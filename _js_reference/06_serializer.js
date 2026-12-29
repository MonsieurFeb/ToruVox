// =====================================================================
// 06_serializer.js — Бинарная сериализация и сжатие мира (формат MC3)
// =====================================================================

async function pipeStreamBytes(bytes, stream) {
    const w = stream.writable.getWriter();
    w.write(bytes);
    w.close();
    return new Uint8Array(await new Response(stream.readable).arrayBuffer());
}

async function exportWorldCode() {
    const byChunk = new Map();
    for (const [k, v] of modifiedBlocks.entries()) {
        const [x, y, z] = k.split(',').map(Number);
        const cx = Math.floor(x / CHUNK_SIZE);
        const cz = Math.floor(z / CHUNK_SIZE);
        const ck = chunkKey(cx, cz);
        if (!byChunk.has(ck)) byChunk.set(ck, [cx, cz, []]);

        const lx = ((x % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
        const lz = ((z % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
        byChunk.get(ck)[2].push([vIdx(lx, y, lz), v]);
    }

    const invItems = allStorageSlots().filter((st) => st?.count > 0);
    const buf = [];
    const pushU16 = (n) => buf.push(n & 255, (n >> 8) & 255);

    pushU16(byChunk.size);
    for (const [cx, cz, list] of byChunk.values()) {
        list.sort((a, b) => a[0] - b[0]);
        const runs = [];
        for (const [idx, val] of list) {
            const last = runs[runs.length - 1];
            if (last && last[2] === val && last[0] + last[1] === idx && last[1] < 255) {
                last[1]++;
            } else {
                runs.push([idx, 1, val]);
            }
        }
        pushU16(cx & 0xFFFF);
        pushU16(cz & 0xFFFF);
        pushU16(runs.length);
        for (const [idx, len, val] of runs) {
            pushU16(idx);
            buf.push(len, val);
        }
    }

    buf.push(invItems.length);
    for (const st of invItems) {
        buf.push(st.id, Math.min(255, st.count));
        pushU16(isToolItem(st.id) ? st.dur : 0);
    }

    let raw = new Uint8Array(buf);
    let zFlag = 0;
    if (typeof CompressionStream !== 'undefined' && raw.length > 24) {
        try {
            const comp = await pipeStreamBytes(raw, new CompressionStream('deflate-raw'));
            if (comp.length < raw.length) {
                raw = comp;
                zFlag = 1;
            }
        } catch (e) {}
    }

    let bin = '';
    for (let i = 0; i < raw.length; i += 8192) {
        bin += String.fromCharCode(...raw.subarray(i, i + 8192));
    }
    const posStr = `${camera.position.x.toFixed(1)},${camera.position.y.toFixed(1)},${camera.position.z.toFixed(1)},${yaw.toFixed(2)},${pitch.toFixed(2)}`;
    return `MC3:${worldSeed.toString(36)}:${posStr}:${zFlag}:${btoa(bin)}`;
}

async function importWorldCode(raw) {
    const p = raw.trim().split(':');
    if (p.length !== 5 || p[0] !== 'MC3') return false;

    const seed = parseInt(p[1], 36);
    const pos = p[2].split(',').map(Number);
    const zFlag = +p[3];
    if (isNaN(seed) || pos.length < 3 || pos.some(isNaN)) return false;

    try {
        let bytes = Uint8Array.from(atob(p[4]), (c) => c.charCodeAt(0));
        if (zFlag === 1) {
            bytes = await pipeStreamBytes(bytes, new DecompressionStream('deflate-raw'));
        }
        const dv = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
        let o = 0;
        const chunkCount = dv.getUint16(o, true);
        o += 2;

        const nextMods = new Map();
        for (let i = 0; i < chunkCount; i++) {
            const cx = dv.getInt16(o, true);
            const cz = dv.getInt16(o + 2, true);
            const runCount = dv.getUint16(o + 4, true);
            o += 6;

            for (let r = 0; r < runCount; r++) {
                const startIdx = dv.getUint16(o, true);
                const len = bytes[o + 2];
                const val = bytes[o + 3];
                o += 4;

                for (let k = 0; k < len; k++) {
                    const idx = startIdx + k;
                    const wx = cx * CHUNK_SIZE + (idx & 15);
                    const wy = idx >> 8;
                    const wz = cz * CHUNK_SIZE + ((idx >> 4) & 15);
                    nextMods.set(`${wx},${wy},${wz}`, val);
                }
            }
        }

        const invCount = bytes[o++];
        worldSeed = seed;
        modifiedBlocks.clear();
        for (const [k, v] of nextMods) modifiedBlocks.set(k, v);

        hotbarSlots.fill(null);
        invSlots.fill(null);
        trashSlot = null;
        for (let i = 0; i < invCount; i++) {
            const id = bytes[o];
            const c = bytes[o + 1];
            const dur = dv.getUint16(o + 2, true);
            o += 4;
            if (ITEMS[id] && c > 0) addItem(id, c, dur || null);
        }

        notifyInventoryVisuals();
        resetWorldState(pos[0], pos[1], pos[2], pos[3] || 0, pos[4] || 0);
        return true;
    } catch (e) {
        return false;
    }
}
