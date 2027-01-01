using System;
using System.Collections.Generic;
using ToruVox.Core.Blocks;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Containers
{
    /// <summary>
    /// Unified block entity for chests, gravestones, FIFO pouches, and furnaces.
    /// </summary>
    public sealed class ContainerBlockEntity : BlockEntity
    {
        // Standard furnace slot indices
        public const int FurnaceInputSlot = 0;
        public const int FurnaceFuelSlot = 1;
        public const int FurnaceOutputSlot = 2;

        public string TitleKey { get; }
        public InventoryContainer Inventory { get; }
        public bool CanInsert { get; init; } = true;
        public bool DestroyWhenEmpty { get; init; } = false;
        public bool FifoEviction { get; init; } = false;

        // Furnace state (active when IsFurnace == true)
        public bool IsFurnace { get; init; } = false;
        public int BurnTimeRemaining { get; set; }
        public int BurnTimeTotal { get; set; }
        public int CookProgress { get; set; }
        public int CookProgressTotal { get; set; } = 160;

        private readonly List<RecipeDefinition>? _recipes;
        private readonly TagRegistry? _tags;
        private int _fifoWriteCursor;

        public event Action<ContainerBlockEntity>? OnContentsChanged;

        public ContainerBlockEntity(
            WorldBlockPos position,
            string titleKey,
            int slotCount,
            List<RecipeDefinition>? recipes = null,
            TagRegistry? tags = null)
            : base(position)
        {
            TitleKey = titleKey;
            Inventory = new InventoryContainer(slotCount);
            _recipes = recipes;
            _tags = tags;
        }

        public void NotifyChanged()
        {
            OnContentsChanged?.Invoke(this);
        }

        /// <summary>
        /// Inserts an item into a FIFO pouch, overwriting the oldest slot when full.
        /// </summary>
        public void InsertFifo(ItemStack stack, Registry<ItemDefinition> items)
        {
            if (stack.IsEmpty)
                return;

            ItemStack remainder = Inventory.AddItem(stack, items);
            if (!remainder.IsEmpty && FifoEviction)
            {
                Inventory.SetSlot(_fifoWriteCursor, remainder);
                _fifoWriteCursor = (_fifoWriteCursor + 1) % Inventory.Size;
            }

            NotifyChanged();
        }

        public override void Tick(WorldInstance world)
        {
            if (DestroyWhenEmpty && Inventory.IsEmpty())
            {
                world.SetVoxel(Position, CoreBlocks.AirRuntimeId);
                return;
            }

            if (IsFurnace && _recipes != null)
            {
                TickFurnace(world.ItemRegistry);
            }
        }

        private void TickFurnace(Registry<ItemDefinition> items)
        {
            bool dirty = false;

            if (BurnTimeRemaining > 0)
            {
                BurnTimeRemaining--;
                dirty = true;
            }

            ItemStack input = Inventory.GetSlot(FurnaceInputSlot);
            ItemStack fuel = Inventory.GetSlot(FurnaceFuelSlot);
            ItemStack output = Inventory.GetSlot(FurnaceOutputSlot);

            RecipeDefinition? recipe = FindSmeltingRecipe(input, items);

            if (recipe != null && CanAcceptOutput(recipe, output, items))
            {
                CookProgressTotal = recipe.SmeltingTicks > 0 ? recipe.SmeltingTicks : 160;

                // Consume fuel if not currently burning
                if (BurnTimeRemaining <= 0 && !fuel.IsEmpty)
                {
                    ItemDefinition fuelDef = items.Get(fuel.RuntimeItemId);
                    if (fuelDef.FuelBurnTicks > 0)
                    {
                        BurnTimeRemaining = fuelDef.FuelBurnTicks;
                        BurnTimeTotal = fuelDef.FuelBurnTicks;
                        Inventory.SetSlot(FurnaceFuelSlot, fuel.WithCount(fuel.Count - 1));
                        dirty = true;
                    }
                }

                if (BurnTimeRemaining > 0)
                {
                    CookProgress++;
                    dirty = true;

                    if (CookProgress >= CookProgressTotal)
                    {
                        CookProgress = 0;
                        uint resultId = items.GetRuntimeId(recipe.ResultItemId);
                        ItemStack produced = new(resultId, recipe.ResultCount);

                        (ItemStack mergedOutput, _) = output.Merge(produced, items.Get(resultId).MaxStackSize);
                        Inventory.SetSlot(FurnaceOutputSlot, mergedOutput);
                        Inventory.SetSlot(FurnaceInputSlot, input.WithCount(input.Count - 1));
                    }
                }
                else if (CookProgress > 0)
                {
                    CookProgress = System.Math.Max(0, CookProgress - 2);
                    dirty = true;
                }
            }
            else if (CookProgress > 0)
            {
                CookProgress = 0;
                dirty = true;
            }

            if (dirty)
            {
                NotifyChanged();
            }
        }

        private RecipeDefinition? FindSmeltingRecipe(ItemStack input, Registry<ItemDefinition> items)
        {
            if (input.IsEmpty || _recipes == null)
                return null;

            ItemDefinition inputDef = items.Get(input.RuntimeItemId);

            for (int i = 0; i < _recipes.Count; i++)
            {
                RecipeDefinition recipe = _recipes[i];
                if (recipe.Type != RecipeType.Smelting || recipe.Ingredients.Length == 0)
                    continue;

                RecipeIngredient req = recipe.Ingredients[0];
                if (!string.IsNullOrEmpty(req.ItemId) && req.ItemId == inputDef.Id)
                    return recipe;

                if (!string.IsNullOrEmpty(req.Tag) && _tags != null && _tags.HasTag(req.Tag, inputDef.Id))
                    return recipe;
            }

            return null;
        }

        private static bool CanAcceptOutput(RecipeDefinition recipe, ItemStack currentOutput, Registry<ItemDefinition> items)
        {
            if (!items.TryGet(recipe.ResultItemId, out ItemDefinition? resultDef) || resultDef == null)
                return false;

            if (currentOutput.IsEmpty)
                return true;

            if (currentOutput.RuntimeItemId != resultDef.RuntimeId)
                return false;

            return currentOutput.Count + recipe.ResultCount <= resultDef.MaxStackSize;
        }
    }
}
