using System;
using System.Collections.Generic;
using System.Linq;
using ToruVox.Core.Items;
using ToruVox.Core.Registries;

namespace ToruVox.Core.Containers
{
    /// <summary>
    /// Slot-based item storage supporting stack merging, Shift-click quick transfers, double-click gathering, and sorting.
    /// </summary>
    public class InventoryContainer
    {
        public const int HotbarSize = 9;
        public const int DefaultPlayerInventorySize = 36; // 9 hotbar + 27 main slots

        public ItemStack[] Slots { get; }
        public int Size => Slots.Length;

        public InventoryContainer(int size = DefaultPlayerInventorySize)
        {
            if (size <= 0)
                throw new ArgumentOutOfRangeException(nameof(size));

            Slots = new ItemStack[size];
            Array.Fill(Slots, ItemStack.Empty);
        }

        public ItemStack GetSlot(int index)
        {
            return (uint)index < (uint)Slots.Length ? Slots[index] : ItemStack.Empty;
        }

        public void SetSlot(int index, ItemStack stack)
        {
            if ((uint)index < (uint)Slots.Length)
            {
                Slots[index] = stack.IsEmpty ? ItemStack.Empty : stack;
            }
        }

        public bool IsEmpty()
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                if (!Slots[i].IsEmpty)
                    return false;
            }
            return true;
        }

        public void Clear()
        {
            Array.Fill(Slots, ItemStack.Empty);
        }

        /// <summary>
        /// Attempts to insert an item stack into existing partial stacks first, then empty slots.
        /// Returns any unmerged remainder.
        /// </summary>
        public ItemStack AddItem(ItemStack incoming, Registry<ItemDefinition> items, int startIndex = 0, int endIndex = -1)
        {
            if (incoming.IsEmpty)
                return ItemStack.Empty;

            if (endIndex < 0 || endIndex > Slots.Length)
                endIndex = Slots.Length;

            int maxStack = items.Get(incoming.RuntimeItemId).MaxStackSize;
            ItemStack remaining = incoming;

            // Pass 1: merge into existing non-full stacks
            for (int i = startIndex; i < endIndex && !remaining.IsEmpty; i++)
            {
                if (!Slots[i].IsEmpty && Slots[i].CanMergeWith(remaining, maxStack))
                {
                    (Slots[i], remaining) = Slots[i].Merge(remaining, maxStack);
                }
            }

            // Pass 2: fill empty slots
            for (int i = startIndex; i < endIndex && !remaining.IsEmpty; i++)
            {
                if (Slots[i].IsEmpty)
                {
                    (Slots[i], remaining) = Slots[i].Merge(remaining, maxStack);
                }
            }

            return remaining;
        }

        /// <summary>
        /// Gathers matching items from all slots into the cursor stack up to maxStackSize (double-click behavior).
        /// </summary>
        public ItemStack CollectMatchingToCursor(ItemStack cursorStack, Registry<ItemDefinition> items)
        {
            if (cursorStack.IsEmpty)
                return cursorStack;

            int maxStack = items.Get(cursorStack.RuntimeItemId).MaxStackSize;
            if (cursorStack.Count >= maxStack)
                return cursorStack;

            ItemStack current = cursorStack;

            // First gather from partial stacks, then full stacks
            for (int pass = 0; pass < 2 && current.Count < maxStack; pass++)
            {
                for (int i = 0; i < Slots.Length && current.Count < maxStack; i++)
                {
                    ItemStack slot = Slots[i];
                    if (slot.IsEmpty || slot.RuntimeItemId != current.RuntimeItemId || slot.Durability != current.Durability)
                        continue;

                    if (pass == 0 && slot.Count >= maxStack)
                        continue;

                    int needed = maxStack - current.Count;
                    int take = System.Math.Min(needed, slot.Count);
                    current = current.WithCount(current.Count + take);
                    Slots[i] = slot.WithCount(slot.Count - take);
                }
            }

            return current;
        }

        /// <summary>
        /// Transfers items from a slot into a target range within the same container (e.g., hotbar <-> main inventory).
        /// </summary>
        public void QuickMoveInternal(int sourceSlotIndex, Registry<ItemDefinition> items)
        {
            if ((uint)sourceSlotIndex >= (uint)Slots.Length)
                return;

            ItemStack source = Slots[sourceSlotIndex];
            if (source.IsEmpty)
                return;

            if (Slots.Length == DefaultPlayerInventorySize)
            {
                if (sourceSlotIndex < HotbarSize)
                {
                    Slots[sourceSlotIndex] = AddItem(source, items, HotbarSize, DefaultPlayerInventorySize);
                }
                else
                {
                    Slots[sourceSlotIndex] = AddItem(source, items, 0, HotbarSize);
                }
            }
        }

        /// <summary>
        /// Consolidates identical stacks and sorts items by RuntimeItemId and count within the specified range.
        /// </summary>
        public void Sort(Registry<ItemDefinition> items, int startIndex = 0, int endIndex = -1)
        {
            if (endIndex < 0 || endIndex > Slots.Length)
                endIndex = Slots.Length;

            int rangeLength = endIndex - startIndex;
            if (rangeLength <= 1)
                return;

            var nonEmpty = new List<ItemStack>(rangeLength);
            for (int i = startIndex; i < endIndex; i++)
            {
                if (!Slots[i].IsEmpty)
                {
                    nonEmpty.Add(Slots[i]);
                    Slots[i] = ItemStack.Empty;
                }
            }

            if (nonEmpty.Count == 0)
                return;

            // Sort by RuntimeItemId ascending, then Count descending
            nonEmpty.Sort((a, b) =>
            {
                int idCmp = a.RuntimeItemId.CompareTo(b.RuntimeItemId);
                return idCmp != 0 ? idCmp : b.Count.CompareTo(a.Count);
            });

            // Re-insert merged stacks cleanly
            for (int i = 0; i < nonEmpty.Count; i++)
            {
                AddItem(nonEmpty[i], items, startIndex, endIndex);
            }
        }
    }
}
