using System;
using Godot;

namespace ToruVox
{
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

    public static class ChunkMesher
    {
        private const int CHUNK_SIZE = ItemRegistry.ChunkSize;
        private const int CHUNK_HEIGHT = ItemRegistry.ChunkHeight;

        public static ChunkMeshBuffers BuildPass(byte[] voxels, ChunkNeighbors nb, bool glassOnly)
        {
            int cap = glassOnly ? 128 : 4096;
            var packed = new uint[cap * 4];
            var indices = new int[cap * 6];
            int qCount = 0;

            int vIdx(int x, int y, int z)
            {
                return x + z * CHUNK_SIZE + y * CHUNK_SIZE * CHUNK_SIZE;
            }

            byte getV(int x, int y, int z)
            {
                if (y < 0 || y >= CHUNK_HEIGHT) return 0;
                if (x >= 0 && x < CHUNK_SIZE && z >= 0 && z < CHUNK_SIZE) return voxels[vIdx(x, y, z)];
                if (x < 0 && nb.Nx != null) return nb.Nx[vIdx(x + CHUNK_SIZE, y, z)];
                if (x >= CHUNK_SIZE && nb.Px != null) return nb.Px[vIdx(x - CHUNK_SIZE, y, z)];
                if (z < 0 && nb.Nz != null) return nb.Nz[vIdx(x, y, z + CHUNK_SIZE)];
                if (z >= CHUNK_SIZE && nb.Pz != null) return nb.Pz[vIdx(x, y, z - CHUNK_SIZE)];
                return 0;
            }

            int[] dims = { CHUNK_SIZE, CHUNK_HEIGHT, CHUNK_SIZE };
            for (int d = 0; d < 3; d++)
            {
                int u = (d + 1) % 3, v = (d + 2) % 3;
                int[] x = { 0, 0, 0 }, q = { 0, 0, 0 };
                q[d] = 1;
                int dimU = dims[u], dimV = dims[v];

                for (x[d] = -1; x[d] < dims[d]; )
                {
                    int n = 0;
                    int[] mask = new int[CHUNK_SIZE * CHUNK_HEIGHT];
                    
                    for (x[v] = 0; x[v] < dimV; x[v]++)
                    {
                        for (x[u] = 0; x[u] < dimU; x[u]++)
                        {
                            byte a = getV(x[0], x[1], x[2]);
                            byte b = getV(x[0] + q[0], x[1] + q[1], x[2] + q[2]);
                            int ba = ItemRegistry.BaseBlockId(a);
                            int bb = ItemRegistry.BaseBlockId(b);

                            bool showA = glassOnly
                                ? (ba == 18 && (bb == 0 || bb == 5))
                                : (ba != 0 && ba != 18 && (bb == 0 || (!ItemRegistry.IsTransparentBlock(a) && ItemRegistry.IsTransparentBlock(b))));
                            bool showB = glassOnly
                                ? (bb == 18 && (ba == 0 || ba == 5))
                                : (bb != 0 && bb != 18 && (ba == 0 || (!ItemRegistry.IsTransparentBlock(b) && ItemRegistry.IsTransparentBlock(a))));

                            if (showA)
                            {
                                int texId = ItemRegistry.GetFaceTexture(a, d * 2);
                                mask[n++] = (texId + 1) | ((d * 2) << 8);
                            }
                            else if (showB)
                            {
                                int texId = ItemRegistry.GetFaceTexture(b, d * 2 + 1);
                                mask[n++] = -((texId + 1) | ((d * 2 + 1) << 8));
                            }
                            else
                            {
                                mask[n++] = 0;
                            }
                        }
                    }
                    x[d]++;
                    n = 0;

                    for (int j = 0; j < dimV; j++)
                    {
                        for (int i = 0; i < dimU; )
                        {
                            int c = mask[n];
                            if (c != 0)
                            {
                                int w = 1, h = 1, done = 0;
                                while (i + w < dimU && w < 7 && mask[n + w] == c) w++;
                                while (j + h < dimV && h < 7)
                                {
                                    for (int k = 0; k < w; k++)
                                    {
                                        if (mask[n + k + h * dimU] != c)
                                        {
                                            done = 1;
                                            break;
                                        }
                                    }
                                    if (done == 1) break;
                                    h++;
                                }
                                for (int l = 0; l < h; l++)
                                {
                                    for (int k = 0; k < w; k++) mask[n + k + l * dimU] = 0;
                                }
                                if (qCount >= cap)
                                {
                                    cap *= 2;
                                    uint[] np = new uint[cap * 4];
                                    Array.Copy(packed, np, packed.Length);
                                    packed = np;
                                    int[] ni = new int[cap * 6];
                                    Array.Copy(indices, ni, indices.Length);
                                    indices = ni;
                                }

                                bool back = c < 0;
                                int absC = Math.Abs(c);
                                int texId = (absC & 0xFF) - 1;
                                int fIdx = (absC >> 8) & 0x07;
                                x[u] = i; x[v] = j;
                                int[] du = { 0, 0, 0 }, dv = { 0, 0, 0 };
                                du[u] = w; dv[v] = h;

                                int[] v0 = { x[0], x[1], x[2] };
                                int[] v1 = { x[0] + du[0], x[1] + du[1], x[2] + du[2] };
                                int[] v2 = { v1[0] + dv[0], v1[1] + dv[1], v1[2] + dv[2] };
                                int[] v3 = { x[0] + dv[0], x[1] + dv[1], x[2] + dv[2] };

                                int[] uv0, uv1, uv2, uv3;
                                if (d == 0)
                                {
                                    uv0 = new int[] { 0, w };
                                    uv1 = new int[] { 0, 0 };
                                    uv2 = new int[] { h, 0 };
                                    uv3 = new int[] { h, w };
                                }
                                else if (d == 1)
                                {
                                    uv0 = new int[] { 0, 0 };
                                    uv1 = new int[] { w, 0 };
                                    uv2 = new int[] { w, h };
                                    uv3 = new int[] { 0, h };
                                }
                                else
                                {
                                    uv0 = new int[] { 0, h };
                                    uv1 = new int[] { w, h };
                                    uv2 = new int[] { w, 0 };
                                    uv3 = new int[] { 0, 0 };
                                }

                                int pack(int[] p, int[] uv)
                                {
                                    int xCoord = p[0] & 31;
                                    int yCoord = (p[1] & 63) << 5;
                                    int zCoord = (p[2] & 31) << 11;
                                    int fIdxPart = fIdx & 7;
                                    int texIdPart = (texId & 63) << 3;
                                    int uv0Part = (uv[0] & 7) << 9;
                                    int uv1Part = (uv[1] & 7) << 12;
                                    return (int)((xCoord | yCoord | zCoord | ((fIdxPart | texIdPart | uv0Part | uv1Part) << 16)) & 0xFFFFFFFF);
                                }

                                int bV = qCount * 4, bI = qCount * 6;
                                packed[bV] = (uint)pack(v0, uv0);
                                packed[bV + 1] = (uint)pack(v1, uv1);
                                packed[bV + 2] = (uint)pack(v2, uv2);
                                packed[bV + 3] = (uint)pack(v3, uv3);

                                // Godot 4 winding order: clockwise for front faces
                                if (back)
                                {
                                    indices[bI]     = bV;
                                    indices[bI + 1] = bV + 1;
                                    indices[bI + 2] = bV + 2;
                                    indices[bI + 3] = bV;
                                    indices[bI + 4] = bV + 2;
                                    indices[bI + 5] = bV + 3;
                                }
                                else
                                {
                                    indices[bI]     = bV;
                                    indices[bI + 1] = bV + 2;
                                    indices[bI + 2] = bV + 1;
                                    indices[bI + 3] = bV;
                                    indices[bI + 4] = bV + 3;
                                    indices[bI + 5] = bV + 2;
                                }

                                qCount++;
                                i += w;
                                n += w;
                            }
                            else
                            {
                                i++;
                                n++;
                            }
                        }
                    }
                }
            }

            // Create result arrays
            Vector3[] vertices = new Vector3[qCount * 4];
            Vector2[] uvs = new Vector2[qCount * 4];
            Color[] colors = new Color[qCount * 4];
            int[] resultIndices = new int[qCount * 6];

            Array.Copy(indices, resultIndices, resultIndices.Length);

            // Calculate vertex positions and UVs
            for (int i = 0; i < qCount; i++)
            {
                uint p0 = packed[i * 4];
                uint p1 = packed[i * 4 + 1];
                uint p2 = packed[i * 4 + 2];
                uint p3 = packed[i * 4 + 3];

                int x0 = (int)(p0 & 31);
                int y0 = (int)((p0 >> 5) & 63);
                int z0 = (int)((p0 >> 11) & 31);
                int fIdx0 = (int)((p0 >> 16) & 7);
                int texId0 = (int)((p0 >> 19) & 63);
                int uv0x = (int)((p0 >> 25) & 7);
                int uv0y = (int)((p0 >> 28) & 7);

                int x1 = (int)(p1 & 31);
                int y1 = (int)((p1 >> 5) & 63);
                int z1 = (int)((p1 >> 11) & 31);
                int fIdx1 = (int)((p1 >> 16) & 7);
                int texId1 = (int)((p1 >> 19) & 63);
                int uv1x = (int)((p1 >> 25) & 7);
                int uv1y = (int)((p1 >> 28) & 7);

                int x2 = (int)(p2 & 31);
                int y2 = (int)((p2 >> 5) & 63);
                int z2 = (int)((p2 >> 11) & 31);
                int fIdx2 = (int)((p2 >> 16) & 7);
                int texId2 = (int)((p2 >> 19) & 63);
                int uv2x = (int)((p2 >> 25) & 7);
                int uv2y = (int)((p2 >> 28) & 7);

                int x3 = (int)(p3 & 31);
                int y3 = (int)((p3 >> 5) & 63);
                int z3 = (int)((p3 >> 11) & 31);
                int fIdx3 = (int)((p3 >> 16) & 7);
                int texId3 = (int)((p3 >> 19) & 63);
                int uv3x = (int)((p3 >> 25) & 7);
                int uv3y = (int)((p3 >> 28) & 7);

                // Set vertices
                vertices[i * 4] = new Vector3(x0, y0, z0);
                vertices[i * 4 + 1] = new Vector3(x1, y1, z1);
                vertices[i * 4 + 2] = new Vector3(x2, y2, z2);
                vertices[i * 4 + 3] = new Vector3(x3, y3, z3);

                // Set UVs
                uvs[i * 4] = new Vector2(uv0x, uv0y);
                uvs[i * 4 + 1] = new Vector2(uv1x, uv1y);
                uvs[i * 4 + 2] = new Vector2(uv2x, uv2y);
                uvs[i * 4 + 3] = new Vector2(uv3x, uv3y);

                // Set colors
                float shade0 = fIdx0 == 2 ? 1.0f : (fIdx0 == 3 ? 0.52f : (fIdx0 == 4 ? 0.90f : (fIdx0 == 5 ? 0.76f : 0.84f)));
                float shade1 = fIdx1 == 2 ? 1.0f : (fIdx1 == 3 ? 0.52f : (fIdx1 == 4 ? 0.90f : (fIdx1 == 5 ? 0.76f : 0.84f)));
                float shade2 = fIdx2 == 2 ? 1.0f : (fIdx2 == 3 ? 0.52f : (fIdx2 == 4 ? 0.90f : (fIdx2 == 5 ? 0.76f : 0.84f)));
                float shade3 = fIdx3 == 2 ? 1.0f : (fIdx3 == 3 ? 0.52f : (fIdx3 == 4 ? 0.90f : (fIdx3 == 5 ? 0.76f : 0.84f)));

                colors[i * 4] = new Color(texId0 / 63.0f, shade0, 0f, 1f);
                colors[i * 4 + 1] = new Color(texId1 / 63.0f, shade1, 0f, 1f);
                colors[i * 4 + 2] = new Color(texId2 / 63.0f, shade2, 0f, 1f);
                colors[i * 4 + 3] = new Color(texId3 / 63.0f, shade3, 0f, 1f);
            }

            return new ChunkMeshBuffers
            {
                Vertices = vertices,
                Uvs = uvs,
                Colors = colors,
                Indices = resultIndices
            };
        }
    }
}