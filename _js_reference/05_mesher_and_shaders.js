// =====================================================================
// 05_mesher_and_shaders.js — Greedy Meshing, пул мешей и GLSL-шейдеры
// =====================================================================

let solidPool = null;
let glassPool = null;

const sharedMask = new Int32Array(CHUNK_SIZE * CHUNK_HEIGHT);

function buildChunkMeshPass(voxels, nb, glassOnly) {
    let cap = glassOnly ? 128 : 4096;
    let packed = new Uint32Array(cap * 4);
    let indices = new Uint32Array(cap * 6);
    let qCount = 0;

    const getV = (x, y, z) => {
        if (y < 0 || y >= CHUNK_HEIGHT) return 0;
        if (x >= 0 && x < CHUNK_SIZE && z >= 0 && z < CHUNK_SIZE) return voxels[vIdx(x, y, z)];
        if (x < 0 && nb.nx) return nb.nx[vIdx(x + CHUNK_SIZE, y, z)];
        if (x >= CHUNK_SIZE && nb.px) return nb.px[vIdx(x - CHUNK_SIZE, y, z)];
        if (z < 0 && nb.nz) return nb.nz[vIdx(x, y, z + CHUNK_SIZE)];
        if (z >= CHUNK_SIZE && nb.pz) return nb.pz[vIdx(x, y, z - CHUNK_SIZE)];
        return 0;
    };

    const dims = [CHUNK_SIZE, CHUNK_HEIGHT, CHUNK_SIZE];
    for (let d = 0; d < 3; d++) {
        const u = (d + 1) % 3, v = (d + 2) % 3;
        const x = [0, 0, 0], q = [0, 0, 0];
        q[d] = 1;
        const dimU = dims[u], dimV = dims[v];

        for (x[d] = -1; x[d] < dims[d]; ) {
            let n = 0;
            for (x[v] = 0; x[v] < dimV; x[v]++) {
                for (x[u] = 0; x[u] < dimU; x[u]++) {
                    const a = getV(x[0], x[1], x[2]);
                    const b = getV(x[0] + q[0], x[1] + q[1], x[2] + q[2]);
                    const ba = baseBlockId(a), bb = baseBlockId(b);

                    const showA = glassOnly
                        ? (ba === 18 && (bb === 0 || bb === 5))
                        : (ba !== 0 && ba !== 18 && (bb === 0 || (!isTransparentBlock(a) && isTransparentBlock(b))));
                    const showB = glassOnly
                        ? (bb === 18 && (ba === 0 || ba === 5))
                        : (bb !== 0 && bb !== 18 && (ba === 0 || (!isTransparentBlock(b) && isTransparentBlock(a))));

                    sharedMask[n++] = showA
                        ? ((getFaceTexture(a, d * 2) + 1) | ((d * 2) << 8))
                        : (showB ? -((getFaceTexture(b, d * 2 + 1) + 1) | ((d * 2 + 1) << 8)) : 0);
                }
            }
            x[d]++;
            n = 0;

            for (let j = 0; j < dimV; j++) {
                for (let i = 0; i < dimU; ) {
                    const c = sharedMask[n];
                    if (c) {
                        let w = 1, h = 1, done = false;
                        while (i + w < dimU && w < 7 && sharedMask[n + w] === c) w++;
                        while (j + h < dimV && h < 7) {
                            for (let k = 0; k < w; k++) {
                                if (sharedMask[n + k + h * dimU] !== c) { done = true; break; }
                            }
                            if (done) break;
                            h++;
                        }
                        for (let l = 0; l < h; l++) {
                            for (let k = 0; k < w; k++) sharedMask[n + k + l * dimU] = 0;
                        }
                        if (qCount >= cap) {
                            cap *= 2;
                            const np = new Uint32Array(cap * 4); np.set(packed); packed = np;
                            const ni = new Uint32Array(cap * 6); ni.set(indices); indices = ni;
                        }

                        const back = c < 0, absC = Math.abs(c);
                        const texId = (absC & 0xFF) - 1, fIdx = (absC >> 8) & 0x07;
                        x[u] = i; x[v] = j;
                        const du = [0, 0, 0], dv = [0, 0, 0];
                        du[u] = w; dv[v] = h;

                        const v0 = [x[0], x[1], x[2]];
                        const v1 = [x[0] + du[0], x[1] + du[1], x[2] + du[2]];
                        const v2 = [v1[0] + dv[0], v1[1] + dv[1], v1[2] + dv[2]];
                        const v3 = [x[0] + dv[0], x[1] + dv[1], x[2] + dv[2]];

                        const [uv0, uv1, uv2, uv3] = d === 0
                            ? [[0, w], [0, 0], [h, 0], [h, w]]
                            : (d === 1 ? [[0, 0], [w, 0], [w, h], [0, h]] : [[0, h], [w, h], [w, 0], [0, 0]]);

                        const pack = (p, uv) => ((p[0] & 31) | ((p[1] & 63) << 5) | ((p[2] & 31) << 11) |
                            (((fIdx & 7) | ((texId & 63) << 3) | ((uv[0] & 7) << 9) | ((uv[1] & 7) << 12)) << 16)) >>> 0;

                        const bV = qCount * 4, bI = qCount * 6;
                        packed[bV] = pack(v0, uv0); packed[bV + 1] = pack(v1, uv1);
                        packed[bV + 2] = pack(v2, uv2); packed[bV + 3] = pack(v3, uv3);

                        indices[bI] = bV; indices[bI + 1] = bV + (back ? 2 : 1); indices[bI + 2] = bV + (back ? 1 : 2);
                        indices[bI + 3] = bV; indices[bI + 4] = bV + (back ? 3 : 2); indices[bI + 5] = bV + (back ? 2 : 3);

                        qCount++; i += w; n += w;
                    } else {
                        i++; n++;
                    }
                }
            }
        }
    }
    return { packed: packed.subarray(0, qCount * 4), indices: indices.subarray(0, qCount * 6), qCount };
}

class ChunkMeshPool {
    constructor(mat, renderOrder = 0) {
        this.pool = [];
        this.mat = mat;
        this.renderOrder = renderOrder;
    }
    acquire() {
        return this.pool.pop() || Object.assign(new THREE.Mesh(new THREE.BufferGeometry(), this.mat), {
            frustumCulled: true,
            renderOrder: this.renderOrder
        });
    }
    release(m) {
        scene.remove(m);
        m.geometry.deleteAttribute('aPacked');
        m.geometry.setIndex(null);
        this.pool.push(m);
    }
}

const releaseChunkEntry = (e) => {
    if (e?.solid) solidPool.release(e.solid);
    if (e?.glass) glassPool.release(e.glass);
};

function spawnChunkPassMesh(pool, md, cx, cz) {
    if (!md.qCount) return null;
    const mesh = pool.acquire();
    const geo = mesh.geometry;
    geo.setAttribute('aPacked', new THREE.BufferAttribute(new Uint16Array(md.packed.slice().buffer), 2, false));
    geo.setIndex(new THREE.BufferAttribute(md.indices.slice(), 1));
    geo.boundingSphere = new THREE.Sphere(new THREE.Vector3(8, CHUNK_HEIGHT * 0.5, 8), Math.hypot(16, CHUNK_HEIGHT, 16) * 0.5);
    mesh.position.set(cx * CHUNK_SIZE, 0, cz * CHUNK_SIZE);
    scene.add(mesh);
    return mesh;
}

const createAtlasShaderMaterial = (tex, isGlassPass = false) => new THREE.ShaderMaterial({
    transparent: isGlassPass,
    depthWrite: !isGlassPass,
    uniforms: {
        uAtlas: { value: tex },
        uFogColor: { value: new THREE.Color(0x87CEEB) },
        uFogNear: { value: 28 },
        uFogFar: { value: 64 }
    },
    vertexShader: `
        attribute vec2 aPacked;
        varying vec2 vLocalUV;
        varying float vTexId, vShade, vFogDepth;
        void main() {
            float w0 = aPacked.x, w1 = aPacked.y, f = mod(w1, 8.0);
            vTexId = mod(floor(w1 / 8.0), 64.0);
            vLocalUV = vec2(mod(floor(w1 / 512.0), 8.0), mod(floor(w1 / 4096.0), 8.0));
            vShade = abs(f - 2.0) < .5 ? 1.0 : (abs(f - 3.0) < .5 ? .52 : (abs(f - 4.0) < .5 ? .90 : (abs(f - 5.0) < .5 ? .76 : .84)));
            vec4 mv = modelViewMatrix * vec4(mod(w0, 32.0), mod(floor(w0 / 32.0), 64.0), floor(w0 / 2048.0), 1.0);
            vFogDepth = -mv.z;
            gl_Position = projectionMatrix * mv;
        }`,
    fragmentShader: `
        uniform sampler2D uAtlas;
        uniform vec3 uFogColor;
        uniform float uFogNear, uFogFar;
        varying vec2 vLocalUV;
        varying float vTexId, vShade, vFogDepth;
        void main() {
            vec2 t = fract(vLocalUV);
            if (vLocalUV.x > 0.0 && t.x < .001) t.x = .999;
            if (vLocalUV.y > 0.0 && t.y < .001) t.y = .999;
            float id = floor(vTexId + .5);
            vec2 uv = (vec2(mod(id, 7.0), floor(id / 7.0)) + clamp(t, .035, .965)) / vec2(7.0, 6.0);
            vec4 texel = texture2D(uAtlas, uv);
            if (texel.a < ${isGlassPass ? '.05' : '.5'}) discard;
            gl_FragColor = vec4(mix(texel.rgb * vShade, uFogColor, smoothstep(uFogNear, uFogFar, vFogDepth)), ${isGlassPass ? 'texel.a' : '1.0'});
        }`
});
