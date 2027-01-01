using System;
using Godot;

namespace ToruVox.Client.Render;

public readonly record struct VertexLight(float Sky, float Block, float Ao);

/// <summary>
/// Packs and unpacks greedy-meshed quad vertices, face indices, 8-bit atlas texture slots, and vertex lighting.
/// </summary>
public static class GreedyQuadPacker
{
    public static void AppendQuad(
        uint[] packed, int[] indices, int quadIndex, int maskVal,
        int[] origin, int d, int u, int v, int w, int h,
        VertexLight[] quadLights, VertexLight[] vertexLights)
    {
        bool back = maskVal < 0;
        int absC = Math.Abs(maskVal);
        int texId = (absC & 0xFF) - 1;
        int fIdx = (absC >> 8) & 0x07;

        int x0 = origin[0], y0 = origin[1], z0 = origin[2];
        int duX = u == 0 ? w : 0, duY = u == 1 ? w : 0, duZ = u == 2 ? w : 0;
        int dvX = v == 0 ? h : 0, dvY = v == 1 ? h : 0, dvZ = v == 2 ? h : 0;

        int x1 = x0 + duX, y1 = y0 + duY, z1 = z0 + duZ;
        int x2 = x1 + dvX, y2 = y1 + dvY, z2 = z1 + dvZ;
        int x3 = x0 + dvX, y3 = y0 + dvY, z3 = z0 + dvZ;

        (int u0, int v0, int u1, int v1, int u2, int v2, int u3, int v3) = d switch
        {
            0 => (0, w, 0, 0, h, 0, h, w),
            1 => (0, 0, w, 0, w, h, 0, h),
            _ => (0, h, w, h, w, 0, 0, 0)
        };

        int bV = quadIndex * 4;
        packed[bV]     = PackVertex(x0, y0, z0, fIdx, texId, u0, v0);
        packed[bV + 1] = PackVertex(x1, y1, z1, fIdx, texId, u1, v1);
        packed[bV + 2] = PackVertex(x2, y2, z2, fIdx, texId, u2, v2);
        packed[bV + 3] = PackVertex(x3, y3, z3, fIdx, texId, u3, v3);

        quadLights[bV]     = vertexLights[0];
        quadLights[bV + 1] = vertexLights[1];
        quadLights[bV + 2] = vertexLights[2];
        quadLights[bV + 3] = vertexLights[3];

        // Flip quad diagonal to eliminate Vertex AO interpolation artifacts
        bool flipDiag = (vertexLights[0].Ao + vertexLights[2].Ao) < (vertexLights[1].Ao + vertexLights[3].Ao);

        int bI = quadIndex * 6;
        if (back)
        {
            if (!flipDiag)
            {
                indices[bI]     = bV;     indices[bI + 1] = bV + 1; indices[bI + 2] = bV + 2;
                indices[bI + 3] = bV;     indices[bI + 4] = bV + 2; indices[bI + 5] = bV + 3;
            }
            else
            {
                indices[bI]     = bV + 1; indices[bI + 1] = bV + 2; indices[bI + 2] = bV + 3;
                indices[bI + 3] = bV + 1; indices[bI + 4] = bV + 3; indices[bI + 5] = bV;
            }
        }
        else
        {
            if (!flipDiag)
            {
                indices[bI]     = bV;     indices[bI + 1] = bV + 2; indices[bI + 2] = bV + 1;
                indices[bI + 3] = bV;     indices[bI + 4] = bV + 3; indices[bI + 5] = bV + 2;
            }
            else
            {
                indices[bI]     = bV + 1; indices[bI + 1] = bV + 3; indices[bI + 2] = bV + 2;
                indices[bI + 3] = bV + 1; indices[bI + 4] = bV;     indices[bI + 5] = bV + 3;
            }
        }
    }

    public static ChunkMeshBuffers UnpackBuffers(uint[] packed, int[] indices, VertexLight[] quadLights, int quadCount)
    {
        var vertices = new Vector3[quadCount * 4];
        var uvs = new Vector2[quadCount * 4];
        var colors = new Color[quadCount * 4];
        var resultIndices = new int[quadCount * 6];
        Array.Copy(indices, resultIndices, resultIndices.Length);

        for (int i = 0; i < quadCount * 4; i++)
        {
            uint p = packed[i];
            int x = (int)(p & 31);
            int y = (int)((p >> 5) & 31);
            int z = (int)((p >> 10) & 31);
            int fIdx = (int)((p >> 15) & 7);
            int texId = (int)((p >> 18) & 255);
            int uvX = (int)((p >> 26) & 7);
            int uvY = (int)((p >> 29) & 7);

            vertices[i] = new Vector3(x, y, z);
            uvs[i] = new Vector2(uvX, uvY);

            float faceShade = fIdx switch
            {
                2 => 1.00f, // +Y (top)
                3 => 0.52f, // -Y (bottom)
                4 => 0.90f, // +Z
                5 => 0.76f, // -Z
                _ => 0.84f  // +/-X
            };

            var light = quadLights[i];
            // R = texId (0..255), G = SkyLight (0..1), B = BlockLight (0..1), A = AO * faceShade
            colors[i] = new Color(texId / 255.0f, light.Sky, light.Block, light.Ao * faceShade);
        }

        return new ChunkMeshBuffers
        {
            Vertices = vertices,
            Uvs = uvs,
            Colors = colors,
            Indices = resultIndices
        };
    }

    private static uint PackVertex(int x, int y, int z, int fIdx, int texId, int uvU, int uvV)
    {
        // Bits: [0..4]=x (5), [5..9]=y (5), [10..14]=z (5), [15..17]=fIdx (3), [18..25]=texId (8), [26..28]=uvU (3), [29..31]=uvV (3)
        uint xyz = (uint)((x & 31) | ((y & 31) << 5) | ((z & 31) << 10));
        uint meta = (uint)((fIdx & 7) | ((texId & 255) << 3) | ((uvU & 7) << 11) | ((uvV & 7) << 14));
        return xyz | (meta << 15);
    }
}
