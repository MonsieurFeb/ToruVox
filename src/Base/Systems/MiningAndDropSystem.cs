using System;
using System.Collections.Generic;
using ToruVox.Base.Blocks;
using ToruVox.Core.Blocks;
using ToruVox.Core.Containers;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Base.Systems;

/// <summary>
/// Handles tool-tier mining speed calculations, tool durability wear, block drop generation, and FIFO pouch merging.
/// </summary>
public sealed class MiningAndDropSystem
{
    private readonly GameContentContext _context;
    private readonly Random _random = new();

    public MiningAndDropSystem(GameContentContext context)
    {
        _context = context;
        _context.OnPlayerBreakBlock += HandlePlayerBreakBlock;
        _context.MergeDroppedItemsToPouch = (world, originPos, stacks) =>
            MergeStacksIntoPouch(world, originPos.ToBlockPos(), stacks);
    }

    private void HandlePlayerBreakBlock(WorldInstance world, PlayerEntity player, WorldBlockPos pos, uint brokenVoxel)
    {
        IReadOnlyList<ItemStack> drops = ProcessPlayerBlockBreak(world, player, pos, brokenVoxel);
        if (drops.Count > 0 && _context.SpawnThrownItem != null)
        {
            WorldEntityPos center = new(pos.X + 0.5, pos.Y + 0.5, pos.Z + 0.5);
            for (int i = 0; i < drops.Count; i++)
            {
                double vx = (_random.NextDouble() - 0.5) * 2.0;
                double vy = 2.5 + _random.NextDouble() * 1.5;
                double vz = (_random.NextDouble() - 0.5) * 2.0;
                _context.SpawnThrownItem(drops[i], center, vx, vy, vz, ThrownItemEntity.DefaultPickupDelayTicks);
            }
        }

        _context.NotifyPlayerInventoryChanged?.Invoke();
    }

    /// <summary>
    /// Computes effective mining duration in seconds based on block hardness, tool tag, and tier.
    /// Returns negative value if unbreakable, or 0 if instant break is enabled.
    /// </summary>
    public static float CalculateBreakSeconds(
        BlockDefinition blockDef,
        ItemDefinition? heldItemDef,
        PlayerAbilities abilities)
    {
        if (abilities.InstantBreak)
            return 0f;

        if (blockDef.Hardness < 0f)
            return -1f;

        if (blockDef.Hardness == 0f)
            return 0.05f;

        bool isEffectiveTool = !string.IsNullOrEmpty(blockDef.EffectiveToolTag)
                               && heldItemDef != null
                               && heldItemDef.ToolTag == blockDef.EffectiveToolTag;

        bool meetsTier = heldItemDef != null && heldItemDef.ToolTier >= blockDef.MinToolTier;

        if (isEffectiveTool && meetsTier)
        {
            float speed = System.Math.Max(1.0f, heldItemDef!.MiningSpeedMultiplier);
            return blockDef.Hardness / speed;
        }

        // Penalty multiplier when harvesting without proper tool or below required tier
        float penalty = blockDef.MinToolTier > 0 ? 5.0f : 1.5f;
        return blockDef.Hardness * penalty;
    }

    /// <summary>
    /// Processes block destruction by a player: evaluates drop eligibility, spawns drops, and consumes tool durability.
    /// </summary>
    public IReadOnlyList<ItemStack> ProcessPlayerBlockBreak(
        WorldInstance world,
        PlayerEntity player,
        WorldBlockPos pos,
        uint brokenVoxel)
    {
        uint runtimeId = Chunk3D.ExtractRuntimeId(brokenVoxel);
        if (runtimeId == CoreBlocks.AirRuntimeId)
            return Array.Empty<ItemStack>();

        BlockDefinition blockDef = world.BlockRegistry.Get(runtimeId);

        // If container block was broken, spill its stored items
        var spilledItems = new List<ItemStack>();
        if (world.GetBlockEntity(pos) is ContainerBlockEntity containerEntity)
        {
            for (int i = 0; i < containerEntity.Inventory.Size; i++)
            {
                ItemStack slot = containerEntity.Inventory.GetSlot(i);
                if (!slot.IsEmpty)
                {
                    spilledItems.Add(slot);
                    containerEntity.Inventory.SetSlot(i, ItemStack.Empty);
                }
            }
        }

        if (player.Abilities.InfiniteResources)
            return spilledItems;

        ItemStack heldStack = player.HeldItem;
        ItemDefinition? heldDef = !heldStack.IsEmpty ? world.ItemRegistry.Get(heldStack.RuntimeItemId) : null;

        // Check tool tier requirement for block drop table
        bool canHarvest = blockDef.MinToolTier <= 0
                          || (heldDef != null
                              && heldDef.ToolTag == blockDef.EffectiveToolTag
                              && heldDef.ToolTier >= blockDef.MinToolTier);

        if (canHarvest && blockDef.DropTable.Length > 0)
        {
            for (int i = 0; i < blockDef.DropTable.Length; i++)
            {
                BlockDropEntry entry = blockDef.DropTable[i];
                if (entry.Chance < 1.0f && _random.NextDouble() > entry.Chance)
                    continue;

                if (!world.ItemRegistry.TryGet(entry.ItemId, out ItemDefinition? dropDef) || dropDef == null)
                    continue;

                int count = entry.MinCount >= entry.MaxCount
                    ? entry.MinCount
                    : _random.Next(entry.MinCount, entry.MaxCount + 1);

                if (count > 0)
                {
                    spilledItems.Add(new ItemStack(dropDef.RuntimeId, count));
                }
            }
        }

        // Consume 1 durability on tools when breaking non-instant blocks
        if (heldDef != null && heldDef.MaxDurability > 0 && blockDef.Hardness > 0f)
        {
            int nextDurability = heldStack.Durability - 1;
            player.Inventory.SetSlot(player.SelectedHotbarSlot, heldStack.WithDurability(nextDurability));
        }

        return spilledItems;
    }

    /// <summary>
    /// Creates or merges overflowing ThrownItemEntities into a 9-slot FIFO pouch block ("base:pouch").
    /// </summary>
    public bool MergeStacksIntoPouch(
        WorldInstance world,
        WorldBlockPos originPos,
        IReadOnlyList<ItemStack> stacks)
    {
        if (stacks.Count == 0)
            return false;

        WorldBlockPos? targetPos = FindNearestAirBlock(world, originPos, maxRadius: 2);
        if (targetPos == null)
            return false;

        uint pouchRuntimeId = world.BlockRegistry.GetRuntimeId(BaseStorageBlocks.Pouch);
        world.SetVoxel(targetPos.Value, pouchRuntimeId);

        var pouchEntity = new ContainerBlockEntity(
            targetPos.Value,
            titleKey: "base:container.pouch",
            slotCount: 9)
        {
            CanInsert = false,
            DestroyWhenEmpty = true,
            FifoEviction = true
        };

        for (int i = 0; i < stacks.Count; i++)
        {
            pouchEntity.InsertFifo(stacks[i], world.ItemRegistry);
        }

        world.SetBlockEntity(targetPos.Value, pouchEntity);
        _context.NotifyBlockChanged(world, targetPos.Value, CoreBlocks.AirRuntimeId, pouchRuntimeId);
        return true;
    }

    private static WorldBlockPos? FindNearestAirBlock(WorldInstance world, WorldBlockPos center, int maxRadius)
    {
        if (Chunk3D.ExtractRuntimeId(world.GetVoxel(center)) == CoreBlocks.AirRuntimeId)
            return center;

        for (int r = 1; r <= maxRadius; r++)
        {
            for (int dy = 0; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        WorldBlockPos candidate = center.Offset(dx, dy, dz);
                        if (Chunk3D.ExtractRuntimeId(world.GetVoxel(candidate)) == CoreBlocks.AirRuntimeId)
                            return candidate;
                    }
                }
            }
        }

        return null;
    }
}
