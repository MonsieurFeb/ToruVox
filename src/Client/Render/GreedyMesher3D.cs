using System;
using ToruVox.Core.Blocks;
using ToruVox.Core.World;

namespace ToruVox.Client.Render;

public static class GreedyMesher3D
{
    public static ChunkMeshBuffers BuildOpaqueMesh(ChunkSnapshot snapshot, BlockVisualRegistry visuals)
    {
        int cap = 4096;
        var packed = new uint[cap * 4];
        var indices = new int[cap * 6];
        var quadLights = new VertexLight[cap * 4];
        int qCount = 0;

        int[] mask = new int[256];
        var cellLights = new VertexLight[256 * 4];
        var tempCornerLights = new VertexLight[4];

        for (int d = 0; d < 3; d++)
        {
            int u = (d + 1) % 3, v = (d + 2) % 3;
            int[] x = [0, 0, 0], q = [0, 0, 0];
            q[d] = 1;

            for (x[d] = -1; x[d] < 16;)
            {
                int n = 0;
                for (x[v] = 0; x[v] < 16; x[v]++)
                {
                    for (x[u] = 0; x[u] < 16; x[u]++)
                    {
                        uint idA = Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(x[0] + 1, x[1] + 1, x[2] + 1));
                        uint idB = Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(x[0] + q[0] + 1, x[1] + q[1] + 1, x[2] + q[2] + 1));
                        var visA = visuals.Get(idA);
                        var visB = visuals.Get(idB);

                        bool validA = idA != 0 && visA.RenderPass == RenderPassType.Opaque;
                        bool validB = idB != 0 && visB.RenderPass == RenderPassType.Opaque;

                        bool showA = validA && !visB.IsOpaque;
                        bool showB = validB && !visA.IsOpaque;

                        if (showA)
                        {
                            int c = (visuals.GetFaceTexture(idA, d * 2) + 1) | ((d * 2) << 8);
                            mask[n] = c;
                            // Нормаль +d, воздушный воксель перед гранью: x + q
                            ComputeFaceCornerLights(snapshot, visuals, x[0] + q[0], x[1] + q[1], x[2] + q[2], u, v, cellLights, n * 4);
                        }
                        else if (showB)
                        {
                            int c = -((visuals.GetFaceTexture(idB, d * 2 + 1) + 1) | ((d * 2 + 1) << 8));
                            mask[n] = c;
                            // Нормаль -d, воздушный воксель перед гранью: x
                            ComputeFaceCornerLights(snapshot, visuals, x[0], x[1], x[2], u, v, cellLights, n * 4);
                        }
                        else
                        {
                            mask[n] = 0;
                        }
                        n++;
                    }
                }
                x[d]++;

                n = 0;
                for (int j = 0; j < 16; j++)
                {
                    for (int i = 0; i < 16;)
                    {
                        int c = mask[n];
                        if (c == 0) { i++; n++; continue; }

                        int baseLightIdx = n * 4;
                        int w = 1, h = 1;
                        while (i + w < 16 && w < 7 && mask[n + w] == c && SameCellLight(cellLights, baseLightIdx, (n + w) * 4))
                            w++;

                        while (j + h < 16 && h < 7 && IsRowMatch(mask, cellLights, n + h * 16, w, c, baseLightIdx))
                            h++;

                        for (int l = 0; l < h; l++)
                            for (int k = 0; k < w; k++)
                                mask[n + k + l * 16] = 0;

                        if (qCount >= cap)
                        {
                            cap *= 2;
                            Array.Resize(ref packed, cap * 4);
                            Array.Resize(ref indices, cap * 6);
                            Array.Resize(ref quadLights, cap * 4);
                        }

                        x[u] = i; x[v] = j;
                        tempCornerLights[0] = cellLights[baseLightIdx];
                        tempCornerLights[1] = cellLights[baseLightIdx + 1];
                        tempCornerLights[2] = cellLights[baseLightIdx + 2];
                        tempCornerLights[3] = cellLights[baseLightIdx + 3];

                        GreedyQuadPacker.AppendQuad(packed, indices, qCount++, c, x, d, u, v, w, h, quadLights, tempCornerLights);
                        i += w; n += w;
                    }
                }
            }
        }
        return GreedyQuadPacker.UnpackBuffers(packed, indices, quadLights, qCount);
    }

    private static bool SameCellLight(VertexLight[] lights, int idxA, int idxB)
    {
        return lights[idxA] == lights[idxB]
            && lights[idxA + 1] == lights[idxB + 1]
            && lights[idxA + 2] == lights[idxB + 2]
            && lights[idxA + 3] == lights[idxB + 3];
    }

    private static bool IsRowMatch(int[] mask, VertexLight[] lights, int offset, int w, int expected, int expectedLightIdx)
    {
        for (int k = 0; k < w; k++)
        {
            if (mask[offset + k] != expected || !SameCellLight(lights, expectedLightIdx, (offset + k) * 4))
                return false;
        }
        return true;
    }

    private static void ComputeFaceCornerLights(
        ChunkSnapshot snapshot, BlockVisualRegistry visuals,
        int fx, int fy, int fz, int u, int v,
        VertexLight[] outLights, int outOffset)
    {
        // Порядок вершин квада в GreedyQuadPacker:
        // 0: (0, 0), 1: (+u, 0), 2: (+u, +v), 3: (0, +v)
        outLights[outOffset]     = SampleCorner(snapshot, visuals, fx, fy, fz, u, -1, v, -1);
        outLights[outOffset + 1] = SampleCorner(snapshot, visuals, fx, fy, fz, u, +1, v, -1);
        outLights[outOffset + 2] = SampleCorner(snapshot, visuals, fx, fy, fz, u, +1, v, +1);
        outLights[outOffset + 3] = SampleCorner(snapshot, visuals, fx, fy, fz, u, -1, v, +1);
    }

    private static VertexLight SampleCorner(
        ChunkSnapshot snapshot, BlockVisualRegistry visuals,
        int fx, int fy, int fz, int u, int su, int v, int sv)
    {
        int duX = u == 0 ? su : 0, duY = u == 1 ? su : 0, duZ = u == 2 ? su : 0;
        int dvX = v == 0 ? sv : 0, dvY = v == 1 ? sv : 0, dvZ = v == 2 ? sv : 0;

        // Переводим локальные координаты чанка (0..15) в координаты 18x18x18 снапшота (+1)
        int sx0 = fx + 1, sy0 = fy + 1, sz0 = fz + 1;
        int sx1 = sx0 + duX, sy1 = sy0 + duY, sz1 = sz0 + duZ;
        int sx2 = sx0 + dvX, sy2 = sy0 + dvY, sz2 = sz0 + dvZ;
        int sx3 = sx0 + duX + dvX, sy3 = sy0 + duY + dvY, sz3 = sz0 + duZ + dvZ;

        bool side1 = visuals.Get(Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(sx1, sy1, sz1))).IsOpaque;
        bool side2 = visuals.Get(Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(sx2, sy2, sz2))).IsOpaque;
        bool corner = (side1 && side2) || visuals.Get(Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(sx3, sy3, sz3))).IsOpaque;

        int occ = (side1 && side2) ? 3 : ((side1 ? 1 : 0) + (side2 ? 1 : 0) + (corner ? 1 : 0));
        float ao = occ switch
        {
            0 => 1.00f,
            1 => 0.75f,
            2 => 0.55f,
            _ => 0.35f
        };

        // Усредняем SkyLight и BlockLight по незакрытым вокселям вокруг угла
        int sumSky = snapshot.GetSkyLight(sx0, sy0, sz0);
        int sumBlock = snapshot.GetBlockLight(sx0, sy0, sz0);
        int count = 1;

        if (!side1)
        {
            sumSky += snapshot.GetSkyLight(sx1, sy1, sz1);
            sumBlock += snapshot.GetBlockLight(sx1, sy1, sz1);
            count++;
        }
        if (!side2)
        {
            sumSky += snapshot.GetSkyLight(sx2, sy2, sz2);
            sumBlock += snapshot.GetBlockLight(sx2, sy2, sz2);
            count++;
        }
        if (!corner)
        {
            sumSky += snapshot.GetSkyLight(sx3, sy3, sz3);
            sumBlock += snapshot.GetBlockLight(sx3, sy3, sz3);
            count++;
        }

        return new VertexLight(
            (sumSky / (float)count) / 15.0f,
            (sumBlock / (float)count) / 15.0f,
            ao
        );
    }
}
