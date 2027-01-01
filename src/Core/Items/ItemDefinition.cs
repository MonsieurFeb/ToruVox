using System;

namespace ToruVox.Core.Items
{
    /// <summary>
    /// Immutable item metadata defining stack limits, durability, tool tier, fuel value, and atlas icon key.
    /// </summary>
    public sealed class ItemDefinition
    {
        public string Id { get; init; } = string.Empty;
        public uint RuntimeId { get; set; }
        public int MaxStackSize { get; init; } = 64;
        public int MaxDurability { get; init; } = 0; // 0 = unbreakable item
        public string? ToolTag { get; init; } = null; // e.g., "core:pickaxes"
        public int ToolTier { get; init; } = 0; // 0 = hand, 1 = wood, 2 = stone, 3 = iron
        public float MiningSpeedMultiplier { get; init; } = 1.0f;
        public string IconTextureKey { get; init; } = string.Empty;
        public string? PlaceBlockId { get; init; } = null; // Target block ID if placeable in the world
        public int FuelBurnTicks { get; init; } = 0; // Furnace burn duration in ticks (20 ticks = 1 sec)

        public ItemDefinition()
        {
        }

        public ItemDefinition(string id, string iconTextureKey, int maxStackSize = 64)
        {
            Id = id;
            IconTextureKey = iconTextureKey;
            MaxStackSize = maxStackSize;
        }
    }
}
