using System;
using System.Collections.Generic;
using System.Linq;

namespace ToruVox
{
    public enum ToolType
    {
        None,
        Pickaxe,
        Axe,
        Shears
    }

    public readonly record struct ItemDef(
        int Id,
        string Name,
        bool IsPlaceable,
        int TileIndex,
        ToolType Tool,
        float MiningSpeed,
        int ToolTier,
        int FuelPower,
        int MaxDurability,
        float HardnessTime,
        ToolType PreferredTool,
        int MinHarvestTier,
        int SmeltOutputId
    );

    public readonly record struct RecipeDef(
        string Name,
        int OutId,
        int OutCount,
        int GridSize,
        int[] Pattern,
        string Hint
    );

    public static class ItemRegistry
    {
        public const int ChunkSize = 16;
        public const int ChunkHeight = 64;
        public const int RenderDistance = 4;

        public static readonly IReadOnlyDictionary<int, ItemDef> Items = new Dictionary<int, ItemDef>
        {
            [1] = new(1, "Трава", true, 1, ToolType.None, 0f, 0, 0, 0, 0.65f, ToolType.Pickaxe, 0, 0),
            [2] = new(2, "Земля", true, 2, ToolType.None, 0f, 0, 0, 0, 0.55f, ToolType.Pickaxe, 0, 0),
            [3] = new(3, "Камень", true, 3, ToolType.None, 0f, 0, 0, 0, 2.8f, ToolType.Pickaxe, 1, 0),
            [4] = new(4, "Бревно", true, 5, ToolType.None, 0f, 0, 2, 0, 3.4f, ToolType.Axe, 0, 15),
            [5] = new(5, "Листва", true, 6, ToolType.None, 0f, 0, 0, 0, 0.25f, ToolType.Shears, 0, 0),
            [6] = new(6, "Доски", true, 7, ToolType.None, 0f, 0, 2, 0, 3.0f, ToolType.Axe, 0, 0),
            [7] = new(7, "Верстак", true, 8, ToolType.None, 0f, 0, 0, 0, 3.2f, ToolType.Axe, 0, 0),
            [8] = new(8, "Булыжник", true, 10, ToolType.None, 0f, 0, 0, 0, 3.1f, ToolType.Pickaxe, 1, 3),
            [9] = new(9, "Палки", false, 15, ToolType.None, 0f, 0, 1, 0, 1.0f, ToolType.None, 0, 0),
            [10] = new(10, "Деревянная кирка", false, 16, ToolType.Pickaxe, 3.2f, 1, 0, 32, 1.0f, ToolType.None, 0, 0),
            [11] = new(11, "Каменная кирка", false, 17, ToolType.Pickaxe, 5.5f, 2, 0, 75, 1.0f, ToolType.None, 0, 0),
            [12] = new(12, "Печка", true, 11, ToolType.None, 0f, 0, 0, 0, 3.2f, ToolType.Pickaxe, 1, 0),
            [13] = new(13, "Угольная руда", true, 13, ToolType.None, 0f, 0, 0, 0, 3.2f, ToolType.Pickaxe, 1, 0),
            [14] = new(14, "Железная руда", true, 14, ToolType.None, 0f, 0, 0, 0, 3.8f, ToolType.Pickaxe, 2, 16),
            [15] = new(15, "Уголь", false, 19, ToolType.None, 0f, 0, 4, 0, 1.0f, ToolType.None, 0, 0),
            [16] = new(16, "Железный слиток", false, 20, ToolType.None, 0f, 0, 0, 0, 1.0f, ToolType.None, 0, 0),
            [17] = new(17, "Железная кирка", false, 18, ToolType.Pickaxe, 8.5f, 3, 0, 160, 1.0f, ToolType.None, 0, 0),
            [18] = new(18, "Стекло", true, 21, ToolType.None, 0f, 0, 0, 0, 0.35f, ToolType.None, 0, 0),
            [19] = new(19, "Песок", true, 22, ToolType.None, 0f, 0, 0, 0, 0.5f, ToolType.Pickaxe, 0, 18),
            [20] = new(20, "Золотая руда", true, 23, ToolType.None, 0f, 0, 0, 0, 4.0f, ToolType.Pickaxe, 3, 23),
            [21] = new(21, "Алмазная руда", true, 24, ToolType.None, 0f, 0, 0, 0, 4.6f, ToolType.Pickaxe, 3, 0),
            [22] = new(22, "Алмаз", false, 25, ToolType.None, 0f, 0, 0, 0, 1.0f, ToolType.None, 0, 0),
            [23] = new(23, "Золотой слиток", false, 26, ToolType.None, 0f, 0, 0, 0, 1.0f, ToolType.None, 0, 0),
            [24] = new(24, "Золотая кирка", false, 27, ToolType.Pickaxe, 12.5f, 2, 0, 24, 1.0f, ToolType.None, 0, 0),
            [25] = new(25, "Алмазная кирка", false, 28, ToolType.Pickaxe, 11.0f, 4, 0, 420, 1.0f, ToolType.None, 0, 0),
            [26] = new(26, "Золотой блок", true, 29, ToolType.None, 0f, 0, 0, 0, 3.6f, ToolType.Pickaxe, 3, 0),
            [27] = new(27, "Алмазный блок", true, 30, ToolType.None, 0f, 0, 0, 0, 4.5f, ToolType.Pickaxe, 3, 0),
            [28] = new(28, "Угольный блок", true, 31, ToolType.None, 0f, 0, 12, 0, 3.4f, ToolType.Pickaxe, 1, 0),
            [29] = new(29, "Железный блок", true, 32, ToolType.None, 0f, 0, 0, 0, 3.8f, ToolType.Pickaxe, 2, 0),
            [30] = new(30, "Песчаник", true, 33, ToolType.None, 0f, 0, 0, 0, 1.6f, ToolType.Pickaxe, 1, 0),
            [31] = new(31, "Деревянный топор", false, 34, ToolType.Axe, 3.6f, 1, 0, 32, 1.0f, ToolType.None, 0, 0),
            [32] = new(32, "Каменный топор", false, 35, ToolType.Axe, 5.8f, 2, 0, 75, 1.0f, ToolType.None, 0, 0),
            [33] = new(33, "Железный топор", false, 36, ToolType.Axe, 8.8f, 3, 0, 160, 1.0f, ToolType.None, 0, 0),
            [34] = new(34, "Золотой топор", false, 37, ToolType.Axe, 12.8f, 2, 0, 24, 1.0f, ToolType.None, 0, 0),
            [35] = new(35, "Алмазный топор", false, 38, ToolType.Axe, 11.3f, 4, 0, 420, 1.0f, ToolType.None, 0, 0)
        };

        public static readonly IReadOnlyList<RecipeDef> Recipes = new List<RecipeDef>
        {
            new("Доски (×4)", 6, 4, 2, new int[] { 4, 0, 0, 0 }, "1 Бревно ➔ 4 Доски"),
            new("Песчаник (×1)", 30, 1, 2, new int[] { 19, 19, 19, 19 }, "4 Песка ➔ Песчаник"),
            new("Песок (×4)", 19, 4, 2, new int[] { 30, 0, 0, 0 }, "1 Песчаник ➔ 4 Песка"),
            new("Верстак (×1)", 7, 1, 2, new int[] { 6, 6, 6, 6 }, "4 Доски ➔ Верстак"),
            new("Палки (×4)", 9, 4, 2, new int[] { 6, 0, 6, 0 }, "2 Доски ➔ 4 Палки"),
            new("Уголь (×9)", 15, 9, 2, new int[] { 28, 0, 0, 0 }, "1 Угольный блок ➔ 9 Угля"),
            new("Железные слитки (×9)", 16, 9, 2, new int[] { 29, 0, 0, 0 }, "1 Железный блок ➔ 9 Слитков"),
            new("Золотые слитки (×9)", 23, 9, 2, new int[] { 26, 0, 0, 0 }, "1 Золотой блок ➔ 9 Слитков"),
            new("Алмазы (×9)", 22, 9, 2, new int[] { 27, 0, 0, 0 }, "1 Алмазный блок ➔ 9 Алмазов"),
            new("Печка (×1)", 12, 1, 3, new int[] { 8, 8, 8, 8, 0, 8, 8, 8, 8 }, "8 Булыжников по кругу ➔ Печка"),
            new("Угольный блок (×1)", 28, 1, 3, new int[] { 15, 15, 15, 15, 15, 15, 15, 15, 15 }, "9 Угля ➔ Угольный блок"),
            new("Железный блок (×1)", 29, 1, 3, new int[] { 16, 16, 16, 16, 16, 16, 16, 16, 16 }, "9 Железных слитков ➔ Железный блок"),
            new("Золотой блок (×1)", 26, 1, 3, new int[] { 23, 23, 23, 23, 23, 23, 23, 23, 23 }, "9 Золотых слитков ➔ Золотой блок"),
            new("Алмазный блок (×1)", 27, 1, 3, new int[] { 22, 22, 22, 22, 22, 22, 22, 22, 22 }, "9 Алмазов ➔ Алмазный блок"),
            new("Деревянный топор", 31, 1, 3, new int[] { 6, 6, 0, 6, 9, 0, 0, 9, 0 }, "3 Доски + 2 Палки ➔ Дер. топор"),
            new("Каменный топор", 32, 1, 3, new int[] { 8, 8, 0, 8, 9, 0, 0, 9, 0 }, "3 Булыжника + 2 Палки ➔ Кам. топор"),
            new("Железный топор", 33, 1, 3, new int[] { 16, 16, 0, 16, 9, 0, 0, 9, 0 }, "3 Жел. слитка + 2 Палки ➔ Жел. топор"),
            new("Золотой топор", 34, 1, 3, new int[] { 23, 23, 0, 23, 9, 0, 0, 9, 0 }, "3 Зол. слитка + 2 Палки ➔ Зол. топор"),
            new("Алмазный топор", 35, 1, 3, new int[] { 22, 22, 0, 22, 9, 0, 0, 9, 0 }, "3 Алмаза + 2 Палки ➔ Алм. топор"),
            new("Деревянная кирка", 10, 1, 3, new int[] { 6, 6, 6, 0, 9, 0, 0, 9, 0 }, "3 Доски + 2 Палки ➔ Дер. кирка"),
            new("Каменная кирка", 11, 1, 3, new int[] { 8, 8, 8, 0, 9, 0, 0, 9, 0 }, "3 Булыжника + 2 Палки ➔ Кам. кирка"),
            new("Железная кирка", 17, 1, 3, new int[] { 16, 16, 16, 0, 9, 0, 0, 9, 0 }, "3 Жел. слитка + 2 Палки ➔ Жел. кирка"),
            new("Золотая кирка", 24, 1, 3, new int[] { 23, 23, 23, 0, 9, 0, 0, 9, 0 }, "3 Зол. слитка + 2 Палки ➔ Зол. кирка"),
            new("Алмазная кирка", 25, 1, 3, new int[] { 22, 22, 22, 0, 9, 0, 0, 9, 0 }, "3 Алмаза + 2 Палки ➔ Алм. кирка")
        };

        public static byte BaseBlockId(byte voxel) => (byte)(voxel & 31);
        
        public static int GetBlockOrientation(byte voxel) => (voxel >> 5) & 7;
        
        public static byte PackVoxel(int id, int orient = 0) => (byte)((id & 31) | ((orient & 7) << 5));
        
        public static bool IsTransparentBlock(byte voxel)
        {
            var b = voxel & 31;
            return b == 5 || b == 18;
        }
        
        public static bool IsToolItem(int id)
        {
            return Items.TryGetValue(id, out var item) && item.MaxDurability > 0;
        }
        
        public static int GetDropItemId(byte blockId)
        {
            return blockId switch
            {
                1 => 2,  // Трава -> Земля
                3 => 8,  // Камень -> Булыжник
                13 => 15, // Угольная руда -> Уголь
                21 => 22, // Алмазная руда -> Алмаз
                _ => blockId
            };
        }
        
        public static int GetFaceTexture(byte voxel, int faceIdx)
        {
            var b = voxel & 31;
            var orient = (voxel >> 5) & 7;
            
            if (b == 4)
            {
                var capA = orient == 1 ? 0 : (orient == 2 ? 4 : 2);
                var capB = orient == 1 ? 1 : (orient == 2 ? 5 : 3);
                return (faceIdx == capA || faceIdx == capB) ? 5 : 4;
            }
            
            if (b == 12)
            {
                var frontFace = orient switch
                {
                    0 => 0,
                    1 => 1,
                    2 => 4,
                    3 => 5,
                    _ => 5
                };
                return faceIdx == frontFace ? 11 : 12;
            }
            
            var faceTexOverride = new Dictionary<int, int[]>
            {
                [1] = new int[] { 1, 1, 0, 2, 1, 1 },
                [4] = new int[] { 4, 4, 5, 5, 4, 4 },
                [7] = new int[] { 9, 9, 8, 7, 9, 9 },
                [12] = new int[] { 12, 12, 12, 12, 12, 11 }
            };
            
            if (faceTexOverride.TryGetValue(b, out var overrideValues))
            {
                return overrideValues[faceIdx];
            }
            
            if (Items.TryGetValue(b, out var item))
            {
                return item.TileIndex;
            }
            
            return 3; // default tile index
        }
    }
}