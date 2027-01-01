using ToruVox.Core.Items;
using ToruVox.Core.Math;

namespace ToruVox.Core.API
{
    /// <summary>
    /// Marker interface for client-to-server input commands.
    /// </summary>
    public interface IClientCommand { }

    public enum SlotMouseButton
    {
        Left,
        Right,
        Middle
    }

    public sealed record MovePlayerCommand(WorldEntityPos TargetPosition, float Yaw, float Pitch) : IClientCommand;

    public sealed record BreakBlockCommand(WorldBlockPos Pos) : IClientCommand;

    public sealed record PlaceBlockCommand(WorldBlockPos Pos, uint BlockRuntimeId) : IClientCommand;

    public sealed record InteractBlockCommand(WorldBlockPos Pos, WorldBlockPos Normal) : IClientCommand;

    public sealed record ToggleFlyCommand() : IClientCommand;

    public record InputStateCommand(
        int SequenceId,
        float MoveForward,
        float MoveRight,
        float Yaw,
        float Pitch,
        bool Jump,
        bool Sneak,
        float DeltaTime) : IClientCommand;

    // Stage 3: Inventory, container, crafting, and survival commands
    public sealed record SelectHotbarSlotCommand(int SlotIndex) : IClientCommand;

    public sealed record SlotClickCommand(
        int ContainerId,
        int SlotIndex,
        SlotMouseButton Button,
        bool ShiftClick = false,
        bool DoubleClick = false) : IClientCommand;

    public sealed record SortContainerCommand(int ContainerId) : IClientCommand;

    public sealed record CloseContainerCommand(int ContainerId) : IClientCommand;

    public sealed record DropItemCommand(bool EntireStack = false) : IClientCommand;

    public sealed record CraftCommand(ItemStack[] GridSnapshot, bool Is3x3, bool CraftAll = false) : IClientCommand;

    public sealed record CreativeTakeItemCommand(uint RuntimeItemId, int Count = 1) : IClientCommand;

    public sealed record RespawnCommand() : IClientCommand;
}
