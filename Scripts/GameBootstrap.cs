using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using static ToruVox.GameModals;

namespace ToruVox
{
    public partial class GameBootstrap : Node3D
    {
        private VoxelWorldData _worldData;
        private InventorySystem _inventory;
        private ChunkRenderPool _renderPool;
        private PlayerController _player;
        private GameHud _hud;
        private GameModals _modals;

        private int _worldGenId = 0;
        //private HashSet<Vector2I> _inFlightChunks = new HashSet<Vector2I>();
        private readonly ConcurrentDictionary<Vector2I, byte> _inFlightChunks = new ConcurrentDictionary<Vector2I, byte>();

        private ConcurrentQueue<(int GenId, Vector2I Coord, ChunkMeshBuffers Solid, ChunkMeshBuffers Glass)> _completedQueue =
            new ConcurrentQueue<(int GenId, Vector2I Coord, ChunkMeshBuffers Solid, ChunkMeshBuffers Glass)>();

        public override void _Ready()
        {
            // Create WorldEnvironment
            var worldEnv = new WorldEnvironment();
            var env = new Godot.Environment();
            env.BackgroundMode = Godot.Environment.BGMode.Color;
            env.BackgroundColor = new Color(0.529f, 0.808f, 0.922f);
            env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            env.AmbientLightColor = Colors.White;
            env.AmbientLightEnergy = 1.0f;
            
            var directionalLight = new DirectionalLight3D();
            directionalLight.RotationDegrees = new Vector3(-45f, 30f, 0f);
            
            worldEnv.Environment = env;
            AddChild(worldEnv);
            AddChild(directionalLight);

            // Initialize components
            _worldData = new VoxelWorldData();
            _worldData.WorldSeed = (int)GD.Randf() * 1000000; // Random seed
            
            _inventory = new InventorySystem();
            _inventory.ResetDefaultInventory();
            
            _renderPool = new ChunkRenderPool(GetWorld3D().Scenario, TextureAtlasGenerator.Generate().AtlasTexture);
            
            _player = new PlayerController();
            _hud = new GameHud();
            _modals = new GameModals();
            
            AddChild(_player);
            AddChild(_hud);
            AddChild(_modals);
            
            // Initialize components
            _player.Initialize(_worldData, _inventory, TextureAtlasGenerator.Generate().AtlasTexture);
            _hud.Initialize(_inventory, _player, TextureAtlasGenerator.Generate().ItemIcons);
            _modals.Initialize(_inventory, TextureAtlasGenerator.Generate().ItemIcons, _worldData,
                () => _player.GlobalPosition,
                () => _player.Yaw,
                () => _player.Pitch);
            
            // Connect events
            _hud.OnPlayPressed += () =>
            {
                _player.IsPlaying = true;
                _player.SetMouseCaptured(true);
            };
            
            _hud.OnOpenInventoryPressed += () =>
            {
                _modals.OpenModal(ModalMode.Craft);
            };
            
            _hud.OnOpenSaveModalPressed += () =>
            {
                _modals.OpenModal(ModalMode.Save);
            };
            
            _hud.OnNewWorldPressed += () =>
            {
                ResetWorldState(TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed), 0f, 0f);
            };
            
            _player.OnRequestOpenModal += (bool useWorkbench) =>
            {
                _modals.OpenModal(ModalMode.Craft, useWorkbench);
            };
            
            _player.OnChunksModified += (List<Vector2I> chunks) =>
            {
                foreach (var chunk in chunks)
                {
                    EnqueueChunkBuild(chunk);
                }
            };
            
            _modals.OnModalClosed += (bool relockMouse) =>
            {
                if (relockMouse)
                {
                    _player.SetMouseCaptured(true);
                }
            };
            
            _modals.OnWorldLoaded += (WorldLoadResult result) =>
            {
                ResetWorldState(result.PlayerPosition, result.Yaw, result.Pitch);
            };
            
            // Reset world state
            ResetWorldState(TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed), 0f, 0f);
        }

        private void ResetWorldState(Vector3 spawnPos, float yaw, float pitch)
        {
            _worldGenId++;
            _worldData.ClearAll();
            
            _player.SetPositionAndRotation(spawnPos, yaw, pitch);
            _player.IsPlaying = false;
            _player.SetMouseCaptured(false);
            
            // Clear all chunks
            _renderPool.ReleaseAllChunks();
            _inFlightChunks.Clear();
            
            // Generate initial chunks around spawn
            var playerChunkCoord = new Vector2I(
                (int)Math.Floor(spawnPos.X / ItemRegistry.ChunkSize),
                (int)Math.Floor(spawnPos.Z / ItemRegistry.ChunkSize)
            );
            
            for (int x = -ItemRegistry.RenderDistance; x <= ItemRegistry.RenderDistance; x++)
            {
                for (int z = -ItemRegistry.RenderDistance; z <= ItemRegistry.RenderDistance; z++)
                {
                    var coord = new Vector2I(playerChunkCoord.X + x, playerChunkCoord.Y + z);
                    EnqueueChunkBuild(coord);
                }
            }
        }

        private void EnqueueChunkBuild(Vector2I coord)
        {
            if (!_inFlightChunks.TryAdd(coord, 0)) return;

            _inFlightChunks.TryAdd(coord, 0);
            
            Task.Run(() =>
            {
                // Generate voxels if missing
                if (!_worldData.ChunkVoxels.ContainsKey(coord))
                {
                    var voxels = TerrainGenerator.GenerateChunkVoxels(
                        coord.X, 
                        coord.Y, 
                        _worldData.WorldSeed, 
                        _worldData.ModifiedBlocks
                    );
                    _worldData.ChunkVoxels[coord] = voxels;
                }

                // Build neighbors
                var neighbors = new ChunkNeighbors();
                if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X - 1, coord.Y), out var nx))
                    neighbors.Nx = nx;
                if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X + 1, coord.Y), out var px))
                    neighbors.Px = px;
                if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X, coord.Y - 1), out var nz))
                    neighbors.Nz = nz;
                if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X, coord.Y + 1), out var pz))
                    neighbors.Pz = pz;

                // Build solid and glass meshes
                var solid = ChunkMesher.BuildPass(_worldData.ChunkVoxels[coord], neighbors, false);
                var glass = ChunkMesher.BuildPass(_worldData.ChunkVoxels[coord], neighbors, true);

                // Enqueue result
                _completedQueue.Enqueue((_worldGenId, coord, solid, glass));
                
                // Remove from in-flight chunks
                _inFlightChunks.TryRemove(coord, out _);
            });
        }

        private void UpdateChunksAroundPlayer()
        {
            var playerChunkCoord = new Vector2I(
                (int)Math.Floor(_player.GlobalPosition.X / ItemRegistry.ChunkSize),
                (int)Math.Floor(_player.GlobalPosition.Z / ItemRegistry.ChunkSize)
            );

            // Schedule chunks within render distance
            var toProcess = new HashSet<Vector2I>();
            for (int x = -ItemRegistry.RenderDistance; x <= ItemRegistry.RenderDistance; x++)
            {
                for (int z = -ItemRegistry.RenderDistance; z <= ItemRegistry.RenderDistance; z++)
                {
                    var coord = new Vector2I(playerChunkCoord.X + x, playerChunkCoord.Y + z);
                    toProcess.Add(coord);
                }
            }

            // Remove chunks outside render distance
            var chunksToRemove = new List<Vector2I>();
            foreach (var chunk in _inFlightChunks.Keys)
            {
                if (!toProcess.Contains(chunk))
                {
                    chunksToRemove.Add(chunk);
                }
            }

            foreach (var chunk in chunksToRemove)
            {
                _inFlightChunks.TryRemove(chunk, out _);
                _renderPool.ReleaseChunk(chunk);
                _worldData.ChunkVoxels.TryRemove(chunk, out _);
            }

            // Enqueue new chunks
            foreach (var coord in toProcess)
            {
                if (!_inFlightChunks.ContainsKey(coord))
                {
                    EnqueueChunkBuild(coord);
                }
            }
        }

        public override void _Process(double delta)
        {
            // Drain completed queue for up to 5.5ms
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5.5 && _completedQueue.TryDequeue(out var item))
            {
                if (item.GenId == _worldGenId)
                {
                    _renderPool.ApplyChunkMesh(item.Coord, item.Solid, item.Glass);
                }
            }

            // Update clouds
            _renderPool.UpdateClouds((float)delta, _player.GlobalPosition);

            // Update chunks around player and dirt growth
            if (_player.IsPlaying && !_modals.IsOpen)
            {
                UpdateChunksAroundPlayer();

                // Process dirt grow queue
                var dirtGrowQueue = _worldData.ProcessDirtGrowQueue(Time.GetTicksMsec() / 1000.0);
                foreach (var chunk in dirtGrowQueue)
                {
                    EnqueueChunkBuild(chunk);
                }
            }

            // Update HUD stats
            _hud.UpdateStats(_player.GlobalPosition, (int)Engine.GetFramesPerSecond());
        }

        public override void _ExitTree()
        {
            _renderPool?.Dispose();
        }
    }
}