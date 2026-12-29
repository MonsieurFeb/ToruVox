using System.Collections.Generic;
using System.IO;
using Godot;

namespace ToruVox;

/// <summary>Encodes and decodes per-chunk modified voxel dictionaries using run-length encoding.</summary>
public static class ChunkVoxelCodec
{
    private const int ChunkSize = ItemRegistry.ChunkSize;

    public static void WriteChunks(BinaryWriter writer, Dictionary<Vector3I, byte> modifiedBlocks)
    {
        var byChunk = new Dictionary<Vector2I, List<(int idx, byte val)>>();

        foreach (var kvp in modifiedBlocks)
        {
            Vector3I pos = kvp.Key;
            int cx = Mathf.FloorToInt((float)pos.X / ChunkSize);
            int cz = Mathf.FloorToInt((float)pos.Z / ChunkSize);
            var coord = new Vector2I(cx, cz);

            if (!byChunk.TryGetValue(coord, out var list))
            {
                list = new List<(int idx, byte val)>();
                byChunk[coord] = list;
            }

            int lx = ((pos.X % ChunkSize) + ChunkSize) % ChunkSize;
            int lz = ((pos.Z % ChunkSize) + ChunkSize) % ChunkSize;
            list.Add((TerrainGenerator.VoxelIndex(lx, pos.Y, lz), kvp.Value));
        }

        writer.Write((ushort)byChunk.Count);

        foreach (var kvp in byChunk)
        {
            var list = kvp.Value;
            list.Sort((a, b) => a.idx.CompareTo(b.idx));

            var runs = BuildRuns(list);
            writer.Write((short)kvp.Key.X);
            writer.Write((short)kvp.Key.Y);
            writer.Write((ushort)runs.Count);

            foreach (var run in runs)
            {
                writer.Write((ushort)run.startIdx);
                writer.Write(run.len);
                writer.Write(run.val);
            }
        }
    }

    public static Dictionary<Vector3I, byte> ReadChunks(BinaryReader reader)
    {
        var result = new Dictionary<Vector3I, byte>();
        ushort chunkCount = reader.ReadUInt16();

        for (int i = 0; i < chunkCount; i++)
        {
            short cx = reader.ReadInt16();
            short cz = reader.ReadInt16();
            ushort runCount = reader.ReadUInt16();

            for (int r = 0; r < runCount; r++)
            {
                ushort startIdx = reader.ReadUInt16();
                byte len = reader.ReadByte();
                byte val = reader.ReadByte();

                for (int k = 0; k < len; k++)
                {
                    int idx = startIdx + k;
                    int wx = cx * ChunkSize + (idx & 15);
                    int wy = idx >> 8;
                    int wz = cz * ChunkSize + ((idx >> 4) & 15);
                    result[new Vector3I(wx, wy, wz)] = val;
                }
            }
        }

        return result;
    }

    private static List<(int startIdx, byte len, byte val)> BuildRuns(List<(int idx, byte val)> sorted)
    {
        var runs = new List<(int startIdx, byte len, byte val)>();
        for (int i = 0; i < sorted.Count; i++)
        {
            var (idx, val) = sorted[i];
            if (runs.Count > 0)
            {
                var last = runs[runs.Count - 1];
                if (last.len < 255 && last.val == val && last.startIdx + last.len == idx)
                {
                    runs[runs.Count - 1] = (last.startIdx, (byte)(last.len + 1), last.val);
                    continue;
                }
            }
            runs.Add((idx, 1, val));
        }
        return runs;
    }
}
