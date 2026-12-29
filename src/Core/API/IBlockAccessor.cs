using ToruVox.Core.Math;
using ToruVox.Core.Blocks;

namespace ToruVox.Core.API
{
    public interface IBlockAccessor
    {
        uint GetBlock(WorldBlockPos pos);
    }
}