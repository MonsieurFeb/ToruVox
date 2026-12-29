// =====================================================================
// 07_player_and_interaction.js — Игрок, 3D-рука, добыча и установка блоков
// =====================================================================

const player = {
    velocity: new THREE.Vector3(),
    canJump: false,
    speed: 6,
    jumpForce: 9.0,
    gravity: 24.0
};

const keys = { w: false, a: false, s: false, d: false, space: false };
let yaw = 0;
let pitch = 0;

let handGroup = null;
let handSprite = null;
let handDefault = null;
let swingTime = 0;

let highlightMesh = null;
let crackOverlayMesh = null;

let isMiningActive = false;
let miningTargetKey = null;
let miningProgress = 0;

function setupFirstPersonHand(atlasTex) {
    handGroup = new THREE.Group();
    handGroup.position.set(0.42, -0.34, -0.58);
    handGroup.rotation.set(0.2, -0.5, 0.15);

    handSprite = new THREE.Mesh(
        new THREE.PlaneGeometry(0.34, 0.34),
        new THREE.MeshBasicMaterial({ map: atlasTex, transparent: true, alphaTest: 0.1, side: THREE.DoubleSide })
    );
    handSprite.position.set(-0.02, 0.06, 0.04);
    handSprite.rotation.set(-0.1, 0.35, 0.1);

    handDefault = new THREE.Mesh(
        new THREE.BoxGeometry(0.14, 0.14, 0.36),
        new THREE.MeshBasicMaterial({ color: 0xf0b284 })
    );
    handDefault.position.set(0.04, -0.04, 0.08);

    handGroup.add(handSprite, handDefault);
    camera.add(handGroup);
    scene.add(camera);
}

function updateHeldItemModel() {
    if (!handGroup) return;
    const st = hotbarSlots[selectedSlotIndex];
    const has = st && st.count > 0 && ITEMS[st.id];
    handSprite.visible = Boolean(has);
    handDefault.visible = !has;

    if (has) {
        const tile = ITEMS[st.id].tile;
        const col = tile % 7;
        const row = Math.floor(tile / 7);
        const u0 = (col + 0.035) / 7;
        const u1 = (col + 0.965) / 7;
        const vTop = (row + 0.035) / 6;
        const vBot = (row + 0.965) / 6;
        const uv = handSprite.geometry.attributes.uv;
        uv.setXY(0, u0, vTop);
        uv.setXY(1, u1, vTop);
        uv.setXY(2, u0, vBot);
        uv.setXY(3, u1, vBot);
        uv.needsUpdate = true;
    }
}

function updateHandAnimation(delta) {
    if (!handGroup) return;
    if (isMiningActive) {
        swingTime += delta * 14;
        const s = Math.sin(swingTime);
        handGroup.rotation.x = 0.2 - Math.abs(s) * 0.85;
        handGroup.rotation.z = 0.15 + s * 0.25;
    } else {
        swingTime = 0;
        const k = Math.min(1, delta * 15);
        handGroup.rotation.x += (0.2 - handGroup.rotation.x) * k;
        handGroup.rotation.z += (0.15 - handGroup.rotation.z) * k;
    }
}

function resetMiningState() {
    miningTargetKey = null;
    miningProgress = 0;
    const barWrap = document.getElementById('mining-bar-wrap');
    const barFill = document.getElementById('mining-bar-fill');
    if (barWrap) barWrap.classList.add('hidden');
    if (barFill) barFill.style.width = '0%';
    if (crackOverlayMesh) crackOverlayMesh.visible = false;
}

function updateMining(delta, hit) {
    if (!isMiningActive || !hit) {
        if (miningProgress > 0) resetMiningState();
        return;
    }
    const tKey = `${hit.x},${hit.y},${hit.z}`;
    if (tKey !== miningTargetKey) {
        miningTargetKey = tKey;
        miningProgress = 0;
    }

    const [bTime, bPref, bTier] = ITEMS[hit.block]?.hard || [1, 0, 0];
    const heldSt = hotbarSlots[selectedSlotIndex];
    const held = heldSt?.count > 0 ? ITEMS[heldSt.id] : null;
    const hasTool = Boolean(held?.toolType);
    const canHarvest = ((hasTool && held.toolType === 'pickaxe') ? held.tier : 0) >= bTier;
    const speed = !canHarvest ? 0.35 : ((hasTool && held.toolType === bPref) ? held.speed : 1.0);

    miningProgress += delta / Math.max(0.08, bTime / speed);

    const barWrap = document.getElementById('mining-bar-wrap');
    const barFill = document.getElementById('mining-bar-fill');
    if (barWrap) barWrap.classList.remove('hidden');
    if (barFill) barFill.style.width = `${Math.min(100, miningProgress * 100)}%`;

    crackOverlayMesh.visible = true;
    crackOverlayMesh.position.set(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5);
    crackOverlayMesh.material.opacity = Math.min(0.68, miningProgress * 0.65);

    if (miningProgress >= 1.0) {
        dirtGrowQueue.delete(tKey);
        setWorldVoxel(hit.x, hit.y, hit.z, 0);
        enqueueDirtGrow(hit.x, hit.y - 1, hit.z);
        if (hit.block !== 18 && canHarvest) {
            addItem(BLOCK_DROPS[hit.block] ?? hit.block, 1);
        }
        if (hasTool) damageHeldTool(selectedSlotIndex, 1);
        resetMiningState();
    }
}

function placeOrInteractTargetBlock() {
    const hit = getTargetHit();
    if (!hit) return;
    if (hit.block === 7 || hit.block === 12) {
        return openModal(hit.block === 7 ? 'craft' : 'furnace', true);
    }

    const st = hotbarSlots[selectedSlotIndex];
    const id = st?.id || 0;
    if (!ITEMS[id]?.placeable || !st || st.count <= 0) return;

    const nx = hit.x + hit.normal[0];
    const ny = hit.y + hit.normal[1];
    const nz = hit.z + hit.normal[2];
    const { x: px, y: py, z: pz } = camera.position;

    const overlapsPlayer = (
        px + 0.3 > nx && px - 0.3 < nx + 1 &&
        pz + 0.3 > nz && pz - 0.3 < nz + 1 &&
        py + 0.2 > ny && py - 1.6 < ny + 1
    );

    if (!overlapsPlayer && consumeSlotItem(hotbarSlots, selectedSlotIndex, 1)) {
        let orient = 0;
        if (id === 4) {
            orient = hit.normal[0] !== 0 ? 1 : (hit.normal[2] !== 0 ? 2 : 0);
        } else if (id === 12) {
            const dx = (nx + 0.5) - px;
            const dz = (nz + 0.5) - pz;
            orient = Math.abs(dx) > Math.abs(dz) ? (dx > 0 ? 1 : 0) : (dz > 0 ? 3 : 2);
        }
        setWorldVoxel(nx, ny, nz, packVoxel(id, orient));
        dirtGrowQueue.delete(`${nx},${ny - 1},${nz}`);
        if (id === 2) enqueueDirtGrow(nx, ny, nz);
    }
}

function updatePlayerMovement(delta) {
    const { x: px, z: pz } = camera.position;
    if (!chunkVoxels.get(chunkKey(Math.floor(px / CHUNK_SIZE), Math.floor(pz / CHUNK_SIZE)))) return;

    const sinY = Math.sin(yaw);
    const cosY = Math.cos(yaw);
    const f = (keys.s ? 1 : 0) - (keys.w ? 1 : 0);
    const r = (keys.d ? 1 : 0) - (keys.a ? 1 : 0);
    let dx = r * cosY + f * sinY;
    let dz = f * cosY - r * sinY;
    const len = Math.hypot(dx, dz);

    if (len > 0) {
        dx = (dx / len) * player.speed * delta;
        dz = (dz / len) * player.speed * delta;
        if (!checkCollision(camera.position.x + dx, camera.position.y, camera.position.z)) camera.position.x += dx;
        if (!checkCollision(camera.position.x, camera.position.y, camera.position.z + dz)) camera.position.z += dz;
    }

    if (keys.space && player.canJump) {
        player.velocity.y = player.jumpForce;
        player.canJump = false;
    }
    player.velocity.y -= player.gravity * delta;
    const ny = camera.position.y + player.velocity.y * delta;

    if (checkCollision(camera.position.x, ny, camera.position.z)) {
        if (player.velocity.y < 0) player.canJump = true;
        player.velocity.y = 0;
    } else {
        camera.position.y = ny;
        player.canJump = false;
    }

    if (camera.position.y < -15) {
        const sp = getSpawnCoords(worldSeed);
        camera.position.set(sp.x, sp.y, sp.z);
        player.velocity.set(0, 0, 0);
    }
}
