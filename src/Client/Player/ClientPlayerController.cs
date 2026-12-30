using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Client.Player;

// Handles camera look, movement, flight, slot selection, and block breaking/placing
public partial class ClientPlayerController : Node3D
{
    public WorldEntityPos WorldPosition { get; private set; }
    public WorldEntityPos EyePosition => new(WorldPosition.X, WorldPosition.Y + VoxelPhysicsEngine.EyeHeight, WorldPosition.Z);
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public bool IsFlying { get; private set; }
    public int SelectedHotbarIndex { get; private set; }
    public string SelectedBlockId => _placeableBlockIds.Count > 0 ? _placeableBlockIds[SelectedHotbarIndex] : "core:air";
    public uint SelectedBlockRuntimeId => _placeableBlockIds.Count > 0 ? _blocks.GetRuntimeId(_placeableBlockIds[SelectedHotbarIndex]) : 0;

    public event Action<string>? OnSelectedBlockChanged;

    private IGameSession _session = null!;
    private ClientWorldCache _worldCache = null!;
    private Registry<BlockDefinition> _blocks = null!;
    private readonly List<string> _placeableBlockIds = new();
    private Camera3D _camera = null!;

    // Локальное состояние игрока для синхронизации
    private double _velX;
    private double _velY;
    private double _velZ;
    private bool _isGrounded;
    private bool _isInWater;
    private int _sequenceId;

    // Буфер истории последних кадров для reconciliation
    private readonly record struct InputHistoryEntry(WorldEntityPos Position, PhysicsStepInput Input);
    private readonly Dictionary<int, InputHistoryEntry> _history = new();

    public void Initialize(IGameSession session, ClientWorldCache worldCache, Registry<BlockDefinition> blocks, WorldEntityPos spawnPos)
    {
        _session = session;
        _worldCache = worldCache;
        _blocks = blocks;
        WorldPosition = spawnPos;

        _camera = new Camera3D { Fov = 75f, Near = 0.05f, Far = 200f, Current = true };
        AddChild(_camera);

        // Приоритетные блоки для тестирования на 1-м и 2-м слотах
        string[] testBlocks = ["base:torch", "base:water_source"];
        foreach (string testId in testBlocks)
        {
            if (blocks.Contains(testId) && _placeableBlockIds.Count < 9)
                _placeableBlockIds.Add(testId);
        }

        // Заполняем оставшиеся слоты инвентаря остальными зарегистрированными блоками
        foreach (var def in blocks.AllByRuntimeId)
        {
            if (def.Id != "core:air" && !_placeableBlockIds.Contains(def.Id) && _placeableBlockIds.Count < 9)
                _placeableBlockIds.Add(def.Id);
        }

        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Yaw -= mm.Relative.X * 0.0025f;
            Pitch = Mathf.Clamp(Pitch - mm.Relative.Y * 0.0025f, -1.56f, 1.56f);
            _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
                Input.MouseMode = Input.MouseMode == Input.MouseModeEnum.Captured ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
            else if (key.Keycode == Key.F)
            {
                IsFlying = !IsFlying;
                _velY = 0;
                _session.SendCommand(new ToggleFlyCommand());
            }
            else if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key9)
            {
                int idx = (int)(key.Keycode - Key.Key1);
                if (idx < _placeableBlockIds.Count) { SelectedHotbarIndex = idx; OnSelectedBlockChanged?.Invoke(SelectedBlockId); }
            }
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelDown && _placeableBlockIds.Count > 0)
            {
                SelectedHotbarIndex = (SelectedHotbarIndex + 1) % _placeableBlockIds.Count;
                OnSelectedBlockChanged?.Invoke(SelectedBlockId);
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp && _placeableBlockIds.Count > 0)
            {
                SelectedHotbarIndex = (SelectedHotbarIndex - 1 + _placeableBlockIds.Count) % _placeableBlockIds.Count;
                OnSelectedBlockChanged?.Invoke(SelectedBlockId);
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                if (Input.MouseMode != Input.MouseModeEnum.Captured) { Input.MouseMode = Input.MouseModeEnum.Captured; return; }
                var hit = VoxelPhysicsEngine.Raycast(_worldCache.GetVoxel, _blocks, EyePosition, LookDir, 6.5, hitLiquids: false);
                if (hit.Hit)
                {
                    _worldCache.SetBlockLocal(hit.BlockPos, 0);
                    _session.SendCommand(new BreakBlockCommand(hit.BlockPos));
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right && SelectedBlockRuntimeId != 0)
            {
                var hit = VoxelPhysicsEngine.Raycast(_worldCache.GetVoxel, _blocks, EyePosition, LookDir, 6.5, hitLiquids: false);
                if (hit.Hit)
                {
                    var placePos = hit.BlockPos.Offset((int)hit.Normal.X, (int)hit.Normal.Y, (int)hit.Normal.Z);
                    uint existingId = Chunk3D.ExtractRuntimeId(_worldCache.GetVoxel(placePos));
                    bool canReplace = existingId == CoreBlocks.AirRuntimeId || _blocks.Get(existingId).RenderPass == RenderPassType.Water;

                    if (canReplace)
                    {
                        var blockDef = _blocks.Get(SelectedBlockRuntimeId);
                        if (VoxelPhysicsEngine.CanPlaceBlock(WorldPosition, placePos, blockDef, SelectedBlockRuntimeId))
                        {
                            _worldCache.SetBlockLocal(placePos, SelectedBlockRuntimeId);
                            _session.SendCommand(new PlaceBlockCommand(placePos, SelectedBlockRuntimeId));
                        }
                    }
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        double dt = System.Math.Min(delta, 0.1);

        // Собираем ввод
        float forward = (Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.S) ? 1 : 0);
        float strafe = (Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.A) ? 1 : 0);
        bool jump = Input.IsKeyPressed(Key.Space);
        bool sneak = Input.IsKeyPressed(Key.Shift);

        // Вызываем VoxelPhysicsEngine.StepPlayer
        var input = new PhysicsStepInput(forward, strafe, Yaw, jump, sneak, IsFlying, (float)dt);
        var result = VoxelPhysicsEngine.StepPlayer(
            _worldCache.GetVoxel,
            _blocks,
            WorldPosition,
            _velX,
            _velY,
            _velZ,
            _isGrounded,
            input
        );

        // Обновляем состояние игрока
        WorldPosition = result.Position;
        _velX = result.VelX;
        _velY = result.VelY;
        _velZ = result.VelZ;
        _isGrounded = result.IsGrounded;
        _isInWater = result.IsInWater;

        // Обновляем буфер истории
        _history[_sequenceId] = new InputHistoryEntry(WorldPosition, input);
        if (_history.Count > 128)
        {
            int oldest = _history.Keys.Min();
            _history.Remove(oldest);
        }

        // Отправляем InputStateCommand на сервер
        _session.SendCommand(new InputStateCommand(
            _sequenceId,
            forward,
            strafe,
            Yaw,
            Pitch,
            jump,
            sneak,
            (float)dt
        ));

        _sequenceId++;
    }

    private System.Numerics.Vector3 LookDir => new(
        (float)(-System.Math.Sin(Yaw) * System.Math.Cos(Pitch)),
        (float)System.Math.Sin(Pitch),
        (float)(-System.Math.Cos(Yaw) * System.Math.Cos(Pitch))
    );

    public void ApplyServerCorrection(PlayerCorrectionEvent correction)
    {
        if (!_history.TryGetValue(correction.SequenceId, out var entry))
            return;

        // Сравниваем серверную позицию с позицией клиента В ТОТ ЖЕ МОМЕНТ ВРЕМЕНИ (historyPos)
        double dx = entry.Position.X - correction.AuthoritativePos.X;
        double dy = entry.Position.Y - correction.AuthoritativePos.Y;
        double dz = entry.Position.Z - correction.AuthoritativePos.Z;
        double distSq = dx * dx + dy * dy + dz * dz;

        // Очищаем устаревшую историю до подтвержденного тика
        foreach (var key in _history.Keys.Where(k => k < correction.SequenceId).ToList())
            _history.Remove(key);

        // Если расхождение ничтожно (погрешность float/double), просто обновляем запись и не дергаем игрока
        if (distSq < 0.0001)
        {
            _history[correction.SequenceId] = entry with { Position = correction.AuthoritativePos };
            return;
        }

        // При реальном расхождении откатываемся к серверному состоянию и пересимулируем инпуты
        WorldEntityPos simPos = correction.AuthoritativePos;
        double simVelX = correction.VelX;
        double simVelY = correction.VelY;
        double simVelZ = correction.VelZ;
        bool simGrounded = correction.IsGrounded;
        bool simInWater = correction.IsInWater;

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
                    stepEntry.Input
                );

                simPos = res.Position;
                simVelX = res.VelX;
                simVelY = res.VelY;
                simVelZ = res.VelZ;
                simGrounded = res.IsGrounded;
                simInWater = res.IsInWater;

                _history[seq] = stepEntry with { Position = simPos };
            }
        }

        WorldPosition = simPos;
        _velX = simVelX;
        _velY = simVelY;
        _velZ = simVelZ;
        _isGrounded = simGrounded;
        _isInWater = simInWater;
    }
}
