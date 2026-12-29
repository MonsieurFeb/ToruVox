// =====================================================================
// 09b_controls_animate.js — Инициализация, ввод и главный цикл animate()
// =====================================================================

function updateViewportSize() {
    const w = $('app-wrapper'), vv = window.visualViewport;
    const scrW = Math.round(vv ? vv.width : (document.documentElement.clientWidth || innerWidth));
    const scrH = Math.round(vv ? vv.height : (document.documentElement.clientHeight || innerHeight));
    const offX = vv ? vv.offsetLeft : 0, offY = vv ? vv.offsetTop : 0;
    const viewW = isRotated ? scrH : scrW, viewH = isRotated ? scrW : scrH;
    const isLandscapeMobile = isMobile && viewW > viewH;

    document.documentElement.style.setProperty('--ui', (isLandscapeMobile ? 1 : Math.max(1, Math.min(1.5, Math.min(viewW, viewH) / 680))).toFixed(2));
    w.classList.toggle('rotated', isRotated);
    w.classList.toggle('is-landscape', isLandscapeMobile);
    w.style.width = `${viewW}px`;
    w.style.height = `${viewH}px`;
    w.style.left = `${isRotated ? offX + scrW * 0.5 : offX}px`;
    w.style.top = `${isRotated ? offY + scrH * 0.5 : offY}px`;

    if (camera && renderer) {
        camera.aspect = viewW / viewH;
        camera.updateProjectionMatrix();
        renderer.setSize(viewW, viewH);
    }
}

function init() {
    scene = new THREE.Scene();
    scene.background = new THREE.Color(0x87CEEB);
    scene.fog = new THREE.Fog(0x87CEEB, 28, 64);

    camera = new THREE.PerspectiveCamera(75, innerWidth / innerHeight, 0.1, 100);
    const sp = getSpawnCoords(worldSeed);
    camera.position.set(sp.x, sp.y, sp.z);
    camera.rotation.order = 'YXZ';

    renderer = new THREE.WebGLRenderer({ antialias: false, powerPreference: 'high-performance' });
    renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2));
    $('game-container').appendChild(renderer.domElement);

    const atlasTex = createTextureAtlas();
    solidPool = new ChunkMeshPool(createAtlasShaderMaterial(atlasTex, false), 0);
    glassPool = new ChunkMeshPool(createAtlasShaderMaterial(atlasTex, true), 1);

    createClouds();
    setupFirstPersonHand(atlasTex);
    buildHotbarUI();
    resetDefaultInventory();

    highlightMesh = new THREE.LineSegments(
        new THREE.EdgesGeometry(new THREE.BoxGeometry(1.006, 1.006, 1.006)),
        new THREE.LineBasicMaterial({ color: 0x000000 })
    );
    highlightMesh.visible = false;
    scene.add(highlightMesh);

    crackOverlayMesh = new THREE.Mesh(
        new THREE.BoxGeometry(1.01, 1.01, 1.01),
        new THREE.MeshBasicMaterial({ color: 0x111111, transparent: true, opacity: 0, depthWrite: false })
    );
    crackOverlayMesh.visible = false;
    scene.add(crackOverlayMesh);

    updateChunksAroundPlayer();
    processTaskQueue();
    setupControls();
    updateViewportSize();

    addEventListener('resize', updateViewportSize);
    addEventListener('orientationchange', () => setTimeout(updateViewportSize, 120));
    if (window.visualViewport) {
        window.visualViewport.addEventListener('resize', updateViewportSize);
        window.visualViewport.addEventListener('scroll', updateViewportSize);
    }
}

function setupControls() {
    $('rotate-btn').onclick = (e) => { e.stopPropagation(); if (isPlaying) { isRotated = !isRotated; updateViewportSize(); requestAnimationFrame(updateViewportSize); } };
    $('new-world-btn').onclick = (e) => { e.stopPropagation(); if (isPlaying) { worldSeed = Math.floor(Math.random() * 1000000); modifiedBlocks.clear(); resetDefaultInventory(); resetWorldState(); } };
    $('craft-open-btn').onclick = (e) => { e.stopPropagation(); if (isPlaying) (activeModalMode === 'craft' || activeModalMode === 'furnace') ? closeModal(true) : openModal('craft', false); };
    $('save-open-btn').onclick = (e) => { e.stopPropagation(); if (isPlaying) activeModalMode === 'save' ? closeModal(true) : openModal('save'); };
    $('modal-close-btn').onclick = () => closeModal(true);

    $('play-btn').onclick = () => {
        $('overlay').style.display = 'none';
        isPlaying = true;
        $('app-wrapper').classList.remove('not-started');
        document.querySelectorAll('#top-hud button, #mobile-controls button').forEach((btn) => (btn.disabled = false));
        requestGamePointerLock();
    };

    const container = $('game-container');
    container.onclick = () => { if (!activeModalMode && isPlaying && document.pointerLockElement !== document.body) requestGamePointerLock(); };

    let isDragging = false;
    document.addEventListener('mousedown', (e) => {
        if (!isPlaying || isMobile || activeModalMode || e.target.closest('button, .slot, #ui-modal')) return;
        if (e.button === 0) { isMiningActive = true; if (document.pointerLockElement !== document.body) isDragging = true; }
        else if (e.button === 2) placeOrInteractTargetBlock();
    });

    const stopMining = () => { isMiningActive = isDragging = false; resetMiningState(); };
    document.addEventListener('mouseup', (e) => { if (e.button === 0) stopMining(); });
    addEventListener('blur', stopMining);

    document.addEventListener('mousemove', (e) => {
        if (isPlaying && !isMobile && !activeModalMode && (document.pointerLockElement === document.body || isDragging)) {
            yaw -= e.movementX * 0.0025;
            pitch = Math.max(-1.56, Math.min(1.56, pitch - e.movementY * 0.0025));
            camera.rotation.y = yaw;
            camera.rotation.x = pitch;
        }
    });

    addEventListener('wheel', (e) => {
        if (isPlaying && !activeModalMode && e.deltaY) selectSlot((selectedSlotIndex + (e.deltaY > 0 ? 1 : -1) + hotbarSlots.length) % hotbarSlots.length);
    }, { passive: true });
    document.addEventListener('contextmenu', (e) => e.preventDefault());

    const keyMap = { KeyW: 'w', ArrowUp: 'w', KeyA: 'a', ArrowLeft: 'a', KeyS: 's', ArrowDown: 's', KeyD: 'd', ArrowRight: 'd', Space: 'space' };
    addEventListener('keydown', (e) => {
        if (!isPlaying) return;
        if (e.code === 'KeyE' && activeModalMode !== 'save') return activeModalMode ? closeModal(true) : openModal('craft', false);
        if (e.code === 'Escape' && activeModalMode) return closeModal(true);
        if (!activeModalMode) {
            if (keyMap[e.code]) keys[keyMap[e.code]] = true;
            else if (e.code >= 'Digit1' && e.code <= 'Digit7') selectSlot(+e.code.slice(5) - 1);
        }
    });
    addEventListener('keyup', (e) => { if (keyMap[e.code]) keys[keyMap[e.code]] = false; });

    const bindHold = (id, onDown, onUp) => {
        const el = $(id);
        el.addEventListener('touchstart', (e) => { e.preventDefault(); if (isPlaying) onDown(); });
        ['touchend', 'touchcancel'].forEach((ev) => el.addEventListener(ev, (e) => { e.preventDefault(); onUp(); }));
    };
    [['btn-up', 'w'], ['btn-down', 's'], ['btn-left', 'a'], ['btn-right', 'd'], ['btn-jump', 'space']].forEach(([id, k]) => bindHold(id, () => (keys[k] = true), () => (keys[k] = false)));
    bindHold('btn-break', () => (isMiningActive = true), () => { isMiningActive = false; resetMiningState(); });
    $('btn-place').addEventListener('touchstart', (e) => { e.preventDefault(); if (isPlaying) placeOrInteractTargetBlock(); });

    let touchId = null, lx = 0, ly = 0;
    container.addEventListener('touchstart', (e) => {
        if (isPlaying && !activeModalMode && touchId === null && e.changedTouches[0]) {
            touchId = e.changedTouches[0].identifier; lx = e.changedTouches[0].clientX; ly = e.changedTouches[0].clientY;
        }
    }, { passive: false });
    container.addEventListener('touchmove', (e) => {
        if (!isPlaying || touchId === null || activeModalMode) return;
        e.preventDefault();
        for (const t of e.changedTouches) if (t.identifier === touchId) {
            const rdx = t.clientX - lx, rdy = t.clientY - ly; lx = t.clientX; ly = t.clientY;
            yaw -= (isRotated ? rdy : rdx) * 0.005;
            pitch = Math.max(-1.56, Math.min(1.56, pitch - (isRotated ? -rdx : rdy) * 0.005));
            camera.rotation.y = yaw; camera.rotation.x = pitch; break;
        }
    }, { passive: false });
    ['touchend', 'touchcancel'].forEach((ev) => container.addEventListener(ev, (e) => { for (const t of e.changedTouches) if (t.identifier === touchId) touchId = null; }));
}

let prevTime = performance.now(), fpsFrames = 0, fpsLast = performance.now();

function animate() {
    requestAnimationFrame(animate);
    const now = performance.now(), delta = Math.min((now - prevTime) / 1000, 0.1);
    prevTime = now;

    processTaskQueue();
    updateClouds(delta);
    updateHandAnimation(delta);

    const hintEl = $('interact-hint');
    if (isPlaying && !activeModalMode) {
        updateChunksAroundPlayer();
        processDirtGrowQueue(now);
        updatePlayerMovement(delta);

        const hit = getTargetHit();
        highlightMesh.visible = Boolean(hit);
        if (hit) highlightMesh.position.set(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5);

        if (hit?.block === 7 || hit?.block === 12) {
            hintEl.textContent = `${hit.block === 7 ? 'Верстак' : 'Печка'}: ПКМ или «Ставить»`;
            hintEl.classList.remove('hidden');
        } else {
            hintEl.classList.add('hidden');
        }
        updateMining(delta, hit);
    } else {
        hintEl.classList.add('hidden');
        if (miningProgress > 0) resetMiningState();
    }

    $('stat-pos').textContent = `${camera.position.x.toFixed(1)}, ${camera.position.y.toFixed(1)}, ${camera.position.z.toFixed(1)}`;
    renderer.render(scene, camera);

    if (++fpsFrames && now - fpsLast >= 500) {
        $('stat-fps').textContent = Math.round((fpsFrames * 1000) / (now - fpsLast));
        fpsFrames = 0; fpsLast = now;
    }
}

window.onload = () => {
    init();
    animate();
};
