using ToruVox.Core.Items;
using ToruVox.Core.Math;

namespace ToruVox.Core.API
{
    /// <summary>
    /// Marker interface for server-to-client world state notifications.
    /// </summary>
    public interface ISessionEvent { }

    public enum ContainerLayoutType
    {
        Grid,
        Crafting3x3,
        Furnace,
        ReadOnlyGrid
    }

    public sealed record PlayerStateEvent(
        WorldEntityPos Position,
        float Yaw,
        float Pitch,
        bool IsFlying,
        float Health = 20f,
        float MaxHealth = 20f,
        bool IsCreative = false) : ISessionEvent;

    public sealed record BlockChangedEvent(WorldBlockPos Pos, uint NewVoxel) : ISessionEvent;

    public sealed record ChunkUnloadedEvent(ChunkCoord3D Coord) : ISessionEvent;

    public record WorldTimeEvent(
        long TotalTicks,
        long TimeOfDay,
        float SunIntensity,
        float SunAngleRadians) : ISessionEvent;

    public record PlayerCorrectionEvent(
        int SequenceId,
        WorldEntityPos AuthoritativePos,
        double VelX,
        double VelY,
        double VelZ,
        bool IsGrounded,
        bool IsInLiquid) : ISessionEvent;

    // Stage 3: Inventory, container, entity, and survival events
    public sealed record InventoryUpdatedEvent(
        ItemStack[] Slots,
        ItemStack CursorStack,
        int SelectedHotbarSlot) : ISessionEvent;

    public sealed record OpenContainerEvent(
        int ContainerId,
        string TitleKey,
        ContainerLayoutType LayoutType,
        int Columns,
        int Rows,
        ItemStack[] Slots,
        float BurnProgress = 0f,
        float CookProgress = 0f) : ISessionEvent;

    public sealed record ContainerUpdatedEvent(
        int ContainerId,
        ItemStack[] Slots,
        float BurnProgress = 0f,
        float CookProgress = 0f) : ISessionEvent;

    public sealed record EntitySpawnedEvent(
        int EntityId,
        string EntityType,
        WorldEntityPos Position,
        ItemStack Stack = default) : ISessionEvent;

    public sealed record EntityMovedEvent(
        int EntityId,
        WorldEntityPos Position) : ISessionEvent;

    public sealed record EntityRemovedEvent(int EntityId) : ISessionEvent;

    public sealed record PlayerDiedEvent(string ReasonKey) : ISessionEvent;
}
