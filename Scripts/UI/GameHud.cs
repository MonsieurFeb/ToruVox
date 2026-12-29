using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox;

/// <summary>Main HUD layer: stats, action buttons, crosshair, mining bar, and delegates hotbar/overlays.</summary>
public partial class GameHud : CanvasLayer
{
    public event Action OnPlayPressed;
    public event Action OnOpenInventoryPressed;
    public event Action OnOpenSaveModalPressed;
    public event Action OnNewWorldPressed;

    private Control _root = null!;
    private Label _statsLabel = null!;
    private Button _inventoryButton = null!;
    private Button _saveButton = null!;
    private Button _newWorldButton = null!;
    private ProgressBar _miningProgressBar = null!;
    private Label _interactionHintLabel = null!;

    private readonly HudHotbarWidget _hotbar = new();
    private readonly HudOverlaysBuilder _overlays = new();

    private InventorySystem _inventory;
    private PlayerController _player;

    public override void _Ready()
    {
        Layer = 1;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        BuildMainHud();
        _hotbar.Build(_root);
        _overlays.BuildStartOverlay(_root, () => OnPlayPressed?.Invoke());
        SetHudControlsEnabled(false);
    }

    public void Initialize(InventorySystem inventory, PlayerController player, Dictionary<int, ImageTexture> itemIcons)
    {
        _inventory = inventory;
        _player = player;

        _hotbar.Initialize(_inventory, itemIcons);
        _overlays.BuildTouchControls(_root, _player);

        _inventory.OnInventoryChanged += RefreshHotbar;
        _inventory.OnSelectedSlotChanged += _ => RefreshHotbar();
        _player.OnMiningProgressChanged += UpdateMiningProgress;
        _player.OnInteractHintChanged += UpdateInteractionHint;

        RefreshHotbar();
    }

    public void UpdateStats(Vector3 playerPos, int fps)
    {
        if (_statsLabel != null)
            _statsLabel.Text = $"XYZ: {playerPos.X:F1}, {playerPos.Y:F1}, {playerPos.Z:F1}\nFPS: {fps}";
    }

    public void RefreshHotbar() => _hotbar.Refresh();

    public void SetHudControlsEnabled(bool enabled)
    {
        if (_inventoryButton != null) _inventoryButton.Disabled = !enabled;
        if (_saveButton != null) _saveButton.Disabled = !enabled;
        if (_newWorldButton != null) _newWorldButton.Disabled = !enabled;
        _overlays.SetControlsEnabled(enabled);
    }

    private void BuildMainHud()
    {
        // 1. Top-left stats box
        var statsBox = new PanelContainer { Position = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
        statsBox.AddThemeStyleboxOverride("panel", CreatePanelStyle(new Color(0f, 0f, 0f, 0.55f), new Color(1f, 1f, 1f, 0.25f), 8, 10, 6));
        _root.AddChild(statsBox);

        _statsLabel = new Label { Text = "XYZ: 0.0, 0.0, 0.0\nFPS: 60" };
        _statsLabel.AddThemeFontSizeOverride("font_size", 13);
        statsBox.AddChild(_statsLabel);

        // 2. Top-right action bar
        var actionBar = new HBoxContainer
        {
            AnchorLeft = 1f, AnchorRight = 1f, AnchorTop = 0f, AnchorBottom = 0f,
            OffsetLeft = -330, OffsetRight = -12, OffsetTop = 12, OffsetBottom = 48,
            Alignment = BoxContainer.AlignmentMode.End
        };
        actionBar.AddThemeConstantOverride("separation", 6);
        _root.AddChild(actionBar);

        _inventoryButton = CreateHudButton("Инвентарь (E)", () => OnOpenInventoryPressed?.Invoke());
        _saveButton = CreateHudButton("Код мира", () => OnOpenSaveModalPressed?.Invoke());
        _newWorldButton = CreateHudButton("Новый", () => OnNewWorldPressed?.Invoke());
        actionBar.AddChild(_inventoryButton);
        actionBar.AddChild(_saveButton);
        actionBar.AddChild(_newWorldButton);

        // 3. Center crosshair
        AddCrosshairBar(-9, 9, -1, 1);
        AddCrosshairBar(-1, 1, -9, 9);

        // 4. Mining progress & interaction hint
        _miningProgressBar = new ProgressBar
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -45, OffsetRight = 45, OffsetTop = 18, OffsetBottom = 26,
            ShowPercentage = false, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _root.AddChild(_miningProgressBar);

        _interactionHintLabel = new Label
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -140, OffsetRight = 140, OffsetTop = 28, OffsetBottom = 50,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(0.99f, 0.88f, 0.28f),
            Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _interactionHintLabel.AddThemeFontSizeOverride("font_size", 13);
        _root.AddChild(_interactionHintLabel);
    }

    private void AddCrosshairBar(float left, float right, float top, float bottom)
    {
        var bar = new ColorRect
        {
            Color = new Color(1f, 1f, 1f, 0.88f),
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = left, OffsetRight = right, OffsetTop = top, OffsetBottom = bottom,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _root.AddChild(bar);
    }

    private static Button CreateHudButton(string text, Action onClick)
    {
        var btn = new Button { Text = text, CustomMinimumSize = new Vector2(0, 34), FocusMode = Control.FocusModeEnum.None };
        btn.AddThemeStyleboxOverride("normal", CreatePanelStyle(new Color(0f, 0f, 0f, 0.55f), new Color(1f, 1f, 1f, 0.55f), 8, 10, 0));
        btn.Pressed += onClick;
        return btn;
    }

    private static StyleBoxFlat CreatePanelStyle(Color bg, Color border, int radius, int marginH, int marginV) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        ContentMarginLeft = marginH, ContentMarginRight = marginH,
        ContentMarginTop = marginV, ContentMarginBottom = marginV
    };

    private void UpdateMiningProgress(float progress)
    {
        if (_miningProgressBar == null) return;
        _miningProgressBar.Visible = progress > 0f;
        _miningProgressBar.Value = progress * 100f;
    }

    private void UpdateInteractionHint(string hint)
    {
        if (_interactionHintLabel == null) return;
        _interactionHintLabel.Visible = !string.IsNullOrEmpty(hint);
        _interactionHintLabel.Text = hint;
    }
}
