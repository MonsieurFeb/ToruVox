using ToruVox.Core.Blocks;
using ToruVox.Core.Registries;

namespace ToruVox.Base.Blocks;

/// <summary>
/// Registers functional storage, crafting, smelting, respawn, gravestone, and FIFO pouch blocks.
/// </summary>
public static class BaseStorageBlocks
{
    public const string Workbench = "base:workbench";
    public const string Furnace = "base:furnace";
    public const string Chest = "base:chest";
    public const string Bed = "base:bed";
    public const string Gravestone = "base:gravestone";
    public const string Pouch = "base:pouch";

    public static void Register(Registry<BlockDefinition> blocks, TagRegistry tags)
    {
        // TextureKeys order: [0: +X, 1: -X, 2: +Y (top), 3: -Y (bottom), 4: +Z, 5: -Z]

        blocks.Register(Workbench, new BlockDefinition(
            Workbench,
            isSolid: true,
            isOpaque: true,
            "base:workbench_side",
            "base:workbench_side",
            "base:workbench_top",
            "base:planks",
            "base:workbench_front",
            "base:workbench_side")
        {
            Hardness = 2.0f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = new[] { new BlockDropEntry(Workbench) }
        });

        blocks.Register(Furnace, new BlockDefinition(
            Furnace,
            isSolid: true,
            isOpaque: true,
            "base:furnace_side",
            "base:furnace_side",
            "base:furnace_top",
            "base:furnace_top",
            "base:furnace_front",
            "base:furnace_side")
        {
            Hardness = 3.5f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 1,
            DropTable = new[] { new BlockDropEntry(Furnace) }
        });

        blocks.Register(Chest, new BlockDefinition(
            Chest,
            isSolid: true,
            isOpaque: false,
            "base:chest_side",
            "base:chest_side",
            "base:chest_top",
            "base:chest_top",
            "base:chest_front",
            "base:chest_side")
        {
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 1,
            Hardness = 2.5f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = new[] { new BlockDropEntry(Chest) }
        });

        blocks.Register(Bed, new BlockDefinition(
            Bed,
            isSolid: true,
            isOpaque: false,
            "base:bed_side",
            "base:bed_side",
            "base:bed_top",
            "base:planks",
            "base:bed_end",
            "base:bed_end")
        {
            Shape = VoxelShape.SlabBottom,
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 1,
            Hardness = 0.8f,
            EffectiveToolTag = "core:axes",
            MinToolTier = 0,
            DropTable = new[] { new BlockDropEntry(Bed) }
        });

        blocks.Register(Gravestone, new BlockDefinition(
            Gravestone,
            isSolid: true,
            isOpaque: false,
            "base:gravestone_side",
            "base:gravestone_side",
            "base:gravestone_top",
            "base:stone",
            "base:gravestone_front",
            "base:gravestone_side")
        {
            Shape = VoxelShape.SlabBottom,
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 0,
            Hardness = 2.0f,
            EffectiveToolTag = "core:pickaxes",
            MinToolTier = 0,
            DropTable = System.Array.Empty<BlockDropEntry>()
        });

        blocks.Register(Pouch, new BlockDefinition(
            Pouch,
            isSolid: false,
            isOpaque: false,
            "base:pouch",
            "base:pouch",
            "base:pouch_top",
            "base:pouch",
            "base:pouch",
            "base:pouch")
        {
            Shape = VoxelShape.SlabBottom,
            RenderPass = RenderPassType.NonFull,
            LightOpacity = 0,
            Hardness = 0.3f,
            MinToolTier = 0,
            DropTable = System.Array.Empty<BlockDropEntry>()
        });

        tags.Add("core:functional_blocks", Workbench, Furnace, Chest, Bed);
    }
}
