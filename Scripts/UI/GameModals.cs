using System;
using System.Collections.Generic;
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

            var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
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

            _modalPanel = new PanelContainer { CustomMinimumSize = new Vector2(520, 0) };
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

            _closeButton = new Button { Text = "Закрыть (E / Esc)" };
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

        public void OpenCraft(bool useWorkbench) => OpenModal(ModalMode.Craft, useWorkbench);
        public void OpenFurnace() => OpenModal(ModalMode.Furnace);
        public void OpenSave() => OpenModal(ModalMode.Save);

        public void Close(bool relockMouse = true)
        {
            if (_currentMode == ModalMode.None) return;
            CloseInternal(true, relockMouse);
        }

        private void CloseInternal(bool invokeEvent, bool relockMouse = true)
        {
            if (_currentMode == ModalMode.Craft || _currentMode == ModalMode.Inventory)
                _inventory.ReturnCraftSlots();
            else if (_currentMode == ModalMode.Furnace)
                _inventory.ReturnFurnaceSlots();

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
                child.QueueFree();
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

        private void RenderSaveModal()
        {
            ClearBody();

            var hint = new Label { Text = "Сжатый код мира MC3 (скопируйте или вставьте для загрузки):" };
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

            var copyBtn = new Button { Text = "Скопировать", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            copyBtn.Pressed += () =>
            {
                DisplayServer.ClipboardSet(textEdit.Text);
                statusLabel.Modulate = new Color(0.29f, 0.87f, 0.5f);
                statusLabel.Text = "Код скопирован в буфер обмена!";
            };

            var loadBtn = new Button { Text = "Загрузить", SizeFlagsHorizontal = SizeFlags.ExpandFill };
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
