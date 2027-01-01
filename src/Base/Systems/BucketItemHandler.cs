using ToruVox.Base.Items;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.World;

namespace ToruVox.Base.Systems
{
    /// <summary>
    /// Handles water pickup and placement logic for empty and filled buckets, updating player inventory slots when applicable.
    /// </summary>
    public static class BucketItemHandler
    {
        /// <summary>
        /// Uses the bucket held in the player's active hotbar slot, swapping between empty and water buckets unless InfiniteResources is enabled.
        /// </summary>
        public static bool TryUseBucket(
            GameContentContext context,
            WorldInstance world,
            PlayerEntity player,
            WorldBlockPos hitBlockPos,
            WorldBlockPos normal)
        {
            ItemStack held = player.HeldItem;
            if (held.IsEmpty)
                return false;

            ItemDefinition heldDef = world.ItemRegistry.Get(held.RuntimeItemId);
            bool isWaterBucket = heldDef.Id == BaseItems.BucketWater;
            bool isEmptyBucket = heldDef.Id == BaseItems.BucketEmpty;

            if (!isWaterBucket && !isEmptyBucket)
                return false;

            if (!TryUseBucket(context, world, hitBlockPos, normal, isFilledBucket: isWaterBucket))
                return false;

            if (!player.Abilities.InfiniteResources)
            {
                string replacementId = isWaterBucket ? BaseItems.BucketEmpty : BaseItems.BucketWater;
                if (world.ItemRegistry.TryGet(replacementId, out ItemDefinition? replacementDef) && replacementDef != null)
                {
                    if (held.Count == 1)
                    {
                        player.Inventory.SetSlot(player.SelectedHotbarSlot, new ItemStack(replacementDef.RuntimeId, 1));
                    }
                    else
                    {
                        player.Inventory.SetSlot(player.SelectedHotbarSlot, held.WithCount(held.Count - 1));
                        ItemStack remainder = player.Inventory.AddItem(new ItemStack(replacementDef.RuntimeId, 1), world.ItemRegistry);
                        if (!remainder.IsEmpty)
                        {
                            // If inventory is completely full, leave remainder to be handled by caller or drop
                        }
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Places or collects a water source block in the world without modifying player inventory.
        /// </summary>
        public static bool TryUseBucket(
            GameContentContext context,
            WorldInstance world,
            WorldBlockPos hitBlockPos,
            WorldBlockPos normal,
            bool isFilledBucket)
        {
            if (isFilledBucket)
            {
                var targetPos = hitBlockPos.Offset((int)normal.X, (int)normal.Y, (int)normal.Z);
                uint targetVoxel = world.GetVoxel(targetPos);
                uint targetRuntimeId = Chunk3D.ExtractRuntimeId(targetVoxel);

                if (targetRuntimeId == 0 || context.Blocks.GetRuntimeId("base:water_flowing") == targetRuntimeId)
                {
                    uint newVoxel = context.Blocks.GetRuntimeId("base:water_source");
                    world.SetVoxel(targetPos, newVoxel);
                    context.NotifyBlockChanged(world, targetPos, targetVoxel, newVoxel);
                    return true;
                }
            }
            else
            {
                uint sourceVoxel = world.GetVoxel(hitBlockPos);
                uint sourceRuntimeId = Chunk3D.ExtractRuntimeId(sourceVoxel);

                if (sourceRuntimeId == context.Blocks.GetRuntimeId("base:water_source"))
                {
                    world.SetVoxel(hitBlockPos, 0u);
                    context.NotifyBlockChanged(world, hitBlockPos, sourceVoxel, 0u);
                    return true;
                }

                var neighborPos = hitBlockPos.Offset((int)normal.X, (int)normal.Y, (int)normal.Z);
                uint neighborVoxel = world.GetVoxel(neighborPos);
                uint neighborRuntimeId = Chunk3D.ExtractRuntimeId(neighborVoxel);

                if (neighborRuntimeId == context.Blocks.GetRuntimeId("base:water_source"))
                {
                    world.SetVoxel(neighborPos, 0u);
                    context.NotifyBlockChanged(world, neighborPos, neighborVoxel, 0u);
                    return true;
                }
            }

            return false;
        }
    }
}
