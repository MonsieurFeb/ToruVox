using System;

namespace ToruVox.Core.Items
{
    /// <summary>
    /// Value-type representation of an item stack with runtime ID, quantity, and remaining durability.
    /// </summary>
    public readonly record struct ItemStack(uint RuntimeItemId, int Count, int Durability = 0)
    {
        public static readonly ItemStack Empty = new(0, 0, 0);

        public bool IsEmpty => RuntimeItemId == 0 || Count <= 0;

        /// <summary>
        /// Checks whether this stack can accept items from another stack within the specified stack limit.
        /// </summary>
        public bool CanMergeWith(ItemStack other, int maxStackSize)
        {
            if (IsEmpty || other.IsEmpty)
                return false;

            if (RuntimeItemId != other.RuntimeItemId)
                return false;

            if (Durability != other.Durability)
                return false;

            return Count < maxStackSize;
        }

        public ItemStack WithCount(int newCount)
        {
            return newCount <= 0 ? Empty : this with { Count = newCount };
        }

        public ItemStack WithDurability(int newDurability)
        {
            return newDurability <= 0 ? Empty : this with { Durability = newDurability };
        }

        /// <summary>
        /// Attempts to merge the incoming stack into this stack, returning the updated stack and any leftover remainder.
        /// </summary>
        public (ItemStack Updated, ItemStack Remainder) Merge(ItemStack incoming, int maxStackSize)
        {
            if (incoming.IsEmpty)
                return (this, Empty);

            if (IsEmpty)
            {
                int take = System.Math.Min(incoming.Count, maxStackSize);
                return (
                    new ItemStack(incoming.RuntimeItemId, take, incoming.Durability),
                    incoming.WithCount(incoming.Count - take)
                );
            }

            if (!CanMergeWith(incoming, maxStackSize))
                return (this, incoming);

            int space = maxStackSize - Count;
            int transfer = System.Math.Min(space, incoming.Count);

            return (
                WithCount(Count + transfer),
                incoming.WithCount(incoming.Count - transfer)
            );
        }

        /// <summary>
        /// Splits the stack in half, rounding up for the taken portion.
        /// </summary>
        public (ItemStack Remaining, ItemStack Split) SplitHalf()
        {
            if (IsEmpty)
                return (Empty, Empty);

            int half = (Count + 1) / 2;
            return (WithCount(Count - half), WithCount(half));
        }
    }
}
