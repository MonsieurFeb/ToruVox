using System.Collections.Generic;
using Godot;

namespace ToruVox;

public sealed class AtlasBuildResult
{
    public ImageTexture AtlasTexture { get; set; }
    public Dictionary<int, ImageTexture> ItemIcons { get; set; }
}

/// <summary>Generates the 7x6 procedural 16x16 texture atlas and extracts per-item UI icons.</summary>
public static class TextureAtlasGenerator
{
    public const int TileSize = 16;
    public const int Columns = 7;
    public const int Rows = 6;

    public const string AxeRle = "06169042350994315323198332724725333382323a414";
    public const string PickRle = "041840b448023430aa3413421153611b5161bb12242822c428233212ba21352613d5163a322";
    public const string GemRle = "000gg100f11001f211ee322cc433aa54452546230aa33";

    public static readonly Dictionary<string, Color[]> Palettes = new()
    {
        ["goldBlock"] = [new("#a16207"), new("#fef08a"), new("#facc15"), new("#eab308"), new("#fde047"), new("#fef9c3")],
        ["diamondBlock"] = [new("#0e7490"), new("#cffafe"), new("#22d3ee"), new("#06b6d4"), new("#67e8f9"), new("#ecfeff")],
        ["coalBlock"] = [new("#090d16"), new("#64748b"), new("#1e293b"), new("#0f172a"), new("#334155"), new("#94a3b8")],
        ["ironBlock"] = [new("#475569"), new("#ffffff"), new("#e2e8f0"), new("#cbd5e1"), new("#f1f5f9"), new("#ffffff")],
        ["coalOre"] = [new("#0f172a"), new("#334155"), new("#64748b")],
        ["ironOre"] = [new("#5c3317"), new("#8c522b"), new("#b87646")],
        ["goldOre"] = [new("#92400e"), new("#facc15"), new("#fef9c3")],
        ["diamondOre"] = [new("#0e7490"), new("#22d3ee"), new("#cffafe")],
        ["wood"] = [new("#4a2c11"), new("#9c6631"), new("#cf9655"), new("#f5cb86")],
        ["stone"] = [new("#0f172a"), new("#334155"), new("#475569"), new("#64748b")],
        ["iron"] = [new("#1e293b"), new("#64748b"), new("#cbd5e1"), new("#ffffff")],
        ["gold"] = [new("#78350f"), new("#ca8a04"), new("#facc15"), new("#fef9c3")],
        ["diamond"] = [new("#155e75"), new("#0891b2"), new("#22d3ee"), new("#ecfeff")]
    };

    private static readonly (int Slot, string Mode, int PaletteType)[] TileSpecs =
    [
        (0, "grassTop", 0), (1, "grassSide", 0), (2, "dirt", 0), (3, "normal", 1),
        (4, "logSide", 0), (5, "logTop", 0), (6, "leaves", 0), (7, "planks", 3),
        (8, "wbTop", 3), (9, "wbSide", 4), (10, "cobble", 2), (11, "furnaceFront", 2),
        (12, "cobble", 2), (13, "coalOre", 1), (14, "ironOre", 1), (15, "stick", 0),
        (16, "woodPick", 0), (17, "stonePick", 0), (18, "ironPick", 0), (19, "coalItem", 0),
        (20, "ironIngot", 0), (21, "glass", 0), (22, "sand", 0), (23, "goldOre", 1),
        (24, "diamondOre", 1), (25, "diamondItem", 0), (26, "goldIngot", 0), (27, "goldPick", 0),
        (28, "diamondPick", 0), (29, "goldBlock", 0), (30, "diamondBlock", 0), (31, "coalBlock", 0),
        (32, "ironBlock", 0), (33, "sandstone", 0), (34, "woodAxe", 0), (35, "stoneAxe", 0),
        (36, "ironAxe", 0), (37, "goldAxe", 0), (38, "diamondAxe", 0)
    ];

    public static AtlasBuildResult Generate()
    {
        var atlasImg = Image.CreateEmpty(TileSize * Columns, TileSize * Rows, false, Image.Format.Rgba8);

        Color[] stone = [new("#949ca8"), new("#b4bcc8"), new("#6e7682")];
        Color[] cobble = [new("#858d99"), new("#a6aeb8"), new("#5c6370")];
        Color[] wood = [new("#dfa45d"), new("#f5cb86"), new("#a87234")];
        Color[] wbSide = [new("#b57c43"), new("#d4985a"), new("#7c4f24")];
        Color[] none = [Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0)];

        foreach (var (slot, mode, palType) in TileSpecs)
        {
            Color[] c = palType switch { 1 => stone, 2 => cobble, 3 => wood, 4 => wbSide, _ => none };
            DrawTile(atlasImg, slot, c[0], c[1], c[2], mode);
        }

        var itemIcons = new Dictionary<int, ImageTexture>();
        foreach (var item in ItemRegistry.Items)
        {
            var iconImg = Image.CreateEmpty(TileSize, TileSize, false, Image.Format.Rgba8);
            int srcX = (item.Value.TileIndex % Columns) * TileSize;
            int srcY = (item.Value.TileIndex / Columns) * TileSize;
            iconImg.BlitRect(atlasImg, new Rect2I(srcX, srcY, TileSize, TileSize), Vector2I.Zero);
            itemIcons[item.Key] = ImageTexture.CreateFromImage(iconImg);
        }

        return new AtlasBuildResult
        {
            AtlasTexture = ImageTexture.CreateFromImage(atlasImg),
            ItemIcons = itemIcons
        };
    }

    private static void DrawTile(Image img, int slot, Color baseColor, Color light, Color shadow, string mode)
    {
        int ox = (slot % Columns) * TileSize;
        int oy = (slot / Columns) * TileSize;

        if (mode is "dirt" or "grassSide")
        {
            PaintNoise(img, ox, oy, slot + 11, new("#8b5e3c"), new("#785032"), new("#9c6b45"), new("#ab7952"), 0.24f, 0.46f, 0.91f);
            BlitRle(img, ox, oy, [new("#785032"), new("#6b4529"), new("#93969c"), new("#a17049")], "02421293210d621158210b92112c2107e211de2132311292213d511357212b91132b2127d113dd21");
        }
        else if (baseColor != Color.Color8(0, 0, 0, 0))
        {
            Fill(img, baseColor, ox, oy, TileSize, TileSize);
            Fill(img, light, ox, oy, TileSize, 1);
            Fill(img, light, ox, oy, 1, TileSize);
            Fill(img, shadow, ox, oy + TileSize - 1, TileSize, 1);
            Fill(img, shadow, ox + TileSize - 1, oy, 1, TileSize);
            BlitRle(img, ox, oy, [light, shadow], "0232219222057221c62203b221ab2207d22");
        }

        AtlasTilePatterns.DrawOverlay(img, ox, oy, mode);
    }

    public static float Hash2D(int x, int y, int salt)
    {
        float n = Mathf.Sin(x * 12.9898f + y * 78.233f + salt * 43.13f) * 43758.5453f;
        return n - Mathf.Floor(n);
    }

    public static void Fill(Image img, Color c, int x, int y, int w, int h)
    {
        for (int py = y; py < y + h; py++)
            for (int px = x; px < x + w; px++)
                img.SetPixel(px, py, c);
    }

    public static void BlitRle(Image img, int ox, int oy, Color[] pal, string rle)
    {
        for (int i = 0; i < rle.Length; i += 5)
        {
            int idx = ParseBase36(rle[i]);
            Fill(img, pal[idx], ox + ParseBase36(rle[i + 1]), oy + ParseBase36(rle[i + 2]), ParseBase36(rle[i + 3]), ParseBase36(rle[i + 4]));
        }
    }

    public static void PaintNoise(Image img, int ox, int oy, int salt, Color cBase, Color c1, Color c2, Color c3, float t1, float t2, float t3)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float r = Hash2D(x, y, salt);
                img.SetPixel(ox + x, oy + y, r < t1 ? c1 : (r < t2 ? c2 : (r > t3 ? c3 : cBase)));
            }
    }

    private static int ParseBase36(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'z' => c - 'a' + 10,
        >= 'A' and <= 'Z' => c - 'A' + 10,
        _ => 0
    };
}
