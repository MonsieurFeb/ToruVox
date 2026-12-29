using System;
using System.Collections.Generic;

namespace ToruVox
{
    public sealed partial class InventorySystem
    {
        public int CraftGridSize { get; private set; } = 2;
        public int[] CraftSlots { get; private set; } = new int[4];

        public int FurnaceInputId { get; private set; }
        public int FurnaceInputCount { get; private set; }
        public int FurnaceFuelId { get; private set; }
        public int FurnaceFuelCount { get; private set; }

        // =====================================================================
        // Крафт (сетки 2x2 и 3x3)
        // =====================================================================

        public void OpenCraftingGrid(int gridSize)
        {
            ReturnCraftSlots();
            CraftGridSize = gridSize == 3 ? 3 : 2;
            CraftSlots = new int[CraftGridSize * CraftGridSize];
            PickedSlot = null;
            NotifyInventoryChanged();
        }

        public void ReturnCraftSlots()
        {
            if (CraftSlots == null) return;
            for (int i = 0; i < CraftSlots.Length; i++)
            {
                if (CraftSlots[i] > 0)
                {
                    AddItem(CraftSlots[i], 1);
                    CraftSlots[i] = 0;
                }
            }
            NotifyInventoryChanged();
        }

        private static bool TryNormalizePattern(int[] slots, int size, out int width, out int height, out int[] trimmed)
        {
            int minR = size, maxR = -1, minC = size, maxC = -1;
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (slots[r * size + c] != 0)
                    {
                        if (r < minR) minR = r;
                        if (r > maxR) maxR = r;
                        if (c < minC) minC = c;
                        if (c > maxC) maxC = c;
                    }
                }
            }

            if (maxR == -1)
            {
                width = 0;
                height = 0;
                trimmed = Array.Empty<int>();
                return false;
            }

            width = maxC - minC + 1;
            height = maxR - minR + 1;
            trimmed = new int[width * height];
            int idx = 0;
            for (int r = minR; r <= maxR; r++)
            {
                for (int c = minC; c <= maxC; c++)
                {
                    trimmed[idx++] = slots[r * size + c];
                }
            }
            return true;
        }

        public bool TryMatchRecipe(out RecipeDef matchedRecipe)
        {
            matchedRecipe = default;
            if (!TryNormalizePattern(CraftSlots, CraftGridSize, out int curW, out int curH, out var curArr))
                return false;

            foreach (var r in ItemRegistry.Recipes)
            {
                if (r.GridSize > CraftGridSize) continue;
                if (!TryNormalizePattern(r.Pattern, r.GridSize, out int recW, out int recH, out var recArr))
                    continue;

                if (recW == curW && recH == curH && recArr.Length == curArr.Length)
                {
                    bool same = true;
                    for (int i = 0; i < curArr.Length; i++)
                    {
                        if (recArr[i] != curArr[i])
                        {
                            same = false;
                            break;
                        }
                    }
                    if (same)
                    {
                        matchedRecipe = r;
                        return true;
                    }
                }
            }
            return false;
        }

        public void InteractCraftSlot(int index)
        {
            if (index < 0 || index >= CraftSlots.Length) return;

            var picked = GetPickedStack();
            if (CraftSlots[index] != 0)
            {
                AddItem(CraftSlots[index], 1);
                CraftSlots[index] = 0;
            }
            else if (picked != null && picked.Count > 0 && PickedSlot.HasValue)
            {
                int itemId = picked.Id;
                var loc = PickedSlot.Value;
                if (loc.Area == SlotArea.Trash)
                {
                    TrashSlot.Count--;
                    if (TrashSlot.Count <= 0)
                    {
                        TrashSlot = null;
                        PickedSlot = null;
                    }
                    CraftSlots[index] = itemId;
                }
                else
                {
                    if (ConsumeSlotItem(loc.Area, loc.Index, 1))
                    {
                        CraftSlots[index] = itemId;
                        if (GetSlotStack(loc) == null)
                            PickedSlot = null;
                    }
                }
            }
            NotifyInventoryChanged();
        }

        public bool CraftTakeResult()
        {
            if (!TryMatchRecipe(out var matched))
                return false;

            Array.Clear(CraftSlots, 0, CraftSlots.Length);
            PickedSlot = null;
            AddItem(matched.OutId, matched.OutCount);
            NotifyInventoryChanged();
            return true;
        }

        public void AutoFillRecipe(RecipeDef recipe)
        {
            ReturnCraftSlots();
            PickedSlot = null;
            if (recipe.GridSize > CraftGridSize) return;

            var needed = new Dictionary<int, int>();
            foreach (int id in recipe.Pattern)
            {
                if (id != 0)
                {
                    needed.TryGetValue(id, out int cur);
                    needed[id] = cur + 1;
                }
            }

            foreach (var kvp in needed)
            {
                if (GetItemCount(kvp.Key) < kvp.Value)
                    return;
            }

            for (int row = 0; row < recipe.GridSize; row++)
            {
                for (int col = 0; col < recipe.GridSize; col++)
                {
                    int item = recipe.Pattern[row * recipe.GridSize + col];
                    if (item != 0 && RemoveItem(item, 1))
                    {
                        CraftSlots[row * CraftGridSize + col] = item;
                    }
                }
            }
            NotifyInventoryChanged();
        }

        // =====================================================================
        // Печка (переплавка сырья с расходом топлива)
        // =====================================================================

        public bool CanFurnaceSmelt()
        {
            if (FurnaceInputId <= 0 || FurnaceInputCount <= 0 || FurnaceFuelId <= 0 || FurnaceFuelCount <= 0)
                return false;

            if (!ItemRegistry.Items.TryGetValue(FurnaceInputId, out var inItem) || inItem.SmeltOutputId <= 0)
                return false;

            if (!ItemRegistry.Items.TryGetValue(FurnaceFuelId, out var fuelItem) || fuelItem.FuelPower <= 0)
                return false;

            return true;
        }

        public void InteractFurnaceSlot(bool isInputSlot)
        {
            var picked = GetPickedStack();
            int handId = picked != null ? picked.Id : 0;
            int curId = isInputSlot ? FurnaceInputId : FurnaceFuelId;
            int curCnt = isInputSlot ? FurnaceInputCount : FurnaceFuelCount;

            bool valid = false;
            if (handId > 0 && ItemRegistry.Items.TryGetValue(handId, out var itemDef))
            {
                valid = isInputSlot ? itemDef.SmeltOutputId > 0 : itemDef.FuelPower > 0;
            }

            int TakeAllFromPicked()
            {
                int c = picked.Count;
                var loc = PickedSlot.Value;
                if (loc.Area == SlotArea.Trash)
                    TrashSlot = null;
                else
                    ConsumeSlotItem(loc.Area, loc.Index, c);
                PickedSlot = null;
                return c;
            }

            if (curId > 0 && curCnt > 0)
            {
                if (handId == curId && picked != null && PickedSlot.HasValue)
                {
                    int added = TakeAllFromPicked();
                    if (isInputSlot) FurnaceInputCount += added;
                    else FurnaceFuelCount += added;
                }
                else
                {
                    AddItem(curId, curCnt);
                    if (isInputSlot) { FurnaceInputId = 0; FurnaceInputCount = 0; }
                    else { FurnaceFuelId = 0; FurnaceFuelCount = 0; }
                }
            }
            else if (valid && picked != null && PickedSlot.HasValue)
            {
                int c = TakeAllFromPicked();
                if (isInputSlot) { FurnaceInputId = handId; FurnaceInputCount = c; }
                else { FurnaceFuelId = handId; FurnaceFuelCount = c; }
            }

            NotifyInventoryChanged();
        }

        public bool SmeltOneItem()
        {
            if (!CanFurnaceSmelt())
                return false;

            int outId = ItemRegistry.Items[FurnaceInputId].SmeltOutputId;
            FurnaceInputCount--;
            if (FurnaceInputCount <= 0) FurnaceInputId = 0;

            FurnaceFuelCount--;
            if (FurnaceFuelCount <= 0) FurnaceFuelId = 0;

            PickedSlot = null;
            AddItem(outId, 1);
            NotifyInventoryChanged();
            return true;
        }

        public void ReturnFurnaceSlots()
        {
            if (FurnaceInputId > 0 && FurnaceInputCount > 0)
                AddItem(FurnaceInputId, FurnaceInputCount);
            if (FurnaceFuelId > 0 && FurnaceFuelCount > 0)
                AddItem(FurnaceFuelId, FurnaceFuelCount);

            FurnaceInputId = 0;
            FurnaceInputCount = 0;
            FurnaceFuelId = 0;
            FurnaceFuelCount = 0;
            NotifyInventoryChanged();
        }
    }
}
