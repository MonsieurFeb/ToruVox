// =====================================================================
// 03_textures.js — Процедурный атлас текстур 112x96 (7x6) и иконки
// =====================================================================

const itemIconDataURLs = {};

function createTextureAtlas() {
    const ts = 16, cols = 7, rows = 6;
    const canvas = document.createElement('canvas');
    canvas.width = ts * cols;
    canvas.height = ts * rows;
    const ctx = canvas.getContext('2d');

    const h2 = (x, y, s) => {
        const n = Math.sin(x * 12.9898 + y * 78.233 + s * 43.13) * 43758.5453;
        return n - Math.floor(n);
    };
    const fill = (c, x, y, w, h) => { ctx.fillStyle = c; ctx.fillRect(x, y, w, h); };
    const blit = (ox, oy, pal, rle) => {
        for (let i = 0; i < rle.length; i += 5) {
            fill(
                pal[+rle[i]],
                ox + parseInt(rle[i + 1], 36),
                oy + parseInt(rle[i + 2], 36),
                parseInt(rle[i + 3], 36),
                parseInt(rle[i + 4], 36)
            );
        }
    };
    const paintNoise = (ox, oy, salt, cBase, c1, c2, c3, t1, t2, t3) => {
        fill(cBase, ox, oy, ts, ts);
        for (let y = 0; y < ts; y++) for (let x = 0; x < ts; x++) {
            const r = h2(x, y, salt);
            fill(r < t1 ? c1 : (r < t2 ? c2 : (r > t3 ? c3 : cBase)), ox + x, oy + y, 1, 1);
        }
    };

    const PALS = {
        goldBlock:    ['#a16207', '#fef08a', '#facc15', '#eab308', '#fde047', '#fef9c3'],
        diamondBlock: ['#0e7490', '#cffafe', '#22d3ee', '#06b6d4', '#67e8f9', '#ecfeff'],
        coalBlock:    ['#090d16', '#64748b', '#1e293b', '#0f172a', '#334155', '#94a3b8'],
        ironBlock:    ['#475569', '#ffffff', '#e2e8f0', '#cbd5e1', '#f1f5f9', '#ffffff'],
        coalOre:      ['#0f172a', '#334155', '#64748b'],
        ironOre:      ['#5c3317', '#8c522b', '#b87646'],
        goldOre:      ['#92400e', '#facc15', '#fef9c3'],
        diamondOre:   ['#0e7490', '#22d3ee', '#cffafe'],
        wood:         ['#4a2c11', '#9c6631', '#cf9655', '#f5cb86'],
        stone:        ['#0f172a', '#334155', '#475569', '#64748b'],
        iron:         ['#1e293b', '#64748b', '#cbd5e1', '#ffffff'],
        gold:         ['#78350f', '#ca8a04', '#facc15', '#fef9c3'],
        diamond:      ['#155e75', '#0891b2', '#22d3ee', '#ecfeff']
    };
    const AXE_RLE = '06169042350994315323198332724725333382323a414';
    const PICK_RLE = '041840b448023430aa3413421153611b5161bb12242822c428233212ba21352613d5163a322';
    const GEM_RLE = '000gg100f11001f211ee322cc433aa54452546230aa33';

    const drawTile = (slot, base, light, shadow, mode = 'normal') => {
        const ox = (slot % cols) * ts, oy = Math.floor(slot / cols) * ts;
        if (mode === 'dirt' || mode === 'grassSide') {
            paintNoise(ox, oy, slot + 11, '#8b5e3c', '#785032', '#9c6b45', '#ab7952', 0.24, 0.46, 0.91);
            blit(ox, oy, ['#785032', '#6b4529', '#93969c', '#a17049'], '02421293210d621158210b92112c2107e211de2132311292213d511357212b91132b2127d113dd21');
        } else if (base) {
            fill(base, ox, oy, ts, ts); fill(light, ox, oy, ts, 1); fill(light, ox, oy, 1, ts);
            fill(shadow, ox, oy + 15, ts, 1); fill(shadow, ox + 15, oy, 1, ts);
            blit(ox, oy, [light, shadow], '0232219222057221c62203b221ab2207d22');
        }

        if (mode === 'grassTop') {
            paintNoise(ox, oy, 71, '#539e36', '#43852a', '#64b344', '#78c756', 0.26, 0.50, 0.88);
            blit(ox, oy, ['#7dcc5a', '#3b7524'], '02112172120d112145120a41211912068121c91203d1219c120ee12');
        } else if (mode === 'grassSide') {
            '3432453435424343'.split('').forEach((c, x) => {
                for (let y = 0; y < +c; y++) fill(y === 0 ? '#6ab849' : (h2(x, y, 93) < 0.35 ? '#43852a' : '#539e36'), ox + x, oy + y, 1, 1);
                ctx.globalAlpha = 0.45; fill('#4d321d', ox + x, oy + +c, 1, 1); ctx.globalAlpha = 1;
            });
        } else if (mode === 'logSide') {
            for (let y = 0; y < ts; y++) for (let x = 0; x < ts; x++) {
                const ridge = Math.sin(x * 1.9 + Math.sin(y * 0.45) * 0.65), r = h2(x, y, 117);
                fill((ridge < -0.55 || r < 0.12) ? '#5e3d23' : ((ridge > 0.62 || r > 0.87) ? '#875d39' : '#754e2e'), ox + x, oy + y, 1, 1);
            }
        } else if (mode === 'leaves') {
            ctx.clearRect(ox, oy, ts, ts);
            for (let y = 0; y < ts; y++) for (let x = 0; x < ts; x++) {
                const r = h2(x, y, 149);
                if (r >= 0.22) fill(r < 0.44 ? '#295e24' : (r < 0.78 ? '#438f39' : '#68bd59'), ox + x, oy + y, 1, 1);
            }
        } else if (mode === 'logTop') blit(ox, oy, ['#633f22', '#cca06e', '#b0804e', '#d6ad7c', '#9c6d3e'], '000gg122cc244883556647722');
        else if (mode === 'planks') blit(ox, oy, ['#f5cb86', '#8a5828'], '010e1103g1014e1107g1018e110bg101ce110fg1170141c414148141ac14');
        else if (mode === 'wbTop') blit(ox, oy, ['#633c1b', '#f2c17d', '#75461f'], '000gg122cc2521c225c12a21c22ac1');
        else if (mode === 'wbSide') blit(ox, oy, ['#633c1b', '#f2c17d', '#38bdf8', '#7c4d25', '#e2e8f0'], '000g3103g123653359254a637');
        else if (mode === 'cobble' || mode === 'furnaceFront') {
            [[1, 1, 6, 5], [8, 1, 7, 4], [1, 7, 5, 4], [7, 6, 8, 5], [2, 12, 7, 3], [10, 12, 5, 3]].forEach(([sx, sy, sw, sh]) => {
                fill('#525966', ox + sx, oy + sy, sw, sh); fill('#9aa3b2', ox + sx, oy + sy, sw - 1, sh - 1); fill('#cbd5e1', ox + sx + 1, oy + sy + 1, sw - 3, 1);
            });
            if (mode === 'furnaceFront') blit(ox, oy, ['#1e293b', '#475569', '#f97316', '#fde047'], '033a414482039a624a8436b43');
        } else if (PALS[mode] && mode.endsWith('Ore')) {
            const c = PALS[mode];
            [[3, 3], [10, 3], [6, 8], [2, 11], [11, 11]].forEach(([px, py]) => {
                fill(c[0], ox + px, oy + py, 3, 3); fill(c[1], ox + px, oy + py, 2, 2); fill(c[2], ox + px, oy + py, 1, 1);
            });
        } else if (mode === 'stick') {
            for (let i = 3; i < 13; i++) { fill('#5c3a1d', ox + i, oy + 15 - i, 3, 3); fill('#c68b53', ox + i, oy + 15 - i, 2, 2); }
        } else if (mode.endsWith('Pick') || mode.endsWith('Axe')) {
            const isAxe = mode.endsWith('Axe');
            for (let i = 2; i < 11; i++) { fill('#4a2c11', ox + i, oy + 14 - i, 2, 2); fill('#c68b53', ox + i, oy + 14 - i, 1, 1); }
            blit(ox, oy, PALS[mode.slice(0, isAxe ? -3 : -4)], isAxe ? AXE_RLE : PICK_RLE);
        } else if (mode === 'coalItem') blit(ox, oy, ['#0f172a', '#334155', '#94a3b8'], '033aa1448825522');
        else if (mode === 'diamondItem') blit(ox, oy, ['#155e75', '#06b6d4', '#67e8f9', '#ecfeff'], '0526c034a8026c41536a135a62545635423');
        else if (mode === 'ironIngot' || mode === 'goldIngot') blit(ox, oy, mode === 'ironIngot' ? ['#475569', '#e2e8f0', '#ffffff'] : ['#78350f', '#facc15', '#fef9c3'], '025c7136a524682');
        else if (PALS[mode]) blit(ox, oy, PALS[mode], GEM_RLE);
        else if (mode === 'sandstone') {
            fill('#b89b58', ox, oy, ts, ts);
            [[0, 0, 7, 3], [8, 0, 8, 3], [0, 4, 11, 3], [12, 4, 4, 3], [0, 8, 5, 3], [6, 8, 10, 3], [0, 12, 9, 3], [10, 12, 6, 3]].forEach(([bx, by, bw, bh]) => {
                fill('#e3ca86', ox + bx, oy + by, bw, bh); fill('#f5e4b0', ox + bx, oy + by, bw, 1); fill('#cbb06c', ox + bx, oy + by + bh - 1, bw, 1);
                for (let y = 0; y < bh; y++) for (let x = 0; x < bw; x++) {
                    const r = h2(bx + x, by + y, 191);
                    if (r < 0.18) fill('#c7ab66', ox + bx + x, oy + by + y, 1, 1);
                    else if (r > 0.86) fill('#f7e8b9', ox + bx + x, oy + by + y, 1, 1);
                }
            });
        } else if (mode === 'glass') {
            ctx.clearRect(ox, oy, ts, ts);
            blit(ox, oy, ['#e0f2fe', '#7dd3fc', 'rgba(224,242,254,0.22)', 'rgba(255,255,255,0.85)'], '000g100fg10001g0f01g111e111ee11111e1e11e222cc33341334223aa313bb21');
        } else if (mode === 'sand') {
            paintNoise(ox, oy, 173, '#e6cf8b', '#d4ba70', '#f2dfa4', '#fbf0c7', 0.24, 0.48, 0.90);
            blit(ox, oy, ['#c9ad63'], '02421082210d62104a210ac21');
        }
    };

    const STONE = ['#949ca8', '#b4bcc8', '#6e7682'], COBBLE = ['#858d99', '#a6aeb8', '#5c6370'], WOOD = ['#dfa45d', '#f5cb86', '#a87234'];
    [
        [0, 0, 0, 0, 'grassTop'], [1, 0, 0, 0, 'grassSide'], [2, 0, 0, 0, 'dirt'], [3, ...STONE, 'normal'],
        [4, 0, 0, 0, 'logSide'], [5, 0, 0, 0, 'logTop'], [6, 0, 0, 0, 'leaves'], [7, ...WOOD, 'planks'],
        [8, ...WOOD, 'wbTop'], [9, '#b57c43', '#d4985a', '#7c4f24', 'wbSide'], [10, ...COBBLE, 'cobble'], [11, ...COBBLE, 'furnaceFront'],
        [12, ...COBBLE, 'cobble'], [13, ...STONE, 'coalOre'], [14, ...STONE, 'ironOre'], [15, 0, 0, 0, 'stick'],
        [16, 0, 0, 0, 'woodPick'], [17, 0, 0, 0, 'stonePick'], [18, 0, 0, 0, 'ironPick'], [19, 0, 0, 0, 'coalItem'],
        [20, 0, 0, 0, 'ironIngot'], [21, 0, 0, 0, 'glass'], [22, 0, 0, 0, 'sand'], [23, ...STONE, 'goldOre'],
        [24, ...STONE, 'diamondOre'], [25, 0, 0, 0, 'diamondItem'], [26, 0, 0, 0, 'goldIngot'], [27, 0, 0, 0, 'goldPick'],
        [28, 0, 0, 0, 'diamondPick'], [29, 0, 0, 0, 'goldBlock'], [30, 0, 0, 0, 'diamondBlock'], [31, 0, 0, 0, 'coalBlock'],
        [32, 0, 0, 0, 'ironBlock'], [33, 0, 0, 0, 'sandstone'], [34, 0, 0, 0, 'woodAxe'], [35, 0, 0, 0, 'stoneAxe'],
        [36, 0, 0, 0, 'ironAxe'], [37, 0, 0, 0, 'goldAxe'], [38, 0, 0, 0, 'diamondAxe']
    ].forEach((args) => drawTile(...args));

    const mini = document.createElement('canvas');
    mini.width = mini.height = 16;
    const mCtx = mini.getContext('2d');
    for (const [id, item] of Object.entries(ITEMS)) {
        mCtx.clearRect(0, 0, 16, 16);
        mCtx.drawImage(canvas, (item.tile % cols) * 16, Math.floor(item.tile / cols) * 16, 16, 16, 0, 0, 16, 16);
        itemIconDataURLs[id] = mini.toDataURL();
    }

    const texture = new THREE.CanvasTexture(canvas);
    texture.magFilter = texture.minFilter = THREE.NearestFilter;
    texture.flipY = false;
    return texture;
}