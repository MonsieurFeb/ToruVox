// =====================================================================
// 04b_voxel_world.js — Хранилище чанков, DDA-рейкаст, коллизии и трава
// =====================================================================

const chunkVoxels = new Map();
const chunkMeshes = new Map();
const pendingMeshRequests = new Set();
const modifiedBlocks = new Map();
const taskQueue = [];
const dirtGrowQueue = new Map();

let lastPlayerChunkX = null;
let lastPlayerChunkZ = null;

function getWorldVoxel(wx, wy, wz) {
    const y = Math.floor(wy);
    if (y < 0 || y >= CHUNK_HEIGHT) return 0;
    const x = Math.floor(wx);
    const z = Math.floor(wz);
    const v = chunkVoxels.get(chunkKey(Math.floor(x / CHUNK_SIZE), Math.floor(z / CHUNK_SIZE)));
    if (!v) return 0;
    const lx = ((x % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
    const lz = ((z % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
    return v[vIdx(lx, y, lz)];
}

function setWorldVoxel(wx, wy, wz, id) {
    const y = Math.floor(wy);
    if (y < 0 || y >= CHUNK_HEIGHT) return;
    const x = Math.floor(wx);
    const z = Math.floor(wz);
    const cx = Math.floor(x / CHUNK_SIZE);
    const cz = Math.floor(z / CHUNK_SIZE);
    const v = chunkVoxels.get(chunkKey(cx, cz));
    if (!v) return;

    const lx = ((x % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
    const lz = ((z % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE;
    v[vIdx(lx, y, lz)] = id;
    modifiedBlocks.set(`${x},${y},${z}`, id);

    requestChunkMesh(cx, cz);
    if (lx === 0) requestChunkMesh(cx - 1, cz);
    else if (lx === CHUNK_SIZE - 1) requestChunkMesh(cx + 1, cz);
    if (lz === 0) requestChunkMesh(cx, cz - 1);
    else if (lz === CHUNK_SIZE - 1) requestChunkMesh(cx, cz + 1);
}

function enqueueDirtGrow(wx, wy, wz, now = performance.now()) {
    const x = Math.floor(wx);
    const y = Math.floor(wy);
    const z = Math.floor(wz);
    if (y >= 0 && y < CHUNK_HEIGHT - 1 && baseBlockId(getWorldVoxel(x, y, z)) === 2 && !getWorldVoxel(x, y + 1, z)) {
        dirtGrowQueue.set(`${x},${y},${z}`, { x, y, z, readyAt: now + 5000 });
    }
}

function processDirtGrowQueue(now) {
    for (const [k, it] of dirtGrowQueue.entries()) {
        if (now >= it.readyAt) {
            dirtGrowQueue.delete(k);
            if (baseBlockId(getWorldVoxel(it.x, it.y, it.z)) === 2 && !getWorldVoxel(it.x, it.y + 1, it.z)) {
                setWorldVoxel(it.x, it.y, it.z, 1);
            }
        }
    }
}

function checkCollision(px, py, pz) {
    for (let x = Math.floor(px - 0.3); x <= Math.floor(px + 0.3); x++) {
        for (let y = Math.floor(py - 1.6); y <= Math.floor(py + 0.2); y++) {
            for (let z = Math.floor(pz - 0.3); z <= Math.floor(pz + 0.3); z++) {
                if (getWorldVoxel(x, y, z)) return true;
            }
        }
    }
    return false;
}

const rayDir = new THREE.Vector3();

function getTargetHit() {
    camera.getWorldDirection(rayDir);
    let x = Math.floor(camera.position.x);
    let y = Math.floor(camera.position.y);
    let z = Math.floor(camera.position.z);

    const sX = rayDir.x > 0 ? 1 : -1;
    const sY = rayDir.y > 0 ? 1 : -1;
    const sZ = rayDir.z > 0 ? 1 : -1;

    const dX = rayDir.x ? Math.abs(1 / rayDir.x) : Infinity;
    const dY = rayDir.y ? Math.abs(1 / rayDir.y) : Infinity;
    const dZ = rayDir.z ? Math.abs(1 / rayDir.z) : Infinity;

    let mX = rayDir.x > 0 ? (x + 1 - camera.position.x) * dX : (camera.position.x - x) * dX;
    let mY = rayDir.y > 0 ? (y + 1 - camera.position.y) * dY : (camera.position.y - y) * dY;
    let mZ = rayDir.z > 0 ? (z + 1 - camera.position.z) * dZ : (camera.position.z - z) * dZ;

    let normal = [0, 0, 0];
    let dist = 0;

    while (dist <= 6.5) {
        const rawVoxel = getWorldVoxel(x, y, z);
        if (rawVoxel) return { x, y, z, normal, block: baseBlockId(rawVoxel) };

        if (mX < mY && mX < mZ) {
            x += sX; dist = mX; mX += dX; normal = [-sX, 0, 0];
        } else if (mY < mZ) {
            y += sY; dist = mY; mY += dY; normal = [0, -sY, 0];
        } else {
            z += sZ; dist = mZ; mZ += dZ; normal = [0, 0, -sZ];
        }
    }
    return null;
}
