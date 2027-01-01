using System.Collections.Generic;
using ToruVox.Base.Blocks;
using ToruVox.Core.Items;

namespace ToruVox.Base.Items;

/// <summary>
/// Registers all base 2x2 crafting, 3x3 workbench crafting, and furnace smelting recipes using tags and item IDs.
/// </summary>
public static class BaseRecipes
{
    public static void Register(List<RecipeDefinition> recipes)
    {
        RegisterGrid2x2Recipes(recipes);
        RegisterGrid3x3Recipes(recipes);
        RegisterSmeltingRecipes(recipes);
    }

    private static void RegisterGrid2x2Recipes(List<RecipeDefinition> recipes)
    {
        var empty = default(RecipeIngredient);
        var logTag = RecipeIngredient.FromTag("core:logs");
        var plankTag = RecipeIngredient.FromTag("core:planks");
        var stick = RecipeIngredient.FromItem(BaseItems.Stick);
        var coal = RecipeIngredient.FromItem(BaseItems.Coal);

        // 1 Log -> 4 Planks (shapeless)
        recipes.Add(new RecipeDefinition
        {
            Id = "base:planks_from_log",
            Type = RecipeType.Grid2x2,
            IsShapeless = true,
            Ingredients = new[] { logTag, empty, empty, empty },
            ResultItemId = BaseBlocks.Planks,
            ResultCount = 4
        });

        // 2 Planks vertically -> 4 Sticks
        recipes.Add(new RecipeDefinition
        {
            Id = "base:sticks_from_planks",
            Type = RecipeType.Grid2x2,
            IsShapeless = false,
            Ingredients = new[]
            {
                plankTag, empty,
                plankTag, empty
            },
            ResultItemId = BaseItems.Stick,
            ResultCount = 4
        });

        // 2x2 Planks -> 1 Workbench
        recipes.Add(new RecipeDefinition
        {
            Id = "base:workbench",
            Type = RecipeType.Grid2x2,
            IsShapeless = false,
            Ingredients = new[]
            {
                plankTag, plankTag,
                plankTag, plankTag
            },
            ResultItemId = BaseStorageBlocks.Workbench,
            ResultCount = 1
        });

        // Coal over Stick -> 4 Torches
        recipes.Add(new RecipeDefinition
        {
            Id = "base:torches",
            Type = RecipeType.Grid2x2,
            IsShapeless = false,
            Ingredients = new[]
            {
                coal,  empty,
                stick, empty
            },
            ResultItemId = BaseBlocks.Torch,
            ResultCount = 4
        });
    }

    private static void RegisterGrid3x3Recipes(List<RecipeDefinition> recipes)
    {
        var empty = default(RecipeIngredient);
        var plankTag = RecipeIngredient.FromTag("core:planks");
        var stoneTag = RecipeIngredient.FromTag("core:stone");
        var iron = RecipeIngredient.FromItem(BaseItems.IronIngot);
        var stick = RecipeIngredient.FromItem(BaseItems.Stick);
        var leaves = RecipeIngredient.FromItem(BaseBlocks.Leaves);

        // 8 Stone ring -> 1 Furnace
        recipes.Add(new RecipeDefinition
        {
            Id = "base:furnace",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                stoneTag, stoneTag, stoneTag,
                stoneTag, empty,    stoneTag,
                stoneTag, stoneTag, stoneTag
            },
            ResultItemId = BaseStorageBlocks.Furnace,
            ResultCount = 1
        });

        // 8 Planks ring -> 1 Chest
        recipes.Add(new RecipeDefinition
        {
            Id = "base:chest",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                plankTag, plankTag, plankTag,
                plankTag, empty,    plankTag,
                plankTag, plankTag, plankTag
            },
            ResultItemId = BaseStorageBlocks.Chest,
            ResultCount = 1
        });

        // 3 Leaves over 3 Planks -> 1 Bed
        recipes.Add(new RecipeDefinition
        {
            Id = "base:bed",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                empty,    empty,    empty,
                leaves,   leaves,   leaves,
                plankTag, plankTag, plankTag
            },
            ResultItemId = BaseStorageBlocks.Bed,
            ResultCount = 1
        });

        // U-shape Iron -> 1 Empty Bucket
        recipes.Add(new RecipeDefinition
        {
            Id = "base:bucket_empty",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                empty, empty, empty,
                iron,  empty, iron,
                empty, iron,  empty
            },
            ResultItemId = BaseItems.BucketEmpty,
            ResultCount = 1
        });

        // 3 Planks row -> 6 Horizontal Slabs
        recipes.Add(new RecipeDefinition
        {
            Id = "base:slab_h",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                empty,    empty,    empty,
                empty,    empty,    empty,
                plankTag, plankTag, plankTag
            },
            ResultItemId = BaseBlocks.SlabH,
            ResultCount = 6
        });

        // Register 3 tool tiers (Wooden, Stone, Iron)
        RegisterToolSet(recipes, plankTag, stick, BaseItems.WoodenPickaxe, BaseItems.WoodenAxe, BaseItems.WoodenShovel, "wooden");
        RegisterToolSet(recipes, stoneTag, stick, BaseItems.StonePickaxe, BaseItems.StoneAxe, BaseItems.StoneShovel, "stone");
        RegisterToolSet(recipes, iron, stick, BaseItems.IronPickaxe, BaseItems.IronAxe, BaseItems.IronShovel, "iron");
    }

    private static void RegisterToolSet(
        List<RecipeDefinition> recipes,
        RecipeIngredient headMaterial,
        RecipeIngredient stick,
        string pickaxeId,
        string axeId,
        string shovelId,
        string tierPrefix)
    {
        var empty = default(RecipeIngredient);

        // Pickaxe
        recipes.Add(new RecipeDefinition
        {
            Id = $"base:{tierPrefix}_pickaxe",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                headMaterial, headMaterial, headMaterial,
                empty,        stick,        empty,
                empty,        stick,        empty
            },
            ResultItemId = pickaxeId,
            ResultCount = 1
        });

        // Axe
        recipes.Add(new RecipeDefinition
        {
            Id = $"base:{tierPrefix}_axe",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                headMaterial, headMaterial, empty,
                headMaterial, stick,        empty,
                empty,        stick,        empty
            },
            ResultItemId = axeId,
            ResultCount = 1
        });

        // Shovel
        recipes.Add(new RecipeDefinition
        {
            Id = $"base:{tierPrefix}_shovel",
            Type = RecipeType.Grid3x3,
            Ingredients = new[]
            {
                empty, headMaterial, empty,
                empty, stick,        empty,
                empty, stick,        empty
            },
            ResultItemId = shovelId,
            ResultCount = 1
        });
    }

    private static void RegisterSmeltingRecipes(List<RecipeDefinition> recipes)
    {
        recipes.Add(new RecipeDefinition
        {
            Id = "base:smelt_raw_iron",
            Type = RecipeType.Smelting,
            Ingredients = new[] { RecipeIngredient.FromItem(BaseItems.RawIron) },
            ResultItemId = BaseItems.IronIngot,
            ResultCount = 1,
            SmeltingTicks = 160
        });

        recipes.Add(new RecipeDefinition
        {
            Id = "base:smelt_iron_ore",
            Type = RecipeType.Smelting,
            Ingredients = new[] { RecipeIngredient.FromItem(BaseBlocks.IronOre) },
            ResultItemId = BaseItems.IronIngot,
            ResultCount = 1,
            SmeltingTicks = 160
        });

        recipes.Add(new RecipeDefinition
        {
            Id = "base:smelt_gold_ore",
            Type = RecipeType.Smelting,
            Ingredients = new[] { RecipeIngredient.FromItem(BaseBlocks.GoldOre) },
            ResultItemId = BaseItems.GoldIngot,
            ResultCount = 1,
            SmeltingTicks = 160
        });
    }
}
