using System;
using System.Collections.Concurrent;
using System.Threading;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Entities;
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
        
        private readonly IWorldGenerator _generator;
        
        private readonly ConcurrentQueue<IClientCommand> _commandQueue = new();
        private readonly ConcurrentQueue<ISessionEvent> _eventQueue = new();
        private readonly ConcurrentQueue<ChunkSnapshot> _snapshotQueue = new();
        private readonly HashSet<ChunkCoord3D> _sentSnapshots = new();
        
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
                    else if (command is BreakBlockCommand breakCmd)
                    {
                        World.SetVoxel(breakCmd.Pos, CoreBlocks.AirRuntimeId);
                        _eventQueue.Enqueue(new BlockChangedEvent(breakCmd.Pos, CoreBlocks.AirRuntimeId));
                        InvalidateChunkAndNeighbors(breakCmd.Pos);
                    }
                    else if (command is PlaceBlockCommand placeCmd)
                    {
                        if (!ToruVox.Core.Physics.VoxelPhysicsEngine.IntersectsBlock(LocalPlayer.Position, placeCmd.Pos))
                        {
                            World.SetVoxel(placeCmd.Pos, placeCmd.BlockRuntimeId);
                            _eventQueue.Enqueue(new BlockChangedEvent(placeCmd.Pos, placeCmd.BlockRuntimeId));
                            InvalidateChunkAndNeighbors(placeCmd.Pos);
                        }
                    }
                    else if (command is ToggleFlyCommand)
                    {
                        LocalPlayer.IsFlying = !LocalPlayer.IsFlying;
                        _eventQueue.Enqueue(new PlayerStateEvent(LocalPlayer.Position, LocalPlayer.Yaw, LocalPlayer.Pitch, LocalPlayer.IsFlying));
                    }
                }
                
                // Вызываем заглушечный метод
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
                // Пустая реализация - просто освобождаем элементы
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
                           // Ограничиваем количество новых чанков до 8 за один вызов
                           if (newChunksCount >= 64)
                               break;
                               
                           Chunk3D chunk = new Chunk3D(coord);
                           _generator.GenerateChunk(chunk, col!, World.BlockRegistry, World.Seed);
                           World.AddChunk(chunk);
                           newChunksCount++;
                       }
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