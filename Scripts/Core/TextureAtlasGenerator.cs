using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public sealed class AtlasBuildResult
    {
        public ImageTexture AtlasTexture { get; set; }
        public Dictionary<int, ImageTexture> ItemIcons { get; set; }
    }

    public static class TextureAtlasGenerator
    {
        public const int TileSize = 16;
        public const int Columns = 7;
        public const int Rows = 6;

        private static readonly Color[] EmptyColorArray = new Color[0];

        private static int ParseBase36(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'z') return c - 'a' + 10;
            if (c >= 'A' && c <= 'Z') return c - 'A' + 10;
            return 0;
        }

        public static AtlasBuildResult Generate()
        {
            var atlasImg = Image.CreateEmpty(TileSize * Columns, TileSize * Rows, false, Image.Format.Rgba8);
            var itemIcons = new Dictionary<int, ImageTexture>();
            
            // Helper functions
            Func<int, int, int, float> h2 = (int x, int y, int salt) =>
            {
                var n = Mathf.Sin(x * 12.9898f + y * 78.233f + salt * 43.13f) * 43758.5453f;
                return n - Mathf.Floor(n);
            };

            Action<Color, int, int, int, int> fill = (Color c, int x, int y, int w, int h) =>
            {
                for (int py = y; py < y + h; py++)
                {
                    for (int px = x; px < x + w; px++)
                    {
                        atlasImg.SetPixel(px, py, c);
                    }
                }
            };

            Action<int, int, Color[], string> blit = (int ox, int oy, Color[] pal, string rle) =>
            {
                for (int i = 0; i < rle.Length; i += 5)
                {
                    int palIdx = ParseBase36(rle[i]);
                    int x      = ParseBase36(rle[i + 1]);
                    int y      = ParseBase36(rle[i + 2]);
                    int w      = ParseBase36(rle[i + 3]);
                    int h      = ParseBase36(rle[i + 4]);
                    
                    fill(pal[palIdx], ox + x, oy + y, w, h);
                }
            };

            Action<int, int, int, Color, Color, Color, Color, float, float, float> paintNoise = (int ox, int oy, int salt, Color cBase, Color c1, Color c2, Color c3, float t1, float t2, float t3) =>
            {
                fill(cBase, ox, oy, TileSize, TileSize);
                for (int y = 0; y < TileSize; y++)
                {
                    for (int x = 0; x < TileSize; x++)
                    {
                        var r = h2(x, y, salt);
                        Color color;
                        if (r < t1)
                            color = c1;
                        else if (r < t2)
                            color = c2;
                        else if (r > t3)
                            color = c3;
                        else
                            color = cBase;
                        
                        atlasImg.SetPixel(ox + x, oy + y, color);
                    }
                }
            };

            var PALS = new Dictionary<string, Color[]>
            {
                ["goldBlock"] = new Color[] { new Color("#a16207"), new Color("#fef08a"), new Color("#facc15"), new Color("#eab308"), new Color("#fde047"), new Color("#fef9c3") },
                ["diamondBlock"] = new Color[] { new Color("#0e7490"), new Color("#cffafe"), new Color("#22d3ee"), new Color("#06b6d4"), new Color("#67e8f9"), new Color("#ecfeff") },
                ["coalBlock"] = new Color[] { new Color("#090d16"), new Color("#64748b"), new Color("#1e293b"), new Color("#0f172a"), new Color("#334155"), new Color("#94a3b8") },
                ["ironBlock"] = new Color[] { new Color("#475569"), new Color("#ffffff"), new Color("#e2e8f0"), new Color("#cbd5e1"), new Color("#f1f5f9"), new Color("#ffffff") },
                ["coalOre"] = new Color[] { new Color("#0f172a"), new Color("#334155"), new Color("#64748b") },
                ["ironOre"] = new Color[] { new Color("#5c3317"), new Color("#8c522b"), new Color("#b87646") },
                ["goldOre"] = new Color[] { new Color("#92400e"), new Color("#facc15"), new Color("#fef9c3") },
                ["diamondOre"] = new Color[] { new Color("#0e7490"), new Color("#22d3ee"), new Color("#cffafe") },
                ["wood"] = new Color[] { new Color("#4a2c11"), new Color("#9c6631"), new Color("#cf9655"), new Color("#f5cb86") },
                ["stone"] = new Color[] { new Color("#0f172a"), new Color("#334155"), new Color("#475569"), new Color("#64748b") },
                ["iron"] = new Color[] { new Color("#1e293b"), new Color("#64748b"), new Color("#cbd5e1"), new Color("#ffffff") },
                ["gold"] = new Color[] { new Color("#78350f"), new Color("#ca8a04"), new Color("#facc15"), new Color("#fef9c3") },
                ["diamond"] = new Color[] { new Color("#155e75"), new Color("#0891b2"), new Color("#22d3ee"), new Color("#ecfeff") }
            };

            var AXE_RLE = "06169042350994315323198332724725333382323a414";
            var PICK_RLE = "041840b448023430aa3413421153611b5161bb12242822c428233212ba21352613d5163a322";
            var GEM_RLE = "000gg100f11001f211ee322cc433aa54452546230aa33";

            Action<int, Color, Color, Color, string> drawTile = (int slot, Color baseColor, Color lightColor, Color shadowColor, string mode) =>
            {
                var ox = (slot % Columns) * TileSize;
                var oy = Mathf.FloorToInt(slot / (float)Columns) * TileSize;

                if (mode == "dirt" || mode == "grassSide")
                {
                    paintNoise(ox, oy, slot + 11, new Color("#8b5e3c"), new Color("#785032"), new Color("#9c6b45"), new Color("#ab7952"), 0.24f, 0.46f, 0.91f);
                    blit(ox, oy, new Color[] { new Color("#785032"), new Color("#6b4529"), new Color("#93969c"), new Color("#a17049") }, "02421293210d621158210b92112c2107e211de2132311292213d511357212b91132b2127d113dd21");
                }
                else if (baseColor != Color.Color8(0, 0, 0, 0))
                {
                    fill(baseColor, ox, oy, TileSize, TileSize);
                    fill(lightColor, ox, oy, TileSize, 1);
                    fill(lightColor, ox, oy, 1, TileSize);
                    fill(shadowColor, ox, oy + TileSize - 1, TileSize, 1);
                    fill(shadowColor, ox + TileSize - 1, oy, 1, TileSize);
                    blit(ox, oy, new Color[] { lightColor, shadowColor }, "0232219222057221c62203b221ab2207d22");
                }

                if (mode == "grassTop")
                {
                    paintNoise(ox, oy, 71, new Color("#539e36"), new Color("#43852a"), new Color("#64b344"), new Color("#78c756"), 0.26f, 0.50f, 0.88f);
                    blit(ox, oy, new Color[] { new Color("#7dcc5a"), new Color("#3b7524") }, "02112172120d112145120a41211912068121c91203d1219c120ee12");
                }
                else if (mode == "grassSide")
                {
                    var grassSidePattern = "3432453435424343";
                    for (int x = 0; x < grassSidePattern.Length; x++)
                    {
                        int height = int.Parse(grassSidePattern.Substring(x, 1));
                        for (int y = 0; y < height; y++)
                        {
                            Color color;
                            if (y == 0)
                                color = new Color("#6ab849");
                            else
                            {
                                var r = h2(x, y, 93);
                                if (r < 0.35f)
                                    color = new Color("#43852a");
                                else
                                    color = new Color("#539e36");
                            }
                            atlasImg.SetPixel(ox + x, oy + y, color);
                        }
                        // Set alpha to 0.45 for the shadow pixel
                        var existingPixel = atlasImg.GetPixel(ox + x, oy + height);
                        var shadowColorValue = new Color("#4d321d");
                        shadowColorValue.A = 0.45f;
                        atlasImg.SetPixel(ox + x, oy + height, existingPixel.Blend(shadowColorValue));

                    }
                }
                else if (mode == "logSide")
                {
                    for (int y = 0; y < TileSize; y++)
                    {
                        for (int x = 0; x < TileSize; x++)
                        {
                            var ridge = Mathf.Sin(x * 1.9f + Mathf.Sin(y * 0.45f) * 0.65f);
                            var r = h2(x, y, 117);
                            Color color;
                            if (ridge < -0.55f || r < 0.12f)
                                color = new Color("#5e3d23");
                            else if (ridge > 0.62f || r > 0.87f)
                                color = new Color("#875d39");
                            else
                                color = new Color("#754e2e");
                            atlasImg.SetPixel(ox + x, oy + y, color);
                        }
                    }
                }
                else if (mode == "leaves")
                {
                    for (int y = 0; y < TileSize; y++)
                    {
                        for (int x = 0; x < TileSize; x++)
                        {
                            var r = h2(x, y, 149);
                            Color color;
                            if (r >= 0.22f)
                            {
                                if (r < 0.44f)
                                    color = new Color("#295e24");
                                else if (r < 0.78f)
                                    color = new Color("#438f39");
                                else
                                    color = new Color("#68bd59");
                            }
                            else
                            {
                                // Set transparent pixel for leaves
                                color = new Color(0, 0, 0, 0);
                            }
                            atlasImg.SetPixel(ox + x, oy + y, color);
                        }
                    }
                }
                else if (mode == "logTop")
                {
                    blit(ox, oy, new Color[] { new Color("#633f22"), new Color("#cca06e"), new Color("#b0804e"), new Color("#d6ad7c"), new Color("#9c6d3e") }, "000gg122cc244883556647722");
                }
                else if (mode == "planks")
                {
                    blit(ox, oy, new Color[] { new Color("#f5cb86"), new Color("#8a5828") }, "010e1103g1014e1107g1018e110bg101ce110fg1170141c414148141ac14");
                }
                else if (mode == "wbTop")
                {
                    blit(ox, oy, new Color[] { new Color("#633c1b"), new Color("#f2c17d"), new Color("#75461f") }, "000gg122cc2521c225c12a21c22ac1");
                }
                else if (mode == "wbSide")
                {
                    blit(ox, oy, new Color[] { new Color("#633c1b"), new Color("#f2c17d"), new Color("#38bdf8"), new Color("#7c4d25"), new Color("#e2e8f0") }, "000g3103g123653359254a637");
                }
                else if (mode == "cobble" || mode == "furnaceFront")
                {
                    var cobblePatterns = new (int sx, int sy, int sw, int sh)[] { (1, 1, 6, 5), (8, 1, 7, 4), (1, 7, 5, 4), (7, 6, 8, 5), (2, 12, 7, 3), (10, 12, 5, 3) };
                    foreach (var (sx, sy, sw, sh) in cobblePatterns)
                    {
                        fill(new Color("#525966"), ox + sx, oy + sy, sw, sh);
                        fill(new Color("#9aa3b2"), ox + sx, oy + sy, sw - 1, sh - 1);
                        fill(new Color("#cbd5e1"), ox + sx + 1, oy + sy + 1, sw - 3, 1);
                    }
                    if (mode == "furnaceFront")
                    {
                        blit(ox, oy, new Color[] { new Color("#1e293b"), new Color("#475569"), new Color("#f97316"), new Color("#fde047") }, "033a414482039a624a8436b43");
                    }
                }
                else if (mode.EndsWith("Ore"))
                {
                    var c = PALS[mode];
                    var orePatterns = new (int px, int py)[] { (3, 3), (10, 3), (6, 8), (2, 11), (11, 11) };
                    foreach (var (px, py) in orePatterns)
                    {
                        fill(c[0], ox + px, oy + py, 3, 3);
                        fill(c[1], ox + px, oy + py, 2, 2);
                        fill(c[2], ox + px, oy + py, 1, 1);
                    }
                }
                else if (mode == "stick")
                {
                    for (int i = 3; i < 13; i++)
                    {
                        fill(new Color("#5c3a1d"), ox + i, oy + TileSize - 1 - i, 3, 3);
                        fill(new Color("#c68b53"), ox + i, oy + TileSize - 1 - i, 2, 2);
                    }
                }
                else if (mode.EndsWith("Pick") || mode.EndsWith("Axe"))
                {
                    var isAxe = mode.EndsWith("Axe");
                    for (int i = 2; i < 11; i++)
                    {
                        fill(new Color("#4a2c11"), ox + i, oy + TileSize - 1 - i, 2, 2);
                        fill(new Color("#c68b53"), ox + i, oy + TileSize - 1 - i, 1, 1);
                    }
                    if (isAxe)
                        blit(ox, oy, PALS[mode.Substring(0, mode.Length - 3)], AXE_RLE);
                    else
                        blit(ox, oy, PALS[mode.Substring(0, mode.Length - 4)], PICK_RLE);
                }
                else if (mode == "coalItem")
                {
                    blit(ox, oy, new Color[] { new Color("#0f172a"), new Color("#334155"), new Color("#94a3b8") }, "033aa1448825522");
                }
                else if (mode == "diamondItem")
                {
                    blit(ox, oy, new Color[] { new Color("#155e75"), new Color("#06b6d4"), new Color("#67e8f9"), new Color("#ecfeff") }, "0526c034a8026c41536a135a62545635423");
                }
                else if (mode == "ironIngot" || mode == "goldIngot")
                {
                    var ingotColors = mode == "ironIngot" ? 
                        new Color[] { new Color("#475569"), new Color("#e2e8f0"), new Color("#ffffff") } : 
                        new Color[] { new Color("#78350f"), new Color("#facc15"), new Color("#fef9c3") };
                    blit(ox, oy, ingotColors, "025c7136a524682");
                }
                else if (PALS.ContainsKey(mode))
                {
                    blit(ox, oy, PALS[mode], GEM_RLE);
                }
                else if (mode == "sandstone")
                {
                    fill(new Color("#b89b58"), ox, oy, TileSize, TileSize);
                    var sandstonePatterns = new (int bx, int by, int bw, int bh)[] 
                    { 
                        (0, 0, 7, 3), (8, 0, 8, 3), (0, 4, 11, 3), (12, 4, 4, 3), 
                        (0, 8, 5, 3), (6, 8, 10, 3), (0, 12, 9, 3), (10, 12, 6, 3) 
                    };
                    foreach (var (bx, by, bw, bh) in sandstonePatterns)
                    {
                        fill(new Color("#e3ca86"), ox + bx, oy + by, bw, bh);
                        fill(new Color("#f5e4b0"), ox + bx, oy + by, bw, 1);
                        fill(new Color("#cbb06c"), ox + bx, oy + by + bh - 1, bw, 1);
                        for (int y = 0; y < bh; y++)
                        {
                            for (int x = 0; x < bw; x++)
                            {
                                var r = h2(bx + x, by + y, 191);
                                if (r < 0.18f)
                                    fill(new Color("#c7ab66"), ox + bx + x, oy + by + y, 1, 1);
                                else if (r > 0.86f)
                                    fill(new Color("#f7e8b9"), ox + bx + x, oy + by + y, 1, 1);
                            }
                        }
                    }
                }
                else if (mode == "glass")
                {
                    for (int y = 0; y < TileSize; y++)
                    {
                        for (int x = 0; x < TileSize; x++)
                        {
                            // Set transparent pixel for glass
                            atlasImg.SetPixel(ox + x, oy + y, new Color(0, 0, 0, 0));
                        }
                    }
                    blit(ox, oy, new Color[] { new Color("#e0f2fe"), new Color("#7dd3fc"), new Color(224,242,254,0.22f), new Color(255,255,255,0.85f) }, "000g100fg10001g0f01g111e111ee11111e1e11e222cc33341334223aa313bb21");
                }
                else if (mode == "sand")
                {
                    paintNoise(ox, oy, 173, new Color("#e6cf8b"), new Color("#d4ba70"), new Color("#f2dfa4"), new Color("#fbf0c7"), 0.24f, 0.48f, 0.90f);
                    blit(ox, oy, new Color[] { new Color("#c9ad63") }, "02421082210d62104a210ac21");
                }
            };

            var STONE = new Color[] { new Color("#949ca8"), new Color("#b4bcc8"), new Color("#6e7682") };
            var COBBLE = new Color[] { new Color("#858d99"), new Color("#a6aeb8"), new Color("#5c6370") };
            var WOOD = new Color[] { new Color("#dfa45d"), new Color("#f5cb86"), new Color("#a87234") };

            // Draw all tiles
            drawTile(0, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "grassTop");
            drawTile(1, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "grassSide");
            drawTile(2, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "dirt");
            drawTile(3, STONE[0], STONE[1], STONE[2], "normal");
            drawTile(4, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "logSide");
            drawTile(5, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "logTop");
            drawTile(6, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "leaves");
            drawTile(7, WOOD[0], WOOD[1], WOOD[2], "planks");
            drawTile(8, WOOD[0], WOOD[1], WOOD[2], "wbTop");
            drawTile(9, new Color("#b57c43"), new Color("#d4985a"), new Color("#7c4f24"), "wbSide");
            drawTile(10, COBBLE[0], COBBLE[1], COBBLE[2], "cobble");
            drawTile(11, COBBLE[0], COBBLE[1], COBBLE[2], "furnaceFront");
            drawTile(12, COBBLE[0], COBBLE[1], COBBLE[2], "cobble");
            drawTile(13, STONE[0], STONE[1], STONE[2], "coalOre");
            drawTile(14, STONE[0], STONE[1], STONE[2], "ironOre");
            drawTile(15, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "stick");
            drawTile(16, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "woodPick");
            drawTile(17, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "stonePick");
            drawTile(18, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "ironPick");
            drawTile(19, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "coalItem");
            drawTile(20, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "ironIngot");
            drawTile(21, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "glass");
            drawTile(22, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "sand");
            drawTile(23, STONE[0], STONE[1], STONE[2], "goldOre");
            drawTile(24, STONE[0], STONE[1], STONE[2], "diamondOre");
            drawTile(25, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "diamondItem");
            drawTile(26, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "goldIngot");
            drawTile(27, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "goldPick");
            drawTile(28, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "diamondPick");
            drawTile(29, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "goldBlock");
            drawTile(30, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "diamondBlock");
            drawTile(31, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "coalBlock");
            drawTile(32, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "ironBlock");
            drawTile(33, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "sandstone");
            drawTile(34, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "woodAxe");
            drawTile(35, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "stoneAxe");
            drawTile(36, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "ironAxe");
            drawTile(37, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "goldAxe");
            drawTile(38, Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), Color.Color8(0, 0, 0, 0), "diamondAxe");

            // Create item icons
            foreach (var item in ItemRegistry.Items)
            {
                var iconImg = Image.CreateEmpty(TileSize, TileSize, false, Image.Format.Rgba8);
                var srcX = (item.Value.TileIndex % Columns) * TileSize;
                var srcY = Mathf.FloorToInt(item.Value.TileIndex / (float)Columns) * TileSize;
                iconImg.BlitRect(atlasImg, new Rect2I(srcX, srcY, TileSize, TileSize), Vector2I.Zero);
                itemIcons[item.Key] = ImageTexture.CreateFromImage(iconImg);
            }

            return new AtlasBuildResult
            {
                AtlasTexture = ImageTexture.CreateFromImage(atlasImg),
                ItemIcons = itemIcons
            };
        }
    }
}