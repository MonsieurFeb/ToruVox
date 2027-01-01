using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Containers;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Session
{
    /// <summary>
    /// Handles server-authoritative inventory clicks, Shift-transfers, double-click gathering, sorting, dropping, crafting, and container interactions.
    /// </summary>
    public sealed class InventoryCommandHandler
    {
        public const int PlayerInventoryContainerId = 0;

        private readonly WorldInstance _world;
        private readonly Registry<ItemDefinition> _items;
        private readonly List<RecipeDefinition> _recipes;
        private readonly TagRegistry _tags;
        private readonly EntityManager _entities;
        private readonly ConcurrentQueue<ISessionEvent> _eventQueue;

        private int _nextContainerId = 1;

        public InventoryCommandHandler(
            WorldInstance world,
            Registry<ItemDefinition> items,
            List<RecipeDefinition> recipes,
            TagRegistry tags,
            EntityManager entities,
            ConcurrentQueue<ISessionEvent> eventQueue)
        {
            _world = world;
            _items = items;
            _recipes = recipes;
            _tags = tags;
            _entities = entities;
            _eventQueue = eventQueue;
        }

        public void HandleSelectHotbarSlot(PlayerEntity player, SelectHotbarSlotCommand cmd)
        {
            if (cmd.SlotIndex >= 0 && cmd.SlotIndex < InventoryContainer.HotbarSize)
            {
                player.SelectedHotbarSlot = cmd.SlotIndex;
                SyncPlayerSelectedBlock(player);
                NotifyInventoryUpdated(player);
            }
        }

        public void HandleCloseContainer(PlayerEntity player)
        {
            if (!player.CursorStack.IsEmpty)
            {
                ItemStack remainder = player.Inventory.AddItem(player.CursorStack, _items);
                if (!remainder.IsEmpty)
                {
                    SpawnDroppedFromPlayer(player, remainder);
                }
                player.CursorStack = ItemStack.Empty;
                NotifyInventoryUpdated(player);
            }

            player.OpenContainerId = null;
            player.OpenContainerPos = null;
        }

        public void OpenContainerAt(PlayerEntity player, WorldBlockPos pos, ContainerLayoutType layoutType, string titleKey, int columns, int rows, ItemStack[] slots, float burnProgress = 0f, float cookProgress = 0f)
        {
            int containerId = _nextContainerId++;
            player.OpenContainerId = containerId;
            player.OpenContainerPos = pos;

            _eventQueue.Enqueue(new OpenContainerEvent(
                containerId,
                titleKey,
                layoutType,
                columns,
                rows,
                (ItemStack[])slots.Clone(),
                burnProgress,
                cookProgress));
        }

        public void SendContainerSnapshot(PlayerEntity player, ContainerBlockEntity container)
        {
            if (!player.OpenContainerId.HasValue || player.OpenContainerPos != container.Position)
                return;

            ContainerLayoutType layout = container.IsFurnace
                ? ContainerLayoutType.Furnace
                : (container.CanInsert ? ContainerLayoutType.Grid : ContainerLayoutType.ReadOnlyGrid);

            int cols = container.IsFurnace ? 3 : 9;
            int rows = System.Math.Max(1, (container.Inventory.Size + cols - 1) / cols);

            float burnProgress = container.BurnTimeTotal > 0
                ? (float)container.BurnTimeRemaining / container.BurnTimeTotal
                : 0f;
            float cookProgress = container.CookProgressTotal > 0
                ? (float)container.CookProgress / container.CookProgressTotal
                : 0f;

            _eventQueue.Enqueue(new OpenContainerEvent(
                player.OpenContainerId.Value,
                container.TitleKey,
                layout,
                cols,
                rows,
                (ItemStack[])container.Inventory.Slots.Clone(),
                burnProgress,
                cookProgress));
        }

        public void HandleSlotClick(PlayerEntity player, SlotClickCommand cmd)
        {
            ContainerBlockEntity? external = GetActiveContainerEntity(player);
            bool isExternal = cmd.ContainerId != PlayerInventoryContainerId && external != null && player.OpenContainerId == cmd.ContainerId;

            InventoryContainer targetInv = isExternal ? external!.Inventory : player.Inventory;
            int slotIndex = cmd.SlotIndex;

            if ((uint)slotIndex >= (uint)targetInv.Size)
                return;

            bool canInsertTarget = !isExternal || (external!.CanInsert && !(external.IsFurnace && slotIndex == ContainerBlockEntity.FurnaceOutputSlot));

            if (cmd.ShiftClick)
            {
                HandleShiftClick(player, targetInv, external, isExternal, slotIndex);
            }
            else if (cmd.DoubleClick)
            {
                if (!player.CursorStack.IsEmpty)
                {
                    player.CursorStack = player.Inventory.CollectMatchingToCursor(player.CursorStack, _items);
                    if (isExternal && external != null)
                    {
                        player.CursorStack = external.Inventory.CollectMatchingToCursor(player.CursorStack, _items);
                    }
                }
            }
            else
            {
                HandleStandardSlotClick(player, targetInv, slotIndex, cmd.Button, canInsertTarget);
            }

            SyncPlayerSelectedBlock(player);
            NotifyInventoryUpdated(player);

            if (isExternal && external != null)
            {
                external.NotifyChanged();
                SendContainerSnapshot(player, external);
            }
        }

        private void HandleShiftClick(PlayerEntity player, InventoryContainer targetInv, ContainerBlockEntity? external, bool isExternal, int slotIndex)
        {
            ItemStack source = targetInv.GetSlot(slotIndex);
            if (source.IsEmpty)
                return;

            if (isExternal && external != null)
            {
                // Move from external container into player's inventory
                ItemStack remainder = player.Inventory.AddItem(source, _items);
                targetInv.SetSlot(slotIndex, remainder);
            }
            else if (external != null && player.OpenContainerId.HasValue && external.CanInsert)
            {
                // Move from player's inventory into open external container
                int endSlot = external.IsFurnace ? ContainerBlockEntity.FurnaceOutputSlot : external.Inventory.Size;
                ItemStack remainder = external.Inventory.AddItem(source, _items, 0, endSlot);
                player.Inventory.SetSlot(slotIndex, remainder);
            }
            else
            {
                // Internal player transfer (hotbar <-> main inventory)
                player.Inventory.QuickMoveInternal(slotIndex, _items);
            }
        }

        private void HandleStandardSlotClick(PlayerEntity player, InventoryContainer inv, int slotIndex, SlotMouseButton button, bool canInsert)
        {
            ItemStack slotStack = inv.GetSlot(slotIndex);
            ItemStack cursor = player.CursorStack;

            if (button == SlotMouseButton.Left)
            {
                if (cursor.IsEmpty)
                {
                    if (!slotStack.IsEmpty)
                    {
                        player.CursorStack = slotStack;
                        inv.SetSlot(slotIndex, ItemStack.Empty);
                    }
                }
                else if (slotStack.IsEmpty)
                {
                    if (canInsert)
                    {
                        inv.SetSlot(slotIndex, cursor);
                        player.CursorStack = ItemStack.Empty;
                    }
                }
                else if (canInsert && slotStack.CanMergeWith(cursor, _items.Get(cursor.RuntimeItemId).MaxStackSize))
                {
                    int maxStack = _items.Get(cursor.RuntimeItemId).MaxStackSize;
                    (ItemStack merged, ItemStack remainder) = slotStack.Merge(cursor, maxStack);
                    inv.SetSlot(slotIndex, merged);
                    player.CursorStack = remainder;
                }
                else if (canInsert)
                {
                    inv.SetSlot(slotIndex, cursor);
                    player.CursorStack = slotStack;
                }
            }
            else if (button == SlotMouseButton.Right)
            {
                if (cursor.IsEmpty)
                {
                    if (!slotStack.IsEmpty)
                    {
                        (ItemStack remaining, ItemStack split) = slotStack.SplitHalf();
                        inv.SetSlot(slotIndex, remaining);
                        player.CursorStack = split;
                    }
                }
                else if (canInsert)
                {
                    int maxStack = _items.Get(cursor.RuntimeItemId).MaxStackSize;
                    if (slotStack.IsEmpty)
                    {
                        inv.SetSlot(slotIndex, cursor.WithCount(1));
                        player.CursorStack = cursor.WithCount(cursor.Count - 1);
                    }
                    else if (slotStack.CanMergeWith(cursor, maxStack))
                    {
                        inv.SetSlot(slotIndex, slotStack.WithCount(slotStack.Count + 1));
                        player.CursorStack = cursor.WithCount(cursor.Count - 1);
                    }
                }
            }
        }

        public void HandleSortContainer(PlayerEntity player, SortContainerCommand cmd)
        {
            if (cmd.ContainerId == PlayerInventoryContainerId)
            {
                // Sort main inventory (slots 9..35) while keeping hotbar order intact
                player.Inventory.Sort(_items, InventoryContainer.HotbarSize, InventoryContainer.DefaultPlayerInventorySize);
                NotifyInventoryUpdated(player);
                return;
            }

            ContainerBlockEntity? external = GetActiveContainerEntity(player);
            if (external != null && player.OpenContainerId == cmd.ContainerId && !external.IsFurnace)
            {
                external.Inventory.Sort(_items);
                external.NotifyChanged();
                SendContainerSnapshot(player, external);
            }
        }

        public void HandleDropItem(PlayerEntity player, DropItemCommand cmd)
        {
            if (!player.CursorStack.IsEmpty)
            {
                int dropCount = cmd.EntireStack ? player.CursorStack.Count : 1;
                ItemStack toDrop = player.CursorStack.WithCount(dropCount);
                player.CursorStack = player.CursorStack.WithCount(player.CursorStack.Count - dropCount);
                SpawnDroppedFromPlayer(player, toDrop);
                NotifyInventoryUpdated(player);
                return;
            }

            ItemStack held = player.HeldItem;
            if (held.IsEmpty)
                return;

            int count = cmd.EntireStack ? held.Count : 1;
            ItemStack dropped = held.WithCount(count);
            player.Inventory.SetSlot(player.SelectedHotbarSlot, held.WithCount(held.Count - count));

            SpawnDroppedFromPlayer(player, dropped);
            SyncPlayerSelectedBlock(player);
            NotifyInventoryUpdated(player);
        }

        public void HandleCreativeTakeItem(PlayerEntity player, CreativeTakeItemCommand cmd)
        {
            if (!player.Abilities.InfiniteResources)
                return;

            if (cmd.RuntimeItemId >= (uint)_items.Count)
                return;

            ItemDefinition def = _items.Get(cmd.RuntimeItemId);

            int count = System.Math.Clamp(cmd.Count, 1, def.MaxStackSize);
            ItemStack created = new(def.RuntimeId, count, def.MaxDurability);

            if (player.CursorStack.IsEmpty)
            {
                player.CursorStack = created;
            }
            else if (player.CursorStack.RuntimeItemId == created.RuntimeItemId)
            {
                int newCount = System.Math.Min(def.MaxStackSize, player.CursorStack.Count + count);
                player.CursorStack = player.CursorStack.WithCount(newCount);
            }
            else
            {
                player.Inventory.AddItem(created, _items);
            }

            SyncPlayerSelectedBlock(player);
            NotifyInventoryUpdated(player);
        }

        public void HandleCraft(PlayerEntity player, CraftCommand cmd)
        {
            int expectedSize = cmd.Is3x3 ? 9 : 4;
            if (cmd.GridSnapshot == null || cmd.GridSnapshot.Length != expectedSize)
                return;

            RecipeDefinition? matched = FindMatchingRecipe(cmd.GridSnapshot, cmd.Is3x3);
            if (matched == null || !_items.TryGet(matched.ResultItemId, out ItemDefinition? resultDef) || resultDef == null)
                return;

            int maxCrafts = cmd.CraftAll ? 64 : 1;
            int craftedCount = 0;

            while (craftedCount < maxCrafts)
            {
                if (!HasRequiredIngredients(player, cmd.GridSnapshot))
                    break;

                ItemStack produced = new(resultDef.RuntimeId, matched.ResultCount, resultDef.MaxDurability);
                if (!CanReceiveCraftResult(player, produced, resultDef.MaxStackSize))
                    break;

                ConsumeIngredients(player, cmd.GridSnapshot);

                if (player.CursorStack.IsEmpty)
                {
                    player.CursorStack = produced;
                }
                else if (player.CursorStack.CanMergeWith(produced, resultDef.MaxStackSize))
                {
                    player.CursorStack = player.CursorStack.WithCount(player.CursorStack.Count + produced.Count);
                }
                else
                {
                    player.Inventory.AddItem(produced, _items);
                }

                craftedCount++;
            }

            if (craftedCount > 0)
            {
                SyncPlayerSelectedBlock(player);
                NotifyInventoryUpdated(player);
            }
        }

        private RecipeDefinition? FindMatchingRecipe(ItemStack[] grid, bool is3x3)
        {
            int gridDim = is3x3 ? 3 : 2;

            for (int i = 0; i < _recipes.Count; i++)
            {
                RecipeDefinition recipe = _recipes[i];
                if (recipe.Type == RecipeType.Smelting)
                    continue;

                if (recipe.Type == RecipeType.Grid3x3 && !is3x3)
                    continue;

                if (recipe.IsShapeless)
                {
                    if (MatchesShapeless(grid, recipe))
                        return recipe;
                }
                else
                {
                    if (MatchesShaped(grid, gridDim, recipe))
                        return recipe;
                }
            }

            return null;
        }

        private bool MatchesShapeless(ItemStack[] grid, RecipeDefinition recipe)
        {
            var remainingReqs = new List<RecipeIngredient>();
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                if (!recipe.Ingredients[i].IsEmpty)
                    remainingReqs.Add(recipe.Ingredients[i]);
            }

            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i].IsEmpty)
                    continue;

                int matchedIdx = -1;
                for (int r = 0; r < remainingReqs.Count; r++)
                {
                    if (MatchesIngredient(grid[i], remainingReqs[r]))
                    {
                        matchedIdx = r;
                        break;
                    }
                }

                if (matchedIdx < 0)
                    return false;

                remainingReqs.RemoveAt(matchedIdx);
            }

            return remainingReqs.Count == 0;
        }

        private bool MatchesShaped(ItemStack[] grid, int gridDim, RecipeDefinition recipe)
        {
            int recDim = recipe.Type == RecipeType.Grid3x3 ? 3 : 2;
            if (recDim > gridDim || recipe.Ingredients.Length != recDim * recDim)
                return false;

            int maxOffset = gridDim - recDim;
            for (int offY = 0; offY <= maxOffset; offY++)
            {
                for (int offX = 0; offX <= maxOffset; offX++)
                {
                    if (MatchesShapedAtOffset(grid, gridDim, recipe.Ingredients, recDim, offX, offY))
                        return true;
                }
            }

            return false;
        }

        private bool MatchesShapedAtOffset(ItemStack[] grid, int gridDim, RecipeIngredient[] pattern, int recDim, int offX, int offY)
        {
            for (int gy = 0; gy < gridDim; gy++)
            {
                for (int gx = 0; gx < gridDim; gx++)
                {
                    ItemStack cell = grid[gy * gridDim + gx];
                    int rx = gx - offX;
                    int ry = gy - offY;

                    if (rx >= 0 && rx < recDim && ry >= 0 && ry < recDim)
                    {
                        RecipeIngredient req = pattern[ry * recDim + rx];
                        if (!MatchesIngredient(cell, req))
                            return false;
                    }
                    else if (!cell.IsEmpty)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private bool MatchesIngredient(ItemStack stack, RecipeIngredient req)
        {
            if (req.IsEmpty)
                return stack.IsEmpty;

            if (stack.IsEmpty)
                return false;

            ItemDefinition def = _items.Get(stack.RuntimeItemId);
            if (!string.IsNullOrEmpty(req.ItemId))
                return def.Id == req.ItemId;

            if (!string.IsNullOrEmpty(req.Tag))
                return _tags.HasTag(req.Tag, def.Id);

            return false;
        }

        private static bool HasRequiredIngredients(PlayerEntity player, ItemStack[] gridSnapshot)
        {
            var requiredCounts = new Dictionary<uint, int>();
            for (int i = 0; i < gridSnapshot.Length; i++)
            {
                ItemStack s = gridSnapshot[i];
                if (s.IsEmpty)
                    continue;

                requiredCounts[s.RuntimeItemId] = requiredCounts.GetValueOrDefault(s.RuntimeItemId) + 1;
            }

            foreach (var (itemId, needed) in requiredCounts)
            {
                int available = 0;
                for (int i = 0; i < player.Inventory.Size; i++)
                {
                    ItemStack slot = player.Inventory.GetSlot(i);
                    if (!slot.IsEmpty && slot.RuntimeItemId == itemId)
                        available += slot.Count;
                }

                if (available < needed)
                    return false;
            }

            return true;
        }

        private static void ConsumeIngredients(PlayerEntity player, ItemStack[] gridSnapshot)
        {
            for (int i = 0; i < gridSnapshot.Length; i++)
            {
                ItemStack req = gridSnapshot[i];
                if (req.IsEmpty)
                    continue;

                for (int s = 0; s < player.Inventory.Size; s++)
                {
                    ItemStack slot = player.Inventory.GetSlot(s);
                    if (!slot.IsEmpty && slot.RuntimeItemId == req.RuntimeItemId)
                    {
                        player.Inventory.SetSlot(s, slot.WithCount(slot.Count - 1));
                        break;
                    }
                }
            }
        }

        private static bool CanReceiveCraftResult(PlayerEntity player, ItemStack produced, int maxStack)
        {
            if (player.CursorStack.IsEmpty)
                return true;

            if (player.CursorStack.CanMergeWith(produced, maxStack) && player.CursorStack.Count + produced.Count <= maxStack)
                return true;

            for (int i = 0; i < player.Inventory.Size; i++)
            {
                ItemStack slot = player.Inventory.GetSlot(i);
                if (slot.IsEmpty || (slot.CanMergeWith(produced, maxStack) && slot.Count + produced.Count <= maxStack))
                    return true;
            }

            return false;
        }

        private ContainerBlockEntity? GetActiveContainerEntity(PlayerEntity player)
        {
            if (!player.OpenContainerPos.HasValue)
                return null;

            return _world.GetBlockEntity(player.OpenContainerPos.Value) as ContainerBlockEntity;
        }

        private void SpawnDroppedFromPlayer(PlayerEntity player, ItemStack stack)
        {
            double dirX = -System.Math.Sin(player.Yaw) * System.Math.Cos(player.Pitch);
            double dirY = System.Math.Sin(player.Pitch);
            double dirZ = -System.Math.Cos(player.Yaw) * System.Math.Cos(player.Pitch);

            WorldEntityPos eye = new(player.Position.X, player.Position.Y + 1.4, player.Position.Z);
            _entities.SpawnThrownItem(
                stack,
                eye,
                dirX * 6.0,
                dirY * 6.0 + 2.0,
                dirZ * 6.0,
                pickupDelayTicks: 25);
        }

        public void SyncPlayerSelectedBlock(PlayerEntity player)
        {
            ItemStack held = player.HeldItem;
            if (held.IsEmpty)
            {
                player.SelectedBlockRuntimeId = CoreBlocks.AirRuntimeId;
                return;
            }

            ItemDefinition itemDef = _items.Get(held.RuntimeItemId);
            if (!string.IsNullOrEmpty(itemDef.PlaceBlockId) && _world.BlockRegistry.TryGet(itemDef.PlaceBlockId, out BlockDefinition? blockDef) && blockDef != null)
            {
                player.SelectedBlockRuntimeId = blockDef.RuntimeId;
            }
            else
            {
                player.SelectedBlockRuntimeId = CoreBlocks.AirRuntimeId;
            }
        }

        public void NotifyInventoryUpdated(PlayerEntity player)
        {
            _eventQueue.Enqueue(new InventoryUpdatedEvent(
                (ItemStack[])player.Inventory.Slots.Clone(),
                player.CursorStack,
                player.SelectedHotbarSlot));
        }
    }
}
