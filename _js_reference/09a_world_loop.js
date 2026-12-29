// =====================================================================
// 09a_world_loop.js — Three.js сцена, стриминг чанков, облака и init()
// =====================================================================

let scene = null;
let camera = null;
let renderer = null;
let cloudInst = null;
let cloudData = [];
let cloudDummy = null;
let cloudDrift = 0;

let isPlaying = false;
let isRotated = false;
const isMobile = ('ontouchstart' in window) || navigator.maxTouchPoints > 0;

const requestGamePointerLock = () => {
    if (!isMobile && document.body.requestPointerLock) {
        try { document.body.requestPointerLock()?.catch?.(() => {}); } catch (e) {}
    }
};

function createClouds() {
    cloudInst = new THREE.InstancedMesh(
        new THREE.BoxGeometry(1, 1, 1),
        new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.82, fog: true }),
        36
    );
    cloudDummy = new THREE.Object3D();
    cloudData = Array.from({ length: 36 }, () => ({
        bx: (Math.random() - 0.5) * 140,
        by: 52 + Math.random() * 4,
        bz: (Math.random() - 0.5) * 140,
        sx: 6 + Math.floor(Math.random() * 8),
        sy: 1.4,
        sz: 4 + Math.floor(Math.random() * 6)
    }));
    cloudInst.frustumCulled = false;
    scene.add(cloudInst);
}

function updateClouds(delta) {
    if (!cloudInst) return;
    cloudDrift = (cloudDrift + delta * 1.2) % 140;
    const px = camera.position.x, pz = camera.position.z;
    for (let i = 0; i < cloudData.length; i++) {
        const c = cloudData[i];
        cloudDummy.position.set(
            px + ((c.bx + cloudDrift - px + 70) % 140 + 140) % 140 - 70,
            c.by,
            pz + ((c.bz - pz + 70) % 140 + 140) % 140 - 70
        );
        cloudDummy.scale.set(c.sx, c.sy, c.sz);
        cloudDummy.updateMatrix();
        cloudInst.setMatrixAt(i, cloudDummy.matrix);
    }
    cloudInst.instanceMatrix.needsUpdate = true;
}

function requestChunkMesh(cx, cz) {
    const key = chunkKey(cx, cz);
    if (chunkVoxels.get(key) && !pendingMeshRequests.has(key)) {
        pendingMeshRequests.add(key);
        taskQueue.push({ type: 'mesh', cx, cz, seed: worldSeed });
    }
}

function processTaskQueue() {
    const start = performance.now();
    while (taskQueue.length && performance.now() - start < 5.5) {
        const task = taskQueue.shift();
        if (task.seed !== worldSeed) continue;
        const key = chunkKey(task.cx, task.cz);

        if (task.type === 'generate') {
            const voxels = generateChunkVoxels(task.cx, task.cz, task.seed);
            for (const [bKey, bId] of modifiedBlocks.entries()) {
                const [bx, by, bz] = bKey.split(',').map(Number);
                if (Math.floor(bx / CHUNK_SIZE) === task.cx && Math.floor(bz / CHUNK_SIZE) === task.cz && by >= 0 && by < CHUNK_HEIGHT) {
                    voxels[vIdx(((bx % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE, by, ((bz % CHUNK_SIZE) + CHUNK_SIZE) % CHUNK_SIZE)] = bId;
                }
            }
            chunkVoxels.set(key, voxels);
            [[0, 0], [-1, 0], [1, 0], [0, -1], [0, 1]].forEach(([dx, dz]) => requestChunkMesh(task.cx + dx, task.cz + dz));
        } else {
            pendingMeshRequests.delete(key);
            const voxels = chunkVoxels.get(key);
            if (!voxels) continue;
            const nb = {
                nx: chunkVoxels.get(chunkKey(task.cx - 1, task.cz)),
                px: chunkVoxels.get(chunkKey(task.cx + 1, task.cz)),
                nz: chunkVoxels.get(chunkKey(task.cx, task.cz - 1)),
                pz: chunkVoxels.get(chunkKey(task.cx, task.cz + 1))
            };
            if (chunkMeshes.has(key)) { releaseChunkEntry(chunkMeshes.get(key)); chunkMeshes.delete(key); }
            const solid = spawnChunkPassMesh(solidPool, buildChunkMeshPass(voxels, nb, false), task.cx, task.cz);
            const glass = spawnChunkPassMesh(glassPool, buildChunkMeshPass(voxels, nb, true), task.cx, task.cz);
            if (solid || glass) chunkMeshes.set(key, { solid, glass });
        }
    }
}

function updateChunksAroundPlayer() {
    const pcx = Math.floor(camera.position.x / CHUNK_SIZE), pcz = Math.floor(camera.position.z / CHUNK_SIZE);
    if (pcx === lastPlayerChunkX && pcz === lastPlayerChunkZ) return;
    lastPlayerChunkX = pcx; lastPlayerChunkZ = pcz;

    const needed = new Set(), toGen = [];
    for (let dx = -RENDER_DISTANCE; dx <= RENDER_DISTANCE; dx++) for (let dz = -RENDER_DISTANCE; dz <= RENDER_DISTANCE; dz++) {
        const distSq = dx * dx + dz * dz;
        if (distSq <= RENDER_DISTANCE * RENDER_DISTANCE + 2) {
            const cx = pcx + dx, cz = pcz + dz, key = chunkKey(cx, cz);
            needed.add(key);
            if (!chunkVoxels.has(key)) { chunkVoxels.set(key, null); toGen.push({ cx, cz, distSq }); }
            else if (chunkVoxels.get(key) && !chunkMeshes.has(key)) requestChunkMesh(cx, cz);
        }
    }
    toGen.sort((a, b) => a.distSq - b.distSq).forEach((it) => taskQueue.push({ type: 'generate', cx: it.cx, cz: it.cz, seed: worldSeed }));
    for (const [key, entry] of chunkMeshes.entries()) if (!needed.has(key)) { releaseChunkEntry(entry); chunkMeshes.delete(key); }
}

function resetWorldState(px, py, pz, nyaw = 0, npitch = 0) {
    for (const entry of chunkMeshes.values()) releaseChunkEntry(entry);
    chunkMeshes.clear(); chunkVoxels.clear(); pendingMeshRequests.clear();
    taskQueue.length = 0; dirtGrowQueue.clear();
    lastPlayerChunkX = lastPlayerChunkZ = null;

    const sp = getSpawnCoords(worldSeed);
    camera.position.set(px ?? sp.x, py ?? sp.y, pz ?? sp.z);
    yaw = nyaw; pitch = npitch;
    camera.rotation.y = yaw; camera.rotation.x = pitch;
    player.velocity.set(0, 0, 0); player.canJump = false;
    updateChunksAroundPlayer();
}
