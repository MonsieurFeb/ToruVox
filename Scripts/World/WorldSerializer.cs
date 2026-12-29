using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Godot;

namespace ToruVox;

public struct WorldLoadResult
{
    public bool Success;
    public Vector3 PlayerPosition;
    public float Yaw;
    public float Pitch;
}

/// <summary>Exports and imports MC3 world codes containing seed, player transform, RLE chunks, and inventory.</summary>
public static class WorldSerializer
{
    private const string Base36Chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static string ExportWorldCode(VoxelWorldData worldData, InventorySystem inventory, Vector3 playerPos, float yaw, float pitch)
    {
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            ChunkVoxelCodec.WriteChunks(writer, worldData.ModifiedBlocks);

            var invItems = inventory.AllStorageSlots().Where(st => st?.Count > 0).ToList();
            writer.Write((byte)invItems.Count);
            foreach (var st in invItems)
            {
                writer.Write((byte)st.Id);
                writer.Write((byte)Math.Min(255, st.Count));
                writer.Write((ushort)(ItemRegistry.IsToolItem(st.Id) ? st.Durability : 0));
            }
        }

        byte[] raw = ms.ToArray();
        byte[] finalBytes = TryCompress(raw, out int zFlag);

        string seedStr = ToBase36(worldData.WorldSeed);
        string posStr = string.Format(
            CultureInfo.InvariantCulture,
            "{0:F1},{1:F1},{2:F1},{3:F2},{4:F2}",
            playerPos.X, playerPos.Y, playerPos.Z, yaw, pitch);

        return $"MC3:{seedStr}:{posStr}:{zFlag}:{Convert.ToBase64String(finalBytes)}";
    }

    public static WorldLoadResult ImportWorldCode(string rawCode, VoxelWorldData worldData, InventorySystem inventory)
    {
        var result = new WorldLoadResult { Success = false };
        string[] parts = rawCode.Trim().Split(':');
        if (parts.Length != 5 || parts[0] != "MC3") return result;

        try
        {
            int seed = FromBase36(parts[1]);
            if (seed == -1) return result;

            string[] posParts = parts[2].Split(',');
            if (posParts.Length < 3) return result;

            float posX = float.Parse(posParts[0], CultureInfo.InvariantCulture);
            float posY = float.Parse(posParts[1], CultureInfo.InvariantCulture);
            float posZ = float.Parse(posParts[2], CultureInfo.InvariantCulture);
            float yaw = posParts.Length > 3 ? float.Parse(posParts[3], CultureInfo.InvariantCulture) : 0f;
            float pitch = posParts.Length > 4 ? float.Parse(posParts[4], CultureInfo.InvariantCulture) : 0f;

            byte[] bytes = Convert.FromBase64String(parts[4]);
            if (int.Parse(parts[3], CultureInfo.InvariantCulture) == 1)
                bytes = Decompress(bytes);

            using var ms = new MemoryStream(bytes);
            using var reader = new BinaryReader(ms);

            var nextMods = ChunkVoxelCodec.ReadChunks(reader);
            int invCount = reader.ReadByte();

            worldData.WorldSeed = seed;
            worldData.ModifiedBlocks.Clear();
            foreach (var kvp in nextMods)
                worldData.ModifiedBlocks[kvp.Key] = kvp.Value;

            inventory.ResetDefaultInventory();
            for (int i = 0; i < invCount; i++)
            {
                int id = reader.ReadByte();
                int count = reader.ReadByte();
                int durability = reader.ReadUInt16();

                if (ItemRegistry.Items.ContainsKey(id) && count > 0)
                    inventory.AddItem(id, count, durability > 0 ? durability : -1);
            }

            result.Success = true;
            result.PlayerPosition = new Vector3(posX, posY, posZ);
            result.Yaw = yaw;
            result.Pitch = pitch;
        }
        catch
        {
            return result;
        }

        return result;
    }

    private static byte[] TryCompress(byte[] raw, out int zFlag)
    {
        zFlag = 0;
        if (raw.Length <= 24) return raw;

        try
        {
            using var ms = new MemoryStream();
            using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                ds.Write(raw, 0, raw.Length);

            byte[] compressed = ms.ToArray();
            if (compressed.Length < raw.Length)
            {
                zFlag = 1;
                return compressed;
            }
        }
        catch { }

        return raw;
    }

    private static byte[] Decompress(byte[] compressed)
    {
        using var input = new MemoryStream(compressed);
        using var ds = new DeflateStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        ds.CopyTo(output);
        return output.ToArray();
    }

    private static string ToBase36(int value)
    {
        if (value == 0) return "0";
        var sb = new StringBuilder();
        while (value > 0)
        {
            sb.Insert(0, Base36Chars[value % 36]);
            value /= 36;
        }
        return sb.ToString();
    }

    private static int FromBase36(string text)
    {
        if (string.IsNullOrEmpty(text)) return -1;
        int result = 0;
        foreach (char c in text)
        {
            int digit = Base36Chars.IndexOf(char.ToUpperInvariant(c));
            if (digit == -1) return -1;
            result = result * 36 + digit;
        }
        return result;
    }
}
