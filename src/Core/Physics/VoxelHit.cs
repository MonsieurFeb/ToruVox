using ToruVox.Core.Math;

namespace ToruVox.Core.Physics
{
    public readonly record struct VoxelHit(bool Hit, WorldBlockPos BlockPos, WorldBlockPos Normal, uint BlockRuntimeId);
}