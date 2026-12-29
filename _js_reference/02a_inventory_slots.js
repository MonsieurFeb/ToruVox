// =====================================================================
// 02a_inventory_slots.js — Слоты инвентаря, добавление, удаление, износ
// =====================================================================

let selectedSlotIndex = 0;
let hotbarSlots = new Array(7).fill(null);
let invSlots = new Array(27).fill(null);
let trashSlot = null;
let pickedSlot = null;

const allStorageSlots = () => [...hotbarSlots, ...invSlots];

const getItemCount = (id) => {
    if (!id) return 0;
    return allStorageSlots().reduce((sum, st) => sum + (st && st.id === id ? st.count : 0), 0);
};

const getStackDurRatio = (st) => {
    if (!st || !ITEMS[st.id]?.maxDur) return null;
    return Math.max(0, Math.min(1, st.dur / ITEMS[st.id].maxDur));
};

const durBarColor = (r) => (r > 0.5 ? '#4ade80' : (r > 0.25 ? '#facc15' : '#ef4444'));

function findFreeSlot() {
    let i = hotbarSlots.indexOf(null);
    if (i !== -1) return { arr: hotbarSlots, idx: i };
    i = invSlots.indexOf(null);
    return i !== -1 ? { arr: invSlots, idx: i } : null;
}

function notifyInventoryVisuals() {
    if (typeof updateHotbarUI === 'function') updateHotbarUI();
    if (typeof updateHeldItemModel === 'function') updateHeldItemModel();
}

function addItem(id, count = 1, customDur = null) {
    if (!ITEMS[id] || count <= 0) return;
    if (isToolItem(id)) {
        for (let n = 0; n < count; n++) {
            const free = findFreeSlot();
            if (!free) break;
            const maxD = ITEMS[id].maxDur;
            free.arr[free.idx] = {
                id,
                count: 1,
                dur: customDur ? Math.max(1, Math.min(maxD, customDur)) : maxD
            };
        }
    } else {
        const existing = allStorageSlots().find((st) => st && st.id === id);
        if (existing) existing.count += count;
        else {
            const free = findFreeSlot();
            if (free) free.arr[free.idx] = { id, count, dur: 0 };
        }
    }
    notifyInventoryVisuals();
}

function removeItem(id, count = 1) {
    if (getItemCount(id) < count) return false;
    let left = count;
    for (const arr of [invSlots, hotbarSlots]) {
        for (let i = arr.length - 1; i >= 0 && left > 0; i--) {
            if (arr[i]?.id === id) {
                const take = Math.min(arr[i].count, left);
                arr[i].count -= take;
                left -= take;
                if (arr[i].count <= 0) arr[i] = null;
            }
        }
    }
    notifyInventoryVisuals();
    return true;
}

function consumeSlotItem(arr, idx, amount = 1) {
    const st = arr[idx];
    if (!st || st.count < amount) return false;
    st.count -= amount;
    if (st.count <= 0) arr[idx] = null;
    notifyInventoryVisuals();
    return true;
}

function damageHeldTool(slotIdx, amount = 1) {
    const st = hotbarSlots[slotIdx];
    if (!st || !isToolItem(st.id)) return;
    st.dur -= amount;
    if (st.dur <= 0) hotbarSlots[slotIdx] = null;
    notifyInventoryVisuals();
}

function resetDefaultInventory() {
    hotbarSlots.fill(null);
    invSlots.fill(null);
    trashSlot = null;
    pickedSlot = null;
    notifyInventoryVisuals();
}

const getSlotStack = (loc) => {
    if (!loc) return null;
    if (loc.area === 'trash') return trashSlot;
    return loc.area === 'hb' ? hotbarSlots[loc.idx] : invSlots[loc.idx];
};

const setSlotStack = (loc, st) => {
    if (loc.area === 'trash') trashSlot = st;
    else if (loc.area === 'hb') hotbarSlots[loc.idx] = st;
    else invSlots[loc.idx] = st;
};

const getPickedStack = () => getSlotStack(pickedSlot);

function moveOrSwapStorageSlot(area, idx) {
    const clicked = area === 'trash' ? trashSlot : (area === 'hb' ? hotbarSlots[idx] : invSlots[idx]);
    if (!pickedSlot) {
        if (clicked?.count > 0) pickedSlot = { area, idx };
        return;
    }
    if (pickedSlot.area === area && pickedSlot.idx === idx) {
        pickedSlot = null;
        return;
    }
    const picked = getPickedStack();
    if (area === 'trash') {
        trashSlot = picked;
        setSlotStack(pickedSlot, null);
    } else if (picked && clicked && picked.id === clicked.id && !isToolItem(picked.id)) {
        clicked.count += picked.count;
        setSlotStack(pickedSlot, null);
    } else {
        setSlotStack({ area, idx }, picked);
        setSlotStack(pickedSlot, clicked);
    }
    pickedSlot = null;
    notifyInventoryVisuals();
}
