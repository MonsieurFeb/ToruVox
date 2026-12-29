using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public partial class GameHud : CanvasLayer
    {
        // Events for GameBootstrap
        public event Action OnPlayPressed;
        public event Action OnOpenInventoryPressed;
        public event Action OnOpenSaveModalPressed;
        public event Action OnNewWorldPressed;

        // UI Elements
        private Control _root;
        private PanelContainer _statsBox;
        private Label _statsLabel;
        private HBoxContainer _actionBar;
        private Button _inventoryButton;
        private Button _saveButton;
        private Button _newWorldButton;
        private ColorRect _crosshairH;
        private ColorRect _crosshairV;
        private ProgressBar _miningProgressBar;
        private Label _interactionHintLabel;
        private PanelContainer _hotbarWrapper;
        private HBoxContainer _hotbarContainer;
        private TextureRect[] _hotbarIcons;
        private Label[] _hotbarCounts;
        private ColorRect[] _hotbarDurabilityBars;
        private Button[] _hotbarSlots;
        private Control _startOverlay;
        private Button _playButton;
        private Control _touchControls;

        // State
        private InventorySystem _inventory;
        private PlayerController _player;
        private Dictionary<int, ImageTexture> _itemIcons;

        public override void _Ready()
        {
            Layer = 1;
            _root = new Control();
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.MouseFilter = Control.MouseFilterEnum.Ignore;
            AddChild(_root);

            BuildUI();
            SetHudControlsEnabled(false);
        }

        public void Initialize(InventorySystem inventory, PlayerController player, Dictionary<int, ImageTexture> itemIcons)
        {
            _inventory = inventory;
            _player = player;
            _itemIcons = itemIcons;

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

        public void RefreshHotbar()
        {
            if (_inventory == null || _hotbarSlots == null) return;

            for (int i = 0; i < InventorySystem.HotbarSize; i++)
            {
                var stack = _inventory.HotbarSlots[i];

                if (stack != null && stack.Id > 0)
                {
                    if (_itemIcons != null && _itemIcons.TryGetValue(stack.Id, out var texture))
                    {
                        _hotbarIcons[i].Texture = texture;
                        _hotbarIcons[i].Visible = true;
                    }
                    else
                    {
                        _hotbarIcons[i].Visible = false;
                    }

                    bool isTool = ItemRegistry.IsToolItem(stack.Id);
                    if (isTool && stack.Count <= 1)
                    {
                        _hotbarCounts[i].Visible = false;
                    }
                    else
                    {
                        _hotbarCounts[i].Text = stack.Count.ToString();
                        _hotbarCounts[i].Visible = true;
                    }

                    float? ratio = _inventory.GetStackDurabilityRatio(stack);
                    if (ratio.HasValue && ratio.Value < 1f)
                    {
                        _hotbarDurabilityBars[i].Visible = true;
                        _hotbarDurabilityBars[i].Size = new Vector2(36f * ratio.Value, 3f);

                        if (ratio.Value > 0.5f)
                            _hotbarDurabilityBars[i].Color = new Color("#4ade80");
                        else if (ratio.Value > 0.25f)
                            _hotbarDurabilityBars[i].Color = new Color("#facc15");
                        else
                            _hotbarDurabilityBars[i].Color = new Color("#ef4444");
                    }
                    else
                    {
                        _hotbarDurabilityBars[i].Visible = false;
                    }
                }
                else
                {
                    _hotbarIcons[i].Visible = false;
                    _hotbarCounts[i].Visible = false;
                    _hotbarDurabilityBars[i].Visible = false;
                }

                bool selected = (i == _inventory.SelectedSlotIndex);
                var slotStyle = new StyleBoxFlat
                {
                    BgColor = selected ? new Color(0.28f, 0.34f, 0.44f, 0.85f) : new Color(0.08f, 0.1f, 0.14f, 0.72f),
                    BorderColor = selected ? Colors.White : new Color(1f, 1f, 1f, 0.3f),
                    BorderWidthLeft = selected ? 2 : 1,
                    BorderWidthRight = selected ? 2 : 1,
                    BorderWidthTop = selected ? 2 : 1,
                    BorderWidthBottom = selected ? 2 : 1,
                    CornerRadiusTopLeft = 6,
                    CornerRadiusTopRight = 6,
                    CornerRadiusBottomLeft = 6,
                    CornerRadiusBottomRight = 6
                };
                _hotbarSlots[i].AddThemeStyleboxOverride("normal", slotStyle);
                _hotbarSlots[i].AddThemeStyleboxOverride("hover", slotStyle);
                _hotbarSlots[i].AddThemeStyleboxOverride("pressed", slotStyle);
            }
        }

        public void SetHudControlsEnabled(bool enabled)
        {
            if (_inventoryButton != null) _inventoryButton.Disabled = !enabled;
            if (_saveButton != null) _saveButton.Disabled = !enabled;
            if (_newWorldButton != null) _newWorldButton.Disabled = !enabled;

            if (_touchControls != null)
            {
                _touchControls.Visible = enabled && DisplayServer.IsTouchscreenAvailable();
            }

            if (_startOverlay != null)
            {
                _startOverlay.Visible = !enabled;
                _startOverlay.MouseFilter = enabled ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
            }

            if (!enabled && _playButton != null)
            {
                _playButton.Text = "Продолжить";
            }
        }

        private void BuildUI()
        {
            // 1. Top-left stats box
            _statsBox = new PanelContainer
            {
                Position = new Vector2(12, 12),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            var statsStyle = new StyleBoxFlat
            {
                BgColor = new Color(0f, 0f, 0f, 0.55f),
                BorderColor = new Color(1f, 1f, 1f, 0.25f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8,
                ContentMarginLeft = 10,
                ContentMarginRight = 10,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
            _statsBox.AddThemeStyleboxOverride("panel", statsStyle);
            _root.AddChild(_statsBox);

            _statsLabel = new Label
            {
                Text = "XYZ: 0.0, 0.0, 0.0\nFPS: 60"
            };
            _statsLabel.AddThemeFontSizeOverride("font_size", 13);
            _statsBox.AddChild(_statsLabel);

            // 2. Top-right action bar (grows left from top-right corner)
            _actionBar = new HBoxContainer
            {
                AnchorLeft = 1.0f,
                AnchorRight = 1.0f,
                AnchorTop = 0.0f,
                AnchorBottom = 0.0f,
                OffsetLeft = -330,
                OffsetRight = -12,
                OffsetTop = 12,
                OffsetBottom = 48,
                Alignment = BoxContainer.AlignmentMode.End
            };
            _actionBar.AddThemeConstantOverride("separation", 6);
            _root.AddChild(_actionBar);

            _inventoryButton = CreateHudButton("Инвентарь (E)", () => OnOpenInventoryPressed?.Invoke());
            _actionBar.AddChild(_inventoryButton);

            _saveButton = CreateHudButton("Код мира", () => OnOpenSaveModalPressed?.Invoke());
            _actionBar.AddChild(_saveButton);

            _newWorldButton = CreateHudButton("Новый", () => OnNewWorldPressed?.Invoke());
            _actionBar.AddChild(_newWorldButton);

            // 3. Center crosshair (properly centered with negative offsets)
            _crosshairH = new ColorRect
            {
                Color = new Color(1f, 1f, 1f, 0.88f),
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 0.5f,
                AnchorBottom = 0.5f,
                OffsetLeft = -9,
                OffsetRight = 9,
                OffsetTop = -1,
                OffsetBottom = 1,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _root.AddChild(_crosshairH);

            _crosshairV = new ColorRect
            {
                Color = new Color(1f, 1f, 1f, 0.88f),
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 0.5f,
                AnchorBottom = 0.5f,
                OffsetLeft = -1,
                OffsetRight = 1,
                OffsetTop = -9,
                OffsetBottom = 9,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _root.AddChild(_crosshairV);

            // 4. Mining progress bar & interaction hint below crosshair
            _miningProgressBar = new ProgressBar
            {
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 0.5f,
                AnchorBottom = 0.5f,
                OffsetLeft = -45,
                OffsetRight = 45,
                OffsetTop = 18,
                OffsetBottom = 26,
                ShowPercentage = false,
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _root.AddChild(_miningProgressBar);

            _interactionHintLabel = new Label
            {
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 0.5f,
                AnchorBottom = 0.5f,
                OffsetLeft = -140,
                OffsetRight = 140,
                OffsetTop = 28,
                OffsetBottom = 50,
                HorizontalAlignment = HorizontalAlignment.Center,
                Modulate = new Color(0.99f, 0.88f, 0.28f),
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _interactionHintLabel.AddThemeFontSizeOverride("font_size", 13);
            _root.AddChild(_interactionHintLabel);

            // 5. Bottom-center hotbar (7 slots)
            _hotbarWrapper = new PanelContainer
            {
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 1.0f,
                AnchorBottom = 1.0f,
                OffsetLeft = -176,
                OffsetRight = 176,
                OffsetTop = -66,
                OffsetBottom = -12
            };
            var hbBgStyle = new StyleBoxFlat
            {
                BgColor = new Color(0f, 0f, 0f, 0.55f),
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 5,
                ContentMarginBottom = 5
            };
            _hotbarWrapper.AddThemeStyleboxOverride("panel", hbBgStyle);
            _root.AddChild(_hotbarWrapper);

            _hotbarContainer = new HBoxContainer();
            _hotbarContainer.AddThemeConstantOverride("separation", 5);
            _hotbarWrapper.AddChild(_hotbarContainer);

            _hotbarSlots = new Button[InventorySystem.HotbarSize];
            _hotbarIcons = new TextureRect[InventorySystem.HotbarSize];
            _hotbarCounts = new Label[InventorySystem.HotbarSize];
            _hotbarDurabilityBars = new ColorRect[InventorySystem.HotbarSize];

            for (int i = 0; i < InventorySystem.HotbarSize; i++)
            {
                int capturedIdx = i;
                var slotBtn = new Button
                {
                    CustomMinimumSize = new Vector2(44, 44),
                    FocusMode = Control.FocusModeEnum.None
                };
                slotBtn.Pressed += () => _inventory?.SelectSlot(capturedIdx);
                _hotbarContainer.AddChild(slotBtn);
                _hotbarSlots[i] = slotBtn;

                var numLbl = new Label
                {
                    Text = (i + 1).ToString(),
                    Position = new Vector2(4, 1),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                numLbl.AddThemeFontSizeOverride("font_size", 10);
                slotBtn.AddChild(numLbl);

                var icon = new TextureRect
                {
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    Position = new Vector2(8, 8),
                    Size = new Vector2(28, 28),
                    Visible = false,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                slotBtn.AddChild(icon);
                _hotbarIcons[i] = icon;

                var countLbl = new Label
                {
                    Position = new Vector2(2, 24),
                    Size = new Vector2(39, 16),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Visible = false,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                countLbl.AddThemeFontSizeOverride("font_size", 11);
                slotBtn.AddChild(countLbl);
                _hotbarCounts[i] = countLbl;

                var durBg = new ColorRect
                {
                    Color = new Color(0f, 0f, 0f, 0.8f),
                    Position = new Vector2(4, 38),
                    Size = new Vector2(36, 3),
                    Visible = false,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                slotBtn.AddChild(durBg);

                var durFill = new ColorRect
                {
                    Color = new Color("#4ade80"),
                    Position = Vector2.Zero,
                    Size = new Vector2(36, 3),
                    Visible = false,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                durBg.AddChild(durFill);
                _hotbarDurabilityBars[i] = durFill;
            }

            // 6. Mobile touch controls (only visible on touchscreen devices)
            if (DisplayServer.IsTouchscreenAvailable())
            {
                _touchControls = new Control
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                _touchControls.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                _root.AddChild(_touchControls);

                var dpad = new Control
                {
                    AnchorLeft = 0f,
                    AnchorRight = 0f,
                    AnchorTop = 1f,
                    AnchorBottom = 1f,
                    OffsetLeft = 16,
                    OffsetRight = 148,
                    OffsetTop = -210,
                    OffsetBottom = -78,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                _touchControls.AddChild(dpad);

                var btnW = CreateTouchButton("W", () => _player.MoveForward = true, () => _player.MoveForward = false);
                btnW.Position = new Vector2(44, 0);
                dpad.AddChild(btnW);

                var btnA = CreateTouchButton("A", () => _player.MoveLeft = true, () => _player.MoveLeft = false);
                btnA.Position = new Vector2(0, 44);
                dpad.AddChild(btnA);

                var btnS = CreateTouchButton("S", () => _player.MoveBackward = true, () => _player.MoveBackward = false);
                btnS.Position = new Vector2(44, 88);
                dpad.AddChild(btnS);

                var btnD = CreateTouchButton("D", () => _player.MoveRight = true, () => _player.MoveRight = false);
                btnD.Position = new Vector2(88, 44);
                dpad.AddChild(btnD);

                var actionPad = new VBoxContainer
                {
                    AnchorLeft = 1f,
                    AnchorRight = 1f,
                    AnchorTop = 1f,
                    AnchorBottom = 1f,
                    OffsetLeft = -106,
                    OffsetRight = -16,
                    OffsetTop = -220,
                    OffsetBottom = -78
                };
                actionPad.AddThemeConstantOverride("separation", 8);
                _touchControls.AddChild(actionPad);

                actionPad.AddChild(CreateTouchButton("Прыжок", () => _player.JumpPressed = true, () => _player.JumpPressed = false, 88, 42));
                actionPad.AddChild(CreateTouchButton("Ломать", () => _player.TriggerPrimaryActionDown(), () => _player.TriggerPrimaryActionUp(), 88, 42));
                actionPad.AddChild(CreateTouchButton("Ставить", () => _player.TriggerSecondaryAction(), null, 88, 42));
            }

            // 7. Start / Pause Overlay
            _startOverlay = new Control
            {
                Visible = true,
                MouseFilter = Control.MouseFilterEnum.Stop
            };
            _startOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(_startOverlay);

            var overlayBg = new ColorRect
            {
                Color = new Color(0f, 0f, 0f, 0.68f),
                MouseFilter = Control.MouseFilterEnum.Stop
            };
            overlayBg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _startOverlay.AddChild(overlayBg);

            var centerBox = new CenterContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            centerBox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _startOverlay.AddChild(centerBox);

            var menuVBox = new VBoxContainer
            {
                CustomMinimumSize = new Vector2(420, 0),
                Alignment = BoxContainer.AlignmentMode.Center
            };
            menuVBox.AddThemeConstantOverride("separation", 16);
            centerBox.AddChild(menuVBox);

            var titleLbl = new Label
            {
                Text = "TORUVOX",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            titleLbl.AddThemeFontSizeOverride("font_size", 36);
            menuVBox.AddChild(titleLbl);

            var controlsLbl = new Label
            {
                Text = "Исследуйте пещеры, добывайте уголь, железо, золото и алмазы.\nWASD — ходьба • Пробел — прыжок • Esc — пауза\nE — инвентарь/крафт • 1–7 / Колёсико — хотбар",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            controlsLbl.AddThemeFontSizeOverride("font_size", 14);
            menuVBox.AddChild(controlsLbl);

            _playButton = new Button
            {
                Text = "Играть",
                CustomMinimumSize = new Vector2(200, 48),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
            };
            _playButton.AddThemeFontSizeOverride("font_size", 18);
            var playStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.086f, 0.639f, 0.29f),
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8
            };
            _playButton.AddThemeStyleboxOverride("normal", playStyle);
            _playButton.Pressed += () => OnPlayPressed?.Invoke();
            menuVBox.AddChild(_playButton);
        }

        private Button CreateHudButton(string text, Action onClick)
        {
            var btn = new Button
            {
                Text = text,
                CustomMinimumSize = new Vector2(0, 34),
                FocusMode = Control.FocusModeEnum.None
            };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0f, 0f, 0f, 0.55f),
                BorderColor = new Color(1f, 1f, 1f, 0.55f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8,
                ContentMarginLeft = 10,
                ContentMarginRight = 10
            };
            btn.AddThemeStyleboxOverride("normal", style);
            btn.Pressed += onClick;
            return btn;
        }

        private Button CreateTouchButton(string text, Action onDown, Action onUp = null, int w = 42, int h = 42)
        {
            var btn = new Button
            {
                Text = text,
                CustomMinimumSize = new Vector2(w, h),
                Size = new Vector2(w, h),
                FocusMode = Control.FocusModeEnum.None
            };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(1f, 1f, 1f, 0.28f),
                BorderColor = new Color(1f, 1f, 1f, 0.6f),
                BorderWidthLeft = 2,
                BorderWidthRight = 2,
                BorderWidthTop = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8
            };
            btn.AddThemeStyleboxOverride("normal", style);
            if (onDown != null) btn.ButtonDown += onDown;
            if (onUp != null) btn.ButtonUp += onUp;
            return btn;
        }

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
}
