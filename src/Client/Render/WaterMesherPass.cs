using Godot;
using System;
using System.Collections.Generic;
using ToruVox.Core.World;
using ToruVox.Core.Blocks;

namespace ToruVox.Client.Render
{
    public static class WaterMesherPass
    {
        public static ChunkMeshBuffers BuildWaterMesh(ChunkSnapshot snapshot, BlockVisualRegistry visuals)
        {
            var buffers = new ChunkMeshBuffers();
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>();

            // Направления: 0:+Y, 1:-Y, 2:+X, 3:-X, 4:+Z, 5:-Z
            var directions = new[]
            {
                new Vector3(0, 1, 0),
                new Vector3(0, -1, 0),
                new Vector3(1, 0, 0),
                new Vector3(-1, 0, 0),
                new Vector3(0, 0, 1),
                new Vector3(0, 0, -1)
            };

            for (int lx = 0; lx < 16; lx++)
            {
                for (int ly = 0; ly < 16; ly++)
                {
                    for (int lz = 0; lz < 16; lz++)
                    {
                        uint voxel = snapshot.GetVoxel(lx + 1, ly + 1, lz + 1);
                        uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);

                        if (runtimeId == 0)
                            continue;

                        var vis = visuals.Get(runtimeId);
                        if (vis.RenderPass != RenderPassType.Liquid)
                            continue;

                        float topY = GetWaterTopY(snapshot, visuals, lx + 1, ly + 1, lz + 1, voxel);
                        float skyLight = snapshot.GetSkyLight(lx + 1, ly + 1, lz + 1) / 15.0f;
                        float blockLight = snapshot.GetBlockLight(lx + 1, ly + 1, lz + 1) / 15.0f;

                        for (int faceIdx = 0; faceIdx < 6; faceIdx++)
                        {
                            var dir = directions[faceIdx];
                            int nx = lx + 1 + (int)dir.X;
                            int ny = ly + 1 + (int)dir.Y;
                            int nz = lz + 1 + (int)dir.Z;

                            uint nVoxel = snapshot.GetVoxel(nx, ny, nz);
                            var nVis = visuals.Get(Chunk3D.ExtractRuntimeId(nVoxel));

                            // Верхнюю грань воды (faceIdx == 0) не скрываем под непрозрачным блоком,
                            // так как её высота topY < 1.0f и между водой и блоком есть зазор
                            if (nVis.IsOpaque && faceIdx != 0)
                                continue;

                            float bottomY = 0.0f;

                            if (nVis.RenderPass == RenderPassType.Liquid)
                            {
                                // Верхнюю и нижнюю грани между двумя блоками жидкости не рисуем
                                if (faceIdx == 0 || faceIdx == 1)
                                    continue;

                                // Для боковых граней: рисуем перемычку только если наш блок воды выше соседа
                                float neighborTopY = GetWaterTopY(snapshot, visuals, nx, ny, nz, nVoxel);
                                if (topY <= neighborTopY + 0.001f)
                                    continue;

                                bottomY = neighborTopY;
                            }

                            float faceShade = faceIdx switch
                            {
                                0 => 1.00f, // +Y
                                1 => 0.52f, // -Y
                                4 => 0.90f, // +Z
                                5 => 0.76f, // -Z
                                _ => 0.84f  // +/-X
                            };

                            int texId = GetFaceTexture(vis, (uint)faceIdx);

                            Vector3 v0, v1, v2, v3;
                            Vector2 uv0, uv1, uv2, uv3;

                            // Порядок вершин + индексы (0, 2, 1 / 0, 3, 2) для фронтальных граней в Godot
                            switch (faceIdx)
                            {
                                case 0: // +Y (верх)
                                    v0 = new Vector3(lx, ly + topY, lz + 1);
                                    v1 = new Vector3(lx + 1, ly + topY, lz + 1);
                                    v2 = new Vector3(lx + 1, ly + topY, lz);
                                    v3 = new Vector3(lx, ly + topY, lz);
                                    uv0 = new Vector2(0, 1);
                                    uv1 = new Vector2(1, 1);
                                    uv2 = new Vector2(1, 0);
                                    uv3 = new Vector2(0, 0);
                                    break;

                                case 1: // -Y (низ)
                                    v0 = new Vector3(lx, ly, lz);
                                    v1 = new Vector3(lx + 1, ly, lz);
                                    v2 = new Vector3(lx + 1, ly, lz + 1);
                                    v3 = new Vector3(lx, ly, lz + 1);
                                    uv0 = new Vector2(0, 0);
                                    uv1 = new Vector2(1, 0);
                                    uv2 = new Vector2(1, 1);
                                    uv3 = new Vector2(0, 1);
                                    break;

                                case 2: // +X (право)
                                    v0 = new Vector3(lx + 1, ly + bottomY, lz + 1);
                                    v1 = new Vector3(lx + 1, ly + bottomY, lz);
                                    v2 = new Vector3(lx + 1, ly + topY, lz);
                                    v3 = new Vector3(lx + 1, ly + topY, lz + 1);
                                    uv0 = new Vector2(0, 1 - bottomY);
                                    uv1 = new Vector2(1, 1 - bottomY);
                                    uv2 = new Vector2(1, 1 - topY);
                                    uv3 = new Vector2(0, 1 - topY);
                                    break;

                                case 3: // -X (лево)
                                    v0 = new Vector3(lx, ly + bottomY, lz);
                                    v1 = new Vector3(lx, ly + bottomY, lz + 1);
                                    v2 = new Vector3(lx, ly + topY, lz + 1);
                                    v3 = new Vector3(lx, ly + topY, lz);
                                    uv0 = new Vector2(0, 1 - bottomY);
                                    uv1 = new Vector2(1, 1 - bottomY);
                                    uv2 = new Vector2(1, 1 - topY);
                                    uv3 = new Vector2(0, 1 - topY);
                                    break;

                                case 4: // +Z (перед)
                                    v0 = new Vector3(lx, ly + bottomY, lz + 1);
                                    v1 = new Vector3(lx + 1, ly + bottomY, lz + 1);
                                    v2 = new Vector3(lx + 1, ly + topY, lz + 1);
                                    v3 = new Vector3(lx, ly + topY, lz + 1);
                                    uv0 = new Vector2(0, 1 - bottomY);
                                    uv1 = new Vector2(1, 1 - bottomY);
                                    uv2 = new Vector2(1, 1 - topY);
                                    uv3 = new Vector2(0, 1 - topY);
                                    break;

                                default: // -Z (зад)
                                    v0 = new Vector3(lx + 1, ly + bottomY, lz);
                                    v1 = new Vector3(lx, ly + bottomY, lz);
                                    v2 = new Vector3(lx, ly + topY, lz);
                                    v3 = new Vector3(lx + 1, ly + topY, lz);
                                    uv0 = new Vector2(0, 1 - bottomY);
                                    uv1 = new Vector2(1, 1 - bottomY);
                                    uv2 = new Vector2(1, 1 - topY);
                                    uv3 = new Vector2(0, 1 - topY);
                                    break;
                            }

                            int startIndex = vertices.Count;
                            vertices.Add(v0);
                            vertices.Add(v1);
                            vertices.Add(v2);
                            vertices.Add(v3);

                            uvs.Add(uv0);
                            uvs.Add(uv1);
                            uvs.Add(uv2);
                            uvs.Add(uv3);

                            Color color = new Color(texId / 255.0f, skyLight, blockLight, faceShade);
                            for (int i = 0; i < 4; i++)
                                colors.Add(color);

                            indices.Add(startIndex + 0);
                            indices.Add(startIndex + 2);
                            indices.Add(startIndex + 1);
                            indices.Add(startIndex + 0);
                            indices.Add(startIndex + 3);
                            indices.Add(startIndex + 2);
                        }
                    }
                }
            }

            if (vertices.Count == 0)
                return new ChunkMeshBuffers();

            buffers.Vertices = vertices.ToArray();
            buffers.Uvs = uvs.ToArray();
            buffers.Colors = colors.ToArray();
            buffers.Indices = indices.ToArray();

            return buffers;
        }

        private static float GetWaterTopY(ChunkSnapshot snapshot, BlockVisualRegistry visuals, int px, int py, int pz, uint voxel)
        {
            // Проверяем блок сверху, если не выходим за верхнюю границу снапшота (0..17)
            if (py + 1 < ChunkSnapshot.PaddedSize)
            {
                uint topVoxel = snapshot.GetVoxel(px, py + 1, pz);
                var topVis = visuals.Get(Chunk3D.ExtractRuntimeId(topVoxel));
                if (topVis.RenderPass == RenderPassType.Liquid)
                    return 1.0f;
            }

            int level = (int)((voxel >> 20) & 0x7);
            if (level == 0)
                level = 5; // источник воды

            return level switch
            {
                5 => 0.88f,
                4 => 0.72f,
                3 => 0.56f,
                2 => 0.40f,
                1 => 0.24f,
                _ => 0.0f
            };
        }

        private static int GetFaceTexture(BlockVisualData vis, uint faceIdx)
        {
            return faceIdx switch
            {
                0 => vis.TexPosY,
                1 => vis.TexNegY,
                2 => vis.TexPosX,
                3 => vis.TexNegX,
                4 => vis.TexPosZ,
                _ => vis.TexNegZ
            };
        }
    }
}
