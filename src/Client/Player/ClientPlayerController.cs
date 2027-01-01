using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Containers;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Client.Player;

/// <summary>
/// Handles client-side camera look, movement prediction, progressive block breaking, slot selection, and interactions.
/// </summary>
public partial class ClientPlayerController : Node3D
{
    public WorldEntityPos WorldPosition { get; private set; }
    public WorldEntityPos EyePosition => new(WorldPosition.X, WorldPosition.Y + VoxelPhysicsEngine.EyeHeight, WorldPosition.Z);
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public bool IsFlying { get; private set; }
    public bool IsCreative { get; private set; }
    public float Health { get; private set; } = 20f;
    public float MaxHealth { get; private set; } = 20f;

    public int SelectedHotbarIndex { get; private set; }
    public ItemStack[] ClientInventory { get; } = new ItemStack[InventoryContainer.DefaultPlayerInventorySize];
    public ItemStack HeldItem => ClientInventory[SelectedHotbarIndex];

    public string SelectedBlockId
    {
        get
        {
            ItemStack held = HeldItem;
            if (held.IsEmpty || held.RuntimeItemId >= (uint)_items.Count)
                return "core:air";

            ItemDefinition itemDef = _items.Get(held.RuntimeItemId);
            return !string.IsNullOrEmpty(itemDef.PlaceBlockId) ? itemDef.PlaceBlockId : itemDef.Id;
        }
    }

    public uint SelectedBlockRuntimeId
    {
        get
        {
            ItemStack held = HeldItem;
            if (held.IsEmpty || held.RuntimeItemId >= (uint)_items.Count)
                return 0;

            ItemDefinition itemDef = _items.Get(held.RuntimeItemId);
            if (!string.IsNullOrEmpty(itemDef.PlaceBlockId) && _blocks.Contains(itemDef.PlaceBlockId))
                return _blocks.GetRuntimeId(itemDef.PlaceBlockId);

            return 0;
        }
    }

    public float MiningProgress { get; private set; }
    public VoxelHit CurrentHit => VoxelPhysicsEngine.Raycast(_worldCache.GetVoxel, _blocks, EyePosition, LookDir, 6.5, hitLiquids: false);

    public event Action<string>? OnSelectedBlockChanged;
    public event Action? OnInventoryToggleRequested;
    public event Action? OnCloseAnyScreenRequested;

    private IGameSession _session = null!;
    private ClientWorldCache _worldCache = null!;
    private Registry<BlockDefinition> _blocks = null!;
    private Registry<ItemDefinition> _items = null!;
    private TagRegistry _tags = null!;
    private Camera3D _camera = null!;

    private bool _isUiOpen;
    private bool _isMining;
    private WorldBlockPos _miningTargetPos;
    private float _miningElapsed;

    // Client prediction physics state
    private double _velX;
    private double _velY;
    private double _velZ;
    private bool _isGrounded;
    private bool _isInLiquid;
    private int _sequenceId;

    private readonly record struct InputHistoryEntry(WorldEntityPos Position, PhysicsStepInput Input);
    private readonly Dictionary<int, InputHistoryEntry> _history = new();

    public void Initialize(
        IGameSession session,
        ClientWorldCache worldCache,
        Registry<BlockDefinition> blocks,
        Registry<ItemDefinition> items,
        TagRegistry tags,
        WorldEntityPos spawnPos)
    {
        _session = session;
        _worldCache = worldCache;
        _blocks = blocks;
        _items = items;
        _tags = tags;
        WorldPosition = spawnPos;

        _camera = new Camera3D { Fov = 75f, Near = 0.05f, Far = 200f, Current = true };
        AddChild(_camera);

        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public void SetUiOpen(bool isOpen)
    {
        _isUiOpen = isOpen;
        if (isOpen)
        {
            CancelMining();
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    public void UpdateInventory(ItemStack[] slots, int selectedHotbarSlot)
    {
        int count = System.Math.Min(slots.Length, ClientInventory.Length);
        for (int i = 0; i < count; i++)
        {
            ClientInventory[i] = slots[i];
        }

        if ((uint)selectedHotbarSlot < InventoryContainer.HotbarSize)
        {
            SelectedHotbarIndex = selectedHotbarSlot;
        }

        OnSelectedBlockChanged?.Invoke(SelectedBlockId);
    }

    public void ApplyServerState(PlayerStateEvent state)
    {
        IsFlying = state.IsFlying;
        Health = state.Health;
        MaxHealth = state.MaxHealth;
        IsCreative = state.IsCreative;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_isUiOpen)
                {
                    OnCloseAnyScreenRequested?.Invoke();
                }
                else
                {
                    Input.MouseMode = Input.MouseMode == Input.MouseModeEnum.Captured
                        ? Input.MouseModeEnum.Visible
                        : Input.MouseModeEnum.Captured;
                }
                return;
            }

            if (key.Keycode == Key.E)
            {
                OnInventoryToggleRequested?.Invoke();
                return;
            }

            if (_isUiOpen)
                return;

            if (key.Keycode == Key.Q)
            {
                bool entireStack = Input.IsKeyPressed(Key.Ctrl);
                _session.SendCommand(new DropItemCommand(entireStack));
                return;
            }

            if (key.Keycode == Key.F)
            {
                IsFlying = !IsFlying;
                _velY = 0;
                _session.SendCommand(new ToggleFlyCommand());
                return;
            }

            if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key9)
            {
                int idx = (int)(key.Keycode - Key.Key1);
                SelectedHotbarIndex = idx;
                _session.SendCommand(new SelectHotbarSlotCommand(idx));
                OnSelectedBlockChanged?.Invoke(SelectedBlockId);
                return;
            }
        }

        if (_isUiOpen)
            return;

        if (@event is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Yaw -= mm.Relative.X * 0.0025f;
            Pitch = Mathf.Clamp(Pitch - mm.Relative.Y * 0.0025f, -1.56f, 1.56f);
            _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
        }
        else if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                SelectedHotbarIndex = (SelectedHotbarIndex + 1) % InventoryContainer.HotbarSize;
                _session.SendCommand(new SelectHotbarSlotCommand(SelectedHotbarIndex));
                OnSelectedBlockChanged?.Invoke(SelectedBlockId);
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                SelectedHotbarIndex = (SelectedHotbarIndex - 1 + InventoryContainer.HotbarSize) % InventoryContainer.HotbarSize;
                _session.SendCommand(new SelectHotbarSlotCommand(SelectedHotbarIndex));
                OnSelectedBlockChanged?.Invoke(SelectedBlockId);
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    if (Input.MouseMode != Input.MouseModeEnum.Captured)
                    {
                        Input.MouseMode = Input.MouseModeEnum.Captured;
                        return;
                    }

                    HandleLeftPress();
                }
                else
                {
                    CancelMining();
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                if (Input.MouseMode == Input.MouseModeEnum.Captured)
                {
                    HandleRightPress();
                }
            }
        }
    }

    private void HandleLeftPress()
    {
        VoxelHit hit = CurrentHit;
        if (!hit.Hit)
            return;

        if (IsCreative)
        {
            _worldCache.SetBlockLocal(hit.BlockPos, 0);
            _session.SendCommand(new BreakBlockCommand(hit.BlockPos));
            CancelMining();
            return;
        }

        _isMining = true;
        _miningTargetPos = hit.BlockPos;
        _miningElapsed = 0f;
        MiningProgress = 0f;
    }

    private void HandleRightPress()
    {
        VoxelHit hit = CurrentHit;
        if (hit.Hit)
        {
            // Send right-click interaction first (opens chest/workbench/furnace/gravestone/pouch, sets bed spawn, or uses bucket)
            _session.SendCommand(new InteractBlockCommand(hit.BlockPos, hit.Normal));

            // Skip client-side block placement prediction if targeting an interactive functional block or holding a non-block item
            uint targetId = Chunk3D.ExtractRuntimeId(_worldCache.GetVoxel(hit.BlockPos));
            BlockDefinition targetDef = _blocks.Get(targetId);
            if (IsInteractiveBlock(targetDef.Id))
                return;
        }

        uint placeRuntimeId = SelectedBlockRuntimeId;
        if (placeRuntimeId != 0)
        {
            var placeCmd = PlayerInteractionHelper.TryCreatePlaceCommand(
                _worldCache.GetVoxel, _blocks, WorldPosition, Yaw, Pitch, placeRuntimeId);
            if (placeCmd != null)
            {
                _worldCache.SetBlockLocal(placeCmd.Pos, placeCmd.BlockRuntimeId);
                _session.SendCommand(placeCmd);
            }
        }
    }

    private static bool IsInteractiveBlock(string blockId)
    {
        return blockId is "base:workbench"
            or "base:furnace"
            or "base:chest"
            or "base:bed"
            or "base:gravestone"
            or "base:pouch";
    }

    private void CancelMining()
    {
        _isMining = false;
        _miningElapsed = 0f;
        MiningProgress = 0f;
    }

    public override void _Process(double delta)
    {
        double dt = System.Math.Min(delta, 0.1);

        UpdateMining((float)dt);

        float forward = 0f;
        float strafe = 0f;
        bool jump = false;
        bool sneak = false;

        if (!_isUiOpen && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            forward = (Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.S) ? 1 : 0);
            strafe = (Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.A) ? 1 : 0);
            jump = Input.IsKeyPressed(Key.Space);
            sneak = Input.IsKeyPressed(Key.Shift);
        }

        var input = new PhysicsStepInput(forward, strafe, Yaw, jump, sneak, IsFlying, (float)dt);
        var result = VoxelPhysicsEngine.StepPlayer(
            _worldCache.GetVoxel,
            _blocks,
            WorldPosition,
            _velX,
            _velY,
            _velZ,
            _isGrounded,
            input);

        WorldPosition = result.Position;
        _velX = result.VelX;
        _velY = result.VelY;
        _velZ = result.VelZ;
        _isGrounded = result.IsGrounded;
        _isInLiquid = result.IsInLiquid;

        _history[_sequenceId] = new InputHistoryEntry(WorldPosition, input);
        if (_history.Count > 128)
        {
            int oldest = _history.Keys.Min();
            _history.Remove(oldest);
        }

        _session.SendCommand(new InputStateCommand(
            _sequenceId,
            forward,
            strafe,
            Yaw,
            Pitch,
            jump,
            sneak,
            (float)dt));

        _sequenceId++;
    }

    private void UpdateMining(float dt)
    {
        if (!_isMining || _isUiOpen || !Input.IsMouseButtonPressed(MouseButton.Left))
        {
            if (_isMining)
                CancelMining();
            return;
        }

        VoxelHit hit = CurrentHit;
        if (!hit.Hit || hit.BlockPos != _miningTargetPos)
        {
            CancelMining();
            return;
        }

        uint voxel = _worldCache.GetVoxel(hit.BlockPos);
        uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);
        if (runtimeId == CoreBlocks.AirRuntimeId)
        {
            CancelMining();
            return;
        }

        BlockDefinition blockDef = _blocks.Get(runtimeId);
        if (blockDef.Hardness < 0f)
        {
            MiningProgress = 0f;
            return;
        }

        float breakDuration = CalculateBreakDuration(blockDef);
        if (breakDuration <= 0.01f)
        {
            _worldCache.SetBlockLocal(hit.BlockPos, 0);
            _session.SendCommand(new BreakBlockCommand(hit.BlockPos));
            CancelMining();
            return;
        }

        _miningElapsed += dt;
        MiningProgress = Mathf.Clamp(_miningElapsed / breakDuration, 0f, 1f);

        if (MiningProgress >= 1f)
        {
            _worldCache.SetBlockLocal(hit.BlockPos, 0);
            _session.SendCommand(new BreakBlockCommand(hit.BlockPos));
            CancelMining();
        }
    }

    private float CalculateBreakDuration(BlockDefinition blockDef)
    {
        float baseTime = System.Math.Max(0.05f, blockDef.Hardness);
        ItemStack held = HeldItem;

        if (held.IsEmpty || held.RuntimeItemId >= (uint)_items.Count)
            return blockDef.MinToolTier > 0 ? baseTime * 3.0f : baseTime;

        ItemDefinition toolDef = _items.Get(held.RuntimeItemId);
        bool matchesToolTag = !string.IsNullOrEmpty(blockDef.EffectiveToolTag) &&
                              !string.IsNullOrEmpty(toolDef.ToolTag) &&
                              blockDef.EffectiveToolTag == toolDef.ToolTag;

        if (matchesToolTag)
        {
            float speed = System.Math.Max(1.0f, toolDef.MiningSpeedMultiplier);
            return baseTime / speed;
        }

        return blockDef.MinToolTier > 0 ? baseTime * 3.0f : baseTime;
    }

    private System.Numerics.Vector3 LookDir => new(
        (float)(-System.Math.Sin(Yaw) * System.Math.Cos(Pitch)),
        (float)System.Math.Sin(Pitch),
        (float)(-System.Math.Cos(Yaw) * System.Math.Cos(Pitch)));

    public void ApplyServerCorrection(PlayerCorrectionEvent correction)
    {
        if (!_history.TryGetValue(correction.SequenceId, out var entry))
            return;

        double dx = entry.Position.X - correction.AuthoritativePos.X;
        double dy = entry.Position.Y - correction.AuthoritativePos.Y;
        double dz = entry.Position.Z - correction.AuthoritativePos.Z;
        double distSq = dx * dx + dy * dy + dz * dz;

        foreach (var key in _history.Keys.Where(k => k < correction.SequenceId).ToList())
            _history.Remove(key);

        if (distSq < 0.0001)
        {
            _history[correction.SequenceId] = entry with { Position = correction.AuthoritativePos };
            return;
        }

        WorldEntityPos simPos = correction.AuthoritativePos;
        double simVelX = correction.VelX;
        double simVelY = correction.VelY;
        double simVelZ = correction.VelZ;
        bool simGrounded = correction.IsGrounded;
        bool simInLiquid = correction.IsInLiquid;

        _history[correction.SequenceId] = entry with { Position = simPos };

        for (int seq = correction.SequenceId + 1; seq < _sequenceId; seq++)
        {
            if (_history.TryGetValue(seq, out var stepEntry))
            {
                var res = VoxelPhysicsEngine.StepPlayer(
                    _worldCache.GetVoxel,
                    _blocks,
                    simPos,
                    simVelX,
                    simVelY,
                    simVelZ,
                    simGrounded,
                    stepEntry.Input);

                simPos = res.Position;
                simVelX = res.VelX;
                simVelY = res.VelY;
                simVelZ = res.VelZ;
                simGrounded = res.IsGrounded;
                simInLiquid = res.IsInLiquid;

                _history[seq] = stepEntry with { Position = simPos };
            }
        }

        WorldPosition = simPos;
        _velX = simVelX;
        _velY = simVelY;
        _velZ = simVelZ;
        _isGrounded = simGrounded;
        _isInLiquid = simInLiquid;
    }
}
