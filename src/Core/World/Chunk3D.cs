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
        public byte[] LightMap { get; }
        public bool IsDirty { get; set; } = true;

        public Chunk3D(ChunkCoord3D coord)
        {
            Coord = coord;
            LightMap = new byte[Volume];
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

        public byte GetRawLight(int lx, int ly, int lz)
        {
            int idx = GetIndex(lx, ly, lz);
            return LightMap[idx];
        }

        public void SetRawLight(int lx, int ly, int lz, byte rawLight)
        {
            int idx = GetIndex(lx, ly, lz);
            LightMap[idx] = rawLight;
        }

        public byte GetSkyLight(int lx, int ly, int lz)
        {
            int idx = GetIndex(lx, ly, lz);
            return (byte)((LightMap[idx] >> 4) & 0x0F);
        }

        public void SetSkyLight(int lx, int ly, int lz, byte skyLight)
        {
            int idx = GetIndex(lx, ly, lz);
            LightMap[idx] = (byte)((skyLight << 4) | (LightMap[idx] & 0x0F));
        }

        public byte GetBlockLight(int lx, int ly, int lz)
        {
            int idx = GetIndex(lx, ly, lz);
            return (byte)(LightMap[idx] & 0x0F);
        }

        public void SetBlockLight(int lx, int ly, int lz, byte blockLight)
        {
            int idx = GetIndex(lx, ly, lz);
            LightMap[idx] = (byte)((LightMap[idx] & 0xF0) | blockLight);
        }

        public static uint ExtractRuntimeId(uint voxel) => voxel & RuntimeIdMask;
    }
}