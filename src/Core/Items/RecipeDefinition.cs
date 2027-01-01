using System;

namespace ToruVox.Core.Items
{
    public enum RecipeType
    {
        Grid2x2,
        Grid3x3,
        Smelting
    }

    /// <summary>
    /// Single recipe input slot matched either by exact item ID or by a semantic tag.
    /// </summary>
    public readonly record struct RecipeIngredient(string? ItemId = null, string? Tag = null)
    {
        public bool IsEmpty => string.IsNullOrEmpty(ItemId) && string.IsNullOrEmpty(Tag);

        public static RecipeIngredient FromItem(string itemId) => new(ItemId: itemId);
        public static RecipeIngredient FromTag(string tag) => new(Tag: tag);
    }

    /// <summary>
    /// Defines a crafting or smelting recipe with input ingredients, output item, and processing duration.
    /// </summary>
    public sealed class RecipeDefinition
    {
        public string Id { get; init; } = string.Empty;
        public RecipeType Type { get; init; } = RecipeType.Grid3x3;
        public bool IsShapeless { get; init; } = false;

        // Length 4 for Grid2x2, 9 for Grid3x3, or 1 for Smelting
        public RecipeIngredient[] Ingredients { get; init; } = Array.Empty<RecipeIngredient>();

        public string ResultItemId { get; init; } = string.Empty;
        public int ResultCount { get; init; } = 1;
        public int SmeltingTicks { get; init; } = 160; // Default 8 seconds (160 ticks) for furnace smelting
    }
}
