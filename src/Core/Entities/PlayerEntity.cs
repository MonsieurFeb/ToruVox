using ToruVox.Core.Math;

namespace ToruVox.Core.Entities
{
    // Server-side player state: world position, look angles (Yaw, Pitch), and flight flag
    public sealed class PlayerEntity
    {
        public int Id { get; init; }
        public WorldEntityPos Position { get; set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public bool IsFlying { get; set; }
        public uint SelectedBlockRuntimeId { get; set; }
        public double VelX { get; set; }
        public double VelY { get; set; }
        public double VelZ { get; set; }
        public bool IsGrounded { get; set; }
        public bool IsSneaking { get; set; }
        public bool IsInLiquid { get; set; }
        public int LastAckedSequence { get; set; }
    }
}