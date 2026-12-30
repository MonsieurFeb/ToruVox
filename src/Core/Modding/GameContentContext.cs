using ToruVox.Core.Registries;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using System;

namespace ToruVox.Core.Modding;

// Shared registries passed to modules during content initialization
public sealed class GameContentContext
{
    public Registry<BlockDefinition> Blocks { get; }
    public TagRegistry Tags { get; }
    public List<object> Generators { get; }

    public Action<WorldBlockPos, int>? ScheduleBlockTick { get; set; }
    public event Action<WorldInstance, WorldBlockPos, uint, uint>? OnBlockChanged;
    public event Action<WorldInstance, WorldBlockPos>? OnScheduledTick;

    public GameContentContext(
        Registry<BlockDefinition> blocks,
        TagRegistry tags,
        List<object> generators)
    {
        Blocks = blocks;
        Tags = tags;
        Generators = generators;
    }

    public void NotifyBlockChanged(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel) => OnBlockChanged?.Invoke(world, pos, oldVoxel, newVoxel);
    public void NotifyScheduledTick(WorldInstance world, WorldBlockPos pos) => OnScheduledTick?.Invoke(world, pos);
}