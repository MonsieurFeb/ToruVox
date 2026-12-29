using Godot;
using System;

namespace ToruVox.Client.Render
{
    // Unpacked vertex, UV, color, and index arrays ready for RenderingServer
    public sealed class ChunkMeshBuffers
    {
        public bool IsEmpty => Indices == null || Indices.Length == 0;

        public Vector3[] Vertices { get; set; } = Array.Empty<Vector3>();
        public Vector2[] Uvs { get; set; } = Array.Empty<Vector2>();
        public Color[] Colors { get; set; } = Array.Empty<Color>();
        public int[] Indices { get; set; } = Array.Empty<int>();

        public Godot.Collections.Array ToGodotMeshArrays()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = Vertices;
            arrays[(int)Mesh.ArrayType.TexUV] = Uvs;
            arrays[(int)Mesh.ArrayType.Color] = Colors;
            arrays[(int)Mesh.ArrayType.Index] = Indices;
            return arrays;
        }
    }
}