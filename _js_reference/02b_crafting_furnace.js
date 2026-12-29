// =====================================================================
// 02b_crafting_furnace.js — Логика сетки крафта (2x2 / 3x3) и печки
// =====================================================================

let craftGridSize = 2;
let craftSlots = [];

let furnaceInputId = 0;
let furnaceInputCount = 0;
let furnaceFuelId = 0;
let furnaceFuelCount = 0;

// =====================================================================
// Крафт (верстак и инвентарь)
// =====================================================================

function returnCraftSlots() {
    craftSlots.forEach((id, i) => {
        if (id) {
            addItem(id, 1);
            craftSlots[i] = 0;
        }
    });
}

function normalizePattern(slots, size) {
    let minR = size, maxR = -1, minC = size, maxC = -1;
    for (let r = 0; r < size; r++) {
        for (let c = 0; c < size; c++) {
            if (slots[r * size + c]) {
                minR = Math.min(minR, r);
                maxR = Math.max(maxR, r);
                minC = Math.min(minC, c);
                maxC = Math.max(maxC, c);
            }
        }
    }
    if (maxR === -1) return null;
    const arr = [];
    for (let r = minR; r <= maxR; r++) {
        for (let c = minC; c <= maxC; c++) {
            arr.push(slots[r * size + c]);
        }
    }
    return { w: maxC - minC + 1, h: maxR - minR + 1, arr };
}

function matchRecipe() {
    const cur = normalizePattern(craftSlots, craftGridSize);
    if (!cur) return null;
    return RECIPES.find((r) => {
        if (r.gridSize > craftGridSize) return false;
        const rec = normalizePattern(r.pattern, r.gridSize);
        return rec && rec.w === cur.w && rec.h === cur.h && rec.arr.every((v, i) => v === cur.arr[i]);
    }) || null;
}

function interactCraftSlot(i) {
    const pst = getPickedStack();
    if (craftSlots[i]) {
        addItem(craftSlots[i], 1);
        craftSlots[i] = 0;
    } else if (pst?.count > 0) {
        const itemId = pst.id;
        if (pickedSlot.area === 'trash') {
            trashSlot.count--;
            if (trashSlot.count <= 0) {
                trashSlot = null;
                pickedSlot = null;
            }
            craftSlots[i] = itemId;
        } else {
            const arr = pickedSlot.area === 'hb' ? hotbarSlots : invSlots;
            if (consumeSlotItem(arr, pickedSlot.idx, 1)) {
                craftSlots[i] = itemId;
                if (!arr[pickedSlot.idx]) pickedSlot = null;
            }
        }
    }
}

function craftTakeResult() {
    const matched = matchRecipe();
    if (!matched) return false;
    craftSlots.fill(0);
    pickedSlot = null;
    addItem(matched.outId, matched.outCount);
    return true;
}

function autoFillRecipe(recipe) {
    returnCraftSlots();
    pickedSlot = null;
    const need = new Map();
    recipe.pattern.forEach((id) => {
        if (id) need.set(id, (need.get(id) || 0) + 1);
    });
    const canCraft = [...need.entries()].every(([id, c]) => getItemCount(id) >= c);
    if (!canCraft) return;
    for (let row = 0; row < recipe.gridSize; row++) {
        for (let col = 0; col < recipe.gridSize; col++) {
            const item = recipe.pattern[row * recipe.gridSize + col];
            if (item && removeItem(item, 1)) {
                craftSlots[row * craftGridSize + col] = item;
            }
        }
    }
}

// =====================================================================
// Печка (переплавка сырья с расходом топлива)
// =====================================================================

function canFurnaceSmelt() {
    const outId = ITEMS[furnaceInputId]?.smeltOut;
    return Boolean(outId && furnaceInputCount > 0 && furnaceFuelCount > 0 && ITEMS[furnaceFuelId]?.fuelPower);
}

function interactFurnaceSlot(isInputSlot) {
    const pst = getPickedStack();
    const handId = pst?.id || 0;
    const curId = isInputSlot ? furnaceInputId : furnaceFuelId;
    const curCnt = isInputSlot ? furnaceInputCount : furnaceFuelCount;
    const valid = handId && (isInputSlot ? ITEMS[handId]?.smeltOut : ITEMS[handId]?.fuelPower);

    const takeAllFromPicked = () => {
        const c = pst.count;
        if (pickedSlot.area === 'trash') trashSlot = null;
        else consumeSlotItem(pickedSlot.area === 'hb' ? hotbarSlots : invSlots, pickedSlot.idx, c);
        pickedSlot = null;
        return c;
    };

    if (curId && curCnt > 0) {
        if (handId === curId && pst) {
            const added = takeAllFromPicked();
            if (isInputSlot) furnaceInputCount += added;
            else furnaceFuelCount += added;
        } else {
            addItem(curId, curCnt);
            if (isInputSlot) { furnaceInputId = 0; furnaceInputCount = 0; }
            else { furnaceFuelId = 0; furnaceFuelCount = 0; }
        }
    } else if (valid && pst) {
        const c = takeAllFromPicked();
        if (isInputSlot) { furnaceInputId = handId; furnaceInputCount = c; }
        else { furnaceFuelId = handId; furnaceFuelCount = c; }
    }
}

function smeltOneItem() {
    if (!canFurnaceSmelt()) return false;
    const outId = ITEMS[furnaceInputId].smeltOut;
    furnaceInputCount--;
    if (furnaceInputCount <= 0) furnaceInputId = 0;
    furnaceFuelCount--;
    if (furnaceFuelCount <= 0) furnaceFuelId = 0;
    pickedSlot = null;
    addItem(outId, 1);
    return true;
}

function returnFurnaceSlots() {
    if (furnaceInputId && furnaceInputCount > 0) addItem(furnaceInputId, furnaceInputCount);
    if (furnaceFuelId && furnaceFuelCount > 0) addItem(furnaceFuelId, furnaceFuelCount);
    furnaceInputId = 0;
    furnaceInputCount = 0;
    furnaceFuelId = 0;
    furnaceFuelCount = 0;
}
