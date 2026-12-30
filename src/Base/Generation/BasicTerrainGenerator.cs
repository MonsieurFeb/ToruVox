using System;
using ToruVox.Core.API;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Core.Registries;
using ToruVox.Core.Blocks;

namespace ToruVox.Base.Generation
{
    // Noise-based terrain generator producing hills, caves, ores, lakes, and trees
    public sealed class BasicTerrainGenerator : IWorldGenerator
    {
        public string Id => "base:default";
        private const int SeaLevel = 27;

        public static long CalcSurfaceHeight(long wx, long wz, int seed)
        {
            double ox = seed * 13.37, oz = seed * 29.71;
            double val = 32.0
                + Math.Sin((wx + ox) * 0.08) * 4.5
                + Math.Cos((wz + oz) * 0.08) * 4.5
                + Math.Sin((wx + wz + ox) * 0.04) * 3.5;
            return (long)Math.Floor(val);
        }

        private static double Hash3D(long x, long y, long z, int seed)
        {
            double n = Math.Sin(x * 127.1 + y * 269.5 + z * 311.7 + seed * 74.7) * 43758.5453123;
            return n - Math.Floor(n);
        }

        private static bool IsSandAt(long wx, long wz, long h, double ox, double oz)
        {
            double sandNoise = Math.Sin((wx + ox * 0.7) * 0.16)
                + Math.Cos((wz + oz * 0.7) * 0.16)
                + Math.Sin((wx - wz) * 0.11) * 0.45;
            return (h <= 29 && sandNoise > 0.65) || sandNoise > 1.72;
        }

        private static bool IsCaveAt(long wx, long y, long wz, double ox, double oz)
        {
            if (y <= 1) return false;
            double tilt = y * 0.42;
            double t1 = Math.Sin((wx + ox + tilt) * 0.075 + Math.Cos((wz + oz) * 0.065) * 1.5) + Math.Cos(y * 0.14 + (wz + oz) * 0.055);
            double t2 = Math.Cos((wz + oz - tilt) * 0.075 - Math.Sin((wx + ox) * 0.065) * 1.5) + Math.Sin(y * 0.13 - (wx + ox) * 0.055);
            if (Math.Abs(t1) < 0.29 && Math.Abs(t2) < 0.29) return true;
            double cavern = Math.Sin((wx + ox) * 0.11 + y * 0.06) * Math.Cos((wz + oz) * 0.11 - y * 0.06) + Math.Sin(y * 0.28 + (wx + wz + ox) * 0.07) * 0.75;
            return y >= 3 && y <= 24 && cavern > (y <= 12 ? 0.76 : 0.84);
        }

        private static bool CanPlaceTreeAt(long tx, long tz, long th, int seed, double ox, double oz)
        {
            if (th <= SeaLevel)
                return false;

            if (Hash3D(tx, 0, tz, seed) >= 0.024)
                return false;

            if (IsSandAt(tx, tz, th, ox, oz))
                return false;

            // Не ставим дерево, если поверхность или слой прямо под ней вырезаны пещерой
            if (IsCaveAt(tx, th, tz, ox, oz) || IsCaveAt(tx, th - 1, tz, ox, oz))
                return false;

            return true;
        }

        public void GenerateColumnHeightMap(ChunkColumn column, int seed)
        {
            for (int lx = 0; lx <= 15; lx++)
            {
                for (int lz = 0; lz <= 15; lz++)
                {
                    column.SetSurfaceHeight(lx, lz, CalcSurfaceHeight(column.Cx * 16L + lx, column.Cz * 16L + lz, seed));
                }
            }
        }

        public void GenerateChunk(Chunk3D chunk, ChunkColumn column, Registry<BlockDefinition> blocks, int seed)
        {
            uint grassId = blocks.GetRuntimeId("base:grass");
            uint dirtId = blocks.GetRuntimeId("base:dirt");
            uint stoneId = blocks.GetRuntimeId("base:stone");
            uint sandId = blocks.GetRuntimeId("base:sand");
            uint coalId = blocks.GetRuntimeId("base:coal_ore");
            uint ironId = blocks.GetRuntimeId("base:iron_ore");
            uint goldId = blocks.GetRuntimeId("base:gold_ore");
            uint diamondId = blocks.GetRuntimeId("base:diamond_ore");
            uint logId = blocks.GetRuntimeId("base:log");
            uint leavesId = blocks.GetRuntimeId("base:leaves");
            uint waterSourceId = blocks.GetRuntimeId("base:water_source");
            uint siltId = blocks.GetRuntimeId("base:silt");

            double ox = seed * 13.37, oz = seed * 29.71;

            for (int lx = 0; lx <= 15; lx++)
            {
                for (int lz = 0; lz <= 15; lz++)
                {
                    long h = column.GetSurfaceHeight(lx, lz), wx = chunk.Coord.Cx * 16L + lx, wz = chunk.Coord.Cz * 16L + lz;
                    bool isSand = IsSandAt(wx, wz, h, ox, oz);

                    for (int ly = 0; ly <= 15; ly++)
                    {
                        long wy = chunk.Coord.Cy * 16L + ly;

                        // Заполнение воды в низинах (строго ДО отсечения воздуха wy > h)
                        if (h < SeaLevel && wy > h && wy <= SeaLevel)
                        {
                            chunk.SetVoxel(lx, ly, lz, waterSourceId);
                            continue;
                        }

                        if (wy > h || (wy >= 0 && IsCaveAt(wx, wy, wz, ox, oz)))
                        {
                            continue;
                        }

                        // Дно водоёма покрываем слоем ила (silt)
                        if (h < SeaLevel && (wy == h || wy == h - 1))
                        {
                            chunk.SetVoxel(lx, ly, lz, siltId);
                            continue;
                        }

                        if (wy == h)
                        {
                            chunk.SetVoxel(lx, ly, lz, isSand ? sandId : grassId);
                        }
                        else if (wy >= h - 3)
                        {
                            chunk.SetVoxel(lx, ly, lz, dirtId);
                        }
                        else
                        {
                            double r = Hash3D(wx, wy, wz, seed);
                            if (r < 0.024)
                            {
                                chunk.SetVoxel(lx, ly, lz, coalId);
                            }
                            else if (wy <= 14 && r < 0.026)
                            {
                                chunk.SetVoxel(lx, ly, lz, ironId);
                            }
                            else if (wy < 15 && r < 0.016)
                            {
                                chunk.SetVoxel(lx, ly, lz, goldId);
                            }
                            else if (wy < 7 && r < 0.011)
                            {
                                chunk.SetVoxel(lx, ly, lz, diamondId);
                            }
                            else
                            {
                                chunk.SetVoxel(lx, ly, lz, stoneId);
                            }
                        }
                    }
                }
            }

            // Генерация деревьев (только на нетронутой пещерами травяной поверхности выше уровня моря)
            for (int lx = 0; lx <= 15; lx++)
            {
                for (int lz = 0; lz <= 15; lz++)
                {
                    for (int ly = 0; ly <= 15; ly++)
                    {
                        if (chunk.GetVoxel(lx, ly, lz) != 0)
                        {
                            continue;
                        }

                        long wx = chunk.Coord.Cx * 16L + lx, wy = chunk.Coord.Cy * 16L + ly, wz = chunk.Coord.Cz * 16L + lz;

                        for (long tx = wx - 2; tx <= wx + 2; tx++)
                        {
                            for (long tz = wz - 2; tz <= wz + 2; tz++)
                            {
                                long th = CalcSurfaceHeight(tx, tz, seed);
                                if (wy < th + 1 || wy > th + 5)
                                {
                                    continue;
                                }

                                if (!CanPlaceTreeAt(tx, tz, th, seed, ox, oz))
                                {
                                    continue;
                                }

                                if (wx == tx && wz == tz && wy <= th + 4)
                                {
                                    chunk.SetVoxel(lx, ly, lz, logId);
                                    break;
                                }
                                else if (wy >= th + 3 && Math.Abs(wx - tx) + Math.Abs(wz - tz) + Math.Abs(wy - (th + 4)) <= 3)
                                {
                                    chunk.SetVoxel(lx, ly, lz, leavesId);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
