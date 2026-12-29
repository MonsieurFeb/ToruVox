using Godot;
using ToruVox.Core.Math;

namespace ToruVox.Client.Render;

// Camera-origin world offset (double -> float) preventing precision jitter at large coordinates
public sealed class CameraRelativeRoot
{
    public WorldEntityPos CameraWorldPos { get; private set; }

    public void UpdateCameraPosition(WorldEntityPos pos) => CameraWorldPos = pos;

    public Vector3 ChunkOriginToRenderPos(ChunkCoord3D coord)
    {
        double wx = coord.Cx * 16.0 - CameraWorldPos.X;
        double wy = coord.Cy * 16.0 - CameraWorldPos.Y;
        double wz = coord.Cz * 16.0 - CameraWorldPos.Z;
        return new Vector3((float)wx, (float)wy, (float)wz);
    }

    public Vector3 WorldPosToRenderPos(WorldEntityPos pos)
    {
        return new Vector3(
            (float)(pos.X - CameraWorldPos.X),
            (float)(pos.Y - CameraWorldPos.Y),
            (float)(pos.Z - CameraWorldPos.Z));
    }
}