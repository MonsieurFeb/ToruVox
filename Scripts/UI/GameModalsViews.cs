using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ToruVox
{
    public partial class GameModals
    {
        private void RenderCraftModal()
        {
            ClearBody();

            int gridSize = _inventory.CraftGridSize;
            var topRow = new HBoxContainer();
            topRow.AddThemeConstantOverride("separation", 14);
            _modalBody.AddChild(topRow);

            var craftGrid = new GridContainer { Columns = gridSize };
            craftGrid.AddThemeConstantOverride("h_separation", 4);
            craftGrid.AddThemeConstantOverride("v_separation", 4);

            for (int i = 0; i < _inventory.CraftSlots.Length; i++)
            {
                int slotIdx = i;
                int itemId = _inventory.CraftSlots[i];
                var cell = new Panel
                {
                    CustomMinimumSize = new Vector2(44, 44),
                    MouseFilter = MouseFilterEnum.Stop
                };
                cell.AddThemeStyleboxOverride("panel", CreateSlotStyle(false, false));

                if (itemId > 0 && _itemIcons.TryGetValue(itemId, out var tex))
                {
                    var icon = new TextureRect
                    {
                        Texture = tex,
                        CustomMinimumSize = new Vector2(32, 32),
                        Position = new Vector2(6, 6),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    cell.AddChild(icon);
                }

                cell.GuiInput += (InputEvent ev) =>
                {
                    if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                    {
                        _inventory.InteractCraftSlot(slotIdx);
                        RenderCraftModal();
                    }
                };
                craftGrid.AddChild(cell);
            }
            topRow.AddChild(craftGrid);

            topRow.AddChild(new Label { Text = "➔" });

            bool hasMatch = _inventory.TryMatchRecipe(out var matched);
            var resBox = new VBoxContainer();
            var resSlot = new Panel
            {
                CustomMinimumSize = new Vector2(48, 48),
                MouseFilter = MouseFilterEnum.Stop
            };
            resSlot.AddThemeStyleboxOverride("panel", CreateSlotStyle(hasMatch, false));

            if (hasMatch && _itemIcons.TryGetValue(matched.OutId, out var resTex))
            {
                var rIcon = new TextureRect
                {
                    Texture = resTex,
                    CustomMinimumSize = new Vector2(34, 34),
                    Position = new Vector2(7, 7),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                resSlot.AddChild(rIcon);

                if (matched.OutCount > 1)
                {
                    var rCnt = new Label
                    {
                        Text = $"×{matched.OutCount}",
                        Position = new Vector2(22, 28),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    rCnt.AddThemeFontSizeOverride("font_size", 11);
                    resSlot.AddChild(rCnt);
                }
            }

            resSlot.GuiInput += (InputEvent ev) =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    if (_inventory.CraftTakeResult())
                        RenderCraftModal();
                }
            };

            resBox.AddChild(resSlot);
            var resName = new Label { Text = hasMatch ? matched.Name : "Пусто" };
            resName.AddThemeFontSizeOverride("font_size", 11);
            resBox.AddChild(resName);
            topRow.AddChild(resBox);

            BuildStorageSection(RenderCraftModal);

            var recTitle = new Label { Text = "Рецепты (нажмите для автосборки):" };
            recTitle.AddThemeFontSizeOverride("font_size", 12);
            _modalBody.AddChild(recTitle);

            var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 120) };
            var recList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            scroll.AddChild(recList);

            foreach (var recipe in ItemRegistry.Recipes.Where(r => r.GridSize <= gridSize))
            {
                var need = new Dictionary<int, int>();
                foreach (int id in recipe.Pattern)
                {
                    if (id > 0)
                    {
                        need.TryGetValue(id, out int c);
                        need[id] = c + 1;
                    }
                }
                bool canMake = need.All(kvp => _inventory.GetItemCount(kvp.Key) >= kvp.Value);

                var btn = new Button
                {
                    Text = $"{recipe.Hint}  [{(canMake ? "Собрать" : "Мало")}]",
                    Alignment = HorizontalAlignment.Left
                };
                if (!canMake)
                    btn.Modulate = new Color(0.65f, 0.65f, 0.65f);

                var capRecipe = recipe;
                btn.Pressed += () =>
                {
                    _inventory.AutoFillRecipe(capRecipe);
                    RenderCraftModal();
                };
                recList.AddChild(btn);
            }

            _modalBody.AddChild(scroll);
        }

        private void RenderFurnaceModal()
        {
            ClearBody();

            var topRow = new HBoxContainer();
            topRow.AddThemeConstantOverride("separation", 14);
            _modalBody.AddChild(topRow);

            var leftCol = new VBoxContainer();
            leftCol.AddChild(CreateFurnaceCell(_inventory.FurnaceInputId, _inventory.FurnaceInputCount, "Сырьё", true));
            leftCol.AddChild(new Label { Text = "   🔥" });
            leftCol.AddChild(CreateFurnaceCell(_inventory.FurnaceFuelId, _inventory.FurnaceFuelCount, "Топл.", false));
            topRow.AddChild(leftCol);

            topRow.AddChild(new Label { Text = "➔" });

            bool canSmelt = _inventory.CanFurnaceSmelt();
            string outName = canSmelt && ItemRegistry.Items.TryGetValue(ItemRegistry.Items[_inventory.FurnaceInputId].SmeltOutputId, out var outDef)
                ? outDef.Name
                : "";

            var smeltBtn = new Button
            {
                Text = canSmelt ? $"Переплавить 1 шт. в {outName}" : "Положите сырьё и топливо",
                Disabled = !canSmelt
            };
            smeltBtn.Pressed += () =>
            {
                if (_inventory.SmeltOneItem())
                    RenderFurnaceModal();
            };
            topRow.AddChild(smeltBtn);

            BuildStorageSection(RenderFurnaceModal);

            var info = new Label
            {
                Text = "Плавка: Железо/Золото ➔ Слитки | Песок ➔ Стекло | Булыжник ➔ Камень | Бревно ➔ Уголь"
            };
            info.AddThemeFontSizeOverride("font_size", 11);
            _modalBody.AddChild(info);
        }

        private Control CreateFurnaceCell(int itemId, int count, string emptyLabel, bool isInputSlot)
        {
            var cell = new Panel
            {
                CustomMinimumSize = new Vector2(48, 48),
                MouseFilter = MouseFilterEnum.Stop
            };
            cell.AddThemeStyleboxOverride("panel", CreateSlotStyle(false, false));

            if (itemId > 0 && count > 0 && _itemIcons.TryGetValue(itemId, out var tex))
            {
                var icon = new TextureRect
                {
                    Texture = tex,
                    CustomMinimumSize = new Vector2(32, 32),
                    Position = new Vector2(8, 8),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                cell.AddChild(icon);

                var cntLbl = new Label
                {
                    Text = count.ToString(),
                    Position = new Vector2(6, 28),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                cntLbl.AddThemeFontSizeOverride("font_size", 11);
                cell.AddChild(cntLbl);
            }
            else
            {
                var lbl = new Label
                {
                    Text = emptyLabel,
                    Position = new Vector2(6, 14),
                    Modulate = new Color(1f, 1f, 1f, 0.5f),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                lbl.AddThemeFontSizeOverride("font_size", 11);
                cell.AddChild(lbl);
            }

            cell.GuiInput += (InputEvent ev) =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    _inventory.InteractFurnaceSlot(isInputSlot);
                    RenderFurnaceModal();
                }
            };

            return cell;
        }
    }
}
