using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public static class TerrainGenerator
    {
        public static int VoxelIndex(int x, int y, int z)
        {
            return x + z * ItemRegistry.ChunkSize + y * ItemRegistry.ChunkSize * ItemRegistry.ChunkSize;
        }

        public static int GetSurfaceHeightAt(int wx, int wz, int seed)
        {
            double ox = seed * 13.37, oz = seed * 29.71;
            return Mathf.FloorToInt(
                34 +
                Mathf.Sin((float)((wx + ox) * 0.09)) * 3.5f +
                Mathf.Cos((float)((wz + oz) * 0.09)) * 3.5f +
                Mathf.Sin((float)((wx + wz + ox) * 0.045)) * 3.0f
            );
        }

        public static Vector3 GetSpawnCoords(int seed)
        {
            return new Vector3(8.5f, GetSurfaceHeightAt(8, 8, seed) + 3.8f, 8.5f);
        }

        private static double Hash3D(int x, int y, int z, int seed)
        {
            double n = Mathf.Sin((float)(x * 127.1 + y * 269.5 + z * 311.7 + seed * 74.7)) * 43758.5453123;
            return n - Mathf.Floor(n);
        }

        private static bool IsCaveAt(int wx, int y, int wz, double ox, double oz)
        {
            if (y <= 1) return false;
            double tilt = y * 0.42;
            double t1 = Mathf.Sin((float)((wx + ox + tilt) * 0.075 + Mathf.Cos((float)((wz + oz) * 0.065)) * 1.5)) + Mathf.Cos((float)(y * 0.14 + (wz + oz) * 0.055));
            double t2 = Mathf.Cos((float)((wz + oz - tilt) * 0.075 - Mathf.Sin((float)((wx + ox) * 0.065)) * 1.5)) + Mathf.Sin((float)(y * 0.13 - (wx + ox) * 0.055));
            if (Mathf.Abs(t1) < 0.29 && Mathf.Abs(t2) < 0.29) return true;
            double cavern = Mathf.Sin((float)((wx + ox) * 0.11 + y * 0.06)) * Mathf.Cos((float)((wz + oz) * 0.11 - y * 0.06)) + Mathf.Sin((float)(y * 0.28 + (wx + wz + ox) * 0.07)) * 0.75f;
            return y >= 3 && y <= 24 && cavern > (y <= 12 ? 0.76f : 0.84f);
        }

        public static byte[] GenerateChunkVoxels(int cx, int cz, int seed, IReadOnlyDictionary<Vector3I, byte> modifiedBlocks = null)
        {
            byte[] voxels = new byte[ItemRegistry.ChunkSize * ItemRegistry.ChunkHeight * ItemRegistry.ChunkSize];
            double ox = seed * 13.37, oz = seed * 29.71;

            for (int x = 0; x < ItemRegistry.ChunkSize; x++)
            {
                for (int z = 0; z < ItemRegistry.ChunkSize; z++)
                {
                    int wx = cx * ItemRegistry.ChunkSize + x, wz = cz * ItemRegistry.ChunkSize + z;
                    int h = GetSurfaceHeightAt(wx, wz, seed);
                    bool inHouseZone = (cx == 0 && cz == 0 && x >= 2 && x <= 14 && z >= 2 && z <= 14);
                    double sandNoise = Mathf.Sin((float)((wx + ox * 0.7) * 0.16)) + Mathf.Cos((float)((wz + oz * 0.7) * 0.16)) + Mathf.Sin((float)((wx - wz) * 0.11)) * 0.45f;
                    bool isSandPatch = !inHouseZone && ((h <= 28 && sandNoise > 0.65) || sandNoise > 1.72);

                    for (int y = 0; y <= h && y < ItemRegistry.ChunkHeight; y++)
                    {
                        if (!(wx >= 3 && wx <= 13 && wz >= 3 && wz <= 13 && y >= h - 4) && IsCaveAt(wx, y, wz, ox, oz)) continue;
                        if (y == h) voxels[VoxelIndex(x, y, z)] = isSandPatch ? (byte)19 : (byte)1;
                        else if (y >= h - 3) voxels[VoxelIndex(x, y, z)] = (byte)2;
                        else
                        {
                            double r = Hash3D(wx, y, wz, seed);
                            double coal = 0.024, iron = y <= 14 ? 0.026 : (y <= 26 ? 0.015 : 0.006);
                            double gold = y < 15 ? 0.016 : 0, diam = y < 7 ? 0.011 : 0;
                            voxels[VoxelIndex(x, y, z)] = r < coal ? (byte)13 : (r < coal + iron ? (byte)14 : (r < coal + iron + gold ? (byte)20 : (r < coal + iron + gold + diam ? (byte)21 : (byte)3)));
                        }
                    }

                    if (!inHouseZone && x >= 2 && x <= ItemRegistry.ChunkSize - 3 && z >= 2 && z <= ItemRegistry.ChunkSize - 3 && voxels[VoxelIndex(x, h, z)] == 1 && Hash3D(wx, 0, wz, seed) < 0.024 && h + 6 < ItemRegistry.ChunkHeight)
                    {
                        for (int ty = 1; ty <= 4; ty++) voxels[VoxelIndex(x, h + ty, z)] = (byte)4;
                        for (int lx = -2; lx <= 2; lx++)
                        {
                            for (int lz = -2; lz <= 2; lz++)
                            {
                                for (int ly = 3; ly <= 5; ly++)
                                {
                                    if (Mathf.Abs(lx) + Mathf.Abs(lz) + Mathf.Abs(ly - 4) <= 3 && voxels[VoxelIndex(x + lx, h + ly, z + lz)] == 0)
                                    {
                                        voxels[VoxelIndex(x + lx, h + ly, z + lz)] = (byte)5;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (cx == 0 && cz == 0)
            {
                int floorY = GetSurfaceHeightAt(8, 8, seed) + 1;
                for (int hx = 4; hx <= 12; hx++)
                {
                    for (int hz = 4; hz <= 12; hz++)
                    {
                        for (int gy = 2; gy < floorY; gy++) if (voxels[VoxelIndex(hx, gy, hz)] == 0) voxels[VoxelIndex(hx, gy, hz)] = (byte)2;
                        for (int cy = floorY; cy < Math.Min(ItemRegistry.ChunkHeight, floorY + 10); cy++) voxels[VoxelIndex(hx, cy, hz)] = 0;
                        bool inBox = hx >= 5 && hx <= 11 && hz >= 5 && hz <= 11;
                        bool isWall = inBox && (hx == 5 || hx == 11 || hz == 5 || hz == 11);
                        bool isCorner = (hx == 5 || hx == 11) && (hz == 5 || hz == 11);
                        if (inBox)
                        {
                            voxels[VoxelIndex(hx, floorY, hz)] = (byte)8;
                            if (isWall)
                            {
                                for (int wy = 1; wy <= 3 && floorY + wy < ItemRegistry.ChunkHeight; wy++)
                                {
                                    bool isDoor = hx == 8 && hz == 5 && (wy == 1 || wy == 2);
                                    bool isGlass = wy == 2 && ((hz == 5 && (hx == 6 || hx == 10)) || (hz == 11 && hx >= 7 && hx <= 9) || ((hx == 5 || hx == 11) && (hz == 7 || hz == 9)));
                                    voxels[VoxelIndex(hx, floorY + wy, hz)] = isDoor ? (byte)0 : (isGlass ? (byte)18 : (isCorner ? (byte)4 : (byte)6));
                                }
                            }
                        }

                        int dxCenter = Mathf.Abs(hx - 8);
                        if (dxCenter <= 4 && floorY + 7 - dxCenter < ItemRegistry.ChunkHeight)
                        {
                            int roofY = floorY + 7 - dxCenter;
                            if ((hz == 5 || hz == 11) && hx >= 6 && hx <= 10)
                            {
                                for (int fy = floorY + 4; fy < roofY; fy++) voxels[VoxelIndex(hx, fy, hz)] = (byte)6;
                            }
                            voxels[VoxelIndex(hx, roofY, hz)] = (dxCenter == 0 || dxCenter == 4) ? (byte)(4 | (2 << 5)) : (byte)6;
                        }
                    }
                }

                if (floorY + 1 < ItemRegistry.ChunkHeight)
                {
                    voxels[VoxelIndex(6, floorY + 1, 10)] = (byte)7;
                    voxels[VoxelIndex(10, floorY + 1, 10)] = (byte)(12 | (3 << 5));
                }
            }

            // Apply modified blocks if any
            if (modifiedBlocks != null)
            {
                foreach (var kvp in modifiedBlocks)
                {
                    Vector3I pos = kvp.Key;
                    byte blockId = kvp.Value;
                    int chunkX = Mathf.FloorToInt((float)pos.X / ItemRegistry.ChunkSize);
                    int chunkZ = Mathf.FloorToInt((float)pos.Z / ItemRegistry.ChunkSize);
                    if (chunkX == cx && chunkZ == cz && pos.Y >= 0 && pos.Y < ItemRegistry.ChunkHeight)
                    {
                        int voxelIndex = VoxelIndex(pos.X - cx * ItemRegistry.ChunkSize, pos.Y, pos.Z - cz * ItemRegistry.ChunkSize);
                        voxels[voxelIndex] = blockId;
                    }
                }
            }

            return voxels;
        }
    }
}