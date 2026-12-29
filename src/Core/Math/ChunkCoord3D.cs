using System;
using System.Collections.Generic;

namespace ToruVox.Core.Math
{
    // 3D cubic chunk coordinates (Cx, Cy, Cz) with 6- and 26-neighbor lookup
    public readonly record struct ChunkCoord3D(int Cx, int Cy, int Cz)
    {
        public IEnumerable<ChunkCoord3D> GetFaceNeighbors()
        {
            yield return new ChunkCoord3D(Cx + 1, Cy, Cz);
            yield return new ChunkCoord3D(Cx - 1, Cy, Cz);
            yield return new ChunkCoord3D(Cx, Cy + 1, Cz);
            yield return new ChunkCoord3D(Cx, Cy - 1, Cz);
            yield return new ChunkCoord3D(Cx, Cy, Cz + 1);
            yield return new ChunkCoord3D(Cx, Cy, Cz - 1);
        }

        public IEnumerable<ChunkCoord3D> GetAllNeighbors()
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dy == 0 && dz == 0)
                            continue;
                        
                        yield return new ChunkCoord3D(Cx + dx, Cy + dy, Cz + dz);
                    }
                }
            }
        }
    }
}