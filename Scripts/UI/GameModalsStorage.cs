using System;
using Godot;

namespace ToruVox
{
    public partial class GameModals
    {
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
    }
}
