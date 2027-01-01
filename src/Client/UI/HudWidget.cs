using System.Collections.Generic;
using Godot;
using ToruVox.Client.Render;
using ToruVox.Core.API;
using ToruVox.Core.Containers;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;
using ToruVox.Core.Registries;

namespace ToruVox.Client.UI;

/// <summary>
/// Gameplay HUD displaying telemetry, crosshair, mining progress bar, health bar, 9-slot hotbar, and death overlay.
/// </summary>
public partial class HudWidget : CanvasLayer
{
    private IGameSession _session = null!;
    private Registry<ItemDefinition> _items = null!;
    private ImageTexture _atlasTexture = null!;
    private IReadOnlyDictionary<string, int> _textureKeyToSlot = null!;

    private Control _root = null!;
    private Label _statsLabel = null!;
    private Label _activeItemLabel = null!;

    // Health bar
    private PanelContainer _healthBox = null!;
    private ColorRect _healthFill = null!;
    private Label _healthLabel = null!;

    // Mining progress bar
    private PanelContainer _miningBox = null!;
    private ColorRect _miningFill = null!;

    // Hotbar slots
    private readonly PanelContainer[] _slotPanels = new PanelContainer[InventoryContainer.HotbarSize];
    private readonly TextureRect[] _slotIcons = new TextureRect[InventoryContainer.HotbarSize];
    private readonly Label[] _slotCounts = new Label[InventoryContainer.HotbarSize];
    private readonly ColorRect[] _slotDurabilityBg = new ColorRect[InventoryContainer.HotbarSize];
    private readonly ColorRect[] _slotDurabilityFill = new ColorRect[InventoryContainer.HotbarSize];

    // Death screen overlay
    private Control _deathOverlay = null!;

    private StyleBoxFlat _slotNormalStyle = null!;
    private StyleBoxFlat _slotSelectedStyle = null!;
    private int _selectedSlot;

    public void Initialize(
        IGameSession session,
        Registry<ItemDefinition> items,
        ImageTexture atlasTexture,
        IReadOnlyDictionary<string, int> textureKeyToSlot)
    {
        _session = session;
        _items = items;
        _atlasTexture = atlasTexture;
        _textureKeyToSlot = textureKeyToSlot;

        Layer = 1;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        BuildStatsPanel();
        BuildCrosshair();
        BuildMiningIndicator();
        BuildHealthAndHotbar();
        BuildDeathOverlay();
    }

    private void BuildStatsPanel()
    {
        var statsBox = UIBuilder.CreatePixelBox(
            _root,
            new Vector2(12, 12),
            new Color(0.08f, 0.09f, 0.11f, 0.85f),
            new Color(0.55f, 0.58f, 0.64f, 0.95f),
            10, 6);
        _statsLabel = UIBuilder.CreatePixelLabel(
            statsBox,
            "XYZ: 0.00 / 0.00 / 0.00\nCHUNK: 0, 0, 0\nFPS: 60 | FLY: OFF",
            14);
    }

    private void BuildCrosshair()
    {
        AddCrosshairBar(-9, 9, -2, 2, new Color(0f, 0f, 0f, 0.85f));
        AddCrosshairBar(-2, 2, -9, 9, new Color(0f, 0f, 0f, 0.85f));
        AddCrosshairBar(-8, 8, -1, 1, new Color(1f, 1f, 1f, 0.95f));
        AddCrosshairBar(-1, 1, -8, 8, new Color(1f, 1f, 1f, 0.95f));
    }

    private void AddCrosshairBar(float left, float right, float top, float bottom, Color color)
    {
        var bar = new ColorRect
        {
            Color = color,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = left,
            OffsetRight = right,
            OffsetTop = top,
            OffsetBottom = bottom,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _root.AddChild(bar);
    }

    private void BuildMiningIndicator()
    {
        _miningBox = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -60,
            OffsetRight = 60,
            OffsetTop = 18,
            OffsetBottom = 28,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _miningBox.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.06f, 0.06f, 0.08f, 0.9f),
            new Color(0.75f, 0.78f, 0.84f, 0.95f),
            1, 2, 2));
        _root.AddChild(_miningBox);

        var holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _miningBox.AddChild(holder);

        _miningFill = new ColorRect
        {
            Color = new Color(0.95f, 0.75f, 0.2f, 1f),
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        holder.AddChild(_miningFill);
    }

    private void BuildHealthAndHotbar()
    {
        _slotNormalStyle = UIBuilder.CreatePixelPanelStyle(
            new Color(0.10f, 0.11f, 0.14f, 0.88f),
            new Color(0.45f, 0.48f, 0.55f, 0.95f),
            2, 4, 4);

        _slotSelectedStyle = UIBuilder.CreatePixelPanelStyle(
            new Color(0.18f, 0.19f, 0.24f, 0.95f),
            new Color(0.95f, 0.80f, 0.30f, 1.0f),
            3, 4, 4);

        // Active item label above health/hotbar
        _activeItemLabel = new Label
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -180,
            OffsetRight = 180,
            OffsetTop = -114,
            OffsetBottom = -94,
            HorizontalAlignment = HorizontalAlignment.Center,
            Text = string.Empty,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _activeItemLabel.AddThemeFontSizeOverride("font_size", 13);
        _activeItemLabel.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.8f));
        _activeItemLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.9f));
        _activeItemLabel.AddThemeConstantOverride("shadow_offset_x", 2);
        _activeItemLabel.AddThemeConstantOverride("shadow_offset_y", 2);
        _root.AddChild(_activeItemLabel);

        // Health bar
        _healthBox = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -225,
            OffsetRight = -25,
            OffsetTop = -90,
            OffsetBottom = -70,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _healthBox.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.12f, 0.05f, 0.05f, 0.9f),
            new Color(0.75f, 0.25f, 0.25f, 0.95f),
            2, 2, 2));
        _root.AddChild(_healthBox);

        var healthHolder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _healthBox.AddChild(healthHolder);

        _healthFill = new ColorRect
        {
            Color = new Color(0.85f, 0.18f, 0.18f, 1f),
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        healthHolder.AddChild(_healthFill);

        _healthLabel = new Label
        {
            Text = "HP: 20 / 20",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _healthLabel.AddThemeFontSizeOverride("font_size", 11);
        _healthLabel.AddThemeColorOverride("font_color", Colors.White);
        healthHolder.AddChild(_healthLabel);

        // 9-slot hotbar
        const int slotSize = 46;
        const int gap = 4;
        int totalWidth = InventoryContainer.HotbarSize * slotSize + (InventoryContainer.HotbarSize - 1) * gap;
        int startX = -totalWidth / 2;

        for (int i = 0; i < InventoryContainer.HotbarSize; i++)
        {
            int x = startX + i * (slotSize + gap);
            var panel = new PanelContainer
            {
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 1f,
                AnchorBottom = 1f,
                OffsetLeft = x,
                OffsetRight = x + slotSize,
                OffsetTop = -62,
                OffsetBottom = -62 + slotSize,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            panel.AddThemeStyleboxOverride("panel", i == 0 ? _slotSelectedStyle : _slotNormalStyle);
            _root.AddChild(panel);
            _slotPanels[i] = panel;

            var inner = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            panel.AddChild(inner);

            var icon = new TextureRect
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
            inner.AddChild(icon);
            _slotIcons[i] = icon;

            var countLabel = new Label
            {
                AnchorLeft = 0f,
                AnchorRight = 1f,
                AnchorTop = 0f,
                AnchorBottom = 1f,
                OffsetRight = -2,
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
            inner.AddChild(countLabel);
            _slotCounts[i] = countLabel;

            var durBg = new ColorRect
            {
                Color = new Color(0.05f, 0.05f, 0.05f, 0.95f),
                AnchorLeft = 0.1f,
                AnchorRight = 0.9f,
                AnchorTop = 0.88f,
                AnchorBottom = 0.96f,
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            inner.AddChild(durBg);
            _slotDurabilityBg[i] = durBg;

            var durFill = new ColorRect
            {
                Color = new Color(0.2f, 0.9f, 0.25f, 1f),
                AnchorLeft = 0f,
                AnchorRight = 1f,
                AnchorTop = 0f,
                AnchorBottom = 1f,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            durBg.AddChild(durFill);
            _slotDurabilityFill[i] = durFill;
        }
    }

    private void BuildDeathOverlay()
    {
        _deathOverlay = new Control
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _deathOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_deathOverlay);

        var backdrop = new ColorRect
        {
            Color = new Color(0.35f, 0.04f, 0.04f, 0.65f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _deathOverlay.AddChild(backdrop);

        var dialog = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -160,
            OffsetRight = 160,
            OffsetTop = -70,
            OffsetBottom = 70
        };
        dialog.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.08f, 0.08f, 0.10f, 0.95f),
            new Color(0.85f, 0.25f, 0.25f, 1f),
            3, 16, 14));
        _deathOverlay.AddChild(dialog);

        var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vbox.AddThemeConstantOverride("separation", 14);
        dialog.AddChild(vbox);

        var title = UIBuilder.CreatePixelLabel(vbox, "ВЫ ПОГИБЛИ", 20, new Color(1f, 0.35f, 0.35f));
        title.HorizontalAlignment = HorizontalAlignment.Center;

        var respawnBtn = new Button
        {
            Text = "Возродиться",
            CustomMinimumSize = new Vector2(180, 36)
        };
        respawnBtn.AddThemeFontSizeOverride("font_size", 15);
        respawnBtn.Pressed += () =>
        {
            _deathOverlay.Visible = false;
            Input.MouseMode = Input.MouseModeEnum.Captured;
            _session.SendCommand(new RespawnCommand());
        };
        vbox.AddChild(respawnBtn);
    }

    public void UpdateHotbar(ItemStack[] slots, int selectedSlot)
    {
        _selectedSlot = selectedSlot;

        for (int i = 0; i < InventoryContainer.HotbarSize; i++)
        {
            _slotPanels[i].AddThemeStyleboxOverride("panel", i == selectedSlot ? _slotSelectedStyle : _slotNormalStyle);

            ItemStack stack = i < slots.Length ? slots[i] : ItemStack.Empty;
            if (stack.IsEmpty || stack.RuntimeItemId >= (uint)_items.Count)
            {
                _slotIcons[i].Visible = false;
                _slotCounts[i].Visible = false;
                _slotDurabilityBg[i].Visible = false;
                continue;
            }

            ItemDefinition def = _items.Get(stack.RuntimeItemId);
            _slotIcons[i].Texture = CreateSlotAtlasTexture(def.IconTextureKey);
            _slotIcons[i].Visible = true;

            if (stack.Count > 1)
            {
                _slotCounts[i].Text = stack.Count.ToString();
                _slotCounts[i].Visible = true;
            }
            else
            {
                _slotCounts[i].Visible = false;
            }

            if (def.MaxDurability > 0 && stack.Durability < def.MaxDurability)
            {
                float ratio = Mathf.Clamp((float)stack.Durability / def.MaxDurability, 0f, 1f);
                _slotDurabilityBg[i].Visible = true;
                _slotDurabilityFill[i].AnchorRight = ratio;
                _slotDurabilityFill[i].Color = ratio > 0.5f
                    ? new Color(0.2f, 0.9f, 0.25f)
                    : (ratio > 0.2f ? new Color(0.95f, 0.75f, 0.15f) : new Color(0.95f, 0.2f, 0.2f));
            }
            else
            {
                _slotDurabilityBg[i].Visible = false;
            }
        }
    }

    public void SetSelectedBlock(string blockId)
    {
        if (_activeItemLabel != null)
        {
            _activeItemLabel.Text = blockId == "core:air" ? string.Empty : blockId;
        }
    }

    public void ShowDeathScreen()
    {
        if (_deathOverlay != null)
        {
            _deathOverlay.Visible = true;
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    public void UpdateTelemetry(
        WorldEntityPos pos,
        float yaw,
        float pitch,
        VoxelHit hit,
        int fps,
        bool isFlying,
        bool isCreative,
        float miningProgress,
        float health = 20f,
        float maxHealth = 20f)
    {
        if (_statsLabel == null)
            return;

        var chunk = pos.ToBlockPos().ChunkCoord;
        string hitStr = hit.Hit
            ? $"{hit.BlockPos.X}, {hit.BlockPos.Y}, {hit.BlockPos.Z} (N: {hit.Normal.X},{hit.Normal.Y},{hit.Normal.Z})"
            : "none";
        string modeStr = isCreative ? "CREATIVE" : "SURVIVAL";
        _statsLabel.Text =
            $"XYZ: {pos.X:F2} / {pos.Y:F2} / {pos.Z:F2}\n" +
            $"CHUNK: {chunk.Cx}, {chunk.Cy}, {chunk.Cz}\n" +
            $"PITCH: {pitch:F2} | YAW: {yaw:F2}\n" +
            $"HIT: {hitStr}\n" +
            $"FPS: {fps} | FLY: {(isFlying ? "ON" : "OFF")} | {modeStr}";

        if (_healthBox != null)
        {
            _healthBox.Visible = !isCreative;
            if (!isCreative)
            {
                float ratio = maxHealth > 0f ? Mathf.Clamp(health / maxHealth, 0f, 1f) : 0f;
                _healthFill.AnchorRight = ratio;
                _healthLabel.Text = $"HP: {Mathf.CeilToInt(health)} / {Mathf.CeilToInt(maxHealth)}";
            }
        }

        if (_miningBox != null)
        {
            bool showMining = !isCreative && miningProgress > 0.001f && miningProgress < 1f;
            _miningBox.Visible = showMining;
            if (showMining)
            {
                _miningFill.AnchorRight = Mathf.Clamp(miningProgress, 0f, 1f);
            }
        }
    }

    private AtlasTexture CreateSlotAtlasTexture(string textureKey)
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
