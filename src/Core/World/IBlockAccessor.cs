using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;

namespace ToruVox.Core.World
{
    // Read/write voxel and light access abstraction for simulation, physics, and mod systems
    public interface IBlockAccessor
    {
        Registry<BlockDefinition> BlockRegistry { get; }
        uint GetVoxel(WorldBlockPos pos);
        bool SetVoxel(WorldBlockPos pos, uint voxel);
        byte GetRawLight(WorldBlockPos pos);
        byte GetSkyLight(WorldBlockPos pos);
        byte GetBlockLight(WorldBlockPos pos);
    }
}
