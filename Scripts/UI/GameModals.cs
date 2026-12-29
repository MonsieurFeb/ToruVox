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

        // UI Elements
        private Panel _modalPanel;
        private Label _modalTitle;
        private VBoxContainer _modalBody;
        private Button _extraButton;
        private Button _closeButton;

        // Craft and furnace data
        private int _craftGridSize = 2;
        private InventorySystem.CraftSlot[] _craftSlots;

        public GameModals()
        {
            _craftSlots = new InventorySystem.CraftSlot[4];
        }

        public void Initialize(InventorySystem inventory, Dictionary<int, ImageTexture> itemIcons, VoxelWorldData worldData,
            Func<Vector3> getPlayerPosition, Func<float> getYaw, Func<float> getPitch)
        {
            _inventory = inventory;
            _itemIcons = itemIcons;
            _worldData = worldData;
            _getPlayerPosition = getPlayerPosition;
            _getYaw = getYaw;
            _getPitch = getPitch;

            // Set up the modal panel
            Size = new Vector2(800, 600);
            AnchorLeft = 0.5f;
            AnchorTop = 0.5f;
            AnchorRight = 0.5f;
            AnchorBottom = 0.5f;
            Position = new Vector2(-400, -300);

            _modalPanel = new Panel
            {
                Size = new Vector2(800, 600),
                AnchorLeft = 0,
                AnchorTop = 0,
                AnchorRight = 1,
                AnchorBottom = 1
            };
            AddChild(_modalPanel);

            // Title
            _modalTitle = new Label
            {
                Text = "Модальное окно",
                Position = new Vector2(20, 20),
                Size = new Vector2(760, 30)
            };
            _modalPanel.AddChild(_modalTitle);

            // Close button
            _closeButton = new Button
            {
                Text = "Закрыть",
                Position = new Vector2(700, 20),
                Size = new Vector2(80, 30)
            };
            _closeButton.Pressed += () => CloseModal();
            _modalPanel.AddChild(_closeButton);

            // Body container
            _modalBody = new VBoxContainer
            {
                Position = new Vector2(20, 70),
                Size = new Vector2(760, 510)
            };
            _modalPanel.AddChild(_modalBody);

            // Extra button (for clearing craft grid)
            _extraButton = new Button
            {
                Text = "Очистить сетку",
                Visible = false,
                Position = new Vector2(20, 590),
                Size = new Vector2(120, 30)
            };
            _extraButton.Pressed += () => ClearCraftGrid();
            _modalPanel.AddChild(_extraButton);

            // Hide by default
            Visible = false;
        }

        public void OpenModal(ModalMode mode, bool useWorkbench = false)
        {
            if (_currentMode != ModalMode.None)
                CloseModal();

            _currentMode = mode;
            _isOpen = true;

            switch (mode)
            {
                case ModalMode.Inventory:
                    _modalTitle.Text = "Инвентарь";
                    RenderInventory();
                    break;
                case ModalMode.Craft:
                    _craftGridSize = useWorkbench ? 3 : 2;
                    _modalTitle.Text = useWorkbench ? "Верстак (3×3)" : "Крафт";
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

        public void CloseModal()
        {
            if (_currentMode == ModalMode.Craft)
            {
                _inventory.ReturnCraftSlots();
            }
            else if (_currentMode == ModalMode.Furnace)
            {
                _inventory.ReturnFurnaceSlots();
            }

            _currentMode = ModalMode.None;
            Visible = false;
            _isOpen = false;
            OnModalClosed?.Invoke(true);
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
            if (_currentMode != ModalMode.None)
            {
                CloseModal();
                OnModalClosed?.Invoke(relockMouse);
            }
        }

        private void RenderInventory()
        {
            // Clear existing children
            foreach (Node child in _modalBody.GetChildren())
            {
                child.QueueFree();
            }

            // Inventory grid
            var inventoryGrid = new GridContainer
            {
                Columns = 9
            };

            for (int i = 0; i < InventorySystem.MainInventorySize; i++)
            {
                var slot = _inventory.InvSlots[i];
                var slotControl = CreateSlotControl(slot, InventorySystem.SlotArea.Inventory, i);
                inventoryGrid.AddChild(slotControl);
            }

            // Hotbar grid
            var hotbarGrid = new GridContainer
            {
                Columns = 8
            };

            for (int i = 0; i < InventorySystem.HotbarSize; i++)
            {
                var slot = _inventory.HotbarSlots[i];
                var slotControl = CreateSlotControl(slot, InventorySystem.SlotArea.Hotbar, i);
                hotbarGrid.AddChild(slotControl);
            }

            // Trash slot
            var trashSlot = CreateSlotControl(_inventory.TrashSlot, InventorySystem.SlotArea.Trash, 0);
            hotbarGrid.AddChild(trashSlot);

            _modalBody.AddChild(inventoryGrid);
            _modalBody.AddChild(hotbarGrid);
        }

        private Control CreateSlotControl(InventorySystem.ItemStack stack, InventorySystem.SlotArea area, int index)
        {
            var slot = new Panel
            {
                Size = new Vector2(40, 40)
            };

            if (stack != null && stack.Id > 0)
            {
                var icon = new TextureRect
                {
                    Size = new Vector2(36, 36),
                    Position = new Vector2(2, 2)
                };

                if (_itemIcons.TryGetValue(stack.Id, out var texture))
                {
                    icon.Texture = texture;
                }

                slot.AddChild(icon);

                // Count label
                var countLabel = new Label
                {
                    Text = stack.Count.ToString(),
                    Position = new Vector2(2, 2)
                };
                slot.AddChild(countLabel);

                // Durability bar if needed
                if (ItemRegistry.IsToolItem(stack.Id))
                {
                    var durabilityRatio = _inventory.GetStackDurabilityRatio(stack);
                    if (durabilityRatio.HasValue && durabilityRatio.Value < 1)
                    {
                        var durBar = new Control
                        {
                            Size = new Vector2(36, 4),
                            Position = new Vector2(2, 34)
                        };

                        var durFill = new Control
                        {
                            Size = new Vector2(36 * durabilityRatio.Value, 4),
                            Position = new Vector2(0, 0)
                        };

                        durBar.AddChild(durFill);
                        slot.AddChild(durBar);
                    }
                }
            }

            // Add click handler
            slot.MouseFilter = MouseFilterEnum.Stop;
            slot.GuiInput += (InputEvent @event) =>
            {
                if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
                {
                    _inventory.MoveOrSwapStorageSlot(area, index);
                    switch (_currentMode)
                    {
                        case ModalMode.Inventory:
                            RenderInventory();
                            break;
                        case ModalMode.Craft:
                            RenderCraftModal();
                            break;
                        case ModalMode.Furnace:
                            RenderFurnaceModal();
                            break;
                    }
                }
            };

            return slot;
        }

        private void RenderCraftModal()
        {
            // Clear existing children
            foreach (Node child in _modalBody.GetChildren())
            {
                child.QueueFree();
            }

            // Craft grid
            var craftGrid = new GridContainer
            {
                Columns = _craftGridSize
            };

            for (int i = 0; i < _craftSlots.Length; i++)
            {
                var slot = _craftSlots[i];
                var slotControl = CreateCraftSlotControl(slot, i);
                craftGrid.AddChild(slotControl);
            }

            // Result slot
            var resultSlot = new Panel
            {
                Size = new Vector2(40, 40)
            };

            var resultIcon = new TextureRect
            {
                Size = new Vector2(36, 36),
                Position = new Vector2(2, 2)
            };

            // Check if recipe can be crafted
            bool canCraft = _inventory.CanCraftRecipe();
            if (canCraft)
            {
                var matchedRecipe = ItemRegistry.Recipes.FirstOrDefault(recipe =>
                {
                    if (recipe.GridSize > _craftGridSize) return false;

                    var patternMatch = true;
                    for (int i = 0; i < recipe.Pattern.Length; i++)
                    {
                        int slotId = _craftSlots[i]?.Id ?? 0;
                        if (recipe.Pattern[i] != slotId)
                        {
                            patternMatch = false;
                            break;
                        }
                    }

                    return patternMatch;
                });

                if (matchedRecipe != null && _itemIcons.TryGetValue(matchedRecipe.OutId, out var texture))
                {
                    resultIcon.Texture = texture;
                }
            }

            resultSlot.AddChild(resultIcon);

            // Craft grid container
            var craftContainer = new HBoxContainer
            {
                Size = new Vector2(100, 50)
            };

            craftContainer.AddChild(craftGrid);
            craftContainer.AddChild(new Label { Text = "➔", Size = new Vector2(20, 20) });
            craftContainer.AddChild(resultSlot);

            _modalBody.AddChild(craftContainer);

            // Inventory
            RenderInventory();

            // Recipes list
            var recipesContainer = new VBoxContainer();
            var availableRecipes = ItemRegistry.Recipes.Where(r => r.GridSize <= _craftGridSize).ToList();

            foreach (var recipe in availableRecipes)
            {
                var recipeItem = new Button
                {
                    Text = recipe.Hint,
                    Size = new Vector2(100, 30)
                };

                // Check if we have enough ingredients
                bool hasIngredients = true;
                for (int i = 0; i < recipe.Pattern.Length; i++)
                {
                    int id = recipe.Pattern[i];
                    if (id > 0 && _inventory.GetItemCount(id) < 1)
                    {
                        hasIngredients = false;
                        break;
                    }
                }

                if (!hasIngredients)
                {
                    recipeItem.Modulate = new Color(0.5f, 0.5f, 0.5f);
                }

                var recipeToUse = recipe; // Capture for closure
                recipeItem.Pressed += () =>
                {
                    if (hasIngredients)
                    {
                        AutoFillRecipe(recipeToUse);
                        RenderCraftModal();
                    }
                };

                recipesContainer.AddChild(recipeItem);
            }

            _modalBody.AddChild(recipesContainer);
        }

        private Control CreateCraftSlotControl(InventorySystem.CraftSlot slot, int index)
        {
            var craftSlot = new Panel
            {
                Size = new Vector2(40, 40)
            };

            if (slot != null && slot.Id > 0)
            {
                var icon = new TextureRect
                {
                    Size = new Vector2(36, 36),
                    Position = new Vector2(2, 2)
                };

                if (_itemIcons.TryGetValue(slot.Id, out var texture))
                {
                    icon.Texture = texture;
                }

                craftSlot.AddChild(icon);
            }

            // Add click handler
            craftSlot.MouseFilter = MouseFilterEnum.Stop;
            craftSlot.GuiInput += (InputEvent @event) =>
            {
                if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
                {
                    _inventory.InteractCraftSlot(index, slot?.Id ?? 0, slot?.Count ?? 0);
                    RenderCraftModal();
                }
            };

            return craftSlot;
        }

        private void RenderFurnaceModal()
        {
            // Clear existing children
            foreach (Node child in _modalBody.GetChildren())
            {
                child.QueueFree();
            }

            // Furnace input and fuel slots
            var furnaceContainer = new HBoxContainer
            {
                Size = new Vector2(100, 50)
            };

            // Input slot
            var inputSlot = new Panel
            {
                Size = new Vector2(40, 40)
            };

            var inputIcon = new TextureRect
            {
                Size = new Vector2(36, 36),
                Position = new Vector2(2, 2)
            };

            if (_inventory.GetFurnaceSlots().InputId > 0 && _itemIcons.TryGetValue(_inventory.GetFurnaceSlots().InputId, out var inputTexture))
            {
                inputIcon.Texture = inputTexture;
            }

            inputSlot.AddChild(inputIcon);

            // Fuel slot
            var fuelSlot = new Panel
            {
                Size = new Vector2(40, 40)
            };

            var fuelIcon = new TextureRect
            {
                Size = new Vector2(36, 36),
                Position = new Vector2(2, 2)
            };

            if (_inventory.GetFurnaceSlots().FuelId > 0 && _itemIcons.TryGetValue(_inventory.GetFurnaceSlots().FuelId, out var fuelTexture))
            {
                fuelIcon.Texture = fuelTexture;
            }

            fuelSlot.AddChild(fuelIcon);

            // Smelt button
            var smeltButton = new Button
            {
                Text = "Переплавить",
                Size = new Vector2(100, 30)
            };

            bool canSmelt = _inventory.CanFurnaceSmelt();
            if (!canSmelt)
            {
                smeltButton.Modulate = new Color(0.5f, 0.5f, 0.5f);
            }

            smeltButton.Pressed += () =>
            {
                if (canSmelt)
                {
                    _inventory.SmeltOneItem();
                    RenderFurnaceModal();
                }
            };

            furnaceContainer.AddChild(inputSlot);
            furnaceContainer.AddChild(new Label { Text = "🔥", Size = new Vector2(20, 20) });
            furnaceContainer.AddChild(fuelSlot);
            furnaceContainer.AddChild(smeltButton);

            _modalBody.AddChild(furnaceContainer);

            // Inventory
            RenderInventory();

            // Furnace info
            var infoLabel = new Label
            {
                Text = "Рецепты плавки: Железо/Золото ➔ Слитки | Песок ➔ Стекло | Булыжник ➔ Камень | Бревно ➔ Уголь"
            };

            _modalBody.AddChild(infoLabel);
        }

        private void RenderSaveModal()
        {
            // Clear existing children
            foreach (Node child in _modalBody.GetChildren())
            {
                child.QueueFree();
            }

            var code = WorldSerializer.ExportWorldCode(_worldData, _inventory, _getPlayerPosition(), _getYaw(), _getPitch());

            var textArea = new TextEdit
            {
                Text = code,
                Size = new Vector2(760, 150)
            };

            var copyButton = new Button
            {
                Text = "Скопировать",
                Size = new Vector2(100, 30)
            };

            copyButton.Pressed += () =>
            {
                DisplayServer.ClipboardSet(code);
            };

            var loadButton = new Button
            {
                Text = "Загрузить",
                Size = new Vector2(100, 30)
            };

            var statusLabel = new Label
            {
                Text = ""
            };

            loadButton.Pressed += () =>
            {
                // In a real implementation, this would parse the code and load the world
                statusLabel.Text = "Загрузка мира...";
                // Simulate loading
                GD.Print("Loading world from code...");
            };

            var buttonContainer = new HBoxContainer();
            buttonContainer.AddChild(copyButton);
            buttonContainer.AddChild(loadButton);

            _modalBody.AddChild(textArea);
            _modalBody.AddChild(buttonContainer);
            _modalBody.AddChild(statusLabel);
        }

        private void ClearCraftGrid()
        {
            _inventory.ClearCraftSlots();
            RenderCraftModal();
        }

        private void AutoFillRecipe(RecipeDef recipe)
        {
            // This would implement the auto-fill logic for recipes
            // For now, just clear the craft slots and fill them with the recipe ingredients
            _inventory.ClearCraftSlots();

            int slotIndex = 0;
            foreach (int id in recipe.Pattern)
            {
                if (id > 0 && slotIndex < _craftSlots.Length)
                {
                    _inventory.InteractCraftSlot(slotIndex, id, 1);
                    slotIndex++;
                }
            }

            RenderCraftModal();
        }
    }
}