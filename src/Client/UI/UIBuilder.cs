using Godot;

namespace ToruVox.Client.UI;

// Factory for sharp-edged pixel-art Godot Control and StyleBoxFlat widgets
public static class UIBuilder
{
    public static StyleBoxFlat CreatePixelPanelStyle(Color bg, Color border, int borderWidth = 2, int padH = 8, int padV = 6)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            AntiAliasing = false,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV
        };
    }

    public static PanelContainer CreatePixelBox(Control parent, Vector2 pos, Color bg, Color border, int padH = 10, int padV = 6)
    {
        var panel = new PanelContainer
        {
            Position = pos,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        panel.AddThemeStyleboxOverride("panel", CreatePixelPanelStyle(bg, border, 2, padH, padV));
        parent.AddChild(panel);
        return panel;
    }

    public static Label CreatePixelLabel(Control parent, string text, int fontSize = 14, Color? color = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        if (color.HasValue)
            label.AddThemeColorOverride("font_color", color.Value);
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.9f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        label.AddThemeConstantOverride("shadow_outline_size", 0);
        parent.AddChild(label);
        return label;
    }
}