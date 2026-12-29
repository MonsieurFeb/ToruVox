using System;
using Godot;

namespace ToruVox;

public struct ChunkNeighbors
{
    public byte[] Nx;
    public byte[] Px;
    public byte[] Nz;
    public byte[] Pz;
}

public sealed class ChunkMeshBuffers
{
    public bool IsEmpty => Indices == null || Indices.Length == 0;
    public Vector3[] Vertices { get; set; }
    public Vector2[] Uvs { get; set; }
    public Color[] Colors { get; set; }
    public int[] Indices { get; set; }

    public Godot.Collections.Array ToGodotMeshArrays()
    {
        var result = new Godot.Collections.Array();
        result.Resize((int)Mesh.ArrayType.Max);
        result[(int)Mesh.ArrayType.Vertex] = Vertices;
        result[(int)Mesh.ArrayType.TexUV] = Uvs;
        result[(int)Mesh.ArrayType.Color] = Colors;
        result[(int)Mesh.ArrayType.Index] = Indices;
        return result;
    }
}

/// <summary>Builds opaque and glass greedy meshes for a single chunk using neighbor boundary slices.</summary>
public static class ChunkMesher
{
    private const int ChunkSize = ItemRegistry.ChunkSize;
    private const int ChunkHeight = ItemRegistry.ChunkHeight;
    private const int GlassBlockId = 18;
    private const int WaterBlockId = 5;

    public static ChunkMeshBuffers BuildPass(byte[] voxels, ChunkNeighbors nb, bool glassOnly)
    {
        int cap = glassOnly ? 128 : 4096;
        var packed = new uint[cap * 4];
        var indices = new int[cap * 6];
        int qCount = 0;

        int[] dims = [ChunkSize, ChunkHeight, ChunkSize];
        int[] mask = new int[ChunkSize * ChunkHeight];

        for (int d = 0; d < 3; d++)
        {
            int u = (d + 1) % 3, v = (d + 2) % 3;
            int[] x = [0, 0, 0], q = [0, 0, 0];
            q[d] = 1;
            int dimU = dims[u], dimV = dims[v];

            for (x[d] = -1; x[d] < dims[d];)
            {
                FillSliceMask(voxels, nb, mask, x, q, d, u, v, dimU, dimV, glassOnly);
                x[d]++;
                qCount = EmitGreedyQuads(mask, x, d, u, v, dimU, dimV, ref packed, ref indices, ref cap, qCount);
            }
        }

        return GreedyQuadPacker.UnpackBuffers(packed, indices, qCount);
    }

    private static void FillSliceMask(
        byte[] voxels, ChunkNeighbors nb, int[] mask,
        int[] x, int[] q, int d, int u, int v, int dimU, int dimV, bool glassOnly)
    {
        int n = 0;
        for (x[v] = 0; x[v] < dimV; x[v]++)
        {
            for (x[u] = 0; x[u] < dimU; x[u]++)
            {
                byte a = SampleVoxel(voxels, nb, x[0], x[1], x[2]);
                byte b = SampleVoxel(voxels, nb, x[0] + q[0], x[1] + q[1], x[2] + q[2]);
                int ba = ItemRegistry.BaseBlockId(a);
                int bb = ItemRegistry.BaseBlockId(b);

                bool showA = IsFaceVisible(a, ba, b, bb, glassOnly);
                bool showB = IsFaceVisible(b, bb, a, ba, glassOnly);

                if (showA)
                    mask[n++] = (ItemRegistry.GetFaceTexture(a, d * 2) + 1) | ((d * 2) << 8);
                else if (showB)
                    mask[n++] = -((ItemRegistry.GetFaceTexture(b, d * 2 + 1) + 1) | ((d * 2 + 1) << 8));
                else
                    mask[n++] = 0;
            }
        }
    }

    private static bool IsFaceVisible(byte self, int selfId, byte neighbor, int neighborId, bool glassOnly)
    {
        if (glassOnly)
            return selfId == GlassBlockId && (neighborId == 0 || neighborId == WaterBlockId);

        return selfId != 0 && selfId != GlassBlockId &&
               (neighborId == 0 || (!ItemRegistry.IsTransparentBlock(self) && ItemRegistry.IsTransparentBlock(neighbor)));
    }

    private static int EmitGreedyQuads(
        int[] mask, int[] x, int d, int u, int v, int dimU, int dimV,
        ref uint[] packed, ref int[] indices, ref int cap, int qCount)
    {
        int n = 0;
        for (int j = 0; j < dimV; j++)
        {
            for (int i = 0; i < dimU;)
            {
                int c = mask[n];
                if (c == 0)
                {
                    i++;
                    n++;
                    continue;
                }

                int w = 1, h = 1;
                while (i + w < dimU && w < 7 && mask[n + w] == c) w++;
                while (j + h < dimV && h < 7 && IsRowMatching(mask, n + h * dimU, w, c)) h++;

                for (int l = 0; l < h; l++)
                    for (int k = 0; k < w; k++)
                        mask[n + k + l * dimU] = 0;

                if (qCount >= cap)
                {
                    cap *= 2;
                    Array.Resize(ref packed, cap * 4);
                    Array.Resize(ref indices, cap * 6);
                }

                x[u] = i;
                x[v] = j;
                GreedyQuadPacker.AppendQuad(packed, indices, qCount, c, x, d, u, v, w, h);

                qCount++;
                i += w;
                n += w;
            }
        }
        return qCount;
    }

    private static bool IsRowMatching(int[] mask, int rowOffset, int width, int expected)
    {
        for (int k = 0; k < width; k++)
            if (mask[rowOffset + k] != expected) return false;
        return true;
    }

    private static byte SampleVoxel(byte[] voxels, ChunkNeighbors nb, int x, int y, int z)
    {
        if (y < 0 || y >= ChunkHeight) return 0;
        if (x >= 0 && x < ChunkSize && z >= 0 && z < ChunkSize) return voxels[VoxelIndex(x, y, z)];
        if (x < 0 && nb.Nx != null) return nb.Nx[VoxelIndex(x + ChunkSize, y, z)];
        if (x >= ChunkSize && nb.Px != null) return nb.Px[VoxelIndex(x - ChunkSize, y, z)];
        if (z < 0 && nb.Nz != null) return nb.Nz[VoxelIndex(x, y, z + ChunkSize)];
        if (z >= ChunkSize && nb.Pz != null) return nb.Pz[VoxelIndex(x, y, z - ChunkSize)];
        return 0;
    }

    private static int VoxelIndex(int x, int y, int z) => x + z * ChunkSize + y * ChunkSize * ChunkSize;
}
