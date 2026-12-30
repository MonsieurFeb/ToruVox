using System;
using System.Buffers;
using ToruVox.Core.Math;

namespace ToruVox.Core.World
{
    // Thread-safe 18x18x18 chunk copy with 1-voxel neighbor border for background meshing
    public sealed class ChunkSnapshot : IDisposable
    {
        public const int PaddedSize = 18;
        public const int PaddedVolume = 5832;

        public ChunkCoord3D Coord { get; }
        public uint[] PaddedBlocks { get; }
        public byte[] PaddedLightMap { get; }

        private bool _disposed = false;

        public ChunkSnapshot(ChunkCoord3D coord)
        {
            Coord = coord;
            PaddedBlocks = ArrayPool<uint>.Shared.Rent(PaddedVolume);
            Array.Clear(PaddedBlocks, 0, PaddedVolume);
            PaddedLightMap = ArrayPool<byte>.Shared.Rent(PaddedVolume);
            Array.Clear(PaddedLightMap, 0, PaddedVolume);
        }

        public uint GetVoxel(int px, int py, int pz)
        {
            // Координаты 0..17, центр чанка 1..16
            int index = (py * PaddedSize * PaddedSize) + (pz * PaddedSize) + px;
            return PaddedBlocks[index];
        }

        public void SetVoxel(int px, int py, int pz, uint voxel)
        {
            // Координаты 0..17, центр чанка 1..16
            int index = (py * PaddedSize * PaddedSize) + (pz * PaddedSize) + px;
            PaddedBlocks[index] = voxel;
        }

        public byte GetRawLight(int px, int py, int pz)
        {
            // Координаты 0..17
            int index = (py * PaddedSize * PaddedSize) + (pz * PaddedSize) + px;
            return PaddedLightMap[index];
        }

        public void SetRawLight(int px, int py, int pz, byte rawLight)
        {
            // Координаты 0..17
            int index = (py * PaddedSize * PaddedSize) + (pz * PaddedSize) + px;
            PaddedLightMap[index] = rawLight;
        }

        public byte GetSkyLight(int px, int py, int pz)
        {
            // Координаты 0..17
            int index = (py * PaddedSize * PaddedSize) + (pz * PaddedSize) + px;
            return (byte)((PaddedLightMap[index] >> 4) & 0x0F);
        }

        public byte GetBlockLight(int px, int py, int pz)
        {
            // Координаты 0..17
            int index = (py * PaddedSize * PaddedSize) + (pz * PaddedSize) + px;
            return (byte)(PaddedLightMap[index] & 0x0F);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                if (PaddedBlocks != null)
                {
                    ArrayPool<uint>.Shared.Return(PaddedBlocks);
                }
                if (PaddedLightMap != null)
                {
                    ArrayPool<byte>.Shared.Return(PaddedLightMap);
                }
                _disposed = true;
            }
        }
    }
}