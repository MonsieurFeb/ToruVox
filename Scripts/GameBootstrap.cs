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
        private readonly ConcurrentDictionary<Vector2I, byte> _inFlightChunks = new ConcurrentDictionary<Vector2I, byte>();
        private readonly ConcurrentQueue<(int GenId, Vector2I Coord, ChunkMeshBuffers Solid, ChunkMeshBuffers Glass)> _completedQueue =
            new ConcurrentQueue<(int GenId, Vector2I Coord, ChunkMeshBuffers Solid, ChunkMeshBuffers Glass)>();

        public override void _Ready()
        {
            var worldEnv = new WorldEnvironment();
            var env = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.529f, 0.808f, 0.922f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                AmbientLightEnergy = 1.0f
            };
            worldEnv.Environment = env;
            AddChild(worldEnv);

            var directionalLight = new DirectionalLight3D
            {
                RotationDegrees = new Vector3(-45f, 30f, 0f)
            };
            AddChild(directionalLight);

            var atlas = TextureAtlasGenerator.Generate();

            _worldData = new VoxelWorldData
            {
                WorldSeed = (int)(GD.Randi() % 1000000)
            };

            _inventory = new InventorySystem();
            _inventory.ResetDefaultInventory();

            _renderPool = new ChunkRenderPool(GetWorld3D().Scenario, atlas.AtlasTexture);

            _player = new PlayerController();
            _hud = new GameHud();
            _modals = new GameModals();

            // Обёртка CanvasLayer с Layer = 2, чтобы модальные окна были поверх HUD
            var modalLayer = new CanvasLayer { Layer = 2 };
            modalLayer.AddChild(_modals);

            AddChild(_player);
            AddChild(_hud);
            AddChild(modalLayer);

            _player.Initialize(_worldData, _inventory, atlas.AtlasTexture);
            _hud.Initialize(_inventory, _player, atlas.ItemIcons);
            _modals.Initialize(_inventory, atlas.ItemIcons, _worldData,
                () => _player.GlobalPosition,
                () => _player.Yaw,
                () => _player.Pitch);

            _hud.OnPlayPressed += () =>
            {
                _player.IsPlaying = true;
                _hud.SetHudControlsEnabled(true);
                _player.SetMouseCaptured(true);
            };

            _hud.OnOpenInventoryPressed += () =>
            {
                if (_modals.IsOpen) _modals.Close(true);
                else
                {
                    _player.IsModalOpen = true;
                    _player.SetMouseCaptured(false);
                    _modals.OpenModal(ModalMode.Craft, false);
                }
            };

            _hud.OnOpenSaveModalPressed += () =>
            {
                if (_modals.IsOpen) _modals.Close(true);
                else
                {
                    _player.IsModalOpen = true;
                    _player.SetMouseCaptured(false);
                    _modals.OpenModal(ModalMode.Save);
                }
            };

            _hud.OnNewWorldPressed += () =>
            {
                _worldData.WorldSeed = (int)(GD.Randi() % 1000000);
                _worldData.ModifiedBlocks.Clear();
                _inventory.ResetDefaultInventory();
                ResetWorldState(TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed), 0f, 0f, autoStart: true);
            };

            _player.OnRequestOpenModal += (bool useWorkbench) =>
            {
                _player.IsModalOpen = true;
                _player.SetMouseCaptured(false);
                _modals.OpenModal(useWorkbench ? ModalMode.Furnace : ModalMode.Craft, useWorkbench);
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
                _player.IsModalOpen = false;
                if (relockMouse && _player.IsPlaying)
                {
                    _player.SetMouseCaptured(true);
                }
            };

            _modals.OnWorldLoaded += (WorldLoadResult result) =>
            {
                ResetWorldState(result.PlayerPosition, result.Yaw, result.Pitch, autoStart: true);
            };

            ResetWorldState(TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed), 0f, 0f, autoStart: false);
        }

        private void ResetWorldState(Vector3 spawnPos, float yaw, float pitch, bool autoStart)
        {
            _worldGenId++;
            _worldData.ClearAll();

            _player.SetPositionAndRotation(spawnPos, yaw, pitch);
            _player.IsPlaying = autoStart;
            _player.IsModalOpen = false;
            _player.SetMouseCaptured(autoStart);
            _hud.SetHudControlsEnabled(autoStart);

            _renderPool.ReleaseAllChunks();
            _inFlightChunks.Clear();
            while (_completedQueue.TryDequeue(out _)) { }

            UpdateChunksAroundPlayer();
        }

        private void EnqueueChunkBuild(Vector2I coord)
        {
            if (!_inFlightChunks.TryAdd(coord, 0))
                return;

            int genId = _worldGenId;
            int seed = _worldData.WorldSeed;

            Task.Run(() =>
            {
                try
                {
                    if (!_worldData.ChunkVoxels.TryGetValue(coord, out var voxels))
                    {
                        voxels = TerrainGenerator.GenerateChunkVoxels(
                            coord.X,
                            coord.Y,
                            seed,
                            _worldData.ModifiedBlocks
                        );
                        _worldData.ChunkVoxels[coord] = voxels;
                    }

                    var neighbors = new ChunkNeighbors();
                    if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X - 1, coord.Y), out var nx))
                        neighbors.Nx = nx;
                    if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X + 1, coord.Y), out var px))
                        neighbors.Px = px;
                    if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X, coord.Y - 1), out var nz))
                        neighbors.Nz = nz;
                    if (_worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X, coord.Y + 1), out var pz))
                        neighbors.Pz = pz;

                    var solid = ChunkMesher.BuildPass(voxels, neighbors, false);
                    var glass = ChunkMesher.BuildPass(voxels, neighbors, true);

                    _completedQueue.Enqueue((genId, coord, solid, glass));
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"Chunk task failed for {coord}: {ex}");
                }
                finally
                {
                    _inFlightChunks.TryRemove(coord, out _);
                }
            });
        }

        private void UpdateChunksAroundPlayer()
        {
            var playerChunkCoord = new Vector2I(
                Mathf.FloorToInt(_player.GlobalPosition.X / ItemRegistry.ChunkSize),
                Mathf.FloorToInt(_player.GlobalPosition.Z / ItemRegistry.ChunkSize)
            );

            var needed = new HashSet<Vector2I>();
            var toGenerate = new List<(Vector2I coord, int distSq)>();

            for (int dx = -ItemRegistry.RenderDistance; dx <= ItemRegistry.RenderDistance; dx++)
            {
                for (int dz = -ItemRegistry.RenderDistance; dz <= ItemRegistry.RenderDistance; dz++)
                {
                    int distSq = dx * dx + dz * dz;
                    if (distSq <= ItemRegistry.RenderDistance * ItemRegistry.RenderDistance + 2)
                    {
                        var coord = new Vector2I(playerChunkCoord.X + dx, playerChunkCoord.Y + dz);
                        needed.Add(coord);

                        // Ставим в очередь ТОЛЬКО если чанка ещё нет в памяти и он не строится прямо сейчас
                        if (!_worldData.ChunkVoxels.ContainsKey(coord) && !_inFlightChunks.ContainsKey(coord))
                        {
                            toGenerate.Add((coord, distSq));
                        }
                    }
                }
            }

            toGenerate.Sort((a, b) => a.distSq.CompareTo(b.distSq));
            foreach (var item in toGenerate)
            {
                EnqueueChunkBuild(item.coord);
            }

            // Выгружаем далёкие чанки
            foreach (var existing in _worldData.ChunkVoxels.Keys)
            {
                if (!needed.Contains(existing))
                {
                    _renderPool.ReleaseChunk(existing);
                    _worldData.ChunkVoxels.TryRemove(existing, out _);
                }
            }
        }

        public override void _Process(double delta)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalMilliseconds < 5.5 && _completedQueue.TryDequeue(out var item))
            {
                if (item.GenId == _worldGenId)
                {
                    _renderPool.ApplyChunkMesh(item.Coord, item.Solid, item.Glass);
                }
            }

            _renderPool.UpdateClouds((float)delta, _player.GlobalPosition);

            if (_player.IsPlaying && !_modals.IsOpen)
            {
                UpdateChunksAroundPlayer();

                var dirtGrowQueue = _worldData.ProcessDirtGrowQueue(Time.GetTicksMsec() / 1000.0);
                foreach (var chunk in dirtGrowQueue)
                {
                    EnqueueChunkBuild(chunk);
                }
            }

            _hud.UpdateStats(_player.GlobalPosition, (int)Engine.GetFramesPerSecond());
        }

        public override void _ExitTree()
        {
            _renderPool?.Dispose();
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo && keyEvent.Keycode == Key.Escape)
            {
                if (_modals != null && _modals.IsOpen)
                {
                    _modals.Close(true);
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (_player != null && _hud != null)
                {
                    bool resume = !_player.IsPlaying;
                    _player.IsPlaying = resume;
                    _hud.SetHudControlsEnabled(resume);
                    _player.SetMouseCaptured(resume);
                    GetViewport().SetInputAsHandled();
                }
            }
        }
    }
}
