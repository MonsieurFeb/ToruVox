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
/// Universal container screen dynamically building Grid, Crafting3x3, Furnace, and ReadOnlyGrid UIs from OpenContainerEvent.
/// </summary>
public partial class ContainerScreen : CanvasLayer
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
    private PanelContainer _windowPanel = null!;
    private Label _titleLabel = null!;
    private Button _sortButton = null!;
    private Control _dynamicContainerHost = null!;

    // Current external container state
    private int _containerId = -1;
    private ContainerLayoutType _layoutType = ContainerLayoutType.Grid;
    private ItemStack[] _containerSlots = Array.Empty<ItemStack>();
    private readonly List<TextureRect> _extIcons = new();
    private readonly List<Label> _extCounts = new();

    // Furnace progress bars
    private ColorRect? _furnaceBurnFill;
    private ColorRect? _furnaceCookFill;

    // Local 3x3 crafting grid (used when LayoutType == Crafting3x3)
    private readonly ItemStack[] _craft3x3Grid = new ItemStack[9];
    private readonly TextureRect[] _craft3x3Icons = new TextureRect[9];
    private readonly Label[] _craft3x3Counts = new Label[9];
    private TextureRect? _craft3x3ResultIcon;
    private Label? _craft3x3ResultCount;
    private ItemStack _craft3x3Preview = ItemStack.Empty;

    // Player inventory slots (0..8 hotbar, 9..35 main)
    private readonly TextureRect[] _invIcons = new TextureRect[InventoryContainer.DefaultPlayerInventorySize];
    private readonly Label[] _invCounts = new Label[InventoryContainer.DefaultPlayerInventorySize];

    // Floating cursor item visual
    private ItemStack _cursorStack = ItemStack.Empty;
    private Control _cursorVisual = null!;
    private TextureRect _cursorIcon = null!;
    private Label _cursorCount = null!;

    private StyleBoxFlat _slotStyle = null!;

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

        Layer = 11;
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

        BuildWindowSkeleton();
        BuildCursorVisual();
    }

    private void BuildWindowSkeleton()
    {
        _windowPanel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -235,
            OffsetRight = 235,
            OffsetTop = -255,
            OffsetBottom = 255
        };
        _windowPanel.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.08f, 0.09f, 0.12f, 0.96f),
            new Color(0.65f, 0.68f, 0.76f, 1f),
            2, 14, 12));
        _root.AddChild(_windowPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        _windowPanel.AddChild(rootVBox);

        // Header
        var header = new HBoxContainer();
        rootVBox.AddChild(header);

        _titleLabel = UIBuilder.CreatePixelLabel(header, "Контейнер", 16, new Color(0.95f, 0.92f, 0.82f));
        _titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        _sortButton = new Button { Text = "Сортировать" };
        _sortButton.AddThemeFontSizeOverride("font_size", 12);
        _sortButton.Pressed += () =>
        {
            if (_containerId >= 0 && _layoutType == ContainerLayoutType.Grid)
                _session.SendCommand(new SortContainerCommand(_containerId));
        };
        header.AddChild(_sortButton);

        var closeBtn = new Button { Text = "X" };
        closeBtn.AddThemeFontSizeOverride("font_size", 12);
        closeBtn.Pressed += Close;
        header.AddChild(closeBtn);

        // Dynamic top area for container-specific layout
        _dynamicContainerHost = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        rootVBox.AddChild(_dynamicContainerHost);

        // Player backpack (slots 9..35)
        UIBuilder.CreatePixelLabel(rootVBox, "Инвентарь игрока", 13, new Color(0.75f, 0.78f, 0.85f));
        var mainGrid = new GridContainer { Columns = 9 };
        mainGrid.AddThemeConstantOverride("h_separation", SlotGap);
        mainGrid.AddThemeConstantOverride("v_separation", SlotGap);
        rootVBox.AddChild(mainGrid);

        for (int i = InventoryContainer.HotbarSize; i < InventoryContainer.DefaultPlayerInventorySize; i++)
        {
            int slotIdx = i;
            CreateSlotWidget(
                mainGrid,
                out _,
                out _invIcons[i],
                out _invCounts[i],
                mb => OnPlayerSlotClick(slotIdx, mb));
        }

        // Player hotbar (slots 0..8)
        var hotbarGrid = new GridContainer { Columns = 9 };
        hotbarGrid.AddThemeConstantOverride("h_separation", SlotGap);
        hotbarGrid.AddThemeConstantOverride("v_separation", SlotGap);
        rootVBox.AddChild(hotbarGrid);

        for (int i = 0; i < InventoryContainer.HotbarSize; i++)
        {
            int slotIdx = i;
            CreateSlotWidget(
                hotbarGrid,
                out _,
                out _invIcons[i],
                out _invCounts[i],
                mb => OnPlayerSlotClick(slotIdx, mb));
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

    public void Open(OpenContainerEvent ev)
    {
        _containerId = ev.ContainerId;
        _layoutType = ev.LayoutType;
        _containerSlots = ev.Slots ?? Array.Empty<ItemStack>();
        _titleLabel.Text = FormatTitle(ev.TitleKey);
        _sortButton.Visible = ev.LayoutType == ContainerLayoutType.Grid;

        RebuildDynamicLayout(ev);
        RefreshExternalSlots();
        UpdateFurnaceBars(ev.BurnProgress, ev.CookProgress);

        IsOpen = true;
        Visible = true;
    }

    public void UpdateContainer(ContainerUpdatedEvent ev)
    {
        if (!IsOpen || ev.ContainerId != _containerId)
            return;

        _containerSlots = ev.Slots ?? Array.Empty<ItemStack>();
        RefreshExternalSlots();
        UpdateFurnaceBars(ev.BurnProgress, ev.CookProgress);
    }

    public void UpdatePlayerInventory(ItemStack[] slots, ItemStack cursorStack)
    {
        int count = System.Math.Min(slots.Length, _invIcons.Length);
        for (int i = 0; i < count; i++)
        {
            RenderStack(_invIcons[i], _invCounts[i], slots[i]);
        }

        _cursorStack = cursorStack;
        UpdateCursorVisual();
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        // Return any items sitting in the local 3x3 crafting grid back to the server inventory
        if (_layoutType == ContainerLayoutType.Crafting3x3)
        {
            for (int i = 0; i < 9; i++)
            {
                if (!_craft3x3Grid[i].IsEmpty)
                {
                    _session.SendCommand(new CreativeTakeItemCommand(_craft3x3Grid[i].RuntimeItemId, _craft3x3Grid[i].Count));
                    _craft3x3Grid[i] = ItemStack.Empty;
                }
            }
        }

        if (_containerId >= 0)
        {
            _session.SendCommand(new CloseContainerCommand(_containerId));
        }

        _containerId = -1;
        IsOpen = false;
        Visible = false;
        OnClosed?.Invoke();
    }

    private void RebuildDynamicLayout(OpenContainerEvent ev)
    {
        foreach (Node child in _dynamicContainerHost.GetChildren())
        {
            child.QueueFree();
        }

        _extIcons.Clear();
        _extCounts.Clear();
        _furnaceBurnFill = null;
        _furnaceCookFill = null;
        _craft3x3ResultIcon = null;
        _craft3x3ResultCount = null;
        Array.Fill(_craft3x3Grid, ItemStack.Empty);

        switch (ev.LayoutType)
        {
            case ContainerLayoutType.Crafting3x3:
                BuildCrafting3x3Layout();
                break;

            case ContainerLayoutType.Furnace:
                BuildFurnaceLayout();
                break;

            case ContainerLayoutType.Grid:
            case ContainerLayoutType.ReadOnlyGrid:
            default:
                BuildGridLayout(ev.Columns, _containerSlots.Length);
                break;
        }
    }

    private void BuildGridLayout(int columns, int slotCount)
    {
        int cols = System.Math.Clamp(columns, 1, 9);
        var center = new CenterContainer();
        _dynamicContainerHost.AddChild(center);

        var grid = new GridContainer { Columns = cols };
        grid.AddThemeConstantOverride("h_separation", SlotGap);
        grid.AddThemeConstantOverride("v_separation", SlotGap);
        center.AddChild(grid);

        for (int i = 0; i < slotCount; i++)
        {
            int slotIdx = i;
            CreateSlotWidget(
                grid,
                out _,
                out TextureRect icon,
                out Label countLabel,
                mb => OnExternalSlotClick(slotIdx, mb));
            _extIcons.Add(icon);
            _extCounts.Add(countLabel);
        }
    }

    private void BuildCrafting3x3Layout()
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 18);
        _dynamicContainerHost.AddChild(row);

        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", SlotGap);
        grid.AddThemeConstantOverride("v_separation", SlotGap);
        row.AddChild(grid);

        for (int i = 0; i < 9; i++)
        {
            int idx = i;
            CreateSlotWidget(
                grid,
                out _,
                out _craft3x3Icons[i],
                out _craft3x3Counts[i],
                mb => OnCraft3x3SlotClick(idx, mb));
        }

        var arrow = UIBuilder.CreatePixelLabel(row, "=>", 18, new Color(0.85f, 0.85f, 0.9f));
        arrow.VerticalAlignment = VerticalAlignment.Center;

        CreateSlotWidget(
            row,
            out _,
            out _craft3x3ResultIcon,
            out _craft3x3ResultCount,
            OnCraft3x3ResultClick);
    }

    private void BuildFurnaceLayout()
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 16);
        _dynamicContainerHost.AddChild(row);

        var leftCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        leftCol.AddThemeConstantOverride("separation", 6);
        row.AddChild(leftCol);

        // Slot 0: Input
        CreateSlotWidget(leftCol, out _, out TextureRect inIcon, out Label inCount, mb => OnExternalSlotClick(ContainerBlockEntity.FurnaceInputSlot, mb));
        _extIcons.Add(inIcon);
        _extCounts.Add(inCount);

        // Burn progress bar
        var burnBg = new PanelContainer { CustomMinimumSize = new Vector2(SlotSize, 10) };
        burnBg.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(new Color(0.05f, 0.05f, 0.05f, 1f), new Color(0.4f, 0.4f, 0.4f, 1f), 1, 1, 1));
        leftCol.AddChild(burnBg);

        var burnHolder = new Control();
        burnBg.AddChild(burnHolder);
        _furnaceBurnFill = new ColorRect
        {
            Color = new Color(0.95f, 0.45f, 0.1f, 1f),
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 1f
        };
        burnHolder.AddChild(_furnaceBurnFill);

        // Slot 1: Fuel
        CreateSlotWidget(leftCol, out _, out TextureRect fuelIcon, out Label fuelCount, mb => OnExternalSlotClick(ContainerBlockEntity.FurnaceFuelSlot, mb));
        _extIcons.Add(fuelIcon);
        _extCounts.Add(fuelCount);

        // Cook progress bar
        var cookBg = new PanelContainer { CustomMinimumSize = new Vector2(72, 14) };
        cookBg.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(new Color(0.05f, 0.05f, 0.05f, 1f), new Color(0.4f, 0.4f, 0.4f, 1f), 1, 1, 1));
        row.AddChild(cookBg);

        var cookHolder = new Control();
        cookBg.AddChild(cookHolder);
        _furnaceCookFill = new ColorRect
        {
            Color = new Color(0.25f, 0.85f, 0.45f, 1f),
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 1f
        };
        cookHolder.AddChild(_furnaceCookFill);

        // Slot 2: Output
        CreateSlotWidget(row, out _, out TextureRect outIcon, out Label outCount, mb => OnExternalSlotClick(ContainerBlockEntity.FurnaceOutputSlot, mb));
        _extIcons.Add(outIcon);
        _extCounts.Add(outCount);
    }

    private void RefreshExternalSlots()
    {
        int count = System.Math.Min(_extIcons.Count, _containerSlots.Length);
        for (int i = 0; i < count; i++)
        {
            RenderStack(_extIcons[i], _extCounts[i], _containerSlots[i]);
        }
    }

    private void UpdateFurnaceBars(float burnProgress, float cookProgress)
    {
        if (_furnaceBurnFill != null)
            _furnaceBurnFill.AnchorRight = Mathf.Clamp(burnProgress, 0f, 1f);

        if (_furnaceCookFill != null)
            _furnaceCookFill.AnchorRight = Mathf.Clamp(cookProgress, 0f, 1f);
    }

    private void OnExternalSlotClick(int slotIndex, InputEventMouseButton mb)
    {
        if (!mb.Pressed || _containerId < 0)
            return;

        if (mb.ButtonIndex != MouseButton.Left && mb.ButtonIndex != MouseButton.Right)
            return;

        SlotMouseButton button = mb.ButtonIndex == MouseButton.Right ? SlotMouseButton.Right : SlotMouseButton.Left;
        bool shift = Input.IsKeyPressed(Key.Shift);
        _session.SendCommand(new SlotClickCommand(_containerId, slotIndex, button, shift, mb.DoubleClick));
    }

    private void OnPlayerSlotClick(int slotIndex, InputEventMouseButton mb)
    {
        if (!mb.Pressed)
            return;

        if (mb.ButtonIndex != MouseButton.Left && mb.ButtonIndex != MouseButton.Right)
            return;

        SlotMouseButton button = mb.ButtonIndex == MouseButton.Right ? SlotMouseButton.Right : SlotMouseButton.Left;
        bool shift = Input.IsKeyPressed(Key.Shift);
        _session.SendCommand(new SlotClickCommand(-1, slotIndex, button, shift, mb.DoubleClick));
    }

    private void OnCraft3x3SlotClick(int gridIndex, InputEventMouseButton mb)
    {
        if (!mb.Pressed)
            return;

        ItemStack slot = _craft3x3Grid[gridIndex];

        if (mb.ButtonIndex == MouseButton.Left)
        {
            if (_cursorStack.IsEmpty && !slot.IsEmpty)
            {
                _cursorStack = slot;
                _craft3x3Grid[gridIndex] = ItemStack.Empty;
            }
            else if (!_cursorStack.IsEmpty && slot.IsEmpty)
            {
                _craft3x3Grid[gridIndex] = _cursorStack;
                _cursorStack = ItemStack.Empty;
            }
            else if (!_cursorStack.IsEmpty && slot.RuntimeItemId == _cursorStack.RuntimeItemId)
            {
                int maxStack = _items.Get(slot.RuntimeItemId).MaxStackSize;
                (slot, _cursorStack) = slot.Merge(_cursorStack, maxStack);
                _craft3x3Grid[gridIndex] = slot;
            }
        }
        else if (mb.ButtonIndex == MouseButton.Right)
        {
            if (!_cursorStack.IsEmpty && (slot.IsEmpty || slot.RuntimeItemId == _cursorStack.RuntimeItemId))
            {
                int maxStack = _items.Get(_cursorStack.RuntimeItemId).MaxStackSize;
                if (slot.IsEmpty)
                {
                    _craft3x3Grid[gridIndex] = _cursorStack.WithCount(1);
                    _cursorStack = _cursorStack.WithCount(_cursorStack.Count - 1);
                }
                else if (slot.Count < maxStack)
                {
                    _craft3x3Grid[gridIndex] = slot.WithCount(slot.Count + 1);
                    _cursorStack = _cursorStack.WithCount(_cursorStack.Count - 1);
                }
            }
            else if (_cursorStack.IsEmpty && !slot.IsEmpty)
            {
                (_craft3x3Grid[gridIndex], _cursorStack) = slot.SplitHalf();
            }
        }

        RenderStack(_craft3x3Icons[gridIndex], _craft3x3Counts[gridIndex], _craft3x3Grid[gridIndex]);
        UpdateCursorVisual();
        RefreshCraft3x3Preview();
    }

    private void OnCraft3x3ResultClick(InputEventMouseButton mb)
    {
        if (!mb.Pressed || mb.ButtonIndex != MouseButton.Left || _craft3x3Preview.IsEmpty)
            return;

        bool craftAll = Input.IsKeyPressed(Key.Shift);
        var snapshot = (ItemStack[])_craft3x3Grid.Clone();
        _session.SendCommand(new CraftCommand(snapshot, Is3x3: true, CraftAll: craftAll));

        int iterations = craftAll ? 64 : 1;
        for (int iter = 0; iter < iterations; iter++)
        {
            if (MatchRecipe3x3() == null)
                break;

            for (int i = 0; i < 9; i++)
            {
                if (!_craft3x3Grid[i].IsEmpty)
                {
                    _craft3x3Grid[i] = _craft3x3Grid[i].WithCount(_craft3x3Grid[i].Count - 1);
                    RenderStack(_craft3x3Icons[i], _craft3x3Counts[i], _craft3x3Grid[i]);
                }
            }
        }

        RefreshCraft3x3Preview();
    }

    private void RefreshCraft3x3Preview()
    {
        RecipeDefinition? matched = MatchRecipe3x3();
        if (matched != null && _items.TryGet(matched.ResultItemId, out ItemDefinition? resDef) && resDef != null)
        {
            _craft3x3Preview = new ItemStack(resDef.RuntimeId, matched.ResultCount, resDef.MaxDurability);
        }
        else
        {
            _craft3x3Preview = ItemStack.Empty;
        }

        if (_craft3x3ResultIcon != null && _craft3x3ResultCount != null)
            RenderStack(_craft3x3ResultIcon, _craft3x3ResultCount, _craft3x3Preview);
    }

    private RecipeDefinition? MatchRecipe3x3()
    {
        for (int r = 0; r < _recipes.Count; r++)
        {
            RecipeDefinition recipe = _recipes[r];
            if (recipe.Type is not (RecipeType.Grid3x3 or RecipeType.Grid2x2))
                continue;

            if (recipe.IsShapeless ? MatchShapeless3x3(recipe) : MatchShaped3x3(recipe))
                return recipe;
        }

        return null;
    }

    private bool MatchShaped3x3(RecipeDefinition recipe)
    {
        if (recipe.Ingredients.Length == 9)
        {
            for (int i = 0; i < 9; i++)
            {
                if (!MatchesIngredient(_craft3x3Grid[i], recipe.Ingredients[i]))
                    return false;
            }
            return true;
        }

        if (recipe.Ingredients.Length == 4)
        {
            for (int oy = 0; oy <= 1; oy++)
            {
                for (int ox = 0; ox <= 1; ox++)
                {
                    if (Matches2x2Subgrid(recipe, ox, oy))
                        return true;
                }
            }
        }

        return false;
    }

    private bool Matches2x2Subgrid(RecipeDefinition recipe, int ox, int oy)
    {
        for (int gy = 0; gy < 3; gy++)
        {
            for (int gx = 0; gx < 3; gx++)
            {
                ItemStack slot = _craft3x3Grid[gy * 3 + gx];
                int rx = gx - ox;
                int ry = gy - oy;

                if (rx is >= 0 and < 2 && ry is >= 0 and < 2)
                {
                    if (!MatchesIngredient(slot, recipe.Ingredients[ry * 2 + rx]))
                        return false;
                }
                else if (!slot.IsEmpty)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private bool MatchShapeless3x3(RecipeDefinition recipe)
    {
        bool[] used = new bool[9];
        for (int reqIdx = 0; reqIdx < recipe.Ingredients.Length; reqIdx++)
        {
            RecipeIngredient req = recipe.Ingredients[reqIdx];
            if (req.IsEmpty)
                continue;

            bool found = false;
            for (int slotIdx = 0; slotIdx < 9; slotIdx++)
            {
                if (!used[slotIdx] && MatchesIngredient(_craft3x3Grid[slotIdx], req))
                {
                    used[slotIdx] = true;
                    found = true;
                    break;
                }
            }

            if (!found)
                return false;
        }

        for (int i = 0; i < 9; i++)
        {
            if (!used[i] && !_craft3x3Grid[i].IsEmpty)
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

    private void OnBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && !_cursorStack.IsEmpty)
        {
            bool entireStack = mb.ButtonIndex == MouseButton.Left;
            _session.SendCommand(new DropItemCommand(entireStack));
        }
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

    private static string FormatTitle(string titleKey)
    {
        return titleKey switch
        {
            "base:container.workbench" => "Верстак (3x3)",
            "base:container.furnace" => "Печка",
            "base:container.chest" => "Сундук",
            "base:container.gravestone" => "Могилка",
            "base:container.pouch" => "Сумочка (FIFO)",
            _ => titleKey
        };
    }
}
