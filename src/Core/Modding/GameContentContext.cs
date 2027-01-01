using System;
using System.Collections.Generic;
using ToruVox.Core.Blocks;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Modding;

/// <summary>
/// Shared registries and event hooks passed to modules during content initialization.
/// </summary>
public sealed class GameContentContext
{
    public Registry<BlockDefinition> Blocks { get; }
    public Registry<ItemDefinition> Items { get; }
    public List<RecipeDefinition> Recipes { get; }
    public TagRegistry Tags { get; }
    public List<object> Generators { get; }

    public Action<WorldBlockPos, int>? ScheduleBlockTick { get; set; }
    public Action<ItemStack, WorldEntityPos, double, double, double, int>? SpawnThrownItem { get; set; }
    public Action<WorldInstance, WorldEntityPos, List<ItemStack>>? MergeDroppedItemsToPouch { get; set; }
    public Action<string>? NotifyPlayerDied { get; set; }
    public Action? NotifyPlayerStateChanged { get; set; }
    public Action? NotifyPlayerInventoryChanged { get; set; }

    public event Action<WorldInstance, WorldBlockPos, uint, uint>? OnBlockChanged;
    public event Action<WorldInstance, WorldBlockPos>? OnScheduledTick;
    public event Action<WorldInstance, PlayerEntity, WorldBlockPos, uint>? OnPlayerBreakBlock;
    public event Action<WorldInstance, PlayerEntity, WorldBlockPos, WorldBlockPos>? OnPlayerInteractBlock;
    public event Action<WorldInstance, PlayerEntity, float>? OnPlayerTick;

    public GameContentContext(
        Registry<BlockDefinition> blocks,
        Registry<ItemDefinition> items,
        List<RecipeDefinition> recipes,
        TagRegistry tags,
        List<object> generators)
    {
        Blocks = blocks;
        Items = items;
        Recipes = recipes;
        Tags = tags;
        Generators = generators;
    }

    public void NotifyBlockChanged(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel)
        => OnBlockChanged?.Invoke(world, pos, oldVoxel, newVoxel);

    public void NotifyScheduledTick(WorldInstance world, WorldBlockPos pos)
        => OnScheduledTick?.Invoke(world, pos);

    public void NotifyPlayerBreakBlock(WorldInstance world, PlayerEntity player, WorldBlockPos pos, uint brokenVoxel)
        => OnPlayerBreakBlock?.Invoke(world, player, pos, brokenVoxel);

    public void NotifyPlayerInteractBlock(WorldInstance world, PlayerEntity player, WorldBlockPos pos, WorldBlockPos normal)
        => OnPlayerInteractBlock?.Invoke(world, player, pos, normal);

    public void NotifyPlayerTick(WorldInstance world, PlayerEntity player, float deltaTime)
        => OnPlayerTick?.Invoke(world, player, deltaTime);
}
