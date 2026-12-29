using Godot;

namespace ToruVox;

/// <summary>Draws procedural pixel-art overlays onto 16x16 atlas tiles.</summary>
public static class AtlasTilePatterns
{
    private const int TileSize = TextureAtlasGenerator.TileSize;

    public static void DrawOverlay(Image img, int ox, int oy, string mode)
    {
        switch (mode)
        {
            case "grassTop":
                TextureAtlasGenerator.PaintNoise(img, ox, oy, 71, new("#539e36"), new("#43852a"), new("#64b344"), new("#78c756"), 0.26f, 0.50f, 0.88f);
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#7dcc5a"), new("#3b7524")], "02112172120d112145120a41211912068121c91203d1219c120ee12");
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
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#633f22"), new("#cca06e"), new("#b0804e"), new("#d6ad7c"), new("#9c6d3e")], "000gg122cc244883556647722");
                break;

            case "planks":
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#f5cb86"), new("#8a5828")], "010e1103g1014e1107g1018e110bg101ce110fg1170141c414148141ac14");
                break;

            case "wbTop":
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#633c1b"), new("#f2c17d"), new("#75461f")], "000gg122cc2521c225c12a21c22ac1");
                break;

            case "wbSide":
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#633c1b"), new("#f2c17d"), new("#38bdf8"), new("#7c4d25"), new("#e2e8f0")], "000g3103g123653359254a637");
                break;

            case "cobble":
            case "furnaceFront":
                DrawCobbleAndFurnace(img, ox, oy, mode == "furnaceFront");
                break;

            case "stick":
                for (int i = 3; i < 13; i++)
                {
                    TextureAtlasGenerator.Fill(img, new("#5c3a1d"), ox + i, oy + TileSize - 1 - i, 3, 3);
                    TextureAtlasGenerator.Fill(img, new("#c68b53"), ox + i, oy + TileSize - 1 - i, 2, 2);
                }
                break;

            case "coalItem":
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#0f172a"), new("#334155"), new("#94a3b8")], "033aa1448825522");
                break;

            case "diamondItem":
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#155e75"), new("#06b6d4"), new("#67e8f9"), new("#ecfeff")], "0526c034a8026c41536a135a62545635423");
                break;

            case "ironIngot":
            case "goldIngot":
                Color[] ingotColors = mode == "ironIngot"
                    ? [new("#475569"), new("#e2e8f0"), new("#ffffff")]
                    : [new("#78350f"), new("#facc15"), new("#fef9c3")];
                TextureAtlasGenerator.BlitRle(img, ox, oy, ingotColors, "025c7136a524682");
                break;

            case "sandstone":
                DrawSandstone(img, ox, oy);
                break;

            case "glass":
                for (int y = 0; y < TileSize; y++)
                    for (int x = 0; x < TileSize; x++)
                        img.SetPixel(ox + x, oy + y, new Color(0, 0, 0, 0));
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#e0f2fe"), new("#7dd3fc"), new Color(224, 242, 254, 0.22f), new Color(255, 255, 255, 0.85f)], "000g100fg10001g0f01g111e111ee11111e1e11e222cc33341334223aa313bb21");
                break;

            case "sand":
                TextureAtlasGenerator.PaintNoise(img, ox, oy, 173, new("#e6cf8b"), new("#d4ba70"), new("#f2dfa4"), new("#fbf0c7"), 0.24f, 0.48f, 0.90f);
                TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#c9ad63")], "02421082210d62104a210ac21");
                break;

            default:
                DrawDynamicMode(img, ox, oy, mode);
                break;
        }
    }

    private static void DrawDynamicMode(Image img, int ox, int oy, string mode)
    {
        if (mode.EndsWith("Ore"))
        {
            var c = TextureAtlasGenerator.Palettes[mode];
            (int px, int py)[] spots = [(3, 3), (10, 3), (6, 8), (2, 11), (11, 11)];
            foreach (var (px, py) in spots)
            {
                TextureAtlasGenerator.Fill(img, c[0], ox + px, oy + py, 3, 3);
                TextureAtlasGenerator.Fill(img, c[1], ox + px, oy + py, 2, 2);
                TextureAtlasGenerator.Fill(img, c[2], ox + px, oy + py, 1, 1);
            }
        }
        else if (mode.EndsWith("Pick") || mode.EndsWith("Axe"))
        {
            bool isAxe = mode.EndsWith("Axe");
            for (int i = 2; i < 11; i++)
            {
                TextureAtlasGenerator.Fill(img, new("#4a2c11"), ox + i, oy + TileSize - 1 - i, 2, 2);
                TextureAtlasGenerator.Fill(img, new("#c68b53"), ox + i, oy + TileSize - 1 - i, 1, 1);
            }
            string matKey = mode[..(mode.Length - (isAxe ? 3 : 4))];
            TextureAtlasGenerator.BlitRle(img, ox, oy, TextureAtlasGenerator.Palettes[matKey], isAxe ? TextureAtlasGenerator.AxeRle : TextureAtlasGenerator.PickRle);
        }
        else if (TextureAtlasGenerator.Palettes.TryGetValue(mode, out var pal))
        {
            TextureAtlasGenerator.BlitRle(img, ox, oy, pal, TextureAtlasGenerator.GemRle);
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
                Color c = y == 0 ? new("#6ab849") : (TextureAtlasGenerator.Hash2D(x, y, 93) < 0.35f ? new("#43852a") : new("#539e36"));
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
                float r = TextureAtlasGenerator.Hash2D(x, y, 117);
                Color c = (ridge < -0.55f || r < 0.12f) ? new("#5e3d23") : ((ridge > 0.62f || r > 0.87f) ? new("#875d39") : new("#754e2e"));
                img.SetPixel(ox + x, oy + y, c);
            }
    }

    private static void DrawLeaves(Image img, int ox, int oy)
    {
        for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float r = TextureAtlasGenerator.Hash2D(x, y, 149);
                Color c = r < 0.22f ? new(0, 0, 0, 0) : (r < 0.44f ? new("#295e24") : (r < 0.78f ? new("#438f39") : new("#68bd59")));
                img.SetPixel(ox + x, oy + y, c);
            }
    }

    private static void DrawCobbleAndFurnace(Image img, int ox, int oy, bool isFurnace)
    {
        (int sx, int sy, int sw, int sh)[] stones = [(1, 1, 6, 5), (8, 1, 7, 4), (1, 7, 5, 4), (7, 6, 8, 5), (2, 12, 7, 3), (10, 12, 5, 3)];
        foreach (var (sx, sy, sw, sh) in stones)
        {
            TextureAtlasGenerator.Fill(img, new("#525966"), ox + sx, oy + sy, sw, sh);
            TextureAtlasGenerator.Fill(img, new("#9aa3b2"), ox + sx, oy + sy, sw - 1, sh - 1);
            TextureAtlasGenerator.Fill(img, new("#cbd5e1"), ox + sx + 1, oy + sy + 1, sw - 3, 1);
        }
        if (isFurnace)
            TextureAtlasGenerator.BlitRle(img, ox, oy, [new("#1e293b"), new("#475569"), new("#f97316"), new("#fde047")], "033a414482039a624a8436b43");
    }

    private static void DrawSandstone(Image img, int ox, int oy)
    {
        TextureAtlasGenerator.Fill(img, new("#b89b58"), ox, oy, TileSize, TileSize);
        (int bx, int by, int bw, int bh)[] bricks = [(0, 0, 7, 3), (8, 0, 8, 3), (0, 4, 11, 3), (12, 4, 4, 3), (0, 8, 5, 3), (6, 8, 10, 3), (0, 12, 9, 3), (10, 12, 6, 3)];
        foreach (var (bx, by, bw, bh) in bricks)
        {
            TextureAtlasGenerator.Fill(img, new("#e3ca86"), ox + bx, oy + by, bw, bh);
            TextureAtlasGenerator.Fill(img, new("#f5e4b0"), ox + bx, oy + by, bw, 1);
            TextureAtlasGenerator.Fill(img, new("#cbb06c"), ox + bx, oy + by + bh - 1, bw, 1);
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    float r = TextureAtlasGenerator.Hash2D(bx + x, by + y, 191);
                    if (r < 0.18f) TextureAtlasGenerator.Fill(img, new("#c7ab66"), ox + bx + x, oy + by + y, 1, 1);
                    else if (r > 0.86f) TextureAtlasGenerator.Fill(img, new("#f7e8b9"), ox + bx + x, oy + by + y, 1, 1);
                }
        }
    }
}
