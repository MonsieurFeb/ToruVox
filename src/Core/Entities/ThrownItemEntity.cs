using ToruVox.Core.Items;
using ToruVox.Core.Math;

namespace ToruVox.Core.Entities
{
    /// <summary>
    /// World-dropped item entity with velocity, pickup delay, lifetime, and pouch merge eligibility.
    /// </summary>
    public sealed class ThrownItemEntity
    {
        public const int DefaultPickupDelayTicks = 10; // 0.5 seconds at 20 TPS
        public const int DefaultMaxAgeTicks = 6000;    // 5 minutes at 20 TPS

        public int EntityId { get; init; }
        public ItemStack Stack { get; set; }
        public WorldEntityPos Position { get; set; }
        public double VelX { get; set; }
        public double VelY { get; set; }
        public double VelZ { get; set; }
        public int PickupDelayTicks { get; set; } = DefaultPickupDelayTicks;
        public int AgeTicks { get; set; }
        public bool IsGrounded { get; set; }

        public bool CanBePickedUp => PickupDelayTicks <= 0 && !Stack.IsEmpty;
    }
}
