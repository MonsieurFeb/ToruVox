using Godot;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;

namespace ToruVox.Client.UI;

// Minimal pixel-art HUD displaying crosshair, coordinates, chunk, FPS, flight state, and active block
public partial class DebugHud : CanvasLayer
{
    private Control _root = null!;
    private Label _statsLabel = null!;
    private Label _blockLabel = null!;

    public override void _Ready()
    {
        Layer = 1;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var statsBox = UIBuilder.CreatePixelBox(
            _root,
            new Vector2(12, 12),
            new Color(0.08f, 0.09f, 0.11f, 0.85f),
            new Color(0.55f, 0.58f, 0.64f, 0.95f),
            10, 6);
        _statsLabel = UIBuilder.CreatePixelLabel(statsBox, "XYZ: 0.00 / 0.00 / 0.00\nCHUNK: 0, 0, 0\nFPS: 60 | FLY: OFF", 14);

        AddCrosshairBar(-9, 9, -2, 2, new Color(0f, 0f, 0f, 0.85f));
        AddCrosshairBar(-2, 2, -9, 9, new Color(0f, 0f, 0f, 0.85f));
        AddCrosshairBar(-8, 8, -1, 1, new Color(1f, 1f, 1f, 0.95f));
        AddCrosshairBar(-1, 1, -8, 8, new Color(1f, 1f, 1f, 0.95f));

        var blockBox = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -150,
            OffsetRight = 150,
            OffsetTop = -48,
            OffsetBottom = -14,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        blockBox.AddThemeStyleboxOverride("panel", UIBuilder.CreatePixelPanelStyle(
            new Color(0.08f, 0.09f, 0.11f, 0.85f),
            new Color(0.85f, 0.72f, 0.32f, 0.95f),
            2, 10, 6));
        _root.AddChild(blockBox);

        _blockLabel = UIBuilder.CreatePixelLabel(blockBox, "[1-9 / Колесо] Блок: base:grass", 14, new Color(1f, 0.95f, 0.8f));
        _blockLabel.HorizontalAlignment = HorizontalAlignment.Center;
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

    public void UpdateTelemetry(WorldEntityPos pos, float yaw, float pitch, VoxelHit hit, int fps, bool isFlying)
    {
        if (_statsLabel == null) return;
        var chunk = pos.ToBlockPos().ChunkCoord;
        string hitStr = hit.Hit ? $"{hit.BlockPos.X}, {hit.BlockPos.Y}, {hit.BlockPos.Z} (N: {hit.Normal.X},{hit.Normal.Y},{hit.Normal.Z})" : "none";
        _statsLabel.Text = $"XYZ: {pos.X:F2} / {pos.Y:F2} / {pos.Z:F2}\nCHUNK: {chunk.Cx}, {chunk.Cy}, {chunk.Cz}\nPITCH: {pitch:F2} | YAW: {yaw:F2}\nHIT: {hitStr}\nFPS: {fps} | FLY: {(isFlying ? "ON" : "OFF")}";
    }

    public void SetSelectedBlock(string blockId)
    {
        if (_blockLabel != null)
            _blockLabel.Text = $"[1-9 / Колесо] Блок: {blockId}";
    }
}