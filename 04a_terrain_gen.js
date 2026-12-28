// =====================================================================
// 04a_terrain_gen.js — Процедурная генерация чанков, пещер, руд и дома
// =====================================================================

let worldSeed = Math.floor(Math.random() * 100000);

const chunkKey = (cx, cz) => `${cx},${cz}`;
const vIdx = (x, y, z) => x + z * CHUNK_SIZE + y * CHUNK_SIZE * CHUNK_SIZE;

const getSurfaceHeightAt = (wx, wz, seed) => {
    const ox = seed * 13.37, oz = seed * 29.71;
    return Math.floor(
        34 +
        Math.sin((wx + ox) * 0.09) * 3.5 +
        Math.cos((wz + oz) * 0.09) * 3.5 +
        Math.sin((wx + wz + ox) * 0.045) * 3.0
    );
};

const getSpawnCoords = (seed) => ({
    x: 8.5,
    y: getSurfaceHeightAt(8, 8, seed) + 3.8,
    z: 8.5
});

const hash3D = (x, y, z, seed) => {
    const n = Math.sin(x * 127.1 + y * 269.5 + z * 311.7 + seed * 74.7) * 43758.5453123;
    return n - Math.floor(n);
};

function isCaveAt(wx, y, wz, ox, oz) {
    if (y <= 1) return false;
    const tilt = y * 0.42;
    const t1 = Math.sin((wx + ox + tilt) * 0.075 + Math.cos((wz + oz) * 0.065) * 1.5) + Math.cos(y * 0.14 + (wz + oz) * 0.055);
    const t2 = Math.cos((wz + oz - tilt) * 0.075 - Math.sin((wx + ox) * 0.065) * 1.5) + Math.sin(y * 0.13 - (wx + ox) * 0.055);
    if (Math.abs(t1) < 0.29 && Math.abs(t2) < 0.29) return true;
    const cavern = Math.sin((wx + ox) * 0.11 + y * 0.06) * Math.cos((wz + oz) * 0.11 - y * 0.06) + Math.sin(y * 0.28 + (wx + wz + ox) * 0.07) * 0.75;
    return y >= 3 && y <= 24 && cavern > (y <= 12 ? 0.76 : 0.84);
}

function generateChunkVoxels(cx, cz, seed) {
    const voxels = new Uint8Array(CHUNK_SIZE * CHUNK_HEIGHT * CHUNK_SIZE);
    const ox = seed * 13.37, oz = seed * 29.71;

    for (let x = 0; x < CHUNK_SIZE; x++) for (let z = 0; z < CHUNK_SIZE; z++) {
        const wx = cx * CHUNK_SIZE + x, wz = cz * CHUNK_SIZE + z;
        const h = getSurfaceHeightAt(wx, wz, seed);
        const inHouseZone = (cx === 0 && cz === 0 && x >= 2 && x <= 14 && z >= 2 && z <= 14);
        const sandNoise = Math.sin((wx + ox * 0.7) * 0.16) + Math.cos((wz + oz * 0.7) * 0.16) + Math.sin((wx - wz) * 0.11) * 0.45;
        const isSandPatch = !inHouseZone && ((h <= 28 && sandNoise > 0.65) || sandNoise > 1.72);

        for (let y = 0; y <= h && y < CHUNK_HEIGHT; y++) {
            if (!(wx >= 3 && wx <= 13 && wz >= 3 && wz <= 13 && y >= h - 4) && isCaveAt(wx, y, wz, ox, oz)) continue;
            if (y === h) voxels[vIdx(x, y, z)] = isSandPatch ? 19 : 1;
            else if (y >= h - 3) voxels[vIdx(x, y, z)] = 2;
            else {
                const r = hash3D(wx, y, wz, seed);
                const coal = 0.024, iron = y <= 14 ? 0.026 : (y <= 26 ? 0.015 : 0.006);
                const gold = y < 15 ? 0.016 : 0, diam = y < 7 ? 0.011 : 0;
                voxels[vIdx(x, y, z)] = r < coal ? 13 : (r < coal + iron ? 14 : (r < coal + iron + gold ? 20 : (r < coal + iron + gold + diam ? 21 : 3)));
            }
        }
        if (!inHouseZone && x >= 2 && x <= CHUNK_SIZE - 3 && z >= 2 && z <= CHUNK_SIZE - 3 && voxels[vIdx(x, h, z)] === 1 && hash3D(wx, 0, wz, seed) < 0.024 && h + 6 < CHUNK_HEIGHT) {
            for (let ty = 1; ty <= 4; ty++) voxels[vIdx(x, h + ty, z)] = 4;
            for (let lx = -2; lx <= 2; lx++) for (let lz = -2; lz <= 2; lz++) for (let ly = 3; ly <= 5; ly++) {
                if (Math.abs(lx) + Math.abs(lz) + Math.abs(ly - 4) <= 3 && !voxels[vIdx(x + lx, h + ly, z + lz)]) {
                    voxels[vIdx(x + lx, h + ly, z + lz)] = 5;
                }
            }
        }
    }

    if (cx === 0 && cz === 0) {
        const floorY = getSurfaceHeightAt(8, 8, seed) + 1;
        for (let hx = 4; hx <= 12; hx++) for (let hz = 4; hz <= 12; hz++) {
            for (let gy = 2; gy < floorY; gy++) if (!voxels[vIdx(hx, gy, hz)]) voxels[vIdx(hx, gy, hz)] = 2;
            for (let cy = floorY; cy < Math.min(CHUNK_HEIGHT, floorY + 10); cy++) voxels[vIdx(hx, cy, hz)] = 0;
            const inBox = hx >= 5 && hx <= 11 && hz >= 5 && hz <= 11;
            const isWall = inBox && (hx === 5 || hx === 11 || hz === 5 || hz === 11);
            const isCorner = (hx === 5 || hx === 11) && (hz === 5 || hz === 11);
            if (inBox) {
                voxels[vIdx(hx, floorY, hz)] = 8;
                if (isWall) for (let wy = 1; wy <= 3 && floorY + wy < CHUNK_HEIGHT; wy++) {
                    const isDoor = hx === 8 && hz === 5 && (wy === 1 || wy === 2);
                    const isGlass = wy === 2 && ((hz === 5 && (hx === 6 || hx === 10)) || (hz === 11 && hx >= 7 && hx <= 9) || ((hx === 5 || hx === 11) && (hz === 7 || hz === 9)));
                    voxels[vIdx(hx, floorY + wy, hz)] = isDoor ? 0 : (isGlass ? 18 : (isCorner ? 4 : 6));
                }
            }
            const dxCenter = Math.abs(hx - 8);
            if (dxCenter <= 4 && floorY + 7 - dxCenter < CHUNK_HEIGHT) {
                const roofY = floorY + 7 - dxCenter;
                if ((hz === 5 || hz === 11) && hx >= 6 && hx <= 10) for (let fy = floorY + 4; fy < roofY; fy++) voxels[vIdx(hx, fy, hz)] = 6;
                voxels[vIdx(hx, roofY, hz)] = (dxCenter === 0 || dxCenter === 4) ? (4 | (2 << 5)) : 6;
            }
        }
        if (floorY + 1 < CHUNK_HEIGHT) {
            voxels[vIdx(6, floorY + 1, 10)] = 7;
            voxels[vIdx(10, floorY + 1, 10)] = 12 | (3 << 5);
        }
    }
    return voxels;
}
