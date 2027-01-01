using System.Collections.Generic;
using Godot;
using ToruVox.Core.Blocks;
using ToruVox.Core.Items;
using ToruVox.Core.Registries;

namespace ToruVox.Client.Render;

/// <summary>
/// Builds the dynamic 16x16 tile texture atlas from registered BlockDefinition and ItemDefinition keys.
/// </summary>
public static class TextureAtlasGenerator
{
    public const int TileSize = 16;
    public const int Columns = 10;
    public const int Rows = 10;

    public sealed record AtlasBuildResult(ImageTexture AtlasTexture, Dictionary<string, int> TextureKeyToSlot);

    public static AtlasBuildResult Generate(Registry<BlockDefinition> blocks, Registry<ItemDefinition>? items = null)
    {
        var atlasImg = Image.CreateEmpty(TileSize * Columns, TileSize * Rows, false, Image.Format.Rgba8);

        var keyToMode = new Dictionary<string, (string Mode, int PalType)>
        {
            ["base:grass_top"]       = ("grassTop", 0),
            ["base:grass_side"]      = ("grassSide", 0),
            ["base:dirt"]            = ("dirt", 0),
            ["base:stone"]           = ("normal", 1),
            ["base:log_side"]        = ("logSide", 0),
            ["base:log_top"]         = ("logTop", 0),
            ["base:leaves"]          = ("leaves", 0),
            ["base:planks"]          = ("planks", 3),
            ["base:workbench_top"]   = ("wbTop", 3),
            ["base:workbench_side"]  = ("wbSide", 4),
            ["base:workbench_front"] = ("wbSide", 4),
            ["base:cobblestone"]     = ("cobble", 2),
            ["base:sand"]            = ("sand", 0),
            ["base:sandstone"]       = ("sandstone", 0),
            ["base:glass"]           = ("glass", 0),
            ["base:coal_ore"]        = ("coalOre", 1),
            ["base:iron_ore"]        = ("ironOre", 1),
            ["base:gold_ore"]        = ("goldOre", 1),
            ["base:diamond_ore"]     = ("diamondOre", 1),
            ["base:torch"]           = ("torch", 0),
            ["base:gravel"]          = ("gravel", 0),
            ["base:silt"]            = ("silt", 0),
            ["base:sapling"]         = ("sapling", 0),
            ["base:water"]           = ("water", 0),

            // Functional blocks (Stage 3)
            ["base:furnace_top"]     = ("normal", 2),
            ["base:furnace_side"]    = ("cobble", 2),
            ["base:furnace_front"]   = ("furnaceFront", 2),
            ["base:chest_top"]       = ("planks", 3),
            ["base:chest_side"]      = ("planks", 4),
            ["base:chest_front"]     = ("chestFront", 4),
            ["base:bed_top"]         = ("bedTop", 0),
            ["base:bed_side"]        = ("planks", 4),
            ["base:bed_end"]         = ("planks", 4),
            ["base:gravestone_top"]  = ("normal", 1),
            ["base:gravestone_side"] = ("normal", 1),
            ["base:gravestone_front"]= ("gravestoneFront", 1),
            ["base:pouch"]           = ("pouch", 0),
            ["base:pouch_top"]       = ("pouch", 0),

            // Items & Tools (Stage 3)
            ["base:stick"]           = ("itemStick", 0),
            ["base:coal"]            = ("itemCoal", 0),
            ["base:raw_iron"]        = ("itemRawIron", 0),
            ["base:iron_ingot"]      = ("itemIronIngot", 0),
            ["base:gold_ingot"]      = ("itemGoldIngot", 0),
            ["base:diamond"]         = ("itemDiamond", 0),
            ["base:bucket_empty"]    = ("itemBucketEmpty", 0),
            ["base:bucket_water"]    = ("itemBucketWater", 0),
            ["base:wood_pickaxe"]    = ("toolPickaxeWood", 0),
            ["base:stone_pickaxe"]   = ("toolPickaxeStone", 0),
            ["base:iron_pickaxe"]    = ("toolPickaxeIron", 0),
            ["base:wood_axe"]        = ("toolAxeWood", 0),
            ["base:stone_axe"]       = ("toolAxeStone", 0),
            ["base:iron_axe"]        = ("toolAxeIron", 0),
            ["base:wood_shovel"]     = ("toolShovelWood", 0),
            ["base:stone_shovel"]    = ("toolShovelStone", 0),
            ["base:iron_shovel"]     = ("toolShovelIron", 0)
        };

        var allKeys = new HashSet<string>();
        foreach (var def in blocks.AllByRuntimeId)
            if (def.TextureKeys != null)
                foreach (var k in def.TextureKeys)
                    if (!string.IsNullOrEmpty(k)) allKeys.Add(k);

        if (items != null)
        {
            foreach (var itemDef in items.AllByRuntimeId)
                if (!string.IsNullOrEmpty(itemDef.IconTextureKey))
                    allKeys.Add(itemDef.IconTextureKey);
        }

        string[] defaultKeys = ["base:grass_top", "base:grass_side", "base:dirt", "base:stone"];
        var map = new Dictionary<string, int>();
        int slotIndex = 0;

        foreach (var k in defaultKeys)
            if (!map.ContainsKey(k)) map[k] = slotIndex++;
        foreach (var k in allKeys)
            if (!map.ContainsKey(k)) map[k] = slotIndex++;

        Color[] stone  = [new("#949ca8"), new("#b4bcc8"), new("#6e7682")];
        Color[] cobble = [new("#858d99"), new("#a6aeb8"), new("#5c6370")];
        Color[] wood   = [new("#dfa45d"), new("#f5cb86"), new("#a87234")];
        Color[] wbSide = [new("#b57c43"), new("#d4985a"), new("#7c4f24")];
        Color[] none   = [Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0)];

        foreach (var (key, slot) in map)
        {
            if (slot >= Columns * Rows)
                break;

            var (mode, palType) = keyToMode.TryGetValue(key, out var spec) ? spec : ("normal", 1);
            Color[] c = palType switch { 1 => stone, 2 => cobble, 3 => wood, 4 => wbSide, _ => none };
            DrawTile(atlasImg, slot, c[0], c[1], c[2], mode);
        }

        return new AtlasBuildResult(ImageTexture.CreateFromImage(atlasImg), map);
    }

    private static void DrawTile(Image img, int slot, Color baseColor, Color light, Color shadow, string mode)
    {
        int ox = (slot % Columns) * TileSize;
        int oy = (slot / Columns) * TileSize;

        if (mode is "dirt" or "grassSide")
        {
            AtlasTilePatterns.PaintNoise(img, ox, oy, slot + 11, new("#8b5e3c"), new("#785032"), new("#9c6b45"), new("#ab7952"), 0.24f, 0.46f, 0.91f);
            AtlasTilePatterns.BlitRle(img, ox, oy, [new("#785032"), new("#6b4529"), new("#93969c"), new("#a17049")], "02421293210d621158210b92112c2107e211de2132311292213d511357212b91132b2127d113dd21");
        }
        else if (baseColor != Color.Color8(0, 0, 0, 0))
        {
            AtlasTilePatterns.Fill(img, baseColor, ox, oy, TileSize, TileSize);
            AtlasTilePatterns.Fill(img, light, ox, oy, TileSize, 1);
            AtlasTilePatterns.Fill(img, light, ox, oy, 1, TileSize);
            AtlasTilePatterns.Fill(img, shadow, ox, oy + TileSize - 1, TileSize, 1);
            AtlasTilePatterns.Fill(img, shadow, ox + TileSize - 1, oy, 1, TileSize);
            AtlasTilePatterns.BlitRle(img, ox, oy, [light, shadow], "0232219222057221c62203b221ab2207d22");
        }

        if (!TryDrawStage3Pattern(img, ox, oy, mode))
        {
            AtlasTilePatterns.DrawOverlay(img, ox, oy, mode);
        }
    }

    private static bool TryDrawStage3Pattern(Image img, int ox, int oy, string mode)
    {
        switch (mode)
        {
            case "furnaceFront":
                AtlasTilePatterns.Fill(img, new("#2b2f36"), ox + 3, oy + 3, 10, 4);
                AtlasTilePatterns.Fill(img, new("#1e2024"), ox + 4, oy + 9, 8, 5);
                AtlasTilePatterns.Fill(img, new("#ff6b2b"), ox + 5, oy + 11, 6, 2);
                return true;

            case "chestFront":
                AtlasTilePatterns.Fill(img, new("#593718"), ox, oy + 5, 16, 1);
                AtlasTilePatterns.Fill(img, new("#e0c45c"), ox + 7, oy + 4, 2, 3);
                return true;

            case "bedTop":
                AtlasTilePatterns.Fill(img, new("#c93838"), ox, oy, 16, 12);
                AtlasTilePatterns.Fill(img, new("#f0f2f5"), ox, oy + 12, 16, 4);
                return true;

            case "gravestoneFront":
                AtlasTilePatterns.Fill(img, new("#525861"), ox + 5, oy + 4, 6, 1);
                AtlasTilePatterns.Fill(img, new("#525861"), ox + 7, oy + 2, 2, 7);
                return true;

            case "pouch":
                AtlasTilePatterns.Fill(img, new("#7a4d2b"), ox + 3, oy + 5, 10, 9);
                AtlasTilePatterns.Fill(img, new("#9e683e"), ox + 4, oy + 6, 8, 7);
                AtlasTilePatterns.Fill(img, new("#d9b45b"), ox + 6, oy + 4, 4, 2);
                return true;

            case "itemStick":
                for (int i = 3; i <= 12; i++)
                    AtlasTilePatterns.Fill(img, new("#8c5828"), ox + i, oy + (15 - i), 2, 2);
                return true;

            case "itemCoal":
                AtlasTilePatterns.Fill(img, new("#26292e"), ox + 4, oy + 4, 8, 8);
                AtlasTilePatterns.Fill(img, new("#3c4047"), ox + 5, oy + 5, 4, 3);
                return true;

            case "itemRawIron":
                AtlasTilePatterns.Fill(img, new("#b58c74"), ox + 4, oy + 5, 8, 7);
                AtlasTilePatterns.Fill(img, new("#d9b49c"), ox + 5, oy + 6, 4, 3);
                return true;

            case "itemIronIngot":
                AtlasTilePatterns.Fill(img, new("#c8d0d8"), ox + 3, oy + 6, 10, 5);
                AtlasTilePatterns.Fill(img, new("#eef4fa"), ox + 4, oy + 6, 8, 2);
                return true;

            case "itemGoldIngot":
                AtlasTilePatterns.Fill(img, new("#e8b938"), ox + 3, oy + 6, 10, 5);
                AtlasTilePatterns.Fill(img, new("#fff08a"), ox + 4, oy + 6, 8, 2);
                return true;

            case "itemDiamond":
                AtlasTilePatterns.Fill(img, new("#4ce8e0"), ox + 5, oy + 4, 6, 8);
                AtlasTilePatterns.Fill(img, new("#a8fffb"), ox + 6, oy + 5, 3, 3);
                return true;

            case "itemBucketEmpty":
                AtlasTilePatterns.Fill(img, new("#9aa3ad"), ox + 4, oy + 5, 8, 8);
                AtlasTilePatterns.Fill(img, new("#3b4047"), ox + 5, oy + 5, 6, 2);
                return true;

            case "itemBucketWater":
                AtlasTilePatterns.Fill(img, new("#9aa3ad"), ox + 4, oy + 5, 8, 8);
                AtlasTilePatterns.Fill(img, new("#3080e8"), ox + 5, oy + 5, 6, 3);
                return true;

            case "toolPickaxeWood":
            case "toolPickaxeStone":
            case "toolPickaxeIron":
                DrawPickaxeIcon(img, ox, oy, GetTierColor(mode));
                return true;

            case "toolAxeWood":
            case "toolAxeStone":
            case "toolAxeIron":
                DrawAxeIcon(img, ox, oy, GetTierColor(mode));
                return true;

            case "toolShovelWood":
            case "toolShovelStone":
            case "toolShovelIron":
                DrawShovelIcon(img, ox, oy, GetTierColor(mode));
                return true;

            default:
                return false;
        }
    }

    private static Color GetTierColor(string mode)
    {
        if (mode.EndsWith("Wood")) return new Color("#b57c43");
        if (mode.EndsWith("Stone")) return new Color("#949ca8");
        return new Color("#dce3eb");
    }

    private static void DrawPickaxeIcon(Image img, int ox, int oy, Color headColor)
    {
        for (int i = 3; i <= 11; i++)
            AtlasTilePatterns.Fill(img, new("#8c5828"), ox + i, oy + (15 - i), 2, 2);
        AtlasTilePatterns.Fill(img, headColor, ox + 4, oy + 2, 8, 2);
        AtlasTilePatterns.Fill(img, headColor, ox + 3, oy + 4, 2, 2);
        AtlasTilePatterns.Fill(img, headColor, ox + 11, oy + 4, 2, 2);
    }

    private static void DrawAxeIcon(Image img, int ox, int oy, Color headColor)
    {
        for (int i = 3; i <= 11; i++)
            AtlasTilePatterns.Fill(img, new("#8c5828"), ox + i, oy + (15 - i), 2, 2);
        AtlasTilePatterns.Fill(img, headColor, ox + 7, oy + 2, 5, 5);
        AtlasTilePatterns.Fill(img, headColor, ox + 6, oy + 3, 2, 3);
    }

    private static void DrawShovelIcon(Image img, int ox, int oy, Color headColor)
    {
        for (int i = 3; i <= 10; i++)
            AtlasTilePatterns.Fill(img, new("#8c5828"), ox + i, oy + (15 - i), 2, 2);
        AtlasTilePatterns.Fill(img, headColor, ox + 9, oy + 2, 5, 5);
    }
}
