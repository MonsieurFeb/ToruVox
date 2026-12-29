using System;

namespace ToruVox.Core.Math
{
    // 64-bit integer world block coordinates (long) with chunk and local (0..15) mapping
    public readonly record struct WorldBlockPos(long X, long Y, long Z)
    {
        public ChunkCoord3D ChunkCoord => new ChunkCoord3D(
            (int)(X >> 4),
            (int)(Y >> 4),
            (int)(Z >> 4)
        );

        public int LocalX => (int)(X & 15);
        public int LocalY => (int)(Y & 15);
        public int LocalZ => (int)(Z & 15);

        public WorldBlockPos Offset(int dx, int dy, int dz) => new WorldBlockPos(X + dx, Y + dy, Z + dz);
    }
}