using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using ToruVox.Client.Player;
using ToruVox.Client.Render;
using ToruVox.Client.UI;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.Registries;
using ToruVox.Core.Session;
using ToruVox.Core.World;

namespace ToruVox.Client;

/// <summary>
/// Entry scene orchestrating mod loading, LocalGameSession, background meshing, entity rendering, and UI screens.
/// </summary>
public partial class Main : Node3D
{
    private LocalGameSession _session = null!;
    private CameraRelativeRoot _cameraRoot = null!;
    private BlockVisualRegistry _visualRegistry = null!;
    private ChunkRenderPool _renderPool = null!;
    private EntityRenderer _entityRenderer = null!;
    private ClientWorldCache _worldCache = null!;
    private ClientPlayerController _player = null!;
    private HudWidget _hud = null!;
    private InventoryScreen _inventoryScreen = null!;
    private ContainerScreen _containerScreen = null!;
    private SkyAndDayNightController? _skyController;

    private readonly ConcurrentQueue<(ChunkCoord3D Coord, ChunkMeshBuffers Buffers, ChunkMeshBuffers? NonFullBuffers, ChunkMeshBuffers? WaterBuffers)> _readyMeshes = new();
    private readonly HashSet<ChunkCoord3D> _meshingInFlight = new();

    public override void _Ready()
    {
        var skyColor = new Color(0.529f, 0.808f, 0.922f);
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = skyColor,
            SkyHorizonColor = skyColor,
            GroundHorizonColor = skyColor,
            GroundBottomColor = skyColor,
            SunAngleMax = 0f
        };

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            AmbientLightEnergy = 1.0f
        };
        AddChild(new WorldEnvironment { Environment = env });

        var blockRegistry = new Registry<BlockDefinition>();
        var itemRegistry = new Registry<ItemDefinition>();
        var recipes = new List<RecipeDefinition>();
        var tagRegistry = new TagRegistry();
        var generators = new List<object>();
        CoreBlocks.Register(blockRegistry);

        string modsDir = ProjectSettings.GlobalizePath("res://mods");
        if (!Directory.Exists(modsDir))
            modsDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../mods"));
        if (!Directory.Exists(modsDir))
            modsDir = Path.Combine(AppContext.BaseDirectory, "mods");

        GD.Print($"[ToruVox] Loading mods from: {modsDir} (exists: {Directory.Exists(modsDir)})");

        var contentContext = new GameContentContext(blockRegistry, itemRegistry, recipes, tagRegistry, generators);
        var modules = ModuleLoader.LoadAll(modsDir);
        GD.Print($"[ToruVox] Loaded modules count: {modules.Count}");

        foreach (var m in modules)
        {
            GD.Print($"[ToruVox] Init module: {m.Manifest.Id}, ServerModule={m.ServerModule != null}");
            m.ServerModule?.RegisterContent(contentContext);
        }
        foreach (var m in modules)
            m.ServerModule?.PostInit(contentContext);

        if (generators.Count == 0)
            throw new InvalidOperationException($"No IWorldGenerator registered! Checked modsDir: {modsDir}");

        var generator = (IWorldGenerator)generators[0];
        _session = new LocalGameSession(1337, blockRegistry, itemRegistry, recipes, tagRegistry, generator);

        // Bind session delegates and events to GameContentContext after session creation
        contentContext.ScheduleBlockTick = _session.ScheduleBlockTick;
        contentContext.SpawnThrownItem = (stack, pos, vx, vy, vz, delay) =>
            _session.Entities.SpawnThrownItem(stack, pos, vx, vy, vz, delay);
        _session.Entities.OnMergeToPouch = contentContext.MergeDroppedItemsToPouch;
        contentContext.NotifyPlayerDied = _session.NotifyPlayerDied;
        contentContext.NotifyPlayerStateChanged = _session.NotifyPlayerStateChanged;
        contentContext.NotifyPlayerInventoryChanged = () => _session.InventoryHandler.NotifyInventoryUpdated(_session.LocalPlayer);

        _session.OnBlockChanged += contentContext.NotifyBlockChanged;
        _session.OnScheduledBlockTick += contentContext.NotifyScheduledTick;
        _session.OnPlayerBreakBlock += contentContext.NotifyPlayerBreakBlock;
        _session.OnBlockInteract += contentContext.NotifyPlayerInteractBlock;
        _session.OnPlayerTick += contentContext.NotifyPlayerTick;
        contentContext.OnBlockChanged += (_, pos, oldV, newV) => _session.NotifyExternalBlockChanged(pos, oldV, newV);

        _session.Start();

        var atlas = TextureAtlasGenerator.Generate(blockRegistry, itemRegistry);
        _visualRegistry = new BlockVisualRegistry(blockRegistry, atlas.TextureKeyToSlot);
        _cameraRoot = new CameraRelativeRoot();
        _renderPool = new ChunkRenderPool(GetWorld3D().Scenario, atlas.AtlasTexture);
        _entityRenderer = new EntityRenderer(GetWorld3D().Scenario, atlas.AtlasTexture, atlas.TextureKeyToSlot);
        _worldCache = new ClientWorldCache();

        _skyController = new SkyAndDayNightController();
        AddChild(_skyController);

        DirectionalLight3D? sunLight = GetNodeOrNull<DirectionalLight3D>("DirectionalLight3D");
        WorldEnvironment? worldEnv = GetNodeOrNull<WorldEnvironment>("WorldEnvironment");

        if (sunLight == null || worldEnv == null)
        {
            sunLight ??= FindChild("*", true, false) as DirectionalLight3D;
            worldEnv ??= FindChild("*", true, false) as WorldEnvironment;
        }

        _skyController.Initialize(sunLight, worldEnv, _renderPool);
        _skyController.ApplyWorldTime(_session.Time.GetSunIntensity(), (int)_session.Time.TimeOfDay);

        _player = new ClientPlayerController();
        AddChild(_player);
        _player.Initialize(_session, _worldCache, blockRegistry, itemRegistry, tagRegistry, _session.LocalPlayer.Position);

        _hud = new HudWidget();
        AddChild(_hud);
        _hud.Initialize(_session, itemRegistry, atlas.AtlasTexture, atlas.TextureKeyToSlot);

        _inventoryScreen = new InventoryScreen();
        AddChild(_inventoryScreen);
        _inventoryScreen.Initialize(_session, itemRegistry, recipes, tagRegistry, atlas.AtlasTexture, atlas.TextureKeyToSlot);

        _containerScreen = new ContainerScreen();
        AddChild(_containerScreen);
        _containerScreen.Initialize(_session, itemRegistry, recipes, tagRegistry, atlas.AtlasTexture, atlas.TextureKeyToSlot);

        _inventoryScreen.OnClosed += SyncUiCaptureState;
        _containerScreen.OnClosed += SyncUiCaptureState;

        _player.OnInventoryToggleRequested += () =>
        {
            if (_containerScreen.IsOpen)
            {
                _containerScreen.Close();
                SyncUiCaptureState();
                return;
            }

            if (_inventoryScreen.IsOpen)
                _inventoryScreen.Close();
            else
                _inventoryScreen.Open(_player.IsCreative);

            SyncUiCaptureState();
        };

        _player.OnCloseAnyScreenRequested += () =>
        {
            if (_containerScreen.IsOpen)
                _containerScreen.Close();
            if (_inventoryScreen.IsOpen)
                _inventoryScreen.Close();

            SyncUiCaptureState();
        };
    }

    private void SyncUiCaptureState()
    {
        bool anyOpen = _inventoryScreen.IsOpen || _containerScreen.IsOpen;
        _player.SetUiOpen(anyOpen);
    }

    public override void _Process(double delta)
    {
        while (_session.TryDequeueEvent(out var ev))
        {
            if (ev is ChunkUnloadedEvent unloaded)
            {
                _worldCache.RemoveChunk(unloaded.Coord);
                _renderPool.ReleaseChunk(unloaded.Coord);
            }
            else if (ev is WorldTimeEvent timeEv)
            {
                _skyController?.ApplyWorldTime(timeEv.SunIntensity, (int)timeEv.TimeOfDay);
            }
            else if (ev is PlayerCorrectionEvent correction)
            {
                _player.ApplyServerCorrection(correction);
            }
            else if (ev is PlayerStateEvent stateEv)
            {
                _player.ApplyServerState(stateEv);
            }
            else if (ev is BlockChangedEvent blockEv)
            {
                _worldCache.SetBlockLocal(blockEv.Pos, blockEv.NewVoxel);
            }
            else if (ev is InventoryUpdatedEvent invEv)
            {
                _player.UpdateInventory(invEv.Slots, invEv.SelectedHotbarSlot);
                _hud.UpdateHotbar(invEv.Slots, invEv.SelectedHotbarSlot);
                _inventoryScreen.UpdateInventory(invEv.Slots, invEv.CursorStack);
                _containerScreen.UpdatePlayerInventory(invEv.Slots, invEv.CursorStack);
            }
            else if (ev is OpenContainerEvent openEv)
            {
                if (_inventoryScreen.IsOpen)
                    _inventoryScreen.Close();

                _containerScreen.Open(openEv);
                SyncUiCaptureState();
            }
            else if (ev is ContainerUpdatedEvent updEv)
            {
                _containerScreen.UpdateContainer(updEv);
            }
            else if (ev is EntitySpawnedEvent spawnEv)
            {
                _entityRenderer.SpawnOrUpdate(spawnEv.EntityId, spawnEv.EntityType, spawnEv.Position, spawnEv.Stack);
            }
            else if (ev is EntityMovedEvent moveEv)
            {
                _entityRenderer.UpdatePosition(moveEv.EntityId, moveEv.Position);
            }
            else if (ev is EntityRemovedEvent remEv)
            {
                _entityRenderer.RemoveEntity(remEv.EntityId);
            }
            else if (ev is PlayerDiedEvent diedEv)
            {
                if (_containerScreen.IsOpen)
                    _containerScreen.Close();
                if (_inventoryScreen.IsOpen)
                    _inventoryScreen.Close();

                SyncUiCaptureState();
                _hud.ShowDeathScreen();
            }
        }

        int snapCount = 0;
        while (snapCount++ < 6 && _session.TryDequeueChunkSnapshot(out var snapshot) && snapshot != null)
        {
            _worldCache.UpdateFromSnapshot(snapshot);
            if (_meshingInFlight.Add(snapshot.Coord))
            {
                Task.Run(() =>
                {
                    try
                    {
                        var opaqueBuffers = GreedyMesher3D.BuildOpaqueMesh(snapshot, _visualRegistry);
                        var nonFullBuffers = NonFullBlockMesherPass.BuildNonFullMesh(snapshot, _visualRegistry);
                        var waterBuffers = WaterMesherPass.BuildWaterMesh(snapshot, _visualRegistry);
                        _readyMeshes.Enqueue((snapshot.Coord, opaqueBuffers, nonFullBuffers, waterBuffers));
                    }
                    finally
                    {
                        snapshot.Dispose();
                    }
                });
            }
            else
            {
                snapshot.Dispose();
            }
        }

        _cameraRoot.UpdateCameraPosition(_player.EyePosition);
        _renderPool.UpdateAllChunkTransforms(_cameraRoot);
        _entityRenderer.UpdateAllTransforms(_cameraRoot, (float)delta);

        int meshCount = 0;
        while (meshCount++ < 4 && _readyMeshes.TryDequeue(out var ready))
        {
            _meshingInFlight.Remove(ready.Coord);
            _renderPool.ApplyChunkMesh(ready.Coord, ready.Buffers, ready.NonFullBuffers, ready.WaterBuffers, _cameraRoot);
        }

        if (Input.IsKeyPressed(Key.T))
        {
            _session.AdvanceTime(100);
        }

        _hud.UpdateTelemetry(
            _player.WorldPosition,
            _player.Yaw,
            _player.Pitch,
            _player.CurrentHit,
            (int)Engine.GetFramesPerSecond(),
            _player.IsFlying,
            _player.IsCreative,
            _player.MiningProgress,
            _player.Health,
            _player.MaxHealth);
    }

    public override void _ExitTree()
    {
        _session?.Dispose();
        _renderPool?.Dispose();
        _entityRenderer?.Dispose();
    }
}
