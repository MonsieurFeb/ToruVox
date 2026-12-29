using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ToruVox
{
    public partial class GameModals : Control
    {
        public bool IsOpen => _isOpen;
        public event Action<bool> OnModalClosed;
        public event Action<WorldLoadResult> OnWorldLoaded;

        public enum ModalMode
        {
            None,
            Inventory,
            Craft,
            Furnace,
            Save
        }

        private ModalMode _currentMode = ModalMode.None;
        private InventorySystem _inventory;
        private Dictionary<int, ImageTexture> _itemIcons;
        private VoxelWorldData _worldData;
        private Func<Vector3> _getPlayerPosition;
        private Func<float> _getYaw;
        private Func<float> _getPitch;
        private bool _isOpen = false;

        private PanelContainer _modalPanel;
        private Label _modalTitle;
        private VBoxContainer _modalBody;
        private Button _extraButton;
        private Button _closeButton;

        public void Initialize(InventorySystem inventory, Dictionary<int, ImageTexture> itemIcons, VoxelWorldData worldData,
            Func<Vector3> getPlayerPosition, Func<float> getYaw, Func<float> getPitch)
        {
            _inventory = inventory;
            _itemIcons = itemIcons;
            _worldData = worldData;
            _getPlayerPosition = getPlayerPosition;
            _getYaw = getYaw;
            _getPitch = getPitch;

            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Stop;

            var backdrop = new ColorRect
            {
                Color = new Color(0f, 0f, 0f, 0.75f),
                MouseFilter = MouseFilterEnum.Stop
            };
            backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(backdrop);

            var center = new CenterContainer
            {
                MouseFilter = MouseFilterEnum.Ignore
            };
            center.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(center);

            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.118f, 0.161f, 0.231f, 0.98f),
                BorderColor = new Color(1f, 1f, 1f, 0.35f),
                BorderWidthLeft = 2,
                BorderWidthRight = 2,
                BorderWidthTop = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                ContentMarginLeft = 16,
                ContentMarginRight = 16,
                ContentMarginTop = 14,
                ContentMarginBottom = 14
            };

            _modalPanel = new PanelContainer
            {
                CustomMinimumSize = new Vector2(520, 0)
            };
            _modalPanel.AddThemeStyleboxOverride("panel", cardStyle);
            center.AddChild(_modalPanel);

            var rootVBox = new VBoxContainer();
            rootVBox.AddThemeConstantOverride("separation", 10);
            _modalPanel.AddChild(rootVBox);

            var header = new HBoxContainer();
            rootVBox.AddChild(header);

            _modalTitle = new Label
            {
                Text = "Инвентарь",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            header.AddChild(_modalTitle);

            _extraButton = new Button
            {
                Text = "Очистить сетку",
                Visible = false
            };
            _extraButton.Pressed += ClearCraftGrid;
            header.AddChild(_extraButton);

            _modalBody = new VBoxContainer();
            _modalBody.AddThemeConstantOverride("separation", 8);
            rootVBox.AddChild(_modalBody);

            _closeButton = new Button
            {
                Text = "Закрыть (E / Esc)"
            };
            _closeButton.Pressed += () => Close(true);
            rootVBox.AddChild(_closeButton);

            Visible = false;
        }

        public void OpenModal(ModalMode mode, bool useWorkbench = false)
        {
            if (_currentMode != ModalMode.None)
                CloseInternal(false);

            _currentMode = mode;
            _isOpen = true;
            _extraButton.Visible = false;

            switch (mode)
            {
                case ModalMode.Inventory:
                case ModalMode.Craft:
                    _inventory.OpenCraftingGrid(useWorkbench ? 3 : 2);
                    _modalTitle.Text = useWorkbench ? "Верстак (3×3) и Инвентарь" : "Инвентарь и Крафт (2×2)";
                    _extraButton.Visible = true;
                    RenderCraftModal();
                    break;
                case ModalMode.Furnace:
                    _modalTitle.Text = "Печка (Переплавка)";
                    RenderFurnaceModal();
                    break;
                case ModalMode.Save:
                    _modalTitle.Text = "Сохранение и загрузка мира";
                    RenderSaveModal();
                    break;
            }

            Visible = true;
        }

        public void OpenCraft(bool useWorkbench)
        {
            OpenModal(ModalMode.Craft, useWorkbench);
        }

        public void OpenFurnace()
        {
            OpenModal(ModalMode.Furnace);
        }

        public void OpenSave()
        {
            OpenModal(ModalMode.Save);
        }

        public void Close(bool relockMouse = true)
        {
            if (_currentMode == ModalMode.None) return;
            CloseInternal(true, relockMouse);
        }

        private void CloseInternal(bool invokeEvent, bool relockMouse = true)
        {
            if (_currentMode == ModalMode.Craft || _currentMode == ModalMode.Inventory)
            {
                _inventory.ReturnCraftSlots();
            }
            else if (_currentMode == ModalMode.Furnace)
            {
                _inventory.ReturnFurnaceSlots();
            }

            _inventory.PickedSlot = null;
            _currentMode = ModalMode.None;
            _isOpen = false;
            Visible = false;

            if (invokeEvent)
                OnModalClosed?.Invoke(relockMouse);
        }

        private void ClearBody()
        {
            foreach (Node child in _modalBody.GetChildren())
            {
                child.QueueFree();
            }
        }

        private StyleBoxFlat CreateSlotStyle(bool isPicked, bool isTrash)
        {
            return new StyleBoxFlat
            {
                BgColor = isTrash
                    ? new Color(0.5f, 0.11f, 0.11f, 0.85f)
                    : (isPicked ? new Color(0.2f, 0.25f, 0.33f, 1f) : new Color(0.118f, 0.161f, 0.231f, 1f)),
                BorderColor = isPicked
                    ? new Color(0.22f, 0.74f, 0.97f, 1f)
                    : (isTrash ? new Color(0.94f, 0.27f, 0.27f, 1f) : new Color(0.35f, 0.42f, 0.52f, 0.9f)),
                BorderWidthLeft = isPicked ? 2 : 1,
                BorderWidthRight = isPicked ? 2 : 1,
                BorderWidthTop = isPicked ? 2 : 1,
                BorderWidthBottom = isPicked ? 2 : 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4
            };
        }

        private void BuildStorageSection(Action rerender)
        {
            var picked = _inventory.GetPickedStack();
            string statusText;
            if (picked != null && ItemRegistry.Items.TryGetValue(picked.Id, out var pDef))
            {
                string durInfo = ItemRegistry.IsToolItem(picked.Id) ? $" • Прочность: {picked.Durability}/{pDef.MaxDurability}" : "";
                statusText = $"Выбрано: {pDef.Name} ({picked.Count}{durInfo}) — нажмите на ячейку или корзину";
            }
            else
            {
                statusText = "Нажмите на предмет, затем на ячейку (красная корзина удаляет предмет)";
            }

            var hintLbl = new Label { Text = statusText };
            hintLbl.AddThemeFontSizeOverride("font_size", 12);
            _modalBody.AddChild(hintLbl);

            var invGrid = new GridContainer { Columns = 9 };
            invGrid.AddThemeConstantOverride("h_separation", 4);
            invGrid.AddThemeConstantOverride("v_separation", 4);

            for (int i = 0; i < InventorySystem.MainInventorySize; i++)
            {
                invGrid.AddChild(CreateStorageSlotControl(_inventory.InvSlots[i], InventorySystem.SlotArea.Inventory, i, rerender));
            }
            _modalBody.AddChild(invGrid);

            var hbTitle = new Label { Text = "Хотбар (1–7) и корзина удаления:" };
            hbTitle.AddThemeFontSizeOverride("font_size", 11);
            _modalBody.AddChild(hbTitle);

            var hbGrid = new GridContainer { Columns = 8 };
            hbGrid.AddThemeConstantOverride("h_separation", 4);
            hbGrid.AddThemeConstantOverride("v_separation", 4);

            for (int i = 0; i < InventorySystem.HotbarSize; i++)
            {
                hbGrid.AddChild(CreateStorageSlotControl(_inventory.HotbarSlots[i], InventorySystem.SlotArea.Hotbar, i, rerender));
            }
            hbGrid.AddChild(CreateStorageSlotControl(_inventory.TrashSlot, InventorySystem.SlotArea.Trash, 0, rerender));
            _modalBody.AddChild(hbGrid);
        }

        private Control CreateStorageSlotControl(InventorySystem.ItemStack stack, InventorySystem.SlotArea area, int index, Action rerender)
        {
            bool isTrash = area == InventorySystem.SlotArea.Trash;
            bool isPicked = _inventory.PickedSlot.HasValue &&
                            _inventory.PickedSlot.Value.Area == area &&
                            _inventory.PickedSlot.Value.Index == index;

            var slot = new Panel
            {
                CustomMinimumSize = new Vector2(44, 44),
                MouseFilter = MouseFilterEnum.Stop
            };
            slot.AddThemeStyleboxOverride("panel", CreateSlotStyle(isPicked, isTrash));

            if (stack != null && stack.Id > 0)
            {
                var icon = new TextureRect
                {
                    CustomMinimumSize = new Vector2(32, 32),
                    Position = new Vector2(6, 6),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                if (_itemIcons.TryGetValue(stack.Id, out var tex))
                    icon.Texture = tex;
                slot.AddChild(icon);

                if (!ItemRegistry.IsToolItem(stack.Id) || stack.Count > 1)
                {
                    var cntLbl = new Label
                    {
                        Text = stack.Count.ToString(),
                        Position = new Vector2(4, 24),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    cntLbl.AddThemeFontSizeOverride("font_size", 11);
                    slot.AddChild(cntLbl);
                }

                var durRatio = _inventory.GetStackDurabilityRatio(stack);
                if (durRatio.HasValue && durRatio.Value < 1f)
                {
                    var bg = new ColorRect
                    {
                        Color = new Color(0f, 0f, 0f, 0.8f),
                        Position = new Vector2(4, 38),
                        Size = new Vector2(36, 3),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    var fillColor = durRatio.Value > 0.5f
                        ? new Color(0.29f, 0.87f, 0.5f)
                        : (durRatio.Value > 0.25f ? new Color(0.98f, 0.8f, 0.08f) : new Color(0.94f, 0.27f, 0.27f));
                    var fill = new ColorRect
                    {
                        Color = fillColor,
                        Position = Vector2.Zero,
                        Size = new Vector2(36f * durRatio.Value, 3),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    bg.AddChild(fill);
                    slot.AddChild(bg);
                }
            }
            else if (isTrash)
            {
                var delLbl = new Label
                {
                    Text = "Удал.",
                    Position = new Vector2(6, 12),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                delLbl.AddThemeFontSizeOverride("font_size", 11);
                slot.AddChild(delLbl);
            }
            else if (area == InventorySystem.SlotArea.Hotbar)
            {
                var numLbl = new Label
                {
                    Text = (index + 1).ToString(),
                    Position = new Vector2(17, 12),
                    Modulate = new Color(1f, 1f, 1f, 0.35f),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                slot.AddChild(numLbl);
            }

            slot.GuiInput += (InputEvent ev) =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    _inventory.MoveOrSwapStorageSlot(area, index);
                    rerender();
                }
            };

            return slot;
        }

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

            var scroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(0, 120)
            };
            var recList = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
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

        private void RenderSaveModal()
        {
            ClearBody();

            var hint = new Label
            {
                Text = "Сжатый код мира MC3 (скопируйте или вставьте для загрузки):"
            };
            hint.AddThemeFontSizeOverride("font_size", 12);
            _modalBody.AddChild(hint);

            string code = WorldSerializer.ExportWorldCode(_worldData, _inventory, _getPlayerPosition(), _getYaw(), _getPitch());
            var textEdit = new TextEdit
            {
                Text = code,
                CustomMinimumSize = new Vector2(0, 110),
                WrapMode = TextEdit.LineWrappingMode.Boundary
            };
            _modalBody.AddChild(textEdit);

            var statusLabel = new Label { Text = "" };
            statusLabel.AddThemeFontSizeOverride("font_size", 12);

            var btnRow = new HBoxContainer();
            btnRow.AddThemeConstantOverride("separation", 8);

            var copyBtn = new Button
            {
                Text = "Скопировать",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            copyBtn.Pressed += () =>
            {
                DisplayServer.ClipboardSet(textEdit.Text);
                statusLabel.Modulate = new Color(0.29f, 0.87f, 0.5f);
                statusLabel.Text = "Код скопирован в буфер обмена!";
            };

            var loadBtn = new Button
            {
                Text = "Загрузить",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            loadBtn.Pressed += () =>
            {
                var res = WorldSerializer.ImportWorldCode(textEdit.Text, _worldData, _inventory);
                if (res.Success)
                {
                    statusLabel.Modulate = new Color(0.29f, 0.87f, 0.5f);
                    statusLabel.Text = "Мир успешно загружен!";
                    OnWorldLoaded?.Invoke(res);
                    Close(true);
                }
                else
                {
                    statusLabel.Modulate = new Color(0.94f, 0.27f, 0.27f);
                    statusLabel.Text = "Неверный формат кода MC3!";
                }
            };

            btnRow.AddChild(copyBtn);
            btnRow.AddChild(loadBtn);
            _modalBody.AddChild(btnRow);
            _modalBody.AddChild(statusLabel);
        }

        private void ClearCraftGrid()
        {
            _inventory.ReturnCraftSlots();
            RenderCraftModal();
        }
    }
}
