using ToruVox.Core.Math;

namespace ToruVox.Core.Physics
{
    // Voxel raycast result: hit flag, block position, face normal, and runtime ID
    public readonly record struct VoxelHit(bool Hit, WorldBlockPos BlockPos, WorldBlockPos Normal, uint BlockRuntimeId);
}