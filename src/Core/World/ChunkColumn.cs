using System;
using ToruVox.Core.Math;

namespace ToruVox.Core.World
{
    public sealed class ChunkColumn
    {
        public int Cx { get; }
        public int Cz { get; }
        public long[] SurfaceHeightMap { get; } = new long[256];

        public ChunkColumn(int cx, int cz)
        {
            Cx = cx;
            Cz = cz;
        }

        public long GetSurfaceHeight(int lx, int lz)
        {
            int index = (lz << 4) | lx;
            return SurfaceHeightMap[index];
        }

        public void SetSurfaceHeight(int lx, int lz, long height)
        {
            int index = (lz << 4) | lx;
            SurfaceHeightMap[index] = height;
        }
    }
}