using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Containers;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Lighting;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Session
{
    /// <summary>
    /// Threaded 20 TPS local simulation loop handling commands, entities, block entities, chunk streaming, and unloading.
    /// </summary>
    public sealed class LocalGameSession : IGameSession
    {
        public WorldInstance World { get; }
        public PlayerEntity LocalPlayer { get; }
        public EntityManager Entities { get; }
        public InventoryCommandHandler InventoryHandler { get; }
        public WorldTime Time => _worldTime;

        public event Action<WorldInstance, WorldBlockPos>? OnScheduledBlockTick;
        public event Action<WorldInstance, WorldBlockPos, uint, uint>? OnBlockChanged;
        public event Action<WorldInstance, PlayerEntity, WorldBlockPos, uint>? OnPlayerBreakBlock;
        public event Action<WorldInstance, PlayerEntity, WorldBlockPos, WorldBlockPos>? OnBlockInteract;
        public event Action<WorldInstance, PlayerEntity, float>? OnPlayerTick;
        public event Action<WorldInstance, PlayerEntity>? OnPlayerRespawn;

        private readonly IWorldGenerator _generator;
        private readonly LightEngine3D _lightEngine = new();
        private readonly WorldTime _worldTime = new();

        private readonly ConcurrentQueue<IClientCommand> _commandQueue = new();
        private readonly ConcurrentQueue<ISessionEvent> _eventQueue = new();
        private readonly ConcurrentQueue<ChunkSnapshot> _snapshotQueue = new();
        private readonly HashSet<ChunkCoord3D> _sentSnapshots = new();

        private readonly List<(WorldBlockPos Pos, long ExecuteAtTick)> _scheduledTicks = new();
        private readonly HashSet<(WorldBlockPos Pos, long ExecuteAtTick)> _scheduledTickSet = new();
        private readonly object _tickLock = new();

        private const int HorizontalRadius = 5;
        private const int VerticalRadius = 5;
        private const int UnloadBuffer = 2;

        private Thread? _tickThread;
        private volatile bool _running;

        public LocalGameSession(
            int seed,
            Registry<BlockDefinition> blockRegistry,
            Registry<ItemDefinition> itemRegistry,
            List<RecipeDefinition> recipes,
            TagRegistry tagRegistry,
            IWorldGenerator generator)
        {
            World = new WorldInstance(seed, blockRegistry, itemRegistry);
            _generator = generator;

            Entities = new EntityManager(World, itemRegistry, _eventQueue);
            InventoryHandler = new InventoryCommandHandler(
                World,
                itemRegistry,
                recipes,
                tagRegistry,
                Entities,
                _eventQueue);

            ChunkColumn col = new(0, 0);
            _generator.GenerateColumnHeightMap(col, seed);
            World.AddColumn(col);

            long surfaceHeight = col.GetSurfaceHeight(8, 8);
            LocalPlayer = new PlayerEntity
            {
                Position = new WorldEntityPos(8.5, surfaceHeight + 2, 8.5),
                Abilities = PlayerAbilities.Creative()
            };

            for (int i = 0; i < 12; i++)
                UpdateChunksAroundPlayer();

            var safePos = new WorldEntityPos(8.5, surfaceHeight + 1, 8.5);
            while (VoxelPhysicsEngine.CheckPlayerCollision(World, safePos) && safePos.Y < surfaceHeight + 32)
            {
                safePos = new WorldEntityPos(safePos.X, safePos.Y + 1.0, safePos.Z);
            }
            LocalPlayer.Position = safePos;
            LocalPlayer.SpawnPoint = safePos;

            InventoryHandler.NotifyInventoryUpdated(LocalPlayer);
            EmitPlayerState();
        }

        public void AdvanceTime(int ticks)
        {
            _worldTime.Advance(ticks);
        }

        public void ScheduleBlockTick(WorldBlockPos pos, int delayTicks)
        {
            long targetTick = _worldTime.TotalTicks + System.Math.Max(1, delayTicks);
            lock (_tickLock)
            {
                if (_scheduledTickSet.Add((pos, targetTick)))
                    _scheduledTicks.Add((pos, targetTick));
            }
        }

        public void NotifyExternalBlockChanged(WorldBlockPos pos, uint oldVoxel, uint newVoxel)
        {
            _eventQueue.Enqueue(new BlockChangedEvent(pos, newVoxel));
            _lightEngine.OnBlockChanged(World, pos, oldVoxel, newVoxel);
            InvalidateChunkAndNeighbors(pos);
        }

        public void NotifyPlayerStateChanged()
        {
            EmitPlayerState();
        }

        public void NotifyPlayerDied(string reasonKey = "death.generic")
        {
            _eventQueue.Enqueue(new PlayerDiedEvent(reasonKey));
            InventoryHandler.NotifyInventoryUpdated(LocalPlayer);
            EmitPlayerState();
        }

        public void Start()
        {
            _running = true;
            _tickThread = new Thread(TickLoop)
            {
                IsBackground = true
            };
            _tickThread.Start();
        }

        private void TickLoop()
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            while (_running)
            {
                long elapsed = stopwatch.ElapsedMilliseconds;
                long targetTime = 50; // 20 TPS

                if (elapsed < targetTime)
                {
                    Thread.Sleep((int)(targetTime - elapsed));
                }

                stopwatch.Restart();
                TickOnce();
            }
        }

        /// <summary>
        /// Executes a single simulation tick (50 ms at 20 TPS).
        /// </summary>
        public void TickOnce()
        {
            _worldTime.Advance(1);

            lock (_tickLock)
            {
                var currentTicks = _worldTime.TotalTicks;
                for (int i = _scheduledTicks.Count - 1; i >= 0; i--)
                {
                    var (pos, executeAtTick) = _scheduledTicks[i];
                    if (executeAtTick <= currentTicks)
                    {
                        _scheduledTicks.RemoveAt(i);
                        _scheduledTickSet.Remove((pos, executeAtTick));
                        OnScheduledBlockTick?.Invoke(World, pos);
                    }
                }
            }

            if (_worldTime.TotalTicks % 20 == 0)
            {
                _eventQueue.Enqueue(new WorldTimeEvent(
                    _worldTime.TotalTicks,
                    _worldTime.TimeOfDay,
                    _worldTime.GetSunIntensity(),
                    _worldTime.GetSunAngleRadians()));
            }

            ProcessCommands();

            // Tick loaded BlockEntities (furnaces, empty-destroy containers)
            foreach (Chunk3D chunk in World.LoadedChunks)
            {
                if (chunk.BlockEntities.Count == 0)
                    continue;

                foreach (BlockEntity entity in chunk.BlockEntities.Values.ToList())
                {
                    if (!entity.IsRemoved)
                    {
                        entity.Tick(World);
                    }
                }
            }

            // Tick dropped items and survival systems
            Entities.Tick(LocalPlayer);
            OnPlayerTick?.Invoke(World, LocalPlayer, 0.05f);

            // Sync active external container UI if open
            if (LocalPlayer.OpenContainerId.HasValue && LocalPlayer.OpenContainerPos.HasValue)
            {
                if (World.GetBlockEntity(LocalPlayer.OpenContainerPos.Value) is ContainerBlockEntity openContainer)
                {
                    InventoryHandler.SendContainerSnapshot(LocalPlayer, openContainer);
                }
                else
                {
                    InventoryHandler.HandleCloseContainer(LocalPlayer);
                }
            }

            UpdateChunksAroundPlayer();
        }

        private void ProcessCommands()
        {
            while (_commandQueue.TryDequeue(out IClientCommand? command))
            {
                switch (command)
                {
                    case MovePlayerCommand moveCmd:
                        if (LocalPlayer.IsFlying || LocalPlayer.Abilities.NoClip || !VoxelPhysicsEngine.CheckPlayerCollision(World, moveCmd.TargetPosition))
                        {
                            LocalPlayer.Position = moveCmd.TargetPosition;
                            LocalPlayer.Yaw = moveCmd.Yaw;
                            LocalPlayer.Pitch = moveCmd.Pitch;
                            EmitPlayerState();
                        }
                        break;

                    case InputStateCommand inputCmd:
                        HandleInputState(inputCmd);
                        break;

                    case BreakBlockCommand breakCmd:
                        HandleBreakBlock(breakCmd);
                        break;

                    case PlaceBlockCommand placeCmd:
                        HandlePlaceBlock(placeCmd);
                        break;

                    case InteractBlockCommand interactCmd:
                        OnBlockInteract?.Invoke(World, LocalPlayer, interactCmd.Pos, interactCmd.Normal);
                        break;

                    case ToggleFlyCommand:
                        if (LocalPlayer.Abilities.CanFly)
                        {
                            LocalPlayer.IsFlying = !LocalPlayer.IsFlying;
                            EmitPlayerState();
                        }
                        break;

                    case SelectHotbarSlotCommand slotCmd:
                        InventoryHandler.HandleSelectHotbarSlot(LocalPlayer, slotCmd);
                        break;

                    case SlotClickCommand clickCmd:
                        InventoryHandler.HandleSlotClick(LocalPlayer, clickCmd);
                        break;

                    case SortContainerCommand sortCmd:
                        InventoryHandler.HandleSortContainer(LocalPlayer, sortCmd);
                        break;

                    case CloseContainerCommand:
                        InventoryHandler.HandleCloseContainer(LocalPlayer);
                        break;

                    case DropItemCommand dropCmd:
                        InventoryHandler.HandleDropItem(LocalPlayer, dropCmd);
                        break;

                    case CraftCommand craftCmd:
                        InventoryHandler.HandleCraft(LocalPlayer, craftCmd);
                        break;

                    case CreativeTakeItemCommand creativeCmd:
                        InventoryHandler.HandleCreativeTakeItem(LocalPlayer, creativeCmd);
                        break;

                    case RespawnCommand:
                        HandleRespawn();
                        break;
                }
            }
        }

        private void HandleInputState(InputStateCommand inputCmd)
        {
            if (LocalPlayer.IsDead)
                return;

            LocalPlayer.Yaw = inputCmd.Yaw;
            LocalPlayer.Pitch = inputCmd.Pitch;
            LocalPlayer.IsSneaking = inputCmd.Sneak;
            LocalPlayer.LastAckedSequence = inputCmd.SequenceId;

            double prevY = LocalPlayer.Position.Y;

            var physicsResult = VoxelPhysicsEngine.StepPlayer(
                World.GetVoxel,
                World.BlockRegistry,
                LocalPlayer.Position,
                LocalPlayer.VelX,
                LocalPlayer.VelY,
                LocalPlayer.VelZ,
                LocalPlayer.IsGrounded,
                new PhysicsStepInput(
                    inputCmd.MoveForward,
                    inputCmd.MoveRight,
                    inputCmd.Yaw,
                    inputCmd.Jump,
                    inputCmd.Sneak,
                    LocalPlayer.IsFlying,
                    inputCmd.DeltaTime
                ));

            LocalPlayer.Position = physicsResult.Position;
            LocalPlayer.VelX = physicsResult.VelX;
            LocalPlayer.VelY = physicsResult.VelY;
            LocalPlayer.VelZ = physicsResult.VelZ;
            LocalPlayer.IsGrounded = physicsResult.IsGrounded;
            LocalPlayer.IsInLiquid = physicsResult.IsInLiquid;

            if (LocalPlayer.IsFlying || LocalPlayer.IsInLiquid)
            {
                LocalPlayer.FallDistance = 0.0;
            }
            else if (physicsResult.Position.Y < prevY)
            {
                LocalPlayer.FallDistance += (prevY - physicsResult.Position.Y);
            }

            _eventQueue.Enqueue(new PlayerCorrectionEvent(
                inputCmd.SequenceId,
                LocalPlayer.Position,
                LocalPlayer.VelX,
                LocalPlayer.VelY,
                LocalPlayer.VelZ,
                LocalPlayer.IsGrounded,
                LocalPlayer.IsInLiquid));
        }

        private void HandleBreakBlock(BreakBlockCommand breakCmd)
        {
            if (LocalPlayer.IsDead)
                return;

            uint oldVoxel = World.GetVoxel(breakCmd.Pos);
            uint runtimeId = Chunk3D.ExtractRuntimeId(oldVoxel);
            if (runtimeId == CoreBlocks.AirRuntimeId)
                return;

            BlockDefinition def = World.BlockRegistry.Get(runtimeId);
            if (def.Hardness < 0f && !LocalPlayer.Abilities.InstantBreak)
                return;

            // Notify module drop/tool systems before the block and its BlockEntity are removed
            OnPlayerBreakBlock?.Invoke(World, LocalPlayer, breakCmd.Pos, oldVoxel);

            World.SetVoxel(breakCmd.Pos, CoreBlocks.AirRuntimeId);
            _eventQueue.Enqueue(new BlockChangedEvent(breakCmd.Pos, CoreBlocks.AirRuntimeId));
            _lightEngine.OnBlockChanged(World, breakCmd.Pos, oldVoxel, CoreBlocks.AirRuntimeId);
            InvalidateChunkAndNeighbors(breakCmd.Pos);

            OnBlockChanged?.Invoke(World, breakCmd.Pos, oldVoxel, CoreBlocks.AirRuntimeId);
        }

        private void HandlePlaceBlock(PlaceBlockCommand placeCmd)
        {
            if (LocalPlayer.IsDead)
                return;

            uint runtimeId = Chunk3D.ExtractRuntimeId(placeCmd.BlockRuntimeId);
            if (runtimeId == CoreBlocks.AirRuntimeId)
                return;

            BlockDefinition blockDef = World.BlockRegistry.Get(runtimeId);
            if (!VoxelPhysicsEngine.CanPlaceBlock(LocalPlayer.Position, placeCmd.Pos, blockDef, placeCmd.BlockRuntimeId))
                return;

            if (!LocalPlayer.Abilities.InfiniteResources)
            {
                ItemStack held = LocalPlayer.HeldItem;
                if (held.IsEmpty)
                    return;

                ItemDefinition itemDef = World.ItemRegistry.Get(held.RuntimeItemId);
                if (itemDef.PlaceBlockId != blockDef.Id)
                    return;

                LocalPlayer.Inventory.SetSlot(LocalPlayer.SelectedHotbarSlot, held.WithCount(held.Count - 1));
                InventoryHandler.SyncPlayerSelectedBlock(LocalPlayer);
                InventoryHandler.NotifyInventoryUpdated(LocalPlayer);
            }

            uint oldVoxel = World.GetVoxel(placeCmd.Pos);
            World.SetVoxel(placeCmd.Pos, placeCmd.BlockRuntimeId);

            _eventQueue.Enqueue(new BlockChangedEvent(placeCmd.Pos, placeCmd.BlockRuntimeId));
            _lightEngine.OnBlockChanged(World, placeCmd.Pos, oldVoxel, placeCmd.BlockRuntimeId);
            InvalidateChunkAndNeighbors(placeCmd.Pos);

            OnBlockChanged?.Invoke(World, placeCmd.Pos, oldVoxel, placeCmd.BlockRuntimeId);
        }

        private void HandleRespawn()
        {
            if (!LocalPlayer.IsDead)
                return;

            LocalPlayer.Health = LocalPlayer.MaxHealth;
            LocalPlayer.FallDistance = 0.0;
            LocalPlayer.VelX = 0.0;
            LocalPlayer.VelY = 0.0;
            LocalPlayer.VelZ = 0.0;

            if (LocalPlayer.SpawnPoint.HasValue)
            {
                LocalPlayer.Position = LocalPlayer.SpawnPoint.Value;
            }

            OnPlayerRespawn?.Invoke(World, LocalPlayer);
            InventoryHandler.NotifyInventoryUpdated(LocalPlayer);
            EmitPlayerState();
        }

        private void EmitPlayerState()
        {
            _eventQueue.Enqueue(new PlayerStateEvent(
                LocalPlayer.Position,
                LocalPlayer.Yaw,
                LocalPlayer.Pitch,
                LocalPlayer.IsFlying,
                LocalPlayer.Health,
                LocalPlayer.MaxHealth,
                LocalPlayer.Abilities.InfiniteResources));
        }

        public void SendCommand(IClientCommand command)
        {
            _commandQueue.Enqueue(command);
        }

        public bool TryDequeueEvent(out ISessionEvent? sessionEvent)
        {
            return _eventQueue.TryDequeue(out sessionEvent);
        }

        public bool TryDequeueChunkSnapshot(out ChunkSnapshot? snapshot)
        {
            return _snapshotQueue.TryDequeue(out snapshot);
        }

        public void Dispose()
        {
            _running = false;

            if (_tickThread != null)
            {
                _tickThread.Join();
            }

            while (_snapshotQueue.TryDequeue(out ChunkSnapshot? snapshot))
            {
                snapshot?.Dispose();
            }
        }

        private void InvalidateChunkAndNeighbors(WorldBlockPos pos)
        {
            var center = pos.ChunkCoord;
            _sentSnapshots.Remove(center);

            if (pos.LocalX == 0)
                _sentSnapshots.Remove(center with { Cx = center.Cx - 1 });
            else if (pos.LocalX == 15)
                _sentSnapshots.Remove(center with { Cx = center.Cx + 1 });

            if (pos.LocalY == 0)
                _sentSnapshots.Remove(center with { Cy = center.Cy - 1 });
            else if (pos.LocalY == 15)
                _sentSnapshots.Remove(center with { Cy = center.Cy + 1 });

            if (pos.LocalZ == 0)
                _sentSnapshots.Remove(center with { Cz = center.Cz - 1 });
            else if (pos.LocalZ == 15)
                _sentSnapshots.Remove(center with { Cz = center.Cz - 1 });
        }

        private void UpdateChunksAroundPlayer()
        {
            var playerChunk = LocalPlayer.Position.ToBlockPos().ChunkCoord;
            int newChunksCount = 0;

            for (int dx = -HorizontalRadius; dx <= HorizontalRadius; dx++)
            {
                for (int dy = -VerticalRadius; dy <= VerticalRadius; dy++)
                {
                    for (int dz = -HorizontalRadius; dz <= HorizontalRadius; dz++)
                    {
                        var coord = new ChunkCoord3D(playerChunk.Cx + dx, playerChunk.Cy + dy, playerChunk.Cz + dz);

                        if (!World.TryGetColumn(coord.Cx, coord.Cz, out var col))
                        {
                            col = new ChunkColumn(coord.Cx, coord.Cz);
                            _generator.GenerateColumnHeightMap(col, World.Seed);
                            World.AddColumn(col);
                        }

                        if (!World.TryGetChunk(coord, out _))
                        {
                            if (newChunksCount >= 64)
                                break;

                            Chunk3D chunk = new Chunk3D(coord);
                            _generator.GenerateChunk(chunk, col!, World.BlockRegistry, World.Seed);
                            World.AddChunk(chunk);

                            _lightEngine.OnChunkGenerated(chunk, col!, World);
                            newChunksCount++;
                        }
                    }
                }
            }

            foreach (var coord in World.LoadedChunkCoords)
            {
                if (World.TryGetChunk(coord, out var ch) && ch != null && ch.IsDirty)
                {
                    ch.IsDirty = false;
                    _sentSnapshots.Remove(coord);
                    foreach (var faceNeighbor in coord.GetFaceNeighbors())
                    {
                        _sentSnapshots.Remove(faceNeighbor);
                    }
                }
            }

            foreach (var coord in World.LoadedChunkCoords)
            {
                if (System.Math.Abs(coord.Cx - playerChunk.Cx) <= HorizontalRadius &&
                    System.Math.Abs(coord.Cy - playerChunk.Cy) <= VerticalRadius &&
                    System.Math.Abs(coord.Cz - playerChunk.Cz) <= HorizontalRadius &&
                    !_sentSnapshots.Contains(coord) &&
                    World.AreAllNeighborsLoaded(coord))
                {
                    _snapshotQueue.Enqueue(World.CreateSnapshot(coord));
                    _sentSnapshots.Add(coord);
                }
            }

            foreach (var coord in World.LoadedChunkCoords.ToList())
            {
                if (System.Math.Abs(coord.Cx - playerChunk.Cx) > HorizontalRadius + UnloadBuffer ||
                    System.Math.Abs(coord.Cy - playerChunk.Cy) > VerticalRadius + UnloadBuffer ||
                    System.Math.Abs(coord.Cz - playerChunk.Cz) > HorizontalRadius + UnloadBuffer)
                {
                    World.RemoveChunk(coord);
                    _sentSnapshots.Remove(coord);
                    _eventQueue.Enqueue(new ChunkUnloadedEvent(coord));
                }
            }
        }
    }
}
