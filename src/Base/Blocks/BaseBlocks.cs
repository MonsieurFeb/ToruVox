using ToruVox.Core.Blocks;
using ToruVox.Core.Modding;
using ToruVox.Core.Registries;
using System.Collections.Generic;

namespace ToruVox.Base.Blocks;

// Registers standard terrain, wood, stone, ore, workbench, and glass blocks
public static class BaseBlocks
{
    public const string Grass = "base:grass";
    public const string Dirt = "base:dirt";
    public const string Stone = "base:stone";
    public const string Log = "base:log";
    public const string Leaves = "base:leaves";
    public const string Planks = "base:planks";
    public const string Cobblestone = "base:cobblestone";
    public const string CoalOre = "base:coal_ore";
    public const string IronOre = "base:iron_ore";
    public const string GoldOre = "base:gold_ore";
    public const string DiamondOre = "base:diamond_ore";
    public const string Sand = "base:sand";

    public static void Register(Registry<BlockDefinition> blocks, TagRegistry tags)
    {
        // TextureKeys order: [0: +X, 1: -X, 2: +Y (top), 3: -Y (bottom), 4: +Z, 5: -Z]
        
        blocks.Register(Grass, new BlockDefinition(
            Grass,
            true,
            true,
            new[]
            {
                "base:grass_side", // +X
                "base:grass_side", // -X
                "base:grass_top",   // +Y (top)
                "base:dirt",        // -Y (bottom)
                "base:grass_side", // +Z
                "base:grass_side"  // -Z
            }
        ));

        blocks.Register(Dirt, new BlockDefinition(
            Dirt,
            true,
            true,
            new[]
            {
                "base:dirt", // +X
                "base:dirt", // -X
                "base:dirt", // +Y (top)
                "base:dirt", // -Y (bottom)
                "base:dirt", // +Z
                "base:dirt"  // -Z
            }
        ));

        blocks.Register(Stone, new BlockDefinition(
            Stone,
            true,
            true,
            new[]
            {
                "base:stone", // +X
                "base:stone", // -X
                "base:stone", // +Y (top)
                "base:stone", // -Y (bottom)
                "base:stone", // +Z
                "base:stone"  // -Z
            }
        ));

        blocks.Register(Log, new BlockDefinition(
            Log,
            true,
            true,
            new[]
            {
                "base:log_side", // +X
                "base:log_side", // -X
                "base:log_top",   // +Y (top)
                "base:log_top",   // -Y (bottom)
                "base:log_side", // +Z
                "base:log_side"  // -Z
            }
        ));

        blocks.Register(Leaves, new BlockDefinition(
            Leaves,
            true,
            false, // IsOpaque: false
            new[]
            {
                "base:leaves", // +X
                "base:leaves", // -X
                "base:leaves", // +Y (top)
                "base:leaves", // -Y (bottom)
                "base:leaves", // +Z
                "base:leaves"  // -Z
            }
        ));

        blocks.Register(Planks, new BlockDefinition(
            Planks,
            true,
            true,
            new[]
            {
                "base:planks", // +X
                "base:planks", // -X
                "base:planks", // +Y (top)
                "base:planks", // -Y (bottom)
                "base:planks", // +Z
                "base:planks"  // -Z
            }
        ));

        blocks.Register(Cobblestone, new BlockDefinition(
            Cobblestone,
            true,
            true,
            new[]
            {
                "base:cobblestone", // +X
                "base:cobblestone", // -X
                "base:cobblestone", // +Y (top)
                "base:cobblestone", // -Y (bottom)
                "base:cobblestone", // +Z
                "base:cobblestone"  // -Z
            }
        ));

        blocks.Register(CoalOre, new BlockDefinition(
            CoalOre,
            true,
            true,
            new[]
            {
                "base:coal_ore", // +X
                "base:coal_ore", // -X
                "base:coal_ore", // +Y (top)
                "base:coal_ore", // -Y (bottom)
                "base:coal_ore", // +Z
                "base:coal_ore"  // -Z
            }
        ));

        blocks.Register(IronOre, new BlockDefinition(
            IronOre,
            true,
            true,
            new[]
            {
                "base:iron_ore", // +X
                "base:iron_ore", // -X
                "base:iron_ore", // +Y (top)
                "base:iron_ore", // -Y (bottom)
                "base:iron_ore", // +Z
                "base:iron_ore"  // -Z
            }
        ));

        blocks.Register(GoldOre, new BlockDefinition(
            GoldOre,
            true,
            true,
            new[]
            {
                "base:gold_ore", // +X
                "base:gold_ore", // -X
                "base:gold_ore", // +Y (top)
                "base:gold_ore", // -Y (bottom)
                "base:gold_ore", // +Z
                "base:gold_ore"  // -Z
            }
        ));

        blocks.Register(DiamondOre, new BlockDefinition(
            DiamondOre,
            true,
            true,
            new[]
            {
                "base:diamond_ore", // +X
                "base:diamond_ore", // -X
                "base:diamond_ore", // +Y (top)
                "base:diamond_ore", // -Y (bottom)
                "base:diamond_ore", // +Z
                "base:diamond_ore"  // -Z
            }
        ));

        blocks.Register(Sand, new BlockDefinition(
            Sand,
            true,
            true,
            new[]
            {
                "base:sand", // +X
                "base:sand", // -X
                "base:sand", // +Y (top)
                "base:sand", // -Y (bottom)
                "base:sand", // +Z
                "base:sand"  // -Z
            }
        ));

        // Register tags
        tags.Add("core:logs", Log);
        tags.Add("core:stone", Stone);
        tags.Add("core:stone", Cobblestone);
    }
}