using ToruVox.Core.Math;

namespace ToruVox.Core.Entities
{
    public sealed class PlayerEntity
    {
        public int Id { get; init; }
        public WorldEntityPos Position { get; set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public bool IsFlying { get; set; }
        public uint SelectedBlockRuntimeId { get; set; }
    }
}