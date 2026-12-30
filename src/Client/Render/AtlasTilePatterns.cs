using System.Collections.Generic;
using Godot;

namespace ToruVox.Client.Render;

// Procedural 16x16 pixel-art pattern drawer for atlas tiles
public static class AtlasTilePatterns
{
    public const int TileSize = 16;

    public static readonly Dictionary<string, Color[]> Palettes = new()
    {
        ["goldBlock"]    = [new("#a16207"), new("#fef08a"), new("#facc15"), new("#eab308"), new("#fde047"), new("#fef9c3")],
        ["diamondBlock"] = [new("#0e7490"), new("#cffafe"), new("#22d3ee"), new("#06b6d4"), new("#67e8f9"), new("#ecfeff")],
        ["coalBlock"]    = [new("#090d16"), new("#64748b"), new("#1e293b"), new("#0f172a"), new("#334155"), new("#94a3b8")],
        ["ironBlock"]    = [new("#475569"), new("#ffffff"), new("#e2e8f0"), new("#cbd5e1"), new("#f1f5f9"), new("#ffffff")],
        ["coalOre"]      = [new("#0f172a"), new("#334155"), new("#64748b")],
        ["ironOre"]      = [new("#5c3317"), new("#8c522b"), new("#b87646")],
        ["goldOre"]      = [new("#92400e"), new("#facc15"), new("#fef9c3")],
        ["diamondOre"]   = [new("#0e7490"), new("#22d3ee"), new("#cffafe")],
        ["torch"]        = [new("#8b4513"), new("#a0522d"), new("#cd853f"), new("#d2691e"), new("#daa520")],
        ["sapling"]      = [new("#8b4513"), new("#a0522d"), new("#cd853f"), new("#654321"), new("#228b22")],
        ["gravel"]       = [new("#708090"), new("#696969"), new("#808080"), new("#a9a9a9"), new("#c0c0c0")],
        ["silt"]         = [new("#5c4033"), new("#654321"), new("#8b4513"), new("#a0522d"), new("#cd853f")],
        ["water"]        = [new("#1e90ff"), new("#4169e1"), new("#0000ff"), new("#00008b"), new("#00bfff")]
    };

    public static void DrawOverlay(Image img, int ox, int oy, string mode)
    {
        switch (mode)
        {
            case "grassTop":
                PaintNoise(img, ox, oy, 71, new("#539e36"), new("#43852a"), new("#64b344"), new("#78c756"), 0.26f, 0.50f, 0.88f);
                BlitRle(img, ox, oy, [new("#7dcc5a"), new("#3b7524")], "02112172120d112145120a41211912068121c91203d1219c120ee12");
                break;

            case "grassSide":
                DrawGrassSide(img, ox, oy);
                break;

            case "logSide":
                DrawLogSide(img, ox, oy);
                break;

            case "leaves":
                DrawLeaves(img, ox, oy);
                break;

            case "logTop":
                BlitRle(img, ox, oy, [new("#633f22"), new("#cca06e"), new("#b0804e"), new("#d6ad7c"), new("#9c6d3e")], "000gg122cc244883556647722");
                break;

            case "planks":
                BlitRle(img, ox, oy, [new("#f5cb86"), new("#8a5828")], "010e1103g1014e1107g1018e110bg101ce110fg1170141c414148141ac14");
                break;

            case "wbTop":
                BlitRle(img, ox, oy, [new("#633c1b"), new("#f2c17d"), new("#75461f")], "000gg122cc2521c225c12a21c22ac1");
                break;

            case "wbSide":
                BlitRle(img, ox, oy, [new("#633c1b"), new("#f2c17d"), new("#38bdf8"), new("#7c4d25"), new("#e2e8f0")], "000g3103g123653359254a637");
                break;

            case "cobble":
            case "furnaceFront":
                DrawCobbleAndFurnace(img, ox, oy, mode == "furnaceFront");
                break;

            case "sandstone":
                DrawSandstone(img, ox, oy);
                break;

            case "glass":
                for (int y = 0; y < TileSize; y++)
                    for (int x = 0; x < TileSize; x++)
                        img.SetPixel(ox + x, oy + y, new Color(0, 0, 0, 0));
                BlitRle(img, ox, oy, [new("#e0f2fe"), new("#7dd3fc"), new Color(0.878f, 0.949f, 0.996f, 0.22f), new Color(1f, 1f, 1f, 0.85f)], "000g100fg10001g0f01g111e111ee11111e1e11e222cc33341334223aa313bb21");
                break;

            case "sand":
                PaintNoise(img, ox, oy, 173, new("#e6cf8b"), new("#d4ba70"), new("#f2dfa4"), new("#fbf0c7"), 0.24f, 0.48f, 0.90f);
                BlitRle(img, ox, oy, [new("#c9ad63")], "02421082210d62104a210ac21");
                break;

            case "torch":
                DrawTorch(img, ox, oy);
                break;

            case "sapling":
                DrawSapling(img, ox, oy);
                break;

            case "gravel":
                DrawGravel(img, ox, oy);
                break;

            case "silt":
                DrawSilt(img, ox, oy);
                break;

            case "water":
                DrawWater(img, ox, oy);
                break;

            default:
                if (mode.EndsWith("Ore") && Palettes.TryGetValue(mode, out var orePal))
                {
                    (int px, int py)[] spots = [(3, 3), (10, 3), (6, 8), (2, 11), (11, 11)];
                    foreach (var (px, py) in spots)
                    {
                        Fill(img, orePal[0], ox + px, oy + py, 3, 3);
                        Fill(img, orePal[1], ox + px, oy + py, 2, 2);
                        Fill(img, orePal[2], ox + px, oy + py, 1, 1);
                    }
                }
                break;
        }
    }

    private static void DrawGrassSide(Image img, int ox, int oy)
    {
        const string pattern = "3432453435424343";
        for (int x = 0; x < pattern.Length; x++)
        {
            int height = pattern[x] - '0';
            for (int y = 0; y < height; y++)
            {
                Color c = y == 0 ? new("#6ab849") : (Hash2D(x, y, 93) < 0.35f ? new("#43852a") : new("#539e36"));
                img.SetPixel(ox + x, oy + y, c);
            }
            Color shadow = new("#4d321d") { A = 0.45f };
            img.SetPixel(ox + x, oy + height, img.GetPixel(ox + x, oy + height).Blend(shadow));
        }
    }

    private static void DrawLogSide(Image img, int ox, int oy)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float ridge = Mathf.Sin(x * 1.9f + Mathf.Sin(y * 0.45f) * 0.65f);
                float r = Hash2D(x, y, 117);
                Color c = (ridge < -0.55f || r < 0.12f) ? new("#5e3d23") : ((ridge > 0.62f || r > 0.87f) ? new("#875d39") : new("#754e2e"));
                img.SetPixel(ox + x, oy + y, c);
            }
    }

    private static void DrawLeaves(Image img, int ox, int oy)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float r = Hash2D(x, y, 149);
                Color c = r < 0.22f ? new(0, 0, 0, 0) : (r < 0.44f ? new("#295e24") : (r < 0.78f ? new("#438f39") : new("#68bd59")));
                img.SetPixel(ox + x, oy + y, c);
            }
    }

    private static void DrawCobbleAndFurnace(Image img, int ox, int oy, bool isFurnace)
    {
        (int sx, int sy, int sw, int sh)[] stones = [(1, 1, 6, 5), (8, 1, 7, 4), (1, 7, 5, 4), (7, 6, 8, 5), (2, 12, 7, 3), (10, 12, 5, 3)];
        foreach (var (sx, sy, sw, sh) in stones)
        {
            Fill(img, new("#525966"), ox + sx, oy + sy, sw, sh);
            Fill(img, new("#9aa3b2"), ox + sx, oy + sy, sw - 1, sh - 1);
            Fill(img, new("#cbd5e1"), ox + sx + 1, oy + sy + 1, sw - 3, 1);
        }
        if (isFurnace)
            BlitRle(img, ox, oy, [new("#1e293b"), new("#475569"), new("#f97316"), new("#fde047")], "033a414482039a624a8436b43");
    }

    private static void DrawSandstone(Image img, int ox, int oy)
    {
        Fill(img, new("#b89b58"), ox, oy, TileSize, TileSize);
        (int bx, int by, int bw, int bh)[] bricks = [(0, 0, 7, 3), (8, 0, 8, 3), (0, 4, 11, 3), (12, 4, 4, 3), (0, 8, 5, 3), (6, 8, 10, 3), (0, 12, 9, 3), (10, 12, 6, 3)];
        foreach (var (bx, by, bw, bh) in bricks)
        {
            Fill(img, new("#e3ca86"), ox + bx, oy + by, bw, bh);
            Fill(img, new("#f5e4b0"), ox + bx, oy + by, bw, 1);
            Fill(img, new("#cbb06c"), ox + bx, oy + by + bh - 1, bw, 1);
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    float r = Hash2D(bx + x, by + y, 191);
                    if (r < 0.18f) Fill(img, new("#c7ab66"), ox + bx + x, oy + by + y, 1, 1);
                    else if (r > 0.86f) Fill(img, new("#f7e8b9"), ox + bx + x, oy + by + y, 1, 1);
                }
        }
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
                if (px >= 0 && px < img.GetWidth() && py >= 0 && py < img.GetHeight())
                    img.SetPixel(px, py, c);
    }

    public static void BlitRle(Image img, int ox, int oy, Color[] pal, string rle)
    {
        for (int i = 0; i + 4 < rle.Length; i += 5)
        {
            int idx = ParseBase36(rle[i]);
            if (idx >= 0 && idx < pal.Length)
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

    public static void DrawTorch(Image img, int ox, int oy)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
                img.SetPixel(ox + x, oy + y, new Color(0, 0, 0, 0));

        // Деревянная ножка факела (x = 7..8, y = 6..15)
        for (int y = 6; y < 16; y++)
        {
            img.SetPixel(ox + 7, oy + y, new("#784421"));
            img.SetPixel(ox + 8, oy + y, new("#9c5a2b"));
        }

        // Жёлто-оранжевое пламя (x = 6..9, y = 2..5)
        for (int y = 2; y < 6; y++)
            for (int x = 6; x < 10; x++)
            {
                bool isCenter = (x is 7 or 8) && (y is 3 or 4);
                img.SetPixel(ox + x, oy + y, isCenter ? new("#fff3a1") : new("#ff8c00"));
            }
    }

    public static void DrawSapling(Image img, int ox, int oy)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
                img.SetPixel(ox + x, oy + y, new Color(0, 0, 0, 0));

        // Стебель
        for (int y = 10; y < 16; y++)
        {
            img.SetPixel(ox + 7, oy + y, new("#784421"));
            img.SetPixel(ox + 8, oy + y, new("#9c5a2b"));
        }

        // Крона саженца
        for (int y = 2; y < 11; y++)
            for (int x = 3; x < 13; x++)
            {
                float dx = x - 7.5f;
                float dy = y - 6.5f;
                if (dx * dx + dy * dy <= 20f && Hash2D(x, y, 199) > 0.22f)
                {
                    Color c = Hash2D(x, y, 211) < 0.4f ? new("#2d6a27") : new("#4da843");
                    img.SetPixel(ox + x, oy + y, c);
                }
            }
    }

    public static void DrawGravel(Image img, int ox, int oy)
    {
        // Сплошной непрозрачный фон, чтобы сквозь гравий не было дыр в мире
        PaintNoise(img, ox, oy, 199, new("#82878f"), new("#636870"), new("#9ca1a8"), new("#b4b9c2"), 0.28f, 0.56f, 0.85f);
    }

    public static void DrawSilt(Image img, int ox, int oy)
    {
        // Сплошной тёмный мелкозернистый ил
        PaintNoise(img, ox, oy, 200, new("#473d38"), new("#362e2a"), new("#594d47"), new("#6b5d56"), 0.30f, 0.58f, 0.86f);
    }

    public static void DrawWater(Image img, int ox, int oy)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float r = Hash2D(x, y, 201);
                Color c = r < 0.14f
                    ? new Color(0.32f, 0.72f, 1.0f, 0.78f)
                    : new Color(0.12f, 0.52f, 0.96f, 0.75f);
                img.SetPixel(ox + x, oy + y, c);
            }
    }
}
