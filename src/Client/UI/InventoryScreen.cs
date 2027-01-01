using System;
using System.Collections.Generic;
using Godot;
using ToruVox.Client.Render;
using ToruVox.Core.API;
using ToruVox.Core.Containers;
using ToruVox.Core.Items;
using ToruVox.Core.Registries;

namespace ToruVox.Client.UI;

/// <summary>
/// Player inventory screen (E) featuring 36 inventory slots, 2x2 crafting grid, auto-sort, and Creative item catalog.
/// </summary>
public partial class InventoryScreen : CanvasLayer
{
    private const int SlotSize = 44;
    private const int SlotGap = 4;

    public bool IsOpen { get; private set; }
    public event Action? OnClosed;

    private IGameSession _session = null!;
    private Registry<ItemDefinition> _items = null!;
    private List<RecipeDefinition> _recipes = null!;
    private TagRegistry _tags = null!;
    private ImageTexture _atlasTexture = null!;
    private IReadOnlyDictionary<string, int> _textureKeyToSlot = null!;

    private Control _root = null!;
    private PanelContainer _mainPanel = null!;
    private PanelContainer _creativePanel = null!;
    private GridContainer _creativeGrid = null!;

    // Player inventory slots (0..8 hotbar, 9..35 main)
    private readonly Panel[] _invSlotPanels = new Panel[InventoryContainer.DefaultPlayerInventorySize];
    private readonly TextureRect[] _invIcons = new TextureRect[InventoryContainer.DefaultPlayerInventorySize];
    private readonly Label[] _invCounts = new Label[InventoryContainer.DefaultPlayerInventorySize];
    private readonly ItemStack[] _clientSlots = new ItemStack[InventoryContainer.DefaultPlayerInventorySize];

    // Local 2x2 crafting grid
    private readonly ItemStack[] _craftGrid = new ItemStack[4];
    private readonly Panel[] _craftSlotPanels = new Panel[4];
    private readonly TextureRect[] _craftIcons = new TextureRect[4];
    private readonly Label[] _craftCounts = new Label[4];

    private Panel _craftResultPanel = null!;
    private TextureRect _craftResultIcon = null!;
    private Label _craftResultCount = null!;
    private ItemStack _craftPreviewResult = ItemStack.Empty;

    // Cursor stack floating visual
    private ItemStack _cursorStack = ItemStack.Empty;
    private Control _cursorVisual = null!;
    private TextureRect _cursorIcon = null!;
    private Label _cursorCount = null!;

    private StyleBoxFlat _slotStyle = null!;
    private bool _isCreativeMode;

    public void Initialize(
        IGameSession session,
        Registry<ItemDefinition> items,
        List<RecipeDefinition> recipes,
        TagRegistry tags,
        ImageTexture atlasTexture,
        IReadOnlyDictionary<string, int> textureKeyToSlot)
    {
        _session = session;
        _items = items;
        _recipes = recipes;
        _tags = tags;
        _atlasTexture = atlasTexture;
        _textureKeyToSlot = textureKeyToSlot;

        Layer = 10;
        Visible = false;

        _slotStyle = UIBuilder.CreatePixelPanelStyle(
            new Color(0.12f, 0.13f, 0.17f, 0.95f),
            new Color(0.45f, 0.48f, 0.56f, 1f),
            2, 2, 2);

        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.55f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dim.GuiInput += OnBackdropGuiInput;
        _root.AddChild(dim);

        BuildMainInventoryPanel();
        BuildCreativeCatalogPanel();
        BuildCursorVisual();
    }

    private void BuildMainInventoryPanel()
    {
        _mainPanel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -235,
            OffsetRight = 235,
            OffsetTop = -210,
            OffsetBottom = 210
        };
        _mainPanel.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.08f, 0.09f, 0.12f, 0.96f),
            new Color(0.65f, 0.68f, 0.76f, 1f),
            2, 14, 12));
        _root.AddChild(_mainPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        _mainPanel.AddChild(rootVBox);

        // Header bar
        var header = new HBoxContainer();
        rootVBox.AddChild(header);

        var title = UIBuilder.CreatePixelLabel(header, "Инвентарь и Крафт (2x2)", 16, new Color(0.95f, 0.92f, 0.82f));
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var sortBtn = new Button { Text = "Сортировка" };
        sortBtn.AddThemeFontSizeOverride("font_size", 12);
        sortBtn.Pressed += () => _session.SendCommand(new SortContainerCommand(-1));
        header.AddChild(sortBtn);

        var closeBtn = new Button { Text = "X" };
        closeBtn.AddThemeFontSizeOverride("font_size", 12);
        closeBtn.Pressed += Close;
        header.AddChild(closeBtn);

        // Top section: 2x2 Crafting Grid + Output
        var craftRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        craftRow.AddThemeConstantOverride("separation", 16);
        rootVBox.AddChild(craftRow);

        var craftGridContainer = new GridContainer { Columns = 2 };
        craftGridContainer.AddThemeConstantOverride("h_separation", SlotGap);
        craftGridContainer.AddThemeConstantOverride("v_separation", SlotGap);
        craftRow.AddChild(craftGridContainer);

        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            CreateSlotWidget(
                craftGridContainer,
                out _craftSlotPanels[i],
                out _craftIcons[i],
                out _craftCounts[i],
                mb => OnCraftGridClick(idx, mb));
        }

        var arrowLabel = UIBuilder.CreatePixelLabel(craftRow, "=>", 18, new Color(0.85f, 0.85f, 0.9f));
        arrowLabel.VerticalAlignment = VerticalAlignment.Center;

        CreateSlotWidget(
            craftRow,
            out _craftResultPanel,
            out _craftResultIcon,
            out _craftResultCount,
            OnCraftResultClick);

        // Main 27-slot inventory (indices 9..35)
        UIBuilder.CreatePixelLabel(rootVBox, "Рюкзак", 13, new Color(0.75f, 0.78f, 0.85f));
        var mainGrid = new GridContainer { Columns = 9 };
        mainGrid.AddThemeConstantOverride("h_separation", SlotGap);
        mainGrid.AddThemeConstantOverride("v_separation", SlotGap);
        rootVBox.AddChild(mainGrid);

        for (int i = InventoryContainer.HotbarSize; i < InventoryContainer.DefaultPlayerInventorySize; i++)
        {
            int slotIdx = i;
            CreateSlotWidget(
                mainGrid,
                out _invSlotPanels[i],
                out _invIcons[i],
                out _invCounts[i],
                mb => OnInventorySlotClick(slotIdx, mb));
        }

        // 9-slot hotbar (indices 0..8)
        UIBuilder.CreatePixelLabel(rootVBox, "Панель быстрого доступа", 13, new Color(0.75f, 0.78f, 0.85f));
        var hotbarGrid = new GridContainer { Columns = 9 };
        hotbarGrid.AddThemeConstantOverride("h_separation", SlotGap);
        hotbarGrid.AddThemeConstantOverride("v_separation", SlotGap);
        rootVBox.AddChild(hotbarGrid);

        for (int i = 0; i < InventoryContainer.HotbarSize; i++)
        {
            int slotIdx = i;
            CreateSlotWidget(
                hotbarGrid,
                out _invSlotPanels[i],
                out _invIcons[i],
                out _invCounts[i],
                mb => OnInventorySlotClick(slotIdx, mb));
        }
    }

    private void BuildCreativeCatalogPanel()
    {
        _creativePanel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = 245,
            OffsetRight = 505,
            OffsetTop = -210,
            OffsetBottom = 210,
            Visible = false
        };
        _creativePanel.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.08f, 0.09f, 0.12f, 0.96f),
            new Color(0.85f, 0.72f, 0.32f, 1f),
            2, 10, 10));
        _root.AddChild(_creativePanel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        _creativePanel.AddChild(vbox);

        UIBuilder.CreatePixelLabel(vbox, "Каталог предметов", 14, new Color(1f, 0.88f, 0.45f));

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        _creativeGrid = new GridContainer { Columns = 5 };
        _creativeGrid.AddThemeConstantOverride("h_separation", 4);
        _creativeGrid.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(_creativeGrid);

        PopulateCreativeCatalog();
    }

    private void PopulateCreativeCatalog()
    {
        for (int i = 1; i < _items.Count; i++)
        {
            ItemDefinition def = _items.Get((uint)i);
            uint itemId = def.RuntimeId;
            int maxStack = def.MaxStackSize;

            CreateSlotWidget(_creativeGrid, out _, out TextureRect icon, out Label countLabel, mb =>
            {
                if (!mb.Pressed)
                    return;

                int amount = mb.ButtonIndex == MouseButton.Right ? 1 : maxStack;
                _session.SendCommand(new CreativeTakeItemCommand(itemId, amount));
            });

            icon.Texture = CreateAtlasRegion(def.IconTextureKey);
            icon.Visible = true;
            countLabel.Visible = false;
        }
    }

    private void BuildCursorVisual()
    {
        _cursorVisual = new Control
        {
            CustomMinimumSize = new Vector2(SlotSize, SlotSize),
            Size = new Vector2(SlotSize, SlotSize),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false
        };
        _root.AddChild(_cursorVisual);

        _cursorIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            AnchorLeft = 0.1f,
            AnchorRight = 0.9f,
            AnchorTop = 0.1f,
            AnchorBottom = 0.9f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _cursorVisual.AddChild(_cursorIcon);

        _cursorCount = new Label
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _cursorCount.AddThemeFontSizeOverride("font_size", 12);
        _cursorCount.AddThemeColorOverride("font_color", Colors.White);
        _cursorCount.AddThemeColorOverride("font_shadow_color", Colors.Black);
        _cursorCount.AddThemeConstantOverride("shadow_offset_x", 1);
        _cursorCount.AddThemeConstantOverride("shadow_offset_y", 1);
        _cursorVisual.AddChild(_cursorCount);
    }

    private void CreateSlotWidget(
        Control parent,
        out Panel panel,
        out TextureRect icon,
        out Label countLabel,
        Action<InputEventMouseButton> onMouseButton)
    {
        panel = new Panel
        {
            CustomMinimumSize = new Vector2(SlotSize, SlotSize),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", _slotStyle);
        panel.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb)
                onMouseButton(mb);
        };
        parent.AddChild(panel);

        icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            AnchorLeft = 0.12f,
            AnchorRight = 0.88f,
            AnchorTop = 0.12f,
            AnchorBottom = 0.88f,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        panel.AddChild(icon);

        countLabel = new Label
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetRight = -3,
            OffsetBottom = -1,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        countLabel.AddThemeFontSizeOverride("font_size", 11);
        countLabel.AddThemeColorOverride("font_color", Colors.White);
        countLabel.AddThemeColorOverride("font_shadow_color", Colors.Black);
        countLabel.AddThemeConstantOverride("shadow_offset_x", 1);
        countLabel.AddThemeConstantOverride("shadow_offset_y", 1);
        panel.AddChild(countLabel);
    }

    public override void _Process(double delta)
    {
        if (!IsOpen || !_cursorVisual.Visible)
            return;

        Vector2 mousePos = _root.GetLocalMousePosition();
        _cursorVisual.Position = mousePos - new Vector2(SlotSize * 0.5f, SlotSize * 0.5f);
    }

    public void Open(bool isCreative)
    {
        _isCreativeMode = isCreative;
        _creativePanel.Visible = isCreative;

        if (isCreative)
        {
            _mainPanel.OffsetLeft = -370;
            _mainPanel.OffsetRight = 100;
            _creativePanel.OffsetLeft = 110;
            _creativePanel.OffsetRight = 370;
        }
        else
        {
            _mainPanel.OffsetLeft = -235;
            _mainPanel.OffsetRight = 235;
        }

        IsOpen = true;
        Visible = true;
        RefreshCraftingPreview();
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        // Return any items sitting in the local 2x2 crafting grid back to the server inventory
        for (int i = 0; i < 4; i++)
        {
            if (!_craftGrid[i].IsEmpty)
            {
                _session.SendCommand(new CreativeTakeItemCommand(_craftGrid[i].RuntimeItemId, _craftGrid[i].Count));
                _craftGrid[i] = ItemStack.Empty;
            }
        }

        IsOpen = false;
        Visible = false;
        OnClosed?.Invoke();
    }

    public void UpdateInventory(ItemStack[] slots, ItemStack cursorStack)
    {
        int count = System.Math.Min(slots.Length, _clientSlots.Length);
        for (int i = 0; i < count; i++)
        {
            _clientSlots[i] = slots[i];
            RenderStack(_invIcons[i], _invCounts[i], slots[i]);
        }

        _cursorStack = cursorStack;
        UpdateCursorVisual();
    }

    private void OnInventorySlotClick(int slotIndex, InputEventMouseButton mb)
    {
        if (!mb.Pressed)
            return;

        if (mb.ButtonIndex != MouseButton.Left && mb.ButtonIndex != MouseButton.Right)
            return;

        SlotMouseButton button = mb.ButtonIndex == MouseButton.Right ? SlotMouseButton.Right : SlotMouseButton.Left;
        bool shift = Input.IsKeyPressed(Key.Shift);
        _session.SendCommand(new SlotClickCommand(-1, slotIndex, button, shift, mb.DoubleClick));
    }

    private void OnCraftGridClick(int gridIndex, InputEventMouseButton mb)
    {
        if (!mb.Pressed)
            return;

        ItemStack slot = _craftGrid[gridIndex];

        if (mb.ButtonIndex == MouseButton.Left)
        {
            if (_cursorStack.IsEmpty && !slot.IsEmpty)
            {
                _cursorStack = slot;
                _craftGrid[gridIndex] = ItemStack.Empty;
            }
            else if (!_cursorStack.IsEmpty && slot.IsEmpty)
            {
                _craftGrid[gridIndex] = _cursorStack;
                _cursorStack = ItemStack.Empty;
            }
            else if (!_cursorStack.IsEmpty && slot.RuntimeItemId == _cursorStack.RuntimeItemId)
            {
                int maxStack = _items.Get(slot.RuntimeItemId).MaxStackSize;
                (slot, _cursorStack) = slot.Merge(_cursorStack, maxStack);
                _craftGrid[gridIndex] = slot;
            }
        }
        else if (mb.ButtonIndex == MouseButton.Right)
        {
            if (!_cursorStack.IsEmpty && (slot.IsEmpty || slot.RuntimeItemId == _cursorStack.RuntimeItemId))
            {
                int maxStack = _items.Get(_cursorStack.RuntimeItemId).MaxStackSize;
                if (slot.IsEmpty)
                {
                    _craftGrid[gridIndex] = _cursorStack.WithCount(1);
                    _cursorStack = _cursorStack.WithCount(_cursorStack.Count - 1);
                }
                else if (slot.Count < maxStack)
                {
                    _craftGrid[gridIndex] = slot.WithCount(slot.Count + 1);
                    _cursorStack = _cursorStack.WithCount(_cursorStack.Count - 1);
                }
            }
            else if (_cursorStack.IsEmpty && !slot.IsEmpty)
            {
                (_craftGrid[gridIndex], _cursorStack) = slot.SplitHalf();
            }
        }

        RenderStack(_craftIcons[gridIndex], _craftCounts[gridIndex], _craftGrid[gridIndex]);
        UpdateCursorVisual();
        RefreshCraftingPreview();
    }

    private void OnCraftResultClick(InputEventMouseButton mb)
    {
        if (!mb.Pressed || mb.ButtonIndex != MouseButton.Left || _craftPreviewResult.IsEmpty)
            return;

        bool craftAll = Input.IsKeyPressed(Key.Shift);
        var snapshot = (ItemStack[])_craftGrid.Clone();
        _session.SendCommand(new CraftCommand(snapshot, Is3x3: false, CraftAll: craftAll));

        int iterations = craftAll ? 64 : 1;
        for (int iter = 0; iter < iterations; iter++)
        {
            if (MatchRecipe2x2() == null)
                break;

            for (int i = 0; i < 4; i++)
            {
                if (!_craftGrid[i].IsEmpty)
                {
                    _craftGrid[i] = _craftGrid[i].WithCount(_craftGrid[i].Count - 1);
                    RenderStack(_craftIcons[i], _craftCounts[i], _craftGrid[i]);
                }
            }
        }

        RefreshCraftingPreview();
    }

    private void OnBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && !_cursorStack.IsEmpty)
        {
            bool entireStack = mb.ButtonIndex == MouseButton.Left;
            _session.SendCommand(new DropItemCommand(entireStack));
        }
    }

    private void RefreshCraftingPreview()
    {
        RecipeDefinition? matched = MatchRecipe2x2();
        if (matched != null && _items.TryGet(matched.ResultItemId, out ItemDefinition? resDef) && resDef != null)
        {
            _craftPreviewResult = new ItemStack(resDef.RuntimeId, matched.ResultCount, resDef.MaxDurability);
        }
        else
        {
            _craftPreviewResult = ItemStack.Empty;
        }

        RenderStack(_craftResultIcon, _craftResultCount, _craftPreviewResult);
    }

    private RecipeDefinition? MatchRecipe2x2()
    {
        for (int r = 0; r < _recipes.Count; r++)
        {
            RecipeDefinition recipe = _recipes[r];
            if (recipe.Type != RecipeType.Grid2x2 || recipe.Ingredients.Length != 4)
                continue;

            if (recipe.IsShapeless ? MatchShapeless(recipe) : MatchShaped(recipe))
                return recipe;
        }

        return null;
    }

    private bool MatchShaped(RecipeDefinition recipe)
    {
        for (int i = 0; i < 4; i++)
        {
            if (!MatchesIngredient(_craftGrid[i], recipe.Ingredients[i]))
                return false;
        }
        return true;
    }

    private bool MatchShapeless(RecipeDefinition recipe)
    {
        bool[] used = new bool[4];
        for (int reqIdx = 0; reqIdx < 4; reqIdx++)
        {
            RecipeIngredient req = recipe.Ingredients[reqIdx];
            if (req.IsEmpty)
                continue;

            bool found = false;
            for (int slotIdx = 0; slotIdx < 4; slotIdx++)
            {
                if (!used[slotIdx] && MatchesIngredient(_craftGrid[slotIdx], req))
                {
                    used[slotIdx] = true;
                    found = true;
                    break;
                }
            }

            if (!found)
                return false;
        }

        for (int i = 0; i < 4; i++)
        {
            if (!used[i] && !_craftGrid[i].IsEmpty)
                return false;
        }

        return true;
    }

    private bool MatchesIngredient(ItemStack stack, RecipeIngredient req)
    {
        if (req.IsEmpty)
            return stack.IsEmpty;

        if (stack.IsEmpty || stack.RuntimeItemId >= (uint)_items.Count)
            return false;

        ItemDefinition def = _items.Get(stack.RuntimeItemId);
        if (!string.IsNullOrEmpty(req.ItemId))
            return def.Id == req.ItemId;

        if (!string.IsNullOrEmpty(req.Tag))
            return _tags.HasTag(req.Tag, def.Id);

        return false;
    }

    private void RenderStack(TextureRect icon, Label countLabel, ItemStack stack)
    {
        if (stack.IsEmpty || stack.RuntimeItemId >= (uint)_items.Count)
        {
            icon.Visible = false;
            countLabel.Visible = false;
            return;
        }

        ItemDefinition def = _items.Get(stack.RuntimeItemId);
        icon.Texture = CreateAtlasRegion(def.IconTextureKey);
        icon.Visible = true;

        if (stack.Count > 1)
        {
            countLabel.Text = stack.Count.ToString();
            countLabel.Visible = true;
        }
        else
        {
            countLabel.Visible = false;
        }
    }

    private void UpdateCursorVisual()
    {
        if (_cursorStack.IsEmpty || _cursorStack.RuntimeItemId >= (uint)_items.Count)
        {
            _cursorVisual.Visible = false;
            return;
        }

        ItemDefinition def = _items.Get(_cursorStack.RuntimeItemId);
        _cursorIcon.Texture = CreateAtlasRegion(def.IconTextureKey);
        _cursorCount.Text = _cursorStack.Count > 1 ? _cursorStack.Count.ToString() : string.Empty;
        _cursorVisual.Visible = true;
    }

    private AtlasTexture CreateAtlasRegion(string textureKey)
    {
        int slot = _textureKeyToSlot.TryGetValue(textureKey, out int idx) ? idx : 0;
        int col = slot % TextureAtlasGenerator.Columns;
        int row = slot / TextureAtlasGenerator.Columns;

        return new AtlasTexture
        {
            Atlas = _atlasTexture,
            Region = new Rect2(
                col * TextureAtlasGenerator.TileSize,
                row * TextureAtlasGenerator.TileSize,
                TextureAtlasGenerator.TileSize,
                TextureAtlasGenerator.TileSize)
        };
    }
}
