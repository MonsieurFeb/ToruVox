using System;
using System.Buffers;
using ToruVox.Core.Math;

namespace ToruVox.Core.World
{
    // 16x16x16 cubic voxel storage using bit-packed uint (RuntimeId + metadata)
    public sealed class Chunk3D
    {
        public const int Size = 16;
        public const int Volume = 4096;
        public const uint RuntimeIdMask = 0xFFFFF; // Младшие 20 бит — RuntimeId, старшие 12 бит — метаданные

        public ChunkCoord3D Coord { get; }
        public uint[] Blocks { get; } = new uint[Volume];
        public bool IsDirty { get; set; } = true;

        public Chunk3D(ChunkCoord3D coord)
        {
            Coord = coord;
        }

        public static int GetIndex(int lx, int ly, int lz)
        {
            return (ly << 8) | (lz << 4) | lx;
        }

        public uint GetVoxel(int lx, int ly, int lz)
        {
            int index = GetIndex(lx, ly, lz);
            return Blocks[index];
        }

        public void SetVoxel(int lx, int ly, int lz, uint voxel)
        {
            int index = GetIndex(lx, ly, lz);
            Blocks[index] = voxel;
        }

        public static uint ExtractRuntimeId(uint voxel) => voxel & RuntimeIdMask;
    }
}