using System;
using Godot;

namespace ToruVox;

/// <summary>Builds and toggles start/pause overlay and mobile touch controls.</summary>
public sealed class HudOverlaysBuilder
{
    private Control _startOverlay;
    private Button _playButton;
    private Control _touchControls;

    public void BuildStartOverlay(Control parent, Action onPlayPressed)
    {
        _startOverlay = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
        _startOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(_startOverlay);

        var bg = new ColorRect { Color = new Color(0f, 0f, 0f, 0.68f), MouseFilter = Control.MouseFilterEnum.Stop };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _startOverlay.AddChild(bg);

        var centerBox = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centerBox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _startOverlay.AddChild(centerBox);

        var menuVBox = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0), Alignment = BoxContainer.AlignmentMode.Center };
        menuVBox.AddThemeConstantOverride("separation", 16);
        centerBox.AddChild(menuVBox);

        var titleLbl = new Label { Text = "TORUVOX", HorizontalAlignment = HorizontalAlignment.Center };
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
        _playButton.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0.086f, 0.639f, 0.29f),
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8
        });
        _playButton.Pressed += () => onPlayPressed?.Invoke();
        menuVBox.AddChild(_playButton);
    }

    public void BuildTouchControls(Control parent, PlayerController player)
    {
        if (!DisplayServer.IsTouchscreenAvailable() || player == null) return;

        _touchControls = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _touchControls.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(_touchControls);

        var dpad = new Control
        {
            AnchorLeft = 0f, AnchorRight = 0f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetLeft = 16, OffsetRight = 148, OffsetTop = -210, OffsetBottom = -78,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _touchControls.AddChild(dpad);

        AddTouchBtn(dpad, "W", new Vector2(44, 0), () => player.MoveForward = true, () => player.MoveForward = false);
        AddTouchBtn(dpad, "A", new Vector2(0, 44), () => player.MoveLeft = true, () => player.MoveLeft = false);
        AddTouchBtn(dpad, "S", new Vector2(44, 88), () => player.MoveBackward = true, () => player.MoveBackward = false);
        AddTouchBtn(dpad, "D", new Vector2(88, 44), () => player.MoveRight = true, () => player.MoveRight = false);

        var actionPad = new VBoxContainer
        {
            AnchorLeft = 1f, AnchorRight = 1f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetLeft = -106, OffsetRight = -16, OffsetTop = -220, OffsetBottom = -78
        };
        actionPad.AddThemeConstantOverride("separation", 8);
        _touchControls.AddChild(actionPad);

        actionPad.AddChild(CreateTouchButton("Прыжок", () => player.JumpPressed = true, () => player.JumpPressed = false, 88, 42));
        actionPad.AddChild(CreateTouchButton("Ломать", () => player.TriggerPrimaryActionDown(), () => player.TriggerPrimaryActionUp(), 88, 42));
        actionPad.AddChild(CreateTouchButton("Ставить", () => player.TriggerSecondaryAction(), null, 88, 42));
    }

    public void SetControlsEnabled(bool enabled)
    {
        if (_touchControls != null)
            _touchControls.Visible = enabled && DisplayServer.IsTouchscreenAvailable();

        if (_startOverlay != null)
        {
            _startOverlay.Visible = !enabled;
            _startOverlay.MouseFilter = enabled ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        }

        if (!enabled && _playButton != null)
            _playButton.Text = "Продолжить";
    }

    private static void AddTouchBtn(Control parent, string text, Vector2 pos, Action onDown, Action onUp)
    {
        var btn = CreateTouchButton(text, onDown, onUp);
        btn.Position = pos;
        parent.AddChild(btn);
    }

    private static Button CreateTouchButton(string text, Action onDown, Action onUp = null, int w = 42, int h = 42)
    {
        var btn = new Button
        {
            Text = text, CustomMinimumSize = new Vector2(w, h),
            Size = new Vector2(w, h), FocusMode = Control.FocusModeEnum.None
        };
        btn.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(1f, 1f, 1f, 0.28f),
            BorderColor = new Color(1f, 1f, 1f, 0.6f),
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8
        });
        if (onDown != null) btn.ButtonDown += onDown;
        if (onUp != null) btn.ButtonUp += onUp;
        return btn;
    }
}
