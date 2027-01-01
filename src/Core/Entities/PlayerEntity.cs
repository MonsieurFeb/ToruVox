using ToruVox.Core.Containers;
using ToruVox.Core.Items;
using ToruVox.Core.Math;

namespace ToruVox.Core.Entities
{
    /// <summary>
    /// Server-side player state including position, velocity, health, inventory, capabilities, and open container tracking.
    /// </summary>
    public sealed class PlayerEntity
    {
        public const float DefaultMaxHealth = 20.0f;

        public int Id { get; init; }
        public WorldEntityPos Position { get; set; }
        public WorldEntityPos? SpawnPoint { get; set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public bool IsFlying { get; set; }
        public int SelectedHotbarSlot { get; set; }
        public uint SelectedBlockRuntimeId { get; set; }
        public double VelX { get; set; }
        public double VelY { get; set; }
        public double VelZ { get; set; }
        public bool IsGrounded { get; set; }
        public bool IsSneaking { get; set; }
        public bool IsInLiquid { get; set; }
        public int LastAckedSequence { get; set; }

        // Survival & inventory state
        public float Health { get; set; } = DefaultMaxHealth;
        public float MaxHealth { get; set; } = DefaultMaxHealth;
        public double FallDistance { get; set; }
        public bool IsDead => Health <= 0f;

        public PlayerAbilities Abilities { get; set; } = PlayerAbilities.Survival();
        public InventoryContainer Inventory { get; } = new InventoryContainer(InventoryContainer.DefaultPlayerInventorySize);
        public ItemStack CursorStack { get; set; } = ItemStack.Empty;

        // Currently opened external container (chest, furnace, workbench, pouch, gravestone)
        public int? OpenContainerId { get; set; }
        public WorldBlockPos? OpenContainerPos { get; set; }

        public ItemStack HeldItem => Inventory.GetSlot(SelectedHotbarSlot);
    }
}
