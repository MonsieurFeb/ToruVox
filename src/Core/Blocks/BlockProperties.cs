namespace ToruVox.Core.Blocks;

public enum RenderPassType : byte
{
    Opaque = 0,
    Cutout = 1,
    Liquid = 2,
    NonFull = 3
}

public readonly record struct CollapseProperties(bool VerticalFall, int HorizontalSlideRadius)
{
    public static readonly CollapseProperties None = new(false, 0);
    public static readonly CollapseProperties Sand = new(false, 1);
    public static readonly CollapseProperties Gravel = new(true, 0);
}

public readonly record struct DecayProperties(string RequiredSourceTag, int MaxRadius, int DecayIntervalTicks);

public readonly record struct MediumPhysics(float Drag, float Buoyancy, float FallDamageMultiplier, bool IsLiquid = false)
{
    public static readonly MediumPhysics Air = new(0.02f, 0f, 1f, false);
    public static readonly MediumPhysics Liquid = new(0.45f, 0.35f, 0f, true);
}
