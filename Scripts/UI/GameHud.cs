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
        private HBoxContainer _hotbarContainer;
        private TextureRect[] _hotbarIcons;
        private Label[] _hotbarCounts;
        private ColorRect[] _hotbarDurabilityBars;
        private Button[] _hotbarSlots;
        private VBoxContainer _startOverlay;
        private Label _titleLabel;
        private Label _controlsLabel;
        private Button _playButton;
        private VBoxContainer _touchControls;
        private HBoxContainer _dpadContainer;
        private Button _upButton;
        private Button _leftButton;
        private Button _downButton;
        private Button _rightButton;
        private VBoxContainer _actionPadContainer;
        private Button _jumpButton;
        private Button _mineButton;
        private Button _placeButton;

        // State
        private InventorySystem _inventory;
        private PlayerController _player;
        private Dictionary<int, ImageTexture> _itemIcons;

        public override void _Ready()
        {
            // Create root control that fills the screen
            _root = new Control();
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.MouseFilter = Control.MouseFilterEnum.Ignore;
            AddChild(_root);

            // Build UI elements
            BuildUI();
        }

        public void Initialize(InventorySystem inventory, PlayerController player, Dictionary<int, ImageTexture> itemIcons)
        {
            _inventory = inventory;
            _player = player;
            _itemIcons = itemIcons;

            // Subscribe to events
            _inventory.OnInventoryChanged += RefreshHotbar;
            _inventory.OnSelectedSlotChanged += (index) => RefreshHotbar();
            _player.OnMiningProgressChanged += UpdateMiningProgress;
            _player.OnInteractHintChanged += UpdateInteractionHint;

            // Initialize hotbar
            RefreshHotbar();
        }

        public void UpdateStats(Vector3 playerPos, int fps)
        {
            _statsLabel.Text = $"XYZ: {playerPos.X:F1}, {playerPos.Y:F1}, {playerPos.Z:F1}\nFPS: {fps}";
        }

        public void RefreshHotbar()
        {
            if (_inventory == null) return;

            for (int i = 0; i < InventorySystem.HotbarSize; i++)
            {
                var stack = _inventory.HotbarSlots[i];
                
                // Update icon
                if (stack != null && stack.Id > 0)
                {
                    if (_itemIcons.TryGetValue(stack.Id, out var texture))
                    {
                        _hotbarIcons[i].Texture = texture;
                        _hotbarIcons[i].Visible = true;
                    }
                    else
                    {
                        _hotbarIcons[i].Visible = false;
                    }

                    // Update count label (hide if <= 1 for tools)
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

                    // Update durability bar
                    float? ratio = _inventory.GetStackDurabilityRatio(stack);
                    if (ratio.HasValue)
                    {
                        _hotbarDurabilityBars[i].Visible = true;
                        _hotbarDurabilityBars[i].CustomMinimumSize = new Vector2(40, 4);
                        _hotbarDurabilityBars[i].Size = new Vector2(40 * ratio.Value, 4);

                        // Set color based on durability
                        if (ratio.Value > 0.5f)
                        {
                            _hotbarDurabilityBars[i].SelfModulate = new Color("#4ade80");
                        }
                        else if (ratio.Value > 0.25f)
                        {
                            _hotbarDurabilityBars[i].SelfModulate = new Color("#facc15");
                        }
                        else
                        {
                            _hotbarDurabilityBars[i].SelfModulate = new Color("#ef4444");
                        }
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

                // Update active slot highlight
                if (i == _inventory.SelectedSlotIndex)
                {
                    // Use theme overrides for styling
                    var normalStyle = new StyleBoxFlat();
                    normalStyle.BgColor = new Color(0.5f, 0.5f, 0.5f);
                    _hotbarSlots[i].AddThemeStyleboxOverride("normal", normalStyle);
                }
                else
                {
                    var normalStyle = new StyleBoxFlat();
                    normalStyle.BgColor = new Color(0, 0, 0, 0);
                    _hotbarSlots[i].AddThemeStyleboxOverride("normal", normalStyle);
                }
            }
        }

        public void SetHudControlsEnabled(bool enabled)
        {
            // Enable/disable top HUD buttons
            _inventoryButton.Disabled = !enabled;
            _saveButton.Disabled = !enabled;
            _newWorldButton.Disabled = !enabled;

            // Enable/disable touch controls
            if (_touchControls != null)
            {
                _touchControls.Visible = enabled;
            }

            // Hide start overlay when enabled
            if (_startOverlay != null)
            {
                _startOverlay.Visible = false;
            }
        }

        private void BuildUI()
        {
            // Top-left stats box
            _statsBox = new PanelContainer();
            _statsBox.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
            _statsBox.CustomMinimumSize = new Vector2(200, 50);
            var panelStyle = new StyleBoxFlat();
            panelStyle.BgColor = new Color(0, 0, 0, 0.6f);
            _statsBox.AddThemeStyleboxOverride("panel", panelStyle);
            _root.AddChild(_statsBox);

            _statsLabel = new Label();
            _statsLabel.Text = "XYZ: 0.0, 0.0, 0.0\nFPS: 0";
            _statsBox.AddChild(_statsLabel);

            // Top-right action bar
            _actionBar = new HBoxContainer();
            _actionBar.SetAnchorsPreset(Control.LayoutPreset.TopRight);
            _actionBar.CustomMinimumSize = new Vector2(150, 30);
            _root.AddChild(_actionBar);

            _inventoryButton = CreateButton("Инвентарь (E)", () => OnOpenInventoryPressed?.Invoke());
            _actionBar.AddChild(_inventoryButton);

            _saveButton = CreateButton("Код мира", () => OnOpenSaveModalPressed?.Invoke());
            _actionBar.AddChild(_saveButton);

            _newWorldButton = CreateButton("Новый", () => OnNewWorldPressed?.Invoke());
            _actionBar.AddChild(_newWorldButton);

            // Center crosshair
            _crosshairH = new ColorRect();
            _crosshairH.Color = new Color(1, 1, 1);
            _crosshairH.Size = new Vector2(18, 2);
            _crosshairH.AnchorLeft = 0.5f;
            _crosshairH.AnchorRight = 0.5f;
            _crosshairH.AnchorTop = 0.5f;
            _crosshairH.AnchorBottom = 0.5f;
            _crosshairH.MouseFilter = Control.MouseFilterEnum.Ignore;
            _root.AddChild(_crosshairH);

            _crosshairV = new ColorRect();
            _crosshairV.Color = new Color(1, 1, 1);
            _crosshairV.Size = new Vector2(2, 18);
            _crosshairV.AnchorLeft = 0.5f;
            _crosshairV.AnchorRight = 0.5f;
            _crosshairV.AnchorTop = 0.5f;
            _crosshairV.AnchorBottom = 0.5f;
            _crosshairV.MouseFilter = Control.MouseFilterEnum.Ignore;
            _root.AddChild(_crosshairV);

            // Mining progress bar and interaction hint
            _miningProgressBar = new ProgressBar();
            _miningProgressBar.Size = new Vector2(84, 8);
            _miningProgressBar.AnchorLeft = 0.5f;
            _miningProgressBar.AnchorRight = 0.5f;
            _miningProgressBar.AnchorTop = 0.5f;
            _miningProgressBar.AnchorBottom = 0.5f;
            _miningProgressBar.Visible = false;
            _root.AddChild(_miningProgressBar);

            _interactionHintLabel = new Label();
            _interactionHintLabel.Size = new Vector2(200, 30);
            _interactionHintLabel.AnchorLeft = 0.5f;
            _interactionHintLabel.AnchorRight = 0.5f;
            _interactionHintLabel.AnchorTop = 0.5f;
            _interactionHintLabel.AnchorBottom = 0.5f;
            _interactionHintLabel.Visible = false;
            _root.AddChild(_interactionHintLabel);

            // Bottom hotbar
            _hotbarContainer = new HBoxContainer();
            _hotbarContainer.SetAnchorsPreset(Control.LayoutPreset.TopLeft); // Use TopLeft instead of BottomCenter
            _hotbarContainer.AnchorRight = 1.0f; // Align to right edge
            _hotbarContainer.AnchorBottom = 1.0f; // Align to bottom edge
            _hotbarContainer.CustomMinimumSize = new Vector2(308, 44);
            _root.AddChild(_hotbarContainer);

            _hotbarSlots = new Button[InventorySystem.HotbarSize];
            _hotbarIcons = new TextureRect[InventorySystem.HotbarSize];
            _hotbarCounts = new Label[InventorySystem.HotbarSize];
            _hotbarDurabilityBars = new ColorRect[InventorySystem.HotbarSize];

            for (int i = 0; i < InventorySystem.HotbarSize; i++)
            {
                // Slot panel
                var slotPanel = new Button();
                slotPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                slotPanel.CustomMinimumSize = new Vector2(44, 44);
                
                // Create style boxes for different states
                var normalStyle = new StyleBoxFlat();
                normalStyle.BgColor = new Color(0, 0, 0, 0.5f);
                slotPanel.AddThemeStyleboxOverride("normal", normalStyle);
                
                var hoverStyle = new StyleBoxFlat();
                hoverStyle.BgColor = new Color(0.2f, 0.2f, 0.2f, 0.7f);
                slotPanel.AddThemeStyleboxOverride("hover", hoverStyle);
                
                var pressedStyle = new StyleBoxFlat();
                pressedStyle.BgColor = new Color(0.3f, 0.3f, 0.3f, 0.8f);
                slotPanel.AddThemeStyleboxOverride("pressed", pressedStyle);
                
                slotPanel.Pressed += () => _inventory.SelectSlot(i);
                _hotbarContainer.AddChild(slotPanel);
                _hotbarSlots[i] = slotPanel;

                // Slot number label
                var slotNumberLabel = new Label();
                slotNumberLabel.Text = (i + 1).ToString();
                slotNumberLabel.HorizontalAlignment = HorizontalAlignment.Center;
                slotNumberLabel.VerticalAlignment = VerticalAlignment.Top;
                slotNumberLabel.CustomMinimumSize = new Vector2(44, 10);
                slotPanel.AddChild(slotNumberLabel);

                // Icon texture
                var icon = new TextureRect();
                icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
                icon.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
                icon.CustomMinimumSize = new Vector2(28, 28);
                icon.AnchorLeft = 0.5f;
                icon.AnchorRight = 0.5f;
                icon.AnchorTop = 0.5f;
                icon.AnchorBottom = 0.5f;
                slotPanel.AddChild(icon);
                _hotbarIcons[i] = icon;

                // Count label
                var countLabel = new Label();
                countLabel.HorizontalAlignment = HorizontalAlignment.Right;
                countLabel.VerticalAlignment = VerticalAlignment.Bottom;
                countLabel.CustomMinimumSize = new Vector2(30, 15);
                slotPanel.AddChild(countLabel);
                _hotbarCounts[i] = countLabel;

                // Durability bar
                var durabilityBar = new ColorRect();
                durabilityBar.CustomMinimumSize = new Vector2(40, 4);
                durabilityBar.AnchorLeft = 0.5f;
                durabilityBar.AnchorRight = 0.5f;
                durabilityBar.AnchorTop = 1.0f;
                durabilityBar.AnchorBottom = 1.0f;
                durabilityBar.Visible = false;
                slotPanel.AddChild(durabilityBar);
                _hotbarDurabilityBars[i] = durabilityBar;
            }

            // Mobile touch controls
            if (DisplayServer.IsTouchscreenAvailable())
            {
                _touchControls = new VBoxContainer();
                _touchControls.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                _root.AddChild(_touchControls);

                // D-pad container
                _dpadContainer = new HBoxContainer();
                _dpadContainer.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
                _dpadContainer.CustomMinimumSize = new Vector2(100, 100);
                _touchControls.AddChild(_dpadContainer);

                _upButton = CreateTouchButton("W", () => { _player.MoveForward = true; }, () => { _player.MoveForward = false; });
                _dpadContainer.AddChild(_upButton);

                _leftButton = CreateTouchButton("A", () => { _player.MoveLeft = true; }, () => { _player.MoveLeft = false; });
                _dpadContainer.AddChild(_leftButton);

                _downButton = CreateTouchButton("S", () => { _player.MoveBackward = true; }, () => { _player.MoveBackward = false; });
                _dpadContainer.AddChild(_downButton);

                _rightButton = CreateTouchButton("D", () => { _player.MoveRight = true; }, () => { _player.MoveRight = false; });
                _dpadContainer.AddChild(_rightButton);

                // Action pad container
                _actionPadContainer = new VBoxContainer();
                _actionPadContainer.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
                _actionPadContainer.CustomMinimumSize = new Vector2(100, 100);
                _touchControls.AddChild(_actionPadContainer);

                _jumpButton = CreateTouchButton("Прыжок", () => { _player.JumpPressed = true; }, () => { _player.JumpPressed = false; });
                _actionPadContainer.AddChild(_jumpButton);

                _mineButton = CreateTouchButton("Ломать", () => { _player.TriggerPrimaryActionDown(); }, () => { _player.TriggerPrimaryActionUp(); });
                _actionPadContainer.AddChild(_mineButton);

                _placeButton = CreateTouchButton("Ставить", () => { _player.TriggerSecondaryAction(); });
                _actionPadContainer.AddChild(_placeButton);
            }

            // Start overlay
            _startOverlay = new VBoxContainer();
            _startOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _startOverlay.Visible = true;
            _root.AddChild(_startOverlay);

            var overlayBg = new ColorRect();
            overlayBg.Color = new Color(0, 0, 0, 0.65f);
            overlayBg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _startOverlay.AddChild(overlayBg);

            var titleContainer = new VBoxContainer();
            _startOverlay.AddChild(titleContainer);

            _titleLabel = new Label();
            _titleLabel.Text = "TORUVOX";
            _titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _titleLabel.VerticalAlignment = VerticalAlignment.Center;
            _titleLabel.CustomMinimumSize = new Vector2(300, 50);
            titleContainer.AddChild(_titleLabel);

            _controlsLabel = new Label();
            _controlsLabel.Text = "Управление:\nWASD - движение\nПробел - прыжок\nЛКМ - ломать\nПКМ - ставить\nE - переключение слотов";
            _controlsLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _controlsLabel.VerticalAlignment = VerticalAlignment.Center;
            _controlsLabel.CustomMinimumSize = new Vector2(300, 100);
            titleContainer.AddChild(_controlsLabel);

            _playButton = CreateButton("Играть", () => OnPlayPressed?.Invoke());
            _startOverlay.AddChild(_playButton);
        }

        private Button CreateButton(string text, Action onClick)
        {
            var button = new Button();
            button.Text = text;
            button.CustomMinimumSize = new Vector2(50, 30);
            button.Pressed += onClick;
            return button;
        }

        private Button CreateTouchButton(string text, Action onPressed, Action onReleased = null)
        {
            var button = new Button();
            button.Text = text;
            button.CustomMinimumSize = new Vector2(40, 40);
            
            // Create style boxes for different states
            var normalStyle = new StyleBoxFlat();
            normalStyle.BgColor = new Color(0.3f, 0.3f, 0.3f, 0.7f);
            button.AddThemeStyleboxOverride("normal", normalStyle);
            
            var hoverStyle = new StyleBoxFlat();
            hoverStyle.BgColor = new Color(0.4f, 0.4f, 0.4f, 0.8f);
            button.AddThemeStyleboxOverride("hover", hoverStyle);
            
            var pressedStyle = new StyleBoxFlat();
            pressedStyle.BgColor = new Color(0.5f, 0.5f, 0.5f, 0.9f);
            button.AddThemeStyleboxOverride("pressed", pressedStyle);
            
            if (onPressed != null)
            {
                button.ButtonDown += onPressed;
            }
            
            if (onReleased != null)
            {
                button.ButtonUp += onReleased;
            }
            
            return button;
        }

        private void UpdateMiningProgress(float progress)
        {
            _miningProgressBar.Visible = progress > 0;
            _miningProgressBar.Value = progress * 100;
        }

        private void UpdateInteractionHint(string hint)
        {
            _interactionHintLabel.Visible = !string.IsNullOrEmpty(hint);
            _interactionHintLabel.Text = hint;
        }
    }
}