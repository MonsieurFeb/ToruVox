using System.Collections.Generic;
using Godot;
using ToruVox.Core.Blocks;
using ToruVox.Core.Registries;

namespace ToruVox.Client.Render;

// Builds the dynamic 16x16 tile texture atlas from registered BlockDefinition keys
public static class TextureAtlasGenerator
{
    public const int TileSize = 16;
    public const int Columns = 7;
    public const int Rows = 8;

    public sealed record AtlasBuildResult(ImageTexture AtlasTexture, Dictionary<string, int> TextureKeyToSlot);

    public static AtlasBuildResult Generate(Registry<BlockDefinition> blocks)
    {
        var atlasImg = Image.CreateEmpty(TileSize * Columns, TileSize * Rows, false, Image.Format.Rgba8);

        var keyToMode = new Dictionary<string, (string Mode, int PalType)>
        {
            ["base:grass_top"]      = ("grassTop", 0),
            ["base:grass_side"]     = ("grassSide", 0),
            ["base:dirt"]           = ("dirt", 0),
            ["base:stone"]          = ("normal", 1),
            ["base:log_side"]       = ("logSide", 0),
            ["base:log_top"]        = ("logTop", 0),
            ["base:leaves"]         = ("leaves", 0),
            ["base:planks"]         = ("planks", 3),
            ["base:workbench_top"]  = ("wbTop", 3),
            ["base:workbench_side"] = ("wbSide", 4),
            ["base:cobblestone"]    = ("cobble", 2),
            ["base:sand"]           = ("sand", 0),
            ["base:sandstone"]      = ("sandstone", 0),
            ["base:glass"]          = ("glass", 0),
            ["base:coal_ore"]       = ("coalOre", 1),
            ["base:iron_ore"]       = ("ironOre", 1),
            ["base:gold_ore"]       = ("goldOre", 1),
            ["base:diamond_ore"]    = ("diamondOre", 1),
            ["base:torch"]          = ("torch", 0),
            ["base:gravel"]         = ("gravel", 0),
            ["base:silt"]           = ("silt", 0),
            ["base:sapling"]        = ("sapling", 0),
            ["base:water"]          = ("water", 0)
        };

        var allKeys = new HashSet<string>();
        foreach (var def in blocks.AllByRuntimeId)
            if (def.TextureKeys != null)
                foreach (var k in def.TextureKeys)
                    allKeys.Add(k);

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

        AtlasTilePatterns.DrawOverlay(img, ox, oy, mode);
    }
}
