using ToruVox.Base.Items;
using ToruVox.Core.Blocks;
using ToruVox.Core.Registries;

namespace ToruVox.Base.Blocks;

/// <summary>
/// Registers standard terrain, wood, stone, ore, light, and shaped blocks with mining progression and drop tables.
/// </summary>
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
    public const string Gravel = "base:gravel";
    public const string Silt = "base:silt";
    public const string Torch = "base:torch";
    public const string SlabH = "base:slab_h";
    public const string SlabV = "base:slab_v";
    public const string Stairs = "base:stairs";
    public const string Sapling = "base:sapling";
    public const string WaterSource = "base:water_source";
    public const string WaterFlowing = "base:water_flowing";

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
                "base:grass_top",  // +Y (top)
                "base:dirt",       // -Y (bottom)
                "base:grass_side", // +Z
                "base:grass_side"  // -Z
            }
        )
        {
            Hardness = 0.6f,
            EffectiveToolTag = "core:shovels",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Dirt)]
        });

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
        )
        {
            Hardness = 0.5f,
            EffectiveToolTag = "core:shovels",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Dirt)]
        });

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
        )
        {
            Hardness = 1.5f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 1,
            DropTable = [new BlockDropEntry(Cobblestone)]
        });

        blocks.Register(Log, new BlockDefinition(
            Log,
            true,
            true,
            new[]
            {
                "base:log_side", // +X
                "base:log_side", // -X
                "base:log_top",  // +Y (top)
                "base:log_top",  // -Y (bottom)
                "base:log_side", // +Z
                "base:log_side"  // -Z
            }
        )
        {
            Hardness = 2.0f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Log)]
        });

        blocks.Register(Leaves, new BlockDefinition(
            Leaves,
            true,
            false,
            new[]
            {
                "base:leaves", // +X
                "base:leaves", // -X
                "base:leaves", // +Y (top)
                "base:leaves", // -Y (bottom)
                "base:leaves", // +Z
                "base:leaves"  // -Z
            }
        )
        {
            Decay = new DecayProperties("core:logs", 4, 20),
            Hardness = 0.2f,
            MinToolTier = 0,
            DropTable =
            [
                new BlockDropEntry(Sapling, 1, 1, 0.08f),
                new BlockDropEntry(BaseItems.Stick, 1, 2, 0.12f)
            ]
        });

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
        )
        {
            Hardness = 2.0f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Planks)]
        });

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
        )
        {
            Hardness = 2.0f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 1,
            DropTable = [new BlockDropEntry(Cobblestone)]
        });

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
        )
        {
            Hardness = 3.0f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 1,
            DropTable = [new BlockDropEntry(BaseItems.Coal)]
        });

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
        )
        {
            Hardness = 3.0f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 2,
            DropTable = [new BlockDropEntry(BaseItems.RawIron)]
        });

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
        )
        {
            Hardness = 3.0f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 3,
            DropTable = [new BlockDropEntry(GoldOre)]
        });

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
        )
        {
            Hardness = 3.5f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 3,
            DropTable = [new BlockDropEntry(BaseItems.Diamond)]
        });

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
        )
        {
            Collapse = new CollapseProperties(true, 1),
            Hardness = 0.5f,
            EffectiveToolTag = "core:shovels",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Sand)]
        });

        blocks.Register(Gravel, new BlockDefinition(
            Gravel,
            true,
            true,
            new[]
            {
                "base:gravel", // +X
                "base:gravel", // -X
                "base:gravel", // +Y (top)
                "base:gravel", // -Y (bottom)
                "base:gravel", // +Z
                "base:gravel"  // -Z
            }
        )
        {
            Collapse = new CollapseProperties(true, 0),
            Hardness = 0.6f,
            EffectiveToolTag = "core:shovels",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Gravel)]
        });

        blocks.Register(Silt, new BlockDefinition(
            Silt,
            true,
            true,
            new[]
            {
                "base:silt", // +X
                "base:silt", // -X
                "base:silt", // +Y (top)
                "base:silt", // -Y (bottom)
                "base:silt", // +Z
                "base:silt"  // -Z
            }
        )
        {
            Collapse = new CollapseProperties(true, 1),
            Hardness = 0.5f,
            EffectiveToolTag = "core:shovels",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Silt)]
        });

        blocks.Register(Torch, new BlockDefinition(
            Torch,
            false,
            false,
            new[]
            {
                "base:torch", // +X
                "base:torch", // -X
                "base:torch", // +Y (top)
                "base:torch", // -Y (bottom)
                "base:torch", // +Z
                "base:torch"  // -Z
            }
        )
        {
            Shape = VoxelShape.TorchFloor,
            RenderPass = RenderPassType.Cutout,
            LightEmission = 14,
            LightOpacity = 0,
            Hardness = 0f,
            DropTable = [new BlockDropEntry(Torch)]
        });

        blocks.Register(SlabH, new BlockDefinition(
            SlabH,
            true,
            false,
            new[]
            {
                "base:planks", // +X
                "base:planks", // -X
                "base:planks", // +Y (top)
                "base:planks", // -Y (bottom)
                "base:planks", // +Z
                "base:planks"  // -Z
            }
        )
        {
            Shape = VoxelShape.SlabBottom,
            DynamicShape = voxel => (((voxel >> 20) & 1) != 0) ? VoxelShape.SlabTop : VoxelShape.SlabBottom,
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 1,
            Hardness = 2.0f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(SlabH)]
        });

        blocks.Register(SlabV, new BlockDefinition(
            SlabV,
            true,
            false,
            new[]
            {
                "base:stone", // +X
                "base:stone", // -X
                "base:stone", // +Y (top)
                "base:stone", // -Y (bottom)
                "base:stone", // +Z
                "base:stone"  // -Z
            }
        )
        {
            Shape = VoxelShape.GetVerticalSlabShape(0),
            DynamicShape = voxel => VoxelShape.GetVerticalSlabShape((int)((voxel >> 20) & 3)),
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 1,
            Hardness = 2.0f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 1,
            DropTable = [new BlockDropEntry(SlabV)]
        });

        blocks.Register(Stairs, new BlockDefinition(
            Stairs,
            true,
            false,
            new[]
            {
                "base:planks", // +X
                "base:planks", // -X
                "base:planks", // +Y (top)
                "base:planks", // -Y (bottom)
                "base:planks", // +Z
                "base:planks"  // -Z
            }
        )
        {
            Shape = VoxelShape.GetStairsShape(0, false),
            DynamicShape = voxel =>
            {
                int meta = (int)((voxel >> 20) & 0xFFF);
                return VoxelShape.GetStairsShape(meta & 3, (meta & 4) != 0);
            },
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 1,
            Hardness = 2.0f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = [new BlockDropEntry(Stairs)]
        });

        blocks.Register(Sapling, new BlockDefinition(
            Sapling,
            false,
            false,
            new[]
            {
                "base:sapling", // +X
                "base:sapling", // -X
                "base:sapling", // +Y (top)
                "base:sapling", // -Y (bottom)
                "base:sapling", // +Z
                "base:sapling"  // -Z
            }
        )
        {
            Shape = VoxelShape.Empty,
            RenderPass = RenderPassType.Cutout,
            LightOpacity = 0,
            Hardness = 0f,
            DropTable = [new BlockDropEntry(Sapling)]
        });

        static double GetWaterFillHeight(uint voxel)
        {
            int level = (int)((voxel >> 20) & 0x7);
            if (level == 0)
                level = 5;

            return level switch
            {
                5 => 0.88,
                4 => 0.72,
                3 => 0.56,
                2 => 0.40,
                1 => 0.24,
                _ => 0.0
            };
        }

        blocks.Register(WaterSource, new BlockDefinition(
            WaterSource,
            false,
            false,
            new[]
            {
                "base:water", // +X
                "base:water", // -X
                "base:water", // +Y (top)
                "base:water", // -Y (bottom)
                "base:water", // +Z
                "base:water"  // -Z
            }
        )
        {
            Shape = VoxelShape.Empty,
            RenderPass = RenderPassType.Liquid,
            LightOpacity = 2,
            Medium = MediumPhysics.Liquid,
            MediumFillHeight = GetWaterFillHeight,
            Hardness = -1f
        });

        blocks.Register(WaterFlowing, new BlockDefinition(
            WaterFlowing,
            false,
            false,
            new[]
            {
                "base:water", // +X
                "base:water", // -X
                "base:water", // +Y (top)
                "base:water", // -Y (bottom)
                "base:water", // +Z
                "base:water"  // -Z
            }
        )
        {
            Shape = VoxelShape.Empty,
            RenderPass = RenderPassType.Liquid,
            LightOpacity = 2,
            Medium = MediumPhysics.Liquid,
            MediumFillHeight = GetWaterFillHeight,
            Hardness = -1f
        });

        // Register tags
        tags.Add("core:logs", Log);
        tags.Add("core:planks", Planks);
        tags.Add("core:stone", Stone);
        tags.Add("core:stone", Cobblestone);
    }
}
