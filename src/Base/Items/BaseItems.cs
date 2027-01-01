using ToruVox.Base.Blocks;
using ToruVox.Core.Blocks;
using ToruVox.Core.Items;
using ToruVox.Core.Registries;

namespace ToruVox.Base.Items;

/// <summary>
/// Registers all base items, materials, buckets, three-tier tools, and block-item mappings.
/// </summary>
public static class BaseItems
{
    public const string Empty = "core:empty";

    // Materials & resources
    public const string Stick = "base:stick";
    public const string Coal = "base:coal";
    public const string RawIron = "base:raw_iron";
    public const string IronIngot = "base:iron_ingot";
    public const string GoldIngot = "base:gold_ingot";
    public const string Diamond = "base:diamond";

    // Buckets
    public const string BucketEmpty = "base:bucket_empty";
    public const string BucketWater = "base:bucket_water";

    // Wooden tools (Tier 1)
    public const string WoodenPickaxe = "base:wooden_pickaxe";
    public const string WoodenAxe = "base:wooden_axe";
    public const string WoodenShovel = "base:wooden_shovel";

    // Stone tools (Tier 2)
    public const string StonePickaxe = "base:stone_pickaxe";
    public const string StoneAxe = "base:stone_axe";
    public const string StoneShovel = "base:stone_shovel";

    // Iron tools (Tier 3)
    public const string IronPickaxe = "base:iron_pickaxe";
    public const string IronAxe = "base:iron_axe";
    public const string IronShovel = "base:iron_shovel";

    public static void Register(
        Registry<ItemDefinition> items,
        Registry<BlockDefinition> blocks,
        TagRegistry tags)
    {
        // Slot 0 reserved for empty item stack
        RegisterItem(items, new ItemDefinition(Empty, string.Empty, 0));

        // Register placeable block items matching registered blocks
        RegisterBlockItems(items, blocks);

        // Materials & fuel
        RegisterItem(items, new ItemDefinition(Stick, "base:item_stick", 64) { FuelBurnTicks = 100 });
        RegisterItem(items, new ItemDefinition(Coal, "base:item_coal", 64) { FuelBurnTicks = 1600 });
        RegisterItem(items, new ItemDefinition(RawIron, "base:item_raw_iron", 64));
        RegisterItem(items, new ItemDefinition(IronIngot, "base:item_iron_ingot", 64));
        RegisterItem(items, new ItemDefinition(GoldIngot, "base:item_gold_ingot", 64));
        RegisterItem(items, new ItemDefinition(Diamond, "base:item_diamond", 64));

        // Buckets
        RegisterItem(items, new ItemDefinition(BucketEmpty, "base:item_bucket_empty", 16));
        RegisterItem(items, new ItemDefinition(BucketWater, "base:item_bucket_water", 1));

        // Wooden tools (Tier 1, 60 durability, 2.0x speed)
        RegisterTool(items, WoodenPickaxe, "base:item_wooden_pickaxe", "core:pickaxes", 1, 60, 2.0f);
        RegisterTool(items, WoodenAxe, "base:item_wooden_axe", "core:axes", 1, 60, 2.0f);
        RegisterTool(items, WoodenShovel, "base:item_wooden_shovel", "core:shovels", 1, 60, 2.0f);

        // Stone tools (Tier 2, 132 durability, 4.0x speed)
        RegisterTool(items, StonePickaxe, "base:item_stone_pickaxe", "core:pickaxes", 2, 132, 4.0f);
        RegisterTool(items, StoneAxe, "base:item_stone_axe", "core:axes", 2, 132, 4.0f);
        RegisterTool(items, StoneShovel, "base:item_stone_shovel", "core:shovels", 2, 132, 4.0f);

        // Iron tools (Tier 3, 250 durability, 6.0x speed)
        RegisterTool(items, IronPickaxe, "base:item_iron_pickaxe", "core:pickaxes", 3, 250, 6.0f);
        RegisterTool(items, IronAxe, "base:item_iron_axe", "core:axes", 3, 250, 6.0f);
        RegisterTool(items, IronShovel, "base:item_iron_shovel", "core:shovels", 3, 250, 6.0f);

        // Register tool & fuel tags
        tags.Add("core:pickaxes", WoodenPickaxe, StonePickaxe, IronPickaxe);
        tags.Add("core:axes", WoodenAxe, StoneAxe, IronAxe);
        tags.Add("core:shovels", WoodenShovel, StoneShovel, IronShovel);
        tags.Add("core:fuels", Coal, Stick, BaseBlocks.Planks, BaseBlocks.Log);
    }

    private static void RegisterBlockItems(Registry<ItemDefinition> items, Registry<BlockDefinition> blocks)
    {
        string[] placeableBlockIds =
        {
            BaseBlocks.Grass,
            BaseBlocks.Dirt,
            BaseBlocks.Stone,
            BaseBlocks.Log,
            BaseBlocks.Leaves,
            BaseBlocks.Planks,
            BaseBlocks.Cobblestone,
            BaseBlocks.CoalOre,
            BaseBlocks.IronOre,
            BaseBlocks.GoldOre,
            BaseBlocks.DiamondOre,
            BaseBlocks.Sand,
            BaseBlocks.Gravel,
            BaseBlocks.Silt,
            BaseBlocks.Torch,
            BaseBlocks.SlabH,
            BaseBlocks.SlabV,
            BaseBlocks.Stairs,
            BaseBlocks.Sapling,
            BaseStorageBlocks.Workbench,
            BaseStorageBlocks.Furnace,
            BaseStorageBlocks.Chest,
            BaseStorageBlocks.Bed
        };

        for (int i = 0; i < placeableBlockIds.Length; i++)
        {
            string blockId = placeableBlockIds[i];
            if (!blocks.TryGet(blockId, out BlockDefinition? blockDef) || blockDef == null)
                continue;

            string iconKey = blockDef.TextureKeys.Length > 2 ? blockDef.TextureKeys[2] : blockId;
            RegisterItem(items, new ItemDefinition(blockId, iconKey, 64)
            {
                PlaceBlockId = blockId,
                FuelBurnTicks = blockId is BaseBlocks.Planks or BaseBlocks.Log ? 300 : 0
            });
        }
    }

    private static void RegisterTool(
        Registry<ItemDefinition> items,
        string id,
        string iconKey,
        string toolTag,
        int tier,
        int maxDurability,
        float speedMultiplier)
    {
        RegisterItem(items, new ItemDefinition(id, iconKey, 1)
        {
            ToolTag = toolTag,
            ToolTier = tier,
            MaxDurability = maxDurability,
            MiningSpeedMultiplier = speedMultiplier
        });
    }

    private static void RegisterItem(Registry<ItemDefinition> items, ItemDefinition def)
    {
        uint id = items.Register(def.Id, def);
        def.RuntimeId = id;
    }
}
