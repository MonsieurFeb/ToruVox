using Godot;
using System;
using System.Collections.Generic;
using ToruVox.Core.Blocks;
using ToruVox.Core.World;

namespace ToruVox.Client.Render
{
    public static class NonFullBlockMesherPass
    {
        public static ChunkMeshBuffers BuildNonFullMesh(ChunkSnapshot snapshot, BlockVisualRegistry visuals)
        {
            var buffers = new ChunkMeshBuffers();

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>();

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

                        if (vis.RenderPass != RenderPassType.NonFull && vis.RenderPass != RenderPassType.Cutout)
                            continue;

                        float sky = snapshot.GetSkyLight(lx + 1, ly + 1, lz + 1) / 15f;
                        float block = snapshot.GetBlockLight(lx + 1, ly + 1, lz + 1) / 15f;
                        bool isCutout = vis.RenderPass == RenderPassType.Cutout;

                        foreach (var box in vis.Shape.Boxes)
                        {
                            // Поверхность +X (0)
                            AddBoxFace(vertices, uvs, colors, indices, lx, ly, lz, box, 0, sky, block, 0.84f, visuals, runtimeId, isCutout);
                            // Поверхность -X (1)
                            AddBoxFace(vertices, uvs, colors, indices, lx, ly, lz, box, 1, sky, block, 0.84f, visuals, runtimeId, isCutout);
                            // Поверхность +Y (2)
                            AddBoxFace(vertices, uvs, colors, indices, lx, ly, lz, box, 2, sky, block, 1.00f, visuals, runtimeId, isCutout);
                            // Поверхность -Y (3)
                            AddBoxFace(vertices, uvs, colors, indices, lx, ly, lz, box, 3, sky, block, 0.52f, visuals, runtimeId, isCutout);
                            // Поверхность +Z (4)
                            AddBoxFace(vertices, uvs, colors, indices, lx, ly, lz, box, 4, sky, block, 0.90f, visuals, runtimeId, isCutout);
                            // Поверхность -Z (5)
                            AddBoxFace(vertices, uvs, colors, indices, lx, ly, lz, box, 5, sky, block, 0.76f, visuals, runtimeId, isCutout);
                        }
                    }
                }
            }

            if (vertices.Count > 0)
            {
                buffers.Vertices = vertices.ToArray();
                buffers.Uvs = uvs.ToArray();
                buffers.Colors = colors.ToArray();
                buffers.Indices = indices.ToArray();
            }

            return buffers;
        }

        private static void AddBoxFace(
            List<Vector3> vertices,
            List<Vector2> uvs,
            List<Color> colors,
            List<int> indices,
            int lx, int ly, int lz,
            AabbBox box, int faceIdx,
            float sky, float block, float faceShade,
            BlockVisualRegistry visuals, uint runtimeId, bool isCutout)
        {
            int texId = visuals.GetFaceTexture(runtimeId, faceIdx);

            float x0 = lx + box.MinX, x1 = lx + box.MaxX;
            float y0 = ly + box.MinY, y1 = ly + box.MaxY;
            float z0 = lz + box.MinZ, z1 = lz + box.MaxZ;

            Vector3 v0, v1, v2, v3;
            Vector2 uv0, uv1, uv2, uv3;

            float wX = box.MaxX - box.MinX;
            float wY = box.MaxY - box.MinY;
            float wZ = box.MaxZ - box.MinZ;

            float uMinSide, uMaxSide, vTop, vBottom;
            if (isCutout)
            {
                // В DrawTorch: x = 7..8 (центр 0.5), y = 2..15 (пламя сверху y=2..5, ножка снизу y=6..15)
                // В Godot V=0 — верх текстуры, V=1 — низ текстуры
                float halfW = MathF.Max(wX, wZ) * 0.5f;
                uMinSide = 0.5f - halfW;
                uMaxSide = 0.5f + halfW;
                vTop = 1.0f - wY;   // верх бокса (y1) -> верхняя часть рисунка
                vBottom = 1.0f;     // низ бокса (y0) -> нижний край тайла (y=15)
            }
            else
            {
                uMinSide = 0f;
                uMaxSide = faceIdx is 0 or 1 ? wZ : wX;
                vTop = 1.0f - wY;
                vBottom = 1.0f;
            }

            // Вершины заданы в порядке CCW снаружи, а индексы (0, 2, 1 / 0, 3, 2) разворачивают их в CW для Godot (как в GreedyQuadPacker)
            switch (faceIdx)
            {
                case 0: // +X
                    v0 = new Vector3(x1, y0, z1);
                    v1 = new Vector3(x1, y0, z0);
                    v2 = new Vector3(x1, y1, z0);
                    v3 = new Vector3(x1, y1, z1);
                    uv0 = new Vector2(uMinSide, vBottom);
                    uv1 = new Vector2(uMaxSide, vBottom);
                    uv2 = new Vector2(uMaxSide, vTop);
                    uv3 = new Vector2(uMinSide, vTop);
                    break;

                case 1: // -X
                    v0 = new Vector3(x0, y0, z0);
                    v1 = new Vector3(x0, y0, z1);
                    v2 = new Vector3(x0, y1, z1);
                    v3 = new Vector3(x0, y1, z0);
                    uv0 = new Vector2(uMinSide, vBottom);
                    uv1 = new Vector2(uMaxSide, vBottom);
                    uv2 = new Vector2(uMaxSide, vTop);
                    uv3 = new Vector2(uMinSide, vTop);
                    break;

                case 2: // +Y (верх)
                    v0 = new Vector3(x0, y1, z1);
                    v1 = new Vector3(x1, y1, z1);
                    v2 = new Vector3(x1, y1, z0);
                    v3 = new Vector3(x0, y1, z0);
                    if (isCutout)
                    {
                        uv0 = new Vector2(0.4375f, 0.3125f);
                        uv1 = new Vector2(0.5625f, 0.3125f);
                        uv2 = new Vector2(0.5625f, 0.1875f);
                        uv3 = new Vector2(0.4375f, 0.1875f);
                    }
                    else
                    {
                        uv0 = new Vector2(0, wZ);
                        uv1 = new Vector2(wX, wZ);
                        uv2 = new Vector2(wX, 0);
                        uv3 = new Vector2(0, 0);
                    }
                    break;

                case 3: // -Y (низ)
                    v0 = new Vector3(x0, y0, z0);
                    v1 = new Vector3(x1, y0, z0);
                    v2 = new Vector3(x1, y0, z1);
                    v3 = new Vector3(x0, y0, z1);
                    if (isCutout)
                    {
                        uv0 = new Vector2(0.4375f, 1.0f);
                        uv1 = new Vector2(0.5625f, 1.0f);
                        uv2 = new Vector2(0.5625f, 0.875f);
                        uv3 = new Vector2(0.4375f, 0.875f);
                    }
                    else
                    {
                        uv0 = new Vector2(0, wZ);
                        uv1 = new Vector2(wX, wZ);
                        uv2 = new Vector2(wX, 0);
                        uv3 = new Vector2(0, 0);
                    }
                    break;

                case 4: // +Z
                    v0 = new Vector3(x0, y0, z1);
                    v1 = new Vector3(x1, y0, z1);
                    v2 = new Vector3(x1, y1, z1);
                    v3 = new Vector3(x0, y1, z1);
                    uv0 = new Vector2(uMinSide, vBottom);
                    uv1 = new Vector2(uMaxSide, vBottom);
                    uv2 = new Vector2(uMaxSide, vTop);
                    uv3 = new Vector2(uMinSide, vTop);
                    break;

                default: // -Z
                    v0 = new Vector3(x1, y0, z0);
                    v1 = new Vector3(x0, y0, z0);
                    v2 = new Vector3(x0, y1, z0);
                    v3 = new Vector3(x1, y1, z0);
                    uv0 = new Vector2(uMinSide, vBottom);
                    uv1 = new Vector2(uMaxSide, vBottom);
                    uv2 = new Vector2(uMaxSide, vTop);
                    uv3 = new Vector2(uMinSide, vTop);
                    break;
            }

            int start = vertices.Count;
            vertices.Add(v0);
            vertices.Add(v1);
            vertices.Add(v2);
            vertices.Add(v3);

            uvs.Add(uv0);
            uvs.Add(uv1);
            uvs.Add(uv2);
            uvs.Add(uv3);

            Color color = new Color(texId / 255.0f, sky, block, faceShade);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);

            // Точный порядок индексов Godot для фронтальных граней (как в GreedyQuadPacker.cs)
            indices.Add(start + 0);
            indices.Add(start + 2);
            indices.Add(start + 1);
            indices.Add(start + 0);
            indices.Add(start + 3);
            indices.Add(start + 2);
        }
    }
}
