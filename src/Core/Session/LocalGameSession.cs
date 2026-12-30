using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Entities;
using ToruVox.Core.Lighting;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Core.Registries;

namespace ToruVox.Core.Session
{
    // Threaded 20 TPS local simulation loop handling commands, chunk streaming, and unloading
    public sealed class LocalGameSession : IGameSession
    {
        public WorldInstance World { get; }
        
        public PlayerEntity LocalPlayer { get; }
        
        public WorldTime Time { get; } = new WorldTime();
        
        /// <summary>
        /// Продвинуть игровое время на заданное количество тиков
        /// </summary>
        /// <param name="ticks">Количество тиков для продвижения</param>
        public void AdvanceTime(int ticks)
        {
            _worldTime.Advance(ticks);
        }
        
        /// <summary>
        /// Планирует выполнение тика блока через заданное количество тиков
        /// </summary>
        /// <param name="pos">Позиция блока</param>
        /// <param name="delayTicks">Задержка в тиках</param>
        public void ScheduleBlockTick(WorldBlockPos pos, int delayTicks)
        {
            long targetTick = _worldTime.TotalTicks + System.Math.Max(1, delayTicks);
            lock (_tickLock)
            {
                if (_scheduledTickSet.Add((pos, targetTick)))
                    _scheduledTicks.Add((pos, targetTick));
            }
        }
        
        private readonly IWorldGenerator _generator;
        private readonly LightEngine3D _lightEngine = new LightEngine3D();
        private readonly WorldTime _worldTime = new();
        
        private readonly ConcurrentQueue<IClientCommand> _commandQueue = new();
        private readonly ConcurrentQueue<ISessionEvent> _eventQueue = new();
        private readonly ConcurrentQueue<ChunkSnapshot> _snapshotQueue = new();
        private readonly HashSet<ChunkCoord3D> _sentSnapshots = new();
        
        private readonly List<(WorldBlockPos Pos, long ExecuteAtTick)> _scheduledTicks = new();
        private readonly HashSet<(WorldBlockPos Pos, long ExecuteAtTick)> _scheduledTickSet = new();
        private readonly object _tickLock = new();
        public event Action<WorldInstance, WorldBlockPos>? OnScheduledBlockTick;
        public event Action<WorldInstance, WorldBlockPos, uint, uint>? OnBlockChanged;
        
        private const int HorizontalRadius = 4;
        private const int VerticalRadius = 3;
        private const int UnloadBuffer = 2;
        
        private Thread? _tickThread;
        private volatile bool _running;
        
        public LocalGameSession(int seed, Registry<BlockDefinition> blockRegistry, IWorldGenerator generator)
        {
            World = new WorldInstance(seed, blockRegistry);
            _generator = generator;
            
            // Создаём стартовую колонну (0, 0)
            ChunkColumn col = new(0, 0);
            _generator.GenerateColumnHeightMap(col, seed);
            World.AddColumn(col);
            
            // Создаём локального игрока с позицией (8.5, col.GetSurfaceHeight(8, 8) + 2, 8.5)
            long surfaceHeight = col.GetSurfaceHeight(8, 8);
            LocalPlayer = new PlayerEntity
            {
                Position = new WorldEntityPos(8.5, surfaceHeight + 2, 8.5)
            };
            for (int i = 0; i < 12; i++)
                UpdateChunksAroundPlayer();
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
                
                // Обновляем время суток
                _worldTime.Advance(1);
                
                // Обрабатываем отложенные тики блоков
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
                
                // Отправляем событие времени суток каждые 20 тиков (50ms * 20 = 1000ms)
                if (_worldTime.TotalTicks % 20 == 0)
                {
                    _eventQueue.Enqueue(new WorldTimeEvent(
                        _worldTime.TotalTicks,
                        _worldTime.TimeOfDay,
                        _worldTime.GetSunIntensity(),
                        _worldTime.GetSunAngleRadians()));
                }
                 
                // Обрабатываем команды из очереди
                while (_commandQueue.TryDequeue(out IClientCommand? command))
                {
                    if (command is MovePlayerCommand cmd)
                    {
                        if (LocalPlayer.IsFlying || !ToruVox.Core.Physics.VoxelPhysicsEngine.CheckPlayerCollision(World, cmd.TargetPosition))
                        {
                            LocalPlayer.Position = cmd.TargetPosition;
                            LocalPlayer.Yaw = cmd.Yaw;
                            LocalPlayer.Pitch = cmd.Pitch;
                            
                            _eventQueue.Enqueue(new PlayerStateEvent(LocalPlayer.Position, LocalPlayer.Yaw, LocalPlayer.Pitch, LocalPlayer.IsFlying));
                        }
                    }
                    else if (command is InputStateCommand inputCmd)
                    {
                        // Обновляем состояние игрока
                        LocalPlayer.Yaw = inputCmd.Yaw;
                        LocalPlayer.Pitch = inputCmd.Pitch;
                        LocalPlayer.IsSneaking = inputCmd.Sneak;
                        LocalPlayer.LastAckedSequence = inputCmd.SequenceId;
                        
                        // Вызываем физический движок для обновления позиции игрока
                        var physicsResult = ToruVox.Core.Physics.VoxelPhysicsEngine.StepPlayer(
                            World.GetVoxel,
                            World.BlockRegistry,
                            LocalPlayer.Position,
                            LocalPlayer.VelX,
                            LocalPlayer.VelY,
                            LocalPlayer.VelZ,
                            LocalPlayer.IsGrounded,
                            new ToruVox.Core.Physics.PhysicsStepInput(
                                inputCmd.MoveForward,
                                inputCmd.MoveRight,
                                inputCmd.Yaw,
                                inputCmd.Jump,
                                inputCmd.Sneak,
                                LocalPlayer.IsFlying,
                                inputCmd.DeltaTime
                            )
                        );
                        
                        // Обновляем состояние игрока результатами физики
                        LocalPlayer.Position = physicsResult.Position;
                        LocalPlayer.VelX = physicsResult.VelX;
                        LocalPlayer.VelY = physicsResult.VelY;
                        LocalPlayer.VelZ = physicsResult.VelZ;
                        LocalPlayer.IsGrounded = physicsResult.IsGrounded;
                        LocalPlayer.IsInWater = physicsResult.IsInWater;
                        
                        // Помещаем событие коррекции игрока в очередь событий
                        _eventQueue.Enqueue(new PlayerCorrectionEvent(
                            inputCmd.SequenceId,
                            LocalPlayer.Position,
                            LocalPlayer.VelX,
                            LocalPlayer.VelY,
                            LocalPlayer.VelZ,
                            LocalPlayer.IsGrounded,
                            LocalPlayer.IsInWater
                        ));
                    }
                    else if (command is BreakBlockCommand breakCmd)
                    {
                        var oldVoxel = World.GetVoxel(breakCmd.Pos);
                        World.SetVoxel(breakCmd.Pos, CoreBlocks.AirRuntimeId);
                        _eventQueue.Enqueue(new BlockChangedEvent(breakCmd.Pos, CoreBlocks.AirRuntimeId));
                        _lightEngine.OnBlockChanged(World, breakCmd.Pos, oldVoxel, CoreBlocks.AirRuntimeId);
                        InvalidateChunkAndNeighbors(breakCmd.Pos);
                        
                        // Вызываем событие изменения блока для самого блока и его соседей
                        OnBlockChanged?.Invoke(World, breakCmd.Pos, oldVoxel, CoreBlocks.AirRuntimeId);
                        var neighbors = new[]
                        {
                            breakCmd.Pos.Offset(1, 0, 0),
                            breakCmd.Pos.Offset(-1, 0, 0),
                            breakCmd.Pos.Offset(0, 1, 0),
                            breakCmd.Pos.Offset(0, -1, 0),
                            breakCmd.Pos.Offset(0, 0, 1),
                            breakCmd.Pos.Offset(0, 0, -1)
                        };
                        foreach (var neighbor in neighbors)
                        {
                            var neighborVoxel = World.GetVoxel(neighbor);
                            OnBlockChanged?.Invoke(World, neighbor, neighborVoxel, CoreBlocks.AirRuntimeId);
                        }
                    }
                    else if (command is PlaceBlockCommand placeCmd)
                    {
                        uint runtimeId = Chunk3D.ExtractRuntimeId(placeCmd.BlockRuntimeId);
                        var blockDef = World.BlockRegistry.Get(runtimeId);
                        if (ToruVox.Core.Physics.VoxelPhysicsEngine.CanPlaceBlock(LocalPlayer.Position, placeCmd.Pos, blockDef, placeCmd.BlockRuntimeId))
                        {
                            var oldVoxel = World.GetVoxel(placeCmd.Pos);
                            World.SetVoxel(placeCmd.Pos, placeCmd.BlockRuntimeId);

                            _eventQueue.Enqueue(new BlockChangedEvent(placeCmd.Pos, placeCmd.BlockRuntimeId));
                            _lightEngine.OnBlockChanged(World, placeCmd.Pos, oldVoxel, placeCmd.BlockRuntimeId);
                            InvalidateChunkAndNeighbors(placeCmd.Pos);
                            
                            // Вызываем событие изменения блока для самого блока и его соседей
                            OnBlockChanged?.Invoke(World, placeCmd.Pos, oldVoxel, placeCmd.BlockRuntimeId);
                            var neighbors = new[]
                            {
                                placeCmd.Pos.Offset(1, 0, 0),
                                placeCmd.Pos.Offset(-1, 0, 0),
                                placeCmd.Pos.Offset(0, 1, 0),
                                placeCmd.Pos.Offset(0, -1, 0),
                                placeCmd.Pos.Offset(0, 0, 1),
                                placeCmd.Pos.Offset(0, 0, -1)
                            };
                            foreach (var neighbor in neighbors)
                            {
                                var neighborVoxel = World.GetVoxel(neighbor);
                                OnBlockChanged?.Invoke(World, neighbor, neighborVoxel, placeCmd.BlockRuntimeId);
                            }
                        }
                    }
                    else if (command is ToggleFlyCommand)
                    {
                        LocalPlayer.IsFlying = !LocalPlayer.IsFlying;
                        _eventQueue.Enqueue(new PlayerStateEvent(LocalPlayer.Position, LocalPlayer.Yaw, LocalPlayer.Pitch, LocalPlayer.IsFlying));
                    }
                }
                
                UpdateChunksAroundPlayer();
            }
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
            
            // Освобождаем все оставшиеся элементы в очереди снапшотов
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
                _sentSnapshots.Remove(center with { Cz = center.Cz + 1 });
        }
        
        private void UpdateChunksAroundPlayer()
        {
            var playerChunk = LocalPlayer.Position.ToBlockPos().ChunkCoord;
            
            // Счётчик новых чанков для ограничения до 8 за один вызов
            int newChunksCount = 0;
            
            // Проходим по кубу вокруг игрока
            for (int dx = -HorizontalRadius; dx <= HorizontalRadius; dx++)
            {
                for (int dy = -VerticalRadius; dy <= VerticalRadius; dy++)
                {
                    for (int dz = -HorizontalRadius; dz <= HorizontalRadius; dz++)
                    {
                        var coord = new ChunkCoord3D(playerChunk.Cx + dx, playerChunk.Cy + dy, playerChunk.Cz + dz);
                        
                        // Проверяем, существует ли колонна
                        if (!World.TryGetColumn(coord.Cx, coord.Cz, out var col))
                        {
                            // Создаём новую колонну
                            col = new ChunkColumn(coord.Cx, coord.Cz);
                            _generator.GenerateColumnHeightMap(col, World.Seed);
                            World.AddColumn(col);
                        }
                        
                        // Проверяем, существует ли чанк
                        if (!World.TryGetChunk(coord, out _))
                        {
                            // Ограничиваем количество новых чанков
                            if (newChunksCount >= 64)
                                break;
                                
                            Chunk3D chunk = new Chunk3D(coord);
                            _generator.GenerateChunk(chunk, col!, World.BlockRegistry, World.Seed);
                            World.AddChunk(chunk);
                            
                            // Инициализируем освещение для нового чанка
                            _lightEngine.OnChunkGenerated(chunk, col!, World);
                            
                            newChunksCount++;
                        }
                    }
                }
            }
            
            // Собираем все чанки, которые стали грязными (например, после пересчёта света BFS в соседних чанках)
            foreach (var coord in World.LoadedChunkCoords)
            {
                if (World.TryGetChunk(coord, out var ch) && ch != null && ch.IsDirty)
                {
                    ch.IsDirty = false;
                    _sentSnapshots.Remove(coord);
                    // Соседям по граням тоже нужно обновить 1-воксельную границу снапшота для плавного света
                    foreach (var faceNeighbor in coord.GetFaceNeighbors())
                    {
                        _sentSnapshots.Remove(faceNeighbor);
                    }
                }
            }

            // Отправляем снапшоты для загруженных чанков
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
            
            // Выгружаем дальние чанки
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
