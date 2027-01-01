using System;
using System.Collections.Generic;
using ToruVox.Core.Containers;
using ToruVox.Core.Math;

namespace ToruVox.Core.World
{
    /// <summary>
    /// 16x16x16 cubic voxel storage using bit-packed uint (RuntimeId + metadata) and attached BlockEntities.
    /// </summary>
    public sealed class Chunk3D
    {
        public const int Size = 16;
        public const int Volume = 4096;
        public const uint RuntimeIdMask = 0xFFFFF; // Lower 20 bits = RuntimeId, upper 12 bits = metadata

        public ChunkCoord3D Coord { get; }
        public uint[] Blocks { get; } = new uint[Volume];
        public byte[] LightMap { get; }
        public Dictionary<int, BlockEntity> BlockEntities { get; } = new();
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

        public BlockEntity? GetBlockEntity(int lx, int ly, int lz)
        {
            int idx = GetIndex(lx, ly, lz);
            return BlockEntities.TryGetValue(idx, out BlockEntity? entity) ? entity : null;
        }

        public void SetBlockEntity(int lx, int ly, int lz, BlockEntity entity)
        {
            int idx = GetIndex(lx, ly, lz);
            BlockEntities[idx] = entity;
        }

        public bool RemoveBlockEntity(int lx, int ly, int lz, out BlockEntity? removed)
        {
            int idx = GetIndex(lx, ly, lz);
            return BlockEntities.Remove(idx, out removed);
        }

        public static uint ExtractRuntimeId(uint voxel) => voxel & RuntimeIdMask;
    }
}
