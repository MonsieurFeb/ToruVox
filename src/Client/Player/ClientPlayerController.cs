using System;
using System.Collections.Generic;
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
    private double _velocityY;

    public void Initialize(IGameSession session, ClientWorldCache worldCache, Registry<BlockDefinition> blocks, WorldEntityPos spawnPos)
    {
        _session = session;
        _worldCache = worldCache;
        _blocks = blocks;
        WorldPosition = spawnPos;

        _camera = new Camera3D { Fov = 75f, Near = 0.1f, Far = 200f, Current = true };
        AddChild(_camera);

        foreach (var def in blocks.AllByRuntimeId)
        {
            if (def.Id != "core:air" && _placeableBlockIds.Count < 9)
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
                _velocityY = 0;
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
                var hit = VoxelPhysicsEngine.Raycast(_worldCache.GetVoxel, EyePosition, LookDir, 6.5);
                if (hit.Hit)
                {
                    _worldCache.SetBlockLocal(hit.BlockPos, 0);
                    _session.SendCommand(new BreakBlockCommand(hit.BlockPos));
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right && SelectedBlockRuntimeId != 0)
            {
                var hit = VoxelPhysicsEngine.Raycast(_worldCache.GetVoxel, EyePosition, LookDir, 6.5);
                if (hit.Hit)
                {
                    var placePos = hit.BlockPos.Offset((int)hit.Normal.X, (int)hit.Normal.Y, (int)hit.Normal.Z);
                    if (!VoxelPhysicsEngine.IntersectsBlock(WorldPosition, placePos))
                    {
                        _worldCache.SetBlockLocal(placePos, SelectedBlockRuntimeId);
                        _session.SendCommand(new PlaceBlockCommand(placePos, SelectedBlockRuntimeId));
                    }
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        double dt = System.Math.Min(delta, 0.1);
        double forward = (Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.S) ? 1 : 0);
        double strafe = (Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.A) ? 1 : 0);

        double sin = System.Math.Sin(Yaw), cos = System.Math.Cos(Yaw);
        double dirX = -sin * forward + cos * strafe;
        double dirZ = -cos * forward - sin * strafe;
        double len = System.Math.Sqrt(dirX * dirX + dirZ * dirZ);
        if (len > 1e-6) { dirX /= len; dirZ /= len; }

        double speed = IsFlying ? 14.0 : 5.2;
        double dx = dirX * speed * dt;
        double dz = dirZ * speed * dt;

        if (IsFlying)
        {
            double up = (Input.IsKeyPressed(Key.Space) ? 1 : 0) - (Input.IsKeyPressed(Key.Shift) ? 1 : 0);
            double dy = up * speed * dt;
            WorldPosition = new WorldEntityPos(WorldPosition.X + dx, WorldPosition.Y + dy, WorldPosition.Z + dz);
        }
        else
        {
            // Если игрок оказался зажатым в блоке при старте, мягко поднимаем его на поверхность
            int safety = 0;
            while (CheckCollides(WorldPosition) && safety++ < 16)
                WorldPosition = new WorldEntityPos(WorldPosition.X, WorldPosition.Y + 1.0, WorldPosition.Z);

            var feetBlock = WorldPosition.ToBlockPos();
            bool groundChunkReady = _worldCache.IsChunkLoaded(feetBlock.ChunkCoord) &&
                                    _worldCache.IsChunkLoaded(feetBlock.Offset(0, -1, 0).ChunkCoord);

            bool grounded = groundChunkReady && CheckCollides(new WorldEntityPos(WorldPosition.X, WorldPosition.Y - 0.05, WorldPosition.Z));
            if (grounded && _velocityY < 0) _velocityY = 0;
            if (grounded && Input.IsKeyPressed(Key.Space)) _velocityY = 8.2;

            if (groundChunkReady)
                _velocityY -= 24.0 * dt;
            else
                _velocityY = 0;

            double dy = _velocityY * dt;

            double nx = WorldPosition.X + dx;
            if (!CheckCollides(new WorldEntityPos(nx, WorldPosition.Y, WorldPosition.Z)))
                WorldPosition = new WorldEntityPos(nx, WorldPosition.Y, WorldPosition.Z);

            double nz = WorldPosition.Z + dz;
            if (!CheckCollides(new WorldEntityPos(WorldPosition.X, WorldPosition.Y, nz)))
                WorldPosition = new WorldEntityPos(WorldPosition.X, WorldPosition.Y, nz);

            double ny = WorldPosition.Y + dy;
            if (!CheckCollides(new WorldEntityPos(WorldPosition.X, ny, WorldPosition.Z)))
                WorldPosition = new WorldEntityPos(WorldPosition.X, ny, WorldPosition.Z);
            else
                _velocityY = 0;
        }

        _session.SendCommand(new MovePlayerCommand(WorldPosition, Yaw, Pitch));
    }

    private System.Numerics.Vector3 LookDir => new(
        (float)(-System.Math.Sin(Yaw) * System.Math.Cos(Pitch)),
        (float)System.Math.Sin(Pitch),
        (float)(-System.Math.Cos(Yaw) * System.Math.Cos(Pitch))
    );

    private bool CheckCollides(WorldEntityPos feetPos)
    {
        long minX = (long)System.Math.Floor(feetPos.X - 0.299), maxX = (long)System.Math.Floor(feetPos.X + 0.299);
        long minY = (long)System.Math.Floor(feetPos.Y + 0.001), maxY = (long)System.Math.Floor(feetPos.Y + 1.799);
        long minZ = (long)System.Math.Floor(feetPos.Z - 0.299), maxZ = (long)System.Math.Floor(feetPos.Z + 0.299);
        for (long x = minX; x <= maxX; x++)
            for (long y = minY; y <= maxY; y++)
                for (long z = minZ; z <= maxZ; z++)
                {
                    uint id = Chunk3D.ExtractRuntimeId(_worldCache.GetVoxel(new WorldBlockPos(x, y, z)));
                    if (id != 0 && _blocks.Get(id).IsSolid) return true;
                }
        return false;
    }
}
