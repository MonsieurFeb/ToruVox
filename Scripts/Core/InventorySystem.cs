using System;
using System.Collections.Generic;
using System.Linq;

namespace ToruVox
{
    public sealed partial class InventorySystem
    {
        public enum SlotArea
        {
            Hotbar,
            Inventory,
            Trash
        }

        public readonly record struct SlotLocation(SlotArea Area, int Index);

        public sealed class ItemStack
        {
            public int Id { get; set; }
            public int Count { get; set; }
            public int Durability { get; set; }
        }

        public const int HotbarSize = 7;
        public const int MainInventorySize = 27;
        public event Action OnInventoryChanged;
        public event Action<int> OnSelectedSlotChanged;

        public ItemStack[] HotbarSlots { get; } = new ItemStack[HotbarSize];
        public ItemStack[] InvSlots { get; } = new ItemStack[MainInventorySize];
        public ItemStack TrashSlot { get; private set; }
        public SlotLocation? PickedSlot { get; set; }
        public int SelectedSlotIndex { get; private set; }

        internal void NotifyInventoryChanged() => OnInventoryChanged?.Invoke();

        public void SelectSlot(int index)
        {
            if (index >= 0 && index < HotbarSize)
            {
                SelectedSlotIndex = index;
                OnSelectedSlotChanged?.Invoke(index);
            }
        }

        public IEnumerable<ItemStack> AllStorageSlots()
        {
            return HotbarSlots.Concat(InvSlots);
        }

        public int GetItemCount(int id)
        {
            if (id <= 0) return 0;
            return AllStorageSlots().Sum(st => st?.Id == id ? st.Count : 0);
        }

        public float? GetStackDurabilityRatio(ItemStack stack)
        {
            if (stack == null || !ItemRegistry.IsToolItem(stack.Id)) return null;
            var item = ItemRegistry.Items[stack.Id];
            return Math.Max(0, Math.Min(1, (float)stack.Durability / item.MaxDurability));
        }

        public void AddItem(int id, int count = 1, int? customDurability = null)
        {
            if (!ItemRegistry.Items.TryGetValue(id, out var item) || count <= 0) return;
            
            if (item.MaxDurability > 0)
            {
                for (int n = 0; n < count; n++)
                {
                    var free = FindFreeSlot();
                    if (free == null) break;
                    
                    var maxD = item.MaxDurability;
                    free.Value.arr[free.Value.idx] = new ItemStack
                    {
                        Id = id,
                        Count = 1,
                        Durability = customDurability.HasValue 
                            ? Math.Max(1, Math.Min(maxD, customDurability.Value)) 
                            : maxD
                    };
                }
            }
            else
            {
                var existing = AllStorageSlots().FirstOrDefault(st => st?.Id == id);
                if (existing != null)
                {
                    existing.Count += count;
                }
                else
                {
                    var free = FindFreeSlot();
                    if (free != null) 
                    {
                        free.Value.arr[free.Value.idx] = new ItemStack
                        {
                            Id = id,
                            Count = count,
                            Durability = 0
                        };
                    }
                }
            }
            
            NotifyInventoryChanged();
        }

        public bool RemoveItem(int id, int count = 1)
        {
            if (GetItemCount(id) < count) return false;
            int left = count;
            
            // Remove from inventory slots first (backwards)
            for (int i = InvSlots.Length - 1; i >= 0 && left > 0; i--)
            {
                if (InvSlots[i]?.Id == id)
                {
                    int take = Math.Min(InvSlots[i].Count, left);
                    InvSlots[i].Count -= take;
                    left -= take;
                    if (InvSlots[i].Count <= 0) InvSlots[i] = null;
                }
            }
            
            // Remove from hotbar slots second (backwards)
            for (int i = HotbarSlots.Length - 1; i >= 0 && left > 0; i--)
            {
                if (HotbarSlots[i]?.Id == id)
                {
                    int take = Math.Min(HotbarSlots[i].Count, left);
                    HotbarSlots[i].Count -= take;
                    left -= take;
                    if (HotbarSlots[i].Count <= 0) HotbarSlots[i] = null;
                }
            }
            
            NotifyInventoryChanged();
            return true;
        }

        public bool ConsumeSlotItem(SlotArea area, int index, int amount = 1)
        {
            ItemStack[] arr = area == SlotArea.Hotbar ? HotbarSlots : InvSlots;
            var st = arr[index];
            if (st == null || st.Count < amount) return false;
            
            st.Count -= amount;
            if (st.Count <= 0) arr[index] = null;
            
            NotifyInventoryChanged();
            return true;
        }

        public void DamageHeldTool(int slotIndex, int amount = 1)
        {
            if (slotIndex < 0 || slotIndex >= HotbarSlots.Length) return;
            var st = HotbarSlots[slotIndex];
            if (st == null || !ItemRegistry.IsToolItem(st.Id)) return;
            
            st.Durability -= amount;
            if (st.Durability <= 0) HotbarSlots[slotIndex] = null;
            
            NotifyInventoryChanged();
        }

        public void ResetDefaultInventory()
        {
            Array.Fill(HotbarSlots, null);
            Array.Fill(InvSlots, null);
            TrashSlot = null;
            PickedSlot = null;
            NotifyInventoryChanged();
        }

        public ItemStack GetSlotStack(SlotLocation? loc)
        {
            if (loc == null) return null;
            if (loc.Value.Area == SlotArea.Trash) return TrashSlot;
            if (loc.Value.Area == SlotArea.Hotbar) return HotbarSlots[loc.Value.Index];
            return InvSlots[loc.Value.Index];
        }

        public ItemStack GetPickedStack()
        {
            return PickedSlot.HasValue ? GetSlotStack(PickedSlot.Value) : null;
        }

        public void MoveOrSwapStorageSlot(SlotArea area, int index)
        {
            var clicked = area == SlotArea.Trash ? TrashSlot : (area == SlotArea.Hotbar ? HotbarSlots[index] : InvSlots[index]);
            
            if (PickedSlot == null)
            {
                if (clicked?.Count > 0) PickedSlot = new SlotLocation(area, index);
                return;
            }
            
            if (PickedSlot.Value.Area == area && PickedSlot.Value.Index == index)
            {
                PickedSlot = null;
                return;
            }
            
            var picked = GetPickedStack();
            
            if (area == SlotArea.Trash)
            {
                TrashSlot = picked;
                SetSlotStack(PickedSlot.Value, null);
            }
            else if (picked != null && clicked != null && picked.Id == clicked.Id && !ItemRegistry.IsToolItem(picked.Id))
            {
                clicked.Count += picked.Count;
                SetSlotStack(PickedSlot.Value, null);
            }
            else
            {
                SetSlotStack(new SlotLocation(area, index), picked);
                SetSlotStack(PickedSlot.Value, clicked);
            }
            
            PickedSlot = null;
            NotifyInventoryChanged();
        }

        private (ItemStack[] arr, int idx)? FindFreeSlot()
        {
            int i = Array.IndexOf(HotbarSlots, null);
            if (i != -1) return (HotbarSlots, i);
            
            i = Array.IndexOf(InvSlots, null);
            if (i != -1) return (InvSlots, i);
            
            return null;
        }

        private void SetSlotStack(SlotLocation loc, ItemStack st)
        {
            if (loc.Area == SlotArea.Trash) TrashSlot = st;
            else if (loc.Area == SlotArea.Hotbar) HotbarSlots[loc.Index] = st;
            else InvSlots[loc.Index] = st;
        }
    }
}