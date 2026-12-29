using System.Collections.Generic;
using Godot;

namespace ToruVox;

/// <summary>Builds and refreshes the 7-slot bottom hotbar UI (icons, counts, durability bars, selection border).</summary>
public sealed class HudHotbarWidget
{
    private InventorySystem _inventory;
    private Dictionary<int, ImageTexture> _itemIcons;

    private Button[] _slots = null!;
    private TextureRect[] _icons = null!;
    private Label[] _counts = null!;
    private ColorRect[] _durabilityBars = null!;

    public void Initialize(InventorySystem inventory, Dictionary<int, ImageTexture> itemIcons)
    {
        _inventory = inventory;
        _itemIcons = itemIcons;
    }

    public void Build(Control parent)
    {
        var wrapper = new PanelContainer
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetLeft = -176, OffsetRight = 176, OffsetTop = -66, OffsetBottom = -12
        };
        wrapper.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.55f),
            CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10,
            CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10,
            ContentMarginLeft = 6, ContentMarginRight = 6,
            ContentMarginTop = 5, ContentMarginBottom = 5
        });
        parent.AddChild(wrapper);

        var container = new HBoxContainer();
        container.AddThemeConstantOverride("separation", 5);
        wrapper.AddChild(container);

        int size = InventorySystem.HotbarSize;
        _slots = new Button[size];
        _icons = new TextureRect[size];
        _counts = new Label[size];
        _durabilityBars = new ColorRect[size];

        for (int i = 0; i < size; i++)
        {
            int idx = i;
            var slotBtn = new Button { CustomMinimumSize = new Vector2(44, 44), FocusMode = Control.FocusModeEnum.None };
            slotBtn.Pressed += () => _inventory?.SelectSlot(idx);
            container.AddChild(slotBtn);
            _slots[i] = slotBtn;

            var numLbl = new Label { Text = (i + 1).ToString(), Position = new Vector2(4, 1), MouseFilter = Control.MouseFilterEnum.Ignore };
            numLbl.AddThemeFontSizeOverride("font_size", 10);
            slotBtn.AddChild(numLbl);

            var icon = new TextureRect
            {
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Position = new Vector2(8, 8), Size = new Vector2(28, 28),
                Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slotBtn.AddChild(icon);
            _icons[i] = icon;

            var countLbl = new Label
            {
                Position = new Vector2(2, 24), Size = new Vector2(39, 16),
                HorizontalAlignment = HorizontalAlignment.Right,
                Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
            };
            countLbl.AddThemeFontSizeOverride("font_size", 11);
            slotBtn.AddChild(countLbl);
            _counts[i] = countLbl;

            var durBg = new ColorRect
            {
                Color = new Color(0f, 0f, 0f, 0.8f),
                Position = new Vector2(4, 38), Size = new Vector2(36, 3),
                Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slotBtn.AddChild(durBg);

            var durFill = new ColorRect
            {
                Color = new Color("#4ade80"),
                Position = Vector2.Zero, Size = new Vector2(36, 3),
                Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
            };
            durBg.AddChild(durFill);
            _durabilityBars[i] = durFill;
        }
    }

    public void Refresh()
    {
        if (_inventory == null || _slots == null) return;

        for (int i = 0; i < InventorySystem.HotbarSize; i++)
        {
            var stack = _inventory.HotbarSlots[i];
            if (stack != null && stack.Id > 0)
            {
                ImageTexture texture = null;
                bool hasTex = _itemIcons != null && _itemIcons.TryGetValue(stack.Id, out texture);
                _icons[i].Texture = texture;
                _icons[i].Visible = hasTex;

                bool hideCount = ItemRegistry.IsToolItem(stack.Id) && stack.Count <= 1;
                _counts[i].Visible = !hideCount;
                if (!hideCount) _counts[i].Text = stack.Count.ToString();

                float? ratio = _inventory.GetStackDurabilityRatio(stack);
                if (ratio.HasValue && ratio.Value < 1f)
                {
                    _durabilityBars[i].Visible = true;
                    _durabilityBars[i].Size = new Vector2(36f * ratio.Value, 3f);
                    _durabilityBars[i].Color = ratio.Value > 0.5f
                        ? new Color("#4ade80")
                        : (ratio.Value > 0.25f ? new Color("#facc15") : new Color("#ef4444"));
                }
                else
                {
                    _durabilityBars[i].Visible = false;
                }
            }
            else
            {
                _icons[i].Visible = false;
                _counts[i].Visible = false;
                _durabilityBars[i].Visible = false;
            }

            bool selected = i == _inventory.SelectedSlotIndex;
            int border = selected ? 2 : 1;
            var style = new StyleBoxFlat
            {
                BgColor = selected ? new Color(0.28f, 0.34f, 0.44f, 0.85f) : new Color(0.08f, 0.1f, 0.14f, 0.72f),
                BorderColor = selected ? Colors.White : new Color(1f, 1f, 1f, 0.3f),
                BorderWidthLeft = border, BorderWidthRight = border,
                BorderWidthTop = border, BorderWidthBottom = border,
                CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6
            };
            _slots[i].AddThemeStyleboxOverride("normal", style);
            _slots[i].AddThemeStyleboxOverride("hover", style);
            _slots[i].AddThemeStyleboxOverride("pressed", style);
        }
    }
}
