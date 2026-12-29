using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Godot;
using static ToruVox.GameModals;

namespace ToruVox;

/// <summary>Composition root orchestrating world generation, async chunk building, player, HUD, and modals.</summary>
public partial class GameBootstrap : Node3D
{
    private const int SeedModulo = 1_000_000;
    private const double FrameMeshBudgetMs = 5.5;

    private VoxelWorldData _worldData;
    private InventorySystem _inventory;
    private ChunkRenderPool _renderPool;
    private PlayerController _player;
    private GameHud _hud;
    private GameModals _modals;

    private int _worldGenId;
    private readonly ConcurrentDictionary<Vector2I, byte> _inFlightChunks = new();
    private readonly ConcurrentQueue<(int GenId, Vector2I Coord, ChunkMeshBuffers Solid, ChunkMeshBuffers Glass)> _completedQueue = new();

    public override void _Ready()
    {
        SetupEnvironment();

        var atlas = TextureAtlasGenerator.Generate();
        _worldData = new VoxelWorldData { WorldSeed = (int)(GD.Randi() % SeedModulo) };
        _inventory = new InventorySystem();
        _inventory.ResetDefaultInventory();
        _renderPool = new ChunkRenderPool(GetWorld3D().Scenario, atlas.AtlasTexture);

        _player = new PlayerController();
        _hud = new GameHud();
        _modals = new GameModals();

        var modalLayer = new CanvasLayer { Layer = 2 };
        modalLayer.AddChild(_modals);

        AddChild(_player);
        AddChild(_hud);
        AddChild(modalLayer);

        _player.Initialize(_worldData, _inventory, atlas.AtlasTexture);
        _hud.Initialize(_inventory, _player, atlas.ItemIcons);
        _modals.Initialize(_inventory, atlas.ItemIcons, _worldData,
            () => _player.GlobalPosition, () => _player.Yaw, () => _player.Pitch);

        BindEvents();
        ResetWorldState(TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed), 0f, 0f, autoStart: false);
    }

    private void SetupEnvironment()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.529f, 0.808f, 0.922f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                AmbientLightEnergy = 1.0f
            }
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45f, 30f, 0f) });
    }

    private void BindEvents()
    {
        _hud.OnPlayPressed += () => SetPlayState(true);
        _hud.OnOpenInventoryPressed += () => ToggleModal(ModalMode.Craft, useWorkbench: false);
        _hud.OnOpenSaveModalPressed += () => ToggleModal(ModalMode.Save, useWorkbench: false);

        _hud.OnNewWorldPressed += () =>
        {
            _worldData.WorldSeed = (int)(GD.Randi() % SeedModulo);
            _worldData.ModifiedBlocks.Clear();
            _inventory.ResetDefaultInventory();
            ResetWorldState(TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed), 0f, 0f, autoStart: true);
        };

        _player.OnRequestOpenModal += useWorkbench =>
        {
            _player.IsModalOpen = true;
            _player.SetMouseCaptured(false);
            _modals.OpenModal(useWorkbench ? ModalMode.Furnace : ModalMode.Craft, useWorkbench);
        };

        _player.OnChunksModified += chunks =>
        {
            foreach (var chunk in chunks) EnqueueChunkBuild(chunk);
        };

        _modals.OnModalClosed += relockMouse =>
        {
            _player.IsModalOpen = false;
            if (relockMouse && _player.IsPlaying) _player.SetMouseCaptured(true);
        };

        _modals.OnWorldLoaded += res => ResetWorldState(res.PlayerPosition, res.Yaw, res.Pitch, autoStart: true);
    }

    private void ToggleModal(ModalMode mode, bool useWorkbench)
    {
        if (_modals.IsOpen) { _modals.Close(true); return; }
        _player.IsModalOpen = true;
        _player.SetMouseCaptured(false);
        _modals.OpenModal(mode, useWorkbench);
    }

    private void SetPlayState(bool playing)
    {
        _player.IsPlaying = playing;
        _hud.SetHudControlsEnabled(playing);
        _player.SetMouseCaptured(playing);
    }

    private void ResetWorldState(Vector3 spawnPos, float yaw, float pitch, bool autoStart)
    {
        _worldGenId++;
        _worldData.ClearAll();

        _player.SetPositionAndRotation(spawnPos, yaw, pitch);
        _player.IsModalOpen = false;
        SetPlayState(autoStart);

        _renderPool.ReleaseAllChunks();
        _inFlightChunks.Clear();
        while (_completedQueue.TryDequeue(out _)) { }

        UpdateChunksAroundPlayer();
    }

    private void EnqueueChunkBuild(Vector2I coord)
    {
        if (!_inFlightChunks.TryAdd(coord, 0)) return;

        int genId = _worldGenId;
        int seed = _worldData.WorldSeed;

        Task.Run(() =>
        {
            try
            {
                if (!_worldData.ChunkVoxels.TryGetValue(coord, out var voxels))
                {
                    voxels = TerrainGenerator.GenerateChunkVoxels(coord.X, coord.Y, seed, _worldData.ModifiedBlocks);
                    _worldData.ChunkVoxels[coord] = voxels;
                }

                _worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X - 1, coord.Y), out var nx);
                _worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X + 1, coord.Y), out var px);
                _worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X, coord.Y - 1), out var nz);
                _worldData.ChunkVoxels.TryGetValue(new Vector2I(coord.X, coord.Y + 1), out var pz);

                var nb = new ChunkNeighbors { Nx = nx, Px = px, Nz = nz, Pz = pz };
                var solid = ChunkMesher.BuildPass(voxels, nb, glassOnly: false);
                var glass = ChunkMesher.BuildPass(voxels, nb, glassOnly: true);

                _completedQueue.Enqueue((genId, coord, solid, glass));
            }
            catch (Exception ex) { GD.PrintErr($"Chunk task failed for {coord}: {ex}"); }
            finally { _inFlightChunks.TryRemove(coord, out _); }
        });
    }

    private void UpdateChunksAroundPlayer()
    {
        var pChunk = new Vector2I(
            Mathf.FloorToInt(_player.GlobalPosition.X / ItemRegistry.ChunkSize),
            Mathf.FloorToInt(_player.GlobalPosition.Z / ItemRegistry.ChunkSize));

        int r = ItemRegistry.RenderDistance;
        int maxDistSq = r * r + 2;
        var needed = new HashSet<Vector2I>();
        var toGenerate = new List<(Vector2I coord, int distSq)>();

        for (int dx = -r; dx <= r; dx++)
        {
            for (int dz = -r; dz <= r; dz++)
            {
                int distSq = dx * dx + dz * dz;
                if (distSq > maxDistSq) continue;

                var coord = new Vector2I(pChunk.X + dx, pChunk.Y + dz);
                needed.Add(coord);

                if (!_worldData.ChunkVoxels.ContainsKey(coord) && !_inFlightChunks.ContainsKey(coord))
                    toGenerate.Add((coord, distSq));
            }
        }

        toGenerate.Sort((a, b) => a.distSq.CompareTo(b.distSq));
        foreach (var item in toGenerate) EnqueueChunkBuild(item.coord);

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
        while (sw.Elapsed.TotalMilliseconds < FrameMeshBudgetMs && _completedQueue.TryDequeue(out var item))
        {
            if (item.GenId == _worldGenId)
                _renderPool.ApplyChunkMesh(item.Coord, item.Solid, item.Glass);
        }

        _renderPool.UpdateClouds((float)delta, _player.GlobalPosition);

        if (_player.IsPlaying && !_modals.IsOpen)
        {
            UpdateChunksAroundPlayer();
            foreach (var chunk in _worldData.ProcessDirtGrowQueue(Time.GetTicksMsec() / 1000.0))
                EnqueueChunkBuild(chunk);
        }

        _hud.UpdateStats(_player.GlobalPosition, (int)Engine.GetFramesPerSecond());
    }

    public override void _ExitTree() => _renderPool?.Dispose();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo || key.Keycode != Key.Escape) return;

        if (_modals != null && _modals.IsOpen)
        {
            _modals.Close(true);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_player != null && _hud != null)
        {
            SetPlayState(!_player.IsPlaying);
            GetViewport().SetInputAsHandled();
        }
    }
}
