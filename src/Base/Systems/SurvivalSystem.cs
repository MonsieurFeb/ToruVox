using System;
using ToruVox.Base.Blocks;
using ToruVox.Core.Blocks;
using ToruVox.Core.Containers;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.World;

namespace ToruVox.Base.Systems;

/// <summary>
/// Handles fall damage calculation, natural health regeneration, death penalty resolution (Gravestone / Keep / Delete), and player respawn.
/// </summary>
public sealed class SurvivalSystem
{
    public const double SafeFallDistance = 3.0;
    public const int RegenIntervalTicks = 80; // 1 HP every 4 seconds (80 ticks at 20 TPS)

    private readonly GameContentContext _context;
    private double _previousY;
    private bool _hasTrackedPosition;
    private int _regenTickCounter;

    public SurvivalSystem(GameContentContext context)
    {
        _context = context;
        _context.OnPlayerTick += (world, player, _) => TickPlayer(world, player);
    }

    /// <summary>
    /// Advances player survival state by one simulation tick (20 TPS).
    /// Returns true if the player died during this tick.
    /// </summary>
    public bool TickPlayer(WorldInstance world, PlayerEntity player)
    {
        if (player.IsDead)
            return false;

        if (!_hasTrackedPosition)
        {
            _previousY = player.Position.Y;
            _hasTrackedPosition = true;
        }

        // 1. Track vertical fall distance and apply landing damage
        UpdateFallDamage(world, player);

        if (player.IsDead)
            return true;

        // 2. Passive health regeneration
        if (world.Rules.NaturalRegeneration && player.Health < player.MaxHealth)
        {
            _regenTickCounter++;
            if (_regenTickCounter >= RegenIntervalTicks)
            {
                _regenTickCounter = 0;
                player.Health = System.Math.Min(player.MaxHealth, player.Health + 1.0f);
                _context.NotifyPlayerStateChanged?.Invoke();
            }
        }
        else
        {
            _regenTickCounter = 0;
        }

        return false;
    }

    private void UpdateFallDamage(WorldInstance world, PlayerEntity player)
    {
        double currentY = player.Position.Y;
        double deltaY = currentY - _previousY;
        _previousY = currentY;

        if (player.IsFlying || player.Abilities.IsInvulnerable)
        {
            player.FallDistance = 0.0;
            return;
        }

        if (player.IsInLiquid)
        {
            // Liquid cushions fall distance
            player.FallDistance = 0.0;
            return;
        }

        if (!player.IsGrounded)
        {
            if (deltaY < 0.0)
            {
                player.FallDistance += -deltaY;
            }
            else if (deltaY > 0.0)
            {
                // Reset accumulated fall distance when moving upwards
                player.FallDistance = 0.0;
            }
        }
        else if (player.FallDistance > 0.0)
        {
            double fallen = player.FallDistance;
            player.FallDistance = 0.0;

            if (fallen > SafeFallDistance)
            {
                float mediumMultiplier = GetFeetMediumMultiplier(world, player.Position);
                float rawDamage = (float)(fallen - SafeFallDistance) * mediumMultiplier * world.Rules.FallDamageMultiplier;

                if (rawDamage > 0f)
                {
                    ApplyDamage(world, player, rawDamage);
                }
            }
        }
    }

    private static float GetFeetMediumMultiplier(WorldInstance world, WorldEntityPos feetPos)
    {
        WorldBlockPos blockPos = feetPos.ToBlockPos();
        uint runtimeId = Chunk3D.ExtractRuntimeId(world.GetVoxel(blockPos));
        BlockDefinition def = world.BlockRegistry.Get(runtimeId);
        return def.Medium.FallDamageMultiplier;
    }

    /// <summary>
    /// Applies damage to the player and triggers death handling if health reaches zero.
    /// </summary>
    public bool ApplyDamage(WorldInstance world, PlayerEntity player, float amount)
    {
        if (amount <= 0f || player.IsDead || player.Abilities.IsInvulnerable)
            return false;

        player.Health = System.Math.Max(0f, player.Health - amount);
        if (player.IsDead)
        {
            HandlePlayerDeath(world, player);
            _context.NotifyPlayerDied?.Invoke("death.fall");
            return true;
        }

        _context.NotifyPlayerStateChanged?.Invoke();
        return false;
    }

    /// <summary>
    /// Resolves inventory items upon player death according to WorldRules.DeathPenalty.
    /// </summary>
    public void HandlePlayerDeath(WorldInstance world, PlayerEntity player)
    {
        player.VelX = 0;
        player.VelY = 0;
        player.VelZ = 0;
        player.FallDistance = 0;

        switch (world.Rules.DeathPenalty)
        {
            case DeathPenaltyMode.KeepInventory:
                // Keep all slots and cursor stack intact
                break;

            case DeathPenaltyMode.DeleteInventory:
                player.Inventory.Clear();
                player.CursorStack = ItemStack.Empty;
                break;

            case DeathPenaltyMode.Gravestone:
            default:
                SpawnGravestoneWithInventory(world, player);
                break;
        }
    }

    private void SpawnGravestoneWithInventory(WorldInstance world, PlayerEntity player)
    {
        bool hasItems = !player.Inventory.IsEmpty() || !player.CursorStack.IsEmpty;
        if (!hasItems)
            return;

        WorldBlockPos deathBlock = player.Position.ToBlockPos();
        WorldBlockPos? gravePos = FindNearestPlaceableAir(world, deathBlock, maxRadius: 3);

        if (gravePos != null)
        {
            uint graveRuntimeId = world.BlockRegistry.GetRuntimeId(BaseStorageBlocks.Gravestone);
            world.SetVoxel(gravePos.Value, graveRuntimeId);

            // 36 inventory slots + 1 cursor slot = 37 slots max
            var graveEntity = new ContainerBlockEntity(
                gravePos.Value,
                titleKey: "base:container.gravestone",
                slotCount: InventoryContainer.DefaultPlayerInventorySize + 1)
            {
                CanInsert = false,
                DestroyWhenEmpty = true,
                FifoEviction = false
            };

            int targetSlot = 0;
            for (int i = 0; i < player.Inventory.Size; i++)
            {
                ItemStack stack = player.Inventory.GetSlot(i);
                if (!stack.IsEmpty)
                {
                    graveEntity.Inventory.SetSlot(targetSlot++, stack);
                }
            }

            if (!player.CursorStack.IsEmpty)
            {
                graveEntity.Inventory.SetSlot(targetSlot, player.CursorStack);
            }

            world.SetBlockEntity(gravePos.Value, graveEntity);
            _context.NotifyBlockChanged(world, gravePos.Value, CoreBlocks.AirRuntimeId, graveRuntimeId);
        }

        player.Inventory.Clear();
        player.CursorStack = ItemStack.Empty;
    }

    /// <summary>
    /// Restores player health and teleports them to their bed spawn point or world default spawn.
    /// </summary>
    public void RespawnPlayer(PlayerEntity player, WorldEntityPos fallbackSpawnPos)
    {
        player.Health = player.MaxHealth;
        player.VelX = 0;
        player.VelY = 0;
        player.VelZ = 0;
        player.FallDistance = 0;
        player.IsGrounded = false;
        player.Position = player.SpawnPoint ?? fallbackSpawnPos;
        _previousY = player.Position.Y;
        _context.NotifyPlayerStateChanged?.Invoke();
    }

    private static WorldBlockPos? FindNearestPlaceableAir(WorldInstance world, WorldBlockPos center, int maxRadius)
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
