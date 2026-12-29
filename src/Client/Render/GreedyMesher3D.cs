using System;
using ToruVox.Core.World;

namespace ToruVox.Client.Render;

// 3D greedy mesher merging adjacent coplanar voxel faces into optimized quads
public static class GreedyMesher3D
{
    public static ChunkMeshBuffers BuildOpaqueMesh(ChunkSnapshot snapshot, BlockVisualRegistry visuals)
    {
        int cap = 4096;
        var packed = new uint[cap * 4];
        var indices = new int[cap * 6];
        int qCount = 0;

        int[] mask = new int[256];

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

                        bool showA = idA != 0 && (idB == 0 || (visA.IsOpaque && !visB.IsOpaque));
                        bool showB = idB != 0 && (idA == 0 || (visB.IsOpaque && !visA.IsOpaque));

                        if (showA) mask[n++] = (visuals.GetFaceTexture(idA, d * 2) + 1) | ((d * 2) << 8);
                        else if (showB) mask[n++] = -((visuals.GetFaceTexture(idB, d * 2 + 1) + 1) | ((d * 2 + 1) << 8));
                        else mask[n++] = 0;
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
                        int w = 1, h = 1;
                        while (i + w < 16 && w < 7 && mask[n + w] == c) w++;
                        while (j + h < 16 && h < 7 && IsRowMatch(mask, n + h * 16, w, c)) h++;
                        for (int l = 0; l < h; l++)
                            for (int k = 0; k < w; k++)
                                mask[n + k + l * 16] = 0;

                        if (qCount >= cap) { cap *= 2; Array.Resize(ref packed, cap * 4); Array.Resize(ref indices, cap * 6); }
                        x[u] = i; x[v] = j;
                        GreedyQuadPacker.AppendQuad(packed, indices, qCount++, c, x, d, u, v, w, h);
                        i += w; n += w;
                    }
                }
            }
        }
        return GreedyQuadPacker.UnpackBuffers(packed, indices, qCount);
    }

    private static bool IsRowMatch(int[] mask, int offset, int w, int expected)
    {
        for (int k = 0; k < w; k++) if (mask[offset + k] != expected) return false;
        return true;
    }
}