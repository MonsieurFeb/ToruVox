// =====================================================================
// 08_ui.js — Интерфейс: Хотбар, Модальные окна (Инвентарь, Печка, Код)
// =====================================================================

const $ = (id) => document.getElementById(id);

let activeModalMode = null;
let slotEls = [];
let slotIconEls = [];
let slotCntEls = [];
let slotDurWrapEls = [];
let slotDurFillEls = [];

const iconStyle = (id) => (id && itemIconDataURLs[id] ? `background-image:url('${itemIconDataURLs[id]}')` : '');
const durBarHTML = (st) => {
    const r = getStackDurRatio(st);
    return (r !== null && r < 1)
        ? `<div class="absolute bottom-0.5 left-1 right-1 h-1 bg-black/80 rounded-sm overflow-hidden"><div style="width:${r * 100}%;background:${durBarColor(r)}" class="h-full"></div></div>`
        : '';
};

function buildHotbarUI() {
    const hb = $('hotbar');
    hb.innerHTML = hotbarSlots.map((_, idx) => `
        <div data-idx="${idx}" class="slot shrink-0 border-2 ${idx === selectedSlotIndex ? 'border-white scale-105 shadow-[0_0_10px_rgba(255,255,255,0.6)]' : 'border-white/30'} rounded-md flex items-center justify-center relative cursor-pointer transition-transform">
            <span class="absolute top-0.5 left-1 text-[9px] text-white drop-shadow">${idx + 1}</span>
            <div class="item-icon"></div>
            <span class="hb-cnt cnt-lbl text-[10px] text-white"></span>
            <div class="hb-dur hidden absolute bottom-0.5 left-1 right-1 h-1 bg-black/80 rounded-sm overflow-hidden"><div class="hb-dur-fill h-full"></div></div>
        </div>
    `).join('');

    slotEls = [...hb.querySelectorAll('.slot')];
    slotIconEls = slotEls.map((s) => s.querySelector('.item-icon'));
    slotCntEls = slotEls.map((s) => s.querySelector('.hb-cnt'));
    slotDurWrapEls = slotEls.map((s) => s.querySelector('.hb-dur'));
    slotDurFillEls = slotEls.map((s) => s.querySelector('.hb-dur-fill'));

    slotEls.forEach((el, idx) => {
        el.onclick = (e) => {
            e.stopPropagation();
            if (isPlaying) selectSlot(idx);
        };
    });
    updateHotbarUI();
}

function updateHotbarUI() {
    hotbarSlots.forEach((st, idx) => {
        if (!slotEls[idx]) return;
        const has = st?.count > 0 && ITEMS[st.id];
        const r = getStackDurRatio(st);
        slotEls[idx].title = has
            ? (r !== null ? `${ITEMS[st.id].name} (${st.dur}/${ITEMS[st.id].maxDur})` : ITEMS[st.id].name)
            : 'Пусто';
        slotIconEls[idx].style.backgroundImage = has && itemIconDataURLs[st.id] ? `url('${itemIconDataURLs[st.id]}')` : 'none';
        slotIconEls[idx].style.opacity = has ? '1' : '0.22';
        slotCntEls[idx].textContent = has && (!isToolItem(st.id) || st.count > 1) ? st.count : '';

        if (r !== null && r < 1) {
            slotDurWrapEls[idx].classList.remove('hidden');
            slotDurFillEls[idx].style.width = `${r * 100}%`;
            slotDurFillEls[idx].style.background = durBarColor(r);
        } else {
            slotDurWrapEls[idx].classList.add('hidden');
        }
    });
}

function selectSlot(idx) {
    if (!isPlaying || idx < 0 || idx >= hotbarSlots.length) return;
    selectedSlotIndex = idx;
    slotEls.forEach((s, i) => {
        s.classList.toggle('border-white', i === idx);
        s.classList.toggle('scale-105', i === idx);
        s.classList.toggle('border-white/30', i !== idx);
    });
    updateHeldItemModel();
}

async function openModal(mode, useWorkbench = false) {
    if (!isPlaying) return;
    isMiningActive = false;
    resetMiningState();
    if (document.pointerLockElement === document.body && document.exitPointerLock) {
        try { document.exitPointerLock(); } catch (e) {}
    }

    const uiModal = $('ui-modal');
    const modalTitle = $('modal-title');
    const modalBody = $('modal-body');
    const modalExtraBtn = $('modal-extra-btn');

    activeModalMode = mode;
    pickedSlot = null;
    modalExtraBtn.classList.add('hidden');

    if (mode === 'craft') {
        returnCraftSlots();
        craftGridSize = useWorkbench ? 3 : 2;
        craftSlots = new Array(craftGridSize * craftGridSize).fill(0);
        modalTitle.textContent = useWorkbench ? 'Верстак (3×3) и Инвентарь (27)' : 'Инвентарь (27 слотов) и Крафт';
        modalExtraBtn.textContent = 'Очистить сетку';
        modalExtraBtn.classList.remove('hidden');
        modalExtraBtn.onclick = () => {
            returnCraftSlots();
            renderCraftModal();
        };
        renderCraftModal();
    } else if (mode === 'furnace') {
        modalTitle.textContent = 'Печка (Переплавка)';
        renderFurnaceModal();
    } else if (mode === 'save') {
        modalTitle.textContent = 'Сохранение и загрузка мира';
        modalBody.innerHTML = `
            <p class="text-xs text-slate-300 mb-2">Сжатый код мира MC3 (скопируйте или вставьте для загрузки):</p>
            <textarea id="save-code-input" spellcheck="false" class="w-full h-24 bg-slate-900 text-sky-400 border border-slate-600 rounded p-2 font-mono text-[11px] resize-none select-text mb-2">${await exportWorldCode()}</textarea>
            <div class="flex gap-2">
                <button id="btn-copy-code" class="flex-1 py-2 bg-sky-600 rounded font-bold text-xs">Скопировать</button>
                <button id="btn-load-code" class="flex-1 py-2 bg-green-600 rounded font-bold text-xs">Загрузить</button>
            </div>
            <div id="save-status" class="mt-2 text-xs text-green-400 min-h-[16px]"></div>
        `;
        $('btn-copy-code').onclick = () => {
            const inp = $('save-code-input');
            inp.select();
            inp.setSelectionRange(0, 99999);
            try {
                document.execCommand('copy');
                $('save-status').textContent = 'Код скопирован!';
            } catch (e) {}
        };
        $('btn-load-code').onclick = async () => {
            const ok = await importWorldCode($('save-code-input').value);
            const st = $('save-status');
            st.className = `mt-2 text-xs ${ok ? 'text-green-400' : 'text-red-400'}`;
            st.textContent = ok ? 'Мир загружен!' : 'Неверный формат кода MC3!';
            if (ok) setTimeout(() => closeModal(true), 500);
        };
    }

    uiModal.classList.remove('hidden');
    uiModal.classList.add('flex');
}

function closeModal(relockMouse = true) {
    const prev = activeModalMode;
    if (prev === 'craft') returnCraftSlots();
    if (prev === 'furnace') returnFurnaceSlots();
    pickedSlot = null;
    activeModalMode = null;

    const uiModal = $('ui-modal');
    uiModal.classList.add('hidden');
    uiModal.classList.remove('flex');

    if (relockMouse && isPlaying && (prev === 'craft' || prev === 'furnace')) {
        requestGamePointerLock();
    }
}

function renderInventory27HTML() {
    const pst = getPickedStack();
    const dur = pst && isToolItem(pst.id) ? ` • Прочность: ${pst.dur}/${ITEMS[pst.id].maxDur}` : '';
    const selText = pst && ITEMS[pst.id]
        ? `Выбрано: <span class="text-sky-400">${ITEMS[pst.id].name} (${pst.count}${dur})</span> — нажмите на ячейку или корзину`
        : 'Нажмите на предмет, затем на ячейку (красная корзина удаляет предыдущий предмет)';

    const trashSVG = `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" class="w-4 h-4 text-red-200 pointer-events-none"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6M14 11v6"/><path d="M9 6V4a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/></svg>`;

    const slotHTML = (area, idx, st) => {
        const isTrash = area === 'trash';
        const isSel = pickedSlot?.area === area && pickedSlot?.idx === idx;
        const has = st?.count > 0 && ITEMS[st.id];
        const cntLbl = has && (!isToolItem(st.id) || st.count > 1) ? `<span class="cnt-lbl">${st.count}</span>` : '';
        const title = isTrash
            ? (has ? `Удаление: ${ITEMS[st.id].name} (следующий предмет заменит и удалит этот)` : 'Слот удаления предметов')
            : (has ? ITEMS[st.id].name : '');
        const emptyContent = isTrash ? trashSVG : (area === 'hb' ? `<span class="text-[9px] text-slate-500">${idx + 1}</span>` : '');
        const trashBadge = isTrash && has
            ? `<span class="absolute top-0.5 left-0.5 w-2.5 h-2.5 text-red-200 opacity-85 pointer-events-none"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14H6L5 6"/></svg></span>`
            : '';
        return `<div data-sarea="${area}" data-sidx="${idx}" ${title ? `title="${title}"` : ''} class="m-slot ${isTrash ? 'trash-slot' : ''} ${isSel ? 'picked' : ''}">${has ? `${trashBadge}<div class="item-icon" style="${iconStyle(st.id)}"></div>${cntLbl}${durBarHTML(st)}` : emptyContent}</div>`;
    };

    return `
        <div class="text-[11px] font-bold text-slate-300 mb-1">${selText}</div>
        <div class="grid grid-cols-9 gap-1 bg-slate-900 p-1.5 rounded border border-slate-700 mb-1.5">${invSlots.map((st, i) => slotHTML('inv', i, st)).join('')}</div>
        <div class="text-[10px] font-bold text-slate-400 mb-1">Панель быстрого доступа (хотбар 1–7) и удаление:</div>
        <div class="grid grid-cols-8 gap-1 bg-slate-900 p-1.5 rounded border border-slate-700 mb-2.5">${hotbarSlots.map((st, i) => slotHTML('hb', i, st)).join('')}${slotHTML('trash', 0, trashSlot)}</div>
    `;
}

function bindInventory27Events(rerenderFn) {
    $('modal-body').querySelectorAll('[data-sarea]').forEach((el) => {
        el.onclick = () => { moveOrSwapStorageSlot(el.dataset.sarea, +el.dataset.sidx); rerenderFn(); };
    });
}

function renderCraftModal() {
    const modalBody = $('modal-body'), matched = matchRecipe(), avail = RECIPES.filter((r) => r.gridSize <= craftGridSize);
    modalBody.innerHTML = `
        <div class="flex items-center justify-center gap-3 bg-slate-900 p-2.5 rounded-lg border border-slate-700 mb-2.5">
            <div class="grid ${craftGridSize === 3 ? 'grid-cols-3' : 'grid-cols-2'} gap-1 bg-slate-800 p-1.5 rounded border border-slate-600">
                ${craftSlots.map((id, i) => `<div data-cidx="${i}" class="c-box">${id ? `<div class="item-icon" style="${iconStyle(id)}"></div>` : ''}</div>`).join('')}
            </div>
            <span class="text-lg font-bold text-slate-400">➔</span>
            <div class="flex flex-col items-center gap-1">
                <div id="c-res" class="w-11 h-11 rounded-lg border-2 ${matched ? 'border-amber-400 bg-amber-900/60 shadow-lg' : 'border-amber-500/60 bg-slate-800'} flex items-center justify-center relative cursor-pointer">
                    ${matched ? `<div class="item-icon" style="${iconStyle(matched.outId)}"></div><span class="cnt-lbl">${matched.outCount > 1 ? '×' + matched.outCount : ''}</span>` : ''}
                </div>
                <span class="text-[10px] text-amber-300">${matched ? matched.name : 'Пусто'}</span>
            </div>
        </div>
        ${renderInventory27HTML()}
        <div class="text-[11px] font-bold text-slate-400 mb-1">Рецепты (нажмите для сборки):</div>
        <div class="bg-slate-900 border border-slate-700 rounded p-1.5 max-h-24 overflow-y-auto space-y-1">
            ${avail.map((r, idx) => {
                const need = new Map(); r.pattern.forEach((id) => id && need.set(id, (need.get(id) || 0) + 1));
                const ok = [...need.entries()].every(([id, c]) => getItemCount(id) >= c);
                return `<div data-ridx="${idx}" class="flex justify-between items-center text-[11px] px-2 py-0.5 rounded hover:bg-slate-800 cursor-pointer"><span>${r.hint}</span><span class="px-1.5 py-0.5 rounded bg-slate-700 ${ok ? 'text-green-400' : 'text-slate-400'}">${ok ? 'Собрать' : 'Мало'}</span></div>`;
            }).join('')}
        </div>`;

    bindInventory27Events(renderCraftModal);
    modalBody.querySelectorAll('[data-cidx]').forEach((el) => { el.onclick = () => { interactCraftSlot(+el.dataset.cidx); renderCraftModal(); }; });
    $('c-res').onclick = () => { if (craftTakeResult()) renderCraftModal(); };
    modalBody.querySelectorAll('[data-ridx]').forEach((el) => { el.onclick = () => { autoFillRecipe(avail[+el.dataset.ridx]); renderCraftModal(); }; });
}

function renderFurnaceModal() {
    const modalBody = $('modal-body'), outId = ITEMS[furnaceInputId]?.smeltOut, canSmelt = canFurnaceSmelt();
    const fBox = (id, cnt, lbl) => (id && cnt > 0 ? `<div class="item-icon" style="${iconStyle(id)}"></div><span class="cnt-lbl">${cnt}</span>` : `<span class="text-[9px] text-slate-400">${lbl}</span>`);
    modalBody.innerHTML = `
        <div class="flex items-center justify-center gap-4 bg-slate-900 p-3 rounded-lg border border-slate-700 mb-2.5">
            <div class="flex flex-col items-center gap-1.5">
                <div id="f-in" class="c-box">${fBox(furnaceInputId, furnaceInputCount, 'Сырьё')}</div>
                <span class="text-orange-400 text-sm">🔥</span>
                <div id="f-fuel" class="c-box">${fBox(furnaceFuelId, furnaceFuelCount, 'Топл.')}</div>
            </div>
            <span class="text-xl font-bold text-slate-400">➔</span>
            <button id="f-smelt-btn" class="px-3 py-2 rounded-lg font-bold text-xs ${canSmelt ? 'bg-orange-600 hover:bg-orange-500 text-white shadow' : 'bg-slate-700 text-slate-400 cursor-not-allowed'}">
                ${canSmelt ? `Переплавить 1 шт. в ${ITEMS[outId].name}` : 'Положите сырьё и топливо'}
            </button>
        </div>
        ${renderInventory27HTML()}
        <div class="text-[11px] text-slate-300 bg-slate-900 p-2 rounded border border-slate-700"><b>Рецепты плавки:</b> Железо/Золото ➔ Слитки | Песок ➔ Стекло | Булыжник ➔ Камень | Бревно ➔ Уголь</div>`;

    bindInventory27Events(renderFurnaceModal);
    $('f-in').onclick = () => { interactFurnaceSlot(true); renderFurnaceModal(); };
    $('f-fuel').onclick = () => { interactFurnaceSlot(false); renderFurnaceModal(); };
    $('f-smelt-btn').onclick = () => { if (smeltOneItem()) renderFurnaceModal(); };
}
