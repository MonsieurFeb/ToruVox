using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Godot;

namespace ToruVox
{
    public struct WorldLoadResult
    {
        public bool Success;
        public Vector3 PlayerPosition;
        public float Yaw;
        public float Pitch;
    }

    public static class WorldSerializer
    {
        private const int CHUNK_SIZE = ItemRegistry.ChunkSize;
        
        public static string ExportWorldCode(VoxelWorldData worldData, InventorySystem inventory, Vector3 playerPos, float yaw, float pitch)
        {
            // Группируем modifiedBlocks по чанкам
            var byChunk = new Dictionary<string, (int cx, int cz, List<(int idx, byte val)> list)>();
            
            foreach (var kvp in worldData.ModifiedBlocks)
            {
                int x = kvp.Key.X;
                int y = kvp.Key.Y;
                int z = kvp.Key.Z;
                byte value = kvp.Value;
                
                int cx = Mathf.FloorToInt((float)x / CHUNK_SIZE);
                int cz = Mathf.FloorToInt((float)z / CHUNK_SIZE);
                string ck = $"{cx},{cz}";
                
                if (!byChunk.ContainsKey(ck))
                {
                    byChunk[ck] = (cx, cz, new List<(int idx, byte val)>());
                }
                
                int lx = ((x % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
                int lz = ((z % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
                int idx = TerrainGenerator.VoxelIndex(lx, y, lz);
                
                byChunk[ck].list.Add((idx, value));
            }
            
            // Сортируем блоки в каждом чанке по индексу
            foreach (var kvp in byChunk)
            {
                kvp.Value.list.Sort((a, b) => a.idx.CompareTo(b.idx));
            }
            
            // Кодируем последовательности в run-length encoding
            var buf = new List<byte>();
            Action<int> pushU16 = (n) =>
            {
                buf.Add((byte)(n & 0xFF));
                buf.Add((byte)((n >> 8) & 0xFF));
            };
            
            pushU16(byChunk.Count);
            
            foreach (var kvp in byChunk)
            {
                var (cx, cz, list) = kvp.Value;
                
                var runs = new List<(int startIdx, byte len, byte val)>();
                for (int i = 0; i < list.Count; i++)
                {
                    var (idx, val) = list[i];
                    var last = runs.LastOrDefault();
                    
                    if (last.len < 255 && last.val == val && last.startIdx + last.len == idx)
                    {
                        // Продолжаем существующую последовательность
                        runs[runs.Count - 1] = (last.startIdx, (byte)(last.len + 1), last.val);
                    }
                    else
                    {
                        // Начинаем новую последовательность
                        runs.Add((idx, 1, val));
                    }
                }
                
                pushU16(cx & 0xFFFF);
                pushU16(cz & 0xFFFF);
                pushU16(runs.Count);
                
                foreach (var run in runs)
                {
                    pushU16(run.startIdx);
                    buf.Add(run.len);
                    buf.Add(run.val);
                }
            }
            
            // Добавляем предметы инвентаря
            var invItems = inventory.AllStorageSlots().Where(st => st?.Count > 0).ToList();
            buf.Add((byte)invItems.Count);
            
            foreach (var st in invItems)
            {
                buf.Add((byte)st.Id);
                buf.Add((byte)Math.Min(255, st.Count));
                int durability = ItemRegistry.IsToolItem(st.Id) ? st.Durability : 0;
                pushU16(durability);
            }
            
            // Преобразуем в массив байтов
            byte[] raw = buf.ToArray();
            
            // Сжимаем, если размер больше 24 байт и сжатие уменьшает размер
            int zFlag = 0;
            byte[] finalBytes = raw;
            
            if (raw.Length > 24)
            {
                try
                {
                    using (var memoryStream = new MemoryStream())
                    {
                        using (var deflateStream = new DeflateStream(memoryStream, CompressionLevel.Optimal, true))
                        {
                            deflateStream.Write(raw, 0, raw.Length);
                        }
                        
                        byte[] compressed = memoryStream.ToArray();
                        
                        if (compressed.Length < raw.Length)
                        {
                            finalBytes = compressed;
                            zFlag = 1;
                        }
                    }
                }
                catch
                {
                    // Если сжатие не удалось, продолжаем без него
                }
            }
            
            // Формируем строку результата
            string seedStr = ToBase36(worldData.WorldSeed);
            string posStr = $"{playerPos.X:F1},{playerPos.Y:F1},{playerPos.Z:F1},{yaw:F2},{pitch:F2}";
            string base64Str = Convert.ToBase64String(finalBytes);
            
            return $"MC3:{seedStr}:{posStr}:{zFlag}:{base64Str}";
        }
        
        public static WorldLoadResult ImportWorldCode(string rawCode, VoxelWorldData worldData, InventorySystem inventory)
        {
            var result = new WorldLoadResult();
            result.Success = false;
            
            // Разбираем строку
            string[] parts = rawCode.Trim().Split(':');
            if (parts.Length != 5 || parts[0] != "MC3")
                return result;
            
            try
            {
                // Парсим семя мира
                int seed = FromBase36(parts[1]);
                if (seed == -1)
                    return result;
                
                // Парсим позицию и поворот
                string[] posParts = parts[2].Split(',');
                if (posParts.Length < 3)
                    return result;
                
                float posX = float.Parse(posParts[0], System.Globalization.CultureInfo.InvariantCulture);
                float posY = float.Parse(posParts[1], System.Globalization.CultureInfo.InvariantCulture);
                float posZ = float.Parse(posParts[2], System.Globalization.CultureInfo.InvariantCulture);
                float yaw = posParts.Length > 3 ? float.Parse(posParts[3], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                float pitch = posParts.Length > 4 ? float.Parse(posParts[4], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                
                int zFlag = int.Parse(parts[3]);
                
                // Декодируем Base64
                byte[] bytes = Convert.FromBase64String(parts[4]);
                
                // Распаковываем, если нужно
                if (zFlag == 1)
                {
                    using (var memoryStream = new MemoryStream(bytes))
                    {
                        using (var deflateStream = new DeflateStream(memoryStream, CompressionMode.Decompress))
                        {
                            var decompressed = new byte[bytes.Length * 2]; // Предварительный размер
                            int totalBytes = 0;
                            int bytesRead;
                            
                            do
                            {
                                bytesRead = deflateStream.Read(decompressed, totalBytes, decompressed.Length - totalBytes);
                                totalBytes += bytesRead;
                                
                                if (totalBytes >= decompressed.Length)
                                {
                                    Array.Resize(ref decompressed, decompressed.Length * 2);
                                }
                            } while (bytesRead > 0);
                            
                            Array.Resize(ref decompressed, totalBytes);
                            bytes = decompressed;
                        }
                    }
                }
                
                // Парсим данные чанков
                int o = 0;
                ushort chunkCount = BitConverter.ToUInt16(bytes, o);
                o += 2;
                
                var nextMods = new Dictionary<string, byte>();
                
                for (int i = 0; i < chunkCount; i++)
                {
                    short cx = BitConverter.ToInt16(bytes, o);
                    short cz = BitConverter.ToInt16(bytes, o + 2);
                    ushort runCount = BitConverter.ToUInt16(bytes, o + 4);
                    o += 6;
                    
                    for (int r = 0; r < runCount; r++)
                    {
                        ushort startIdx = BitConverter.ToUInt16(bytes, o);
                        byte len = bytes[o + 2];
                        byte val = bytes[o + 3];
                        o += 4;
                        
                        for (int k = 0; k < len; k++)
                        {
                            int idx = startIdx + k;
                            int wx = cx * CHUNK_SIZE + (idx & 15);
                            int wy = idx >> 8;
                            int wz = cz * CHUNK_SIZE + ((idx >> 4) & 15);
                            
                            string key = $"{wx},{wy},{wz}";
                            nextMods[key] = val;
                        }
                    }
                }
                
                // Восстанавливаем инвентарь
                int invCount = bytes[o];
                o++;
                
                worldData.WorldSeed = seed;
                worldData.ModifiedBlocks.Clear();
                
                foreach (var kvp in nextMods)
                {
                    string[] coords = kvp.Key.Split(',');
                    int x = int.Parse(coords[0]);
                    int y = int.Parse(coords[1]);
                    int z = int.Parse(coords[2]);
                    Vector3I pos = new Vector3I(x, y, z);
                    worldData.ModifiedBlocks[pos] = kvp.Value;
                }
                
                inventory.ResetDefaultInventory();
                
                for (int i = 0; i < invCount; i++)
                {
                    int id = bytes[o];
                    int count = bytes[o + 1];
                    ushort durability = BitConverter.ToUInt16(bytes, o + 2);
                    o += 4;
                    
                    if (ItemRegistry.Items.ContainsKey(id) && count > 0)
                    {
                        inventory.AddItem(id, count, durability > 0 ? durability : -1);
                    }
                }
                
                result.Success = true;
                result.PlayerPosition = new Vector3(posX, posY, posZ);
                result.Yaw = yaw;
                result.Pitch = pitch;
            }
            catch
            {
                // В случае ошибки возвращаем неуспешный результат
                return result;
            }
            
            return result;
        }
        
        private static string ToBase36(int value)
        {
            if (value == 0) return "0";
            
            const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var sb = new StringBuilder();
            
            while (value > 0)
            {
                sb.Insert(0, chars[value % 36]);
                value /= 36;
            }
            
            return sb.ToString();
        }
        
        private static int FromBase36(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            
            const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            int result = 0;
            
            foreach (char c in text)
            {
                int digit = chars.IndexOf(char.ToUpper(c));
                if (digit == -1) return -1;
                
                result = result * 36 + digit;
            }
            
            return result;
        }
    }
}