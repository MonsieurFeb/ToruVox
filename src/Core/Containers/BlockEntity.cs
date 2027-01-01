using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Core.Containers
{
    /// <summary>
    /// Base class for stateful block attachments bound to a specific world voxel coordinate.
    /// </summary>
    public abstract class BlockEntity
    {
        public WorldBlockPos Position { get; }
        public bool IsRemoved { get; private set; }

        protected BlockEntity(WorldBlockPos position)
        {
            Position = position;
        }

        /// <summary>
        /// Called every simulation tick (20 TPS) while the parent chunk is loaded.
        /// </summary>
        public virtual void Tick(WorldInstance world)
        {
        }

        /// <summary>
        /// Called when the block is broken or the parent chunk is unloaded.
        /// </summary>
        public virtual void OnRemoved(WorldInstance world)
        {
            IsRemoved = true;
        }
    }
}
