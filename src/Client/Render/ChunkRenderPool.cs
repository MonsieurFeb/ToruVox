using Godot;
using System;
using System.Collections.Generic;
using ToruVox.Core.World;
using ToruVox.Core.Registries;
using ToruVox.Core.Math;

namespace ToruVox.Client.Render
{
    // Object pool of RenderingServer mesh/instance RIDs with custom atlas and fog shader
    public sealed class ChunkRenderPool : IDisposable
    {
        private readonly Rid _scenarioRid;
        private readonly ShaderMaterial _opaqueMaterial;
        private readonly Dictionary<ChunkCoord3D, PoolEntry> _activeChunks = new();
        private readonly Stack<PoolEntry> _pool = new();

        private sealed class PoolEntry
        {
            public Rid MeshRid;
            public Rid InstanceRid;
        }

        public ChunkRenderPool(Rid worldScenarioRid, ImageTexture atlasTexture)
        {
            _scenarioRid = worldScenarioRid;

            // Создаем шейдерный материал с указанным GLSL кодом
            Shader shader = new Shader();
            shader.Code = @"
shader_type spatial;
render_mode unshaded, cull_back;
uniform sampler2D uAtlas : filter_nearest, repeat_disable;
uniform vec3 uFogColor = vec3(0.529, 0.808, 0.922);
uniform float uFogNear = 28.0;
uniform float uFogFar = 54.0;
varying vec2 vLocalUV;
varying float vTexId;
varying float vShade;
varying float vFogDepth;
void vertex() {
    vTexId = COLOR.r * 63.0;
    vShade = COLOR.g;
    vLocalUV = UV;
    vFogDepth = -(MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z;
}
void fragment() {
    vec2 t = fract(vLocalUV);
    if (vLocalUV.x > 0.0 && t.x < 0.001) t.x = 0.999;
    if (vLocalUV.y > 0.0 && t.y < 0.001) t.y = 0.999;
    float id = floor(vTexId + 0.5);
    vec2 uv = (vec2(mod(id, 7.0), floor(id / 7.0)) + clamp(t, 0.035, 0.965)) / vec2(7.0, 6.0);
    vec4 texel = texture(uAtlas, uv);
    if (texel.a < 0.5) discard;
    ALBEDO = mix(texel.rgb * vShade, uFogColor, smoothstep(uFogNear, uFogFar, vFogDepth));
}
";
            _opaqueMaterial = new ShaderMaterial();
            _opaqueMaterial.Shader = shader;
            _opaqueMaterial.SetShaderParameter("uAtlas", atlasTexture);
        }

        public void ApplyChunkMesh(ChunkCoord3D coord, ChunkMeshBuffers buffers, CameraRelativeRoot cameraRoot)
        {
            ReleaseChunk(coord);

            if (buffers == null || buffers.IsEmpty)
                return;

            // Получаем или создаем PoolEntry
            PoolEntry entry = _pool.Count > 0 ? _pool.Pop() : new PoolEntry();

            Rid meshRid = entry.MeshRid;
            if (!meshRid.IsValid)
            {
                meshRid = RenderingServer.MeshCreate();
                entry.MeshRid = meshRid;
            }

            Rid instanceRid = entry.InstanceRid;
            if (!instanceRid.IsValid)
            {
                instanceRid = RenderingServer.InstanceCreate2(meshRid, _scenarioRid);
                entry.InstanceRid = instanceRid;
            }

            // Очищаем и заполняем меш
            RenderingServer.MeshClear(meshRid);
            RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, buffers.ToGodotMeshArrays());
            RenderingServer.MeshSurfaceSetMaterial(meshRid, 0, _opaqueMaterial.GetRid());
            RenderingServer.MeshSetCustomAabb(meshRid, new Aabb(Vector3.Zero, new Vector3(16f, 16f, 16f)));

            // Устанавливаем позицию инстанса и делаем его видимым
            Vector3 position = cameraRoot.ChunkOriginToRenderPos(coord);
            RenderingServer.InstanceSetTransform(instanceRid, new Transform3D(Basis.Identity, position));
            RenderingServer.InstanceSetVisible(instanceRid, true);

            // Сохраняем в активные чанки
            _activeChunks[coord] = entry;
        }

        public void UpdateAllChunkTransforms(CameraRelativeRoot cameraRoot)
        {
            foreach (var kvp in _activeChunks)
            {
                Rid instanceRid = kvp.Value.InstanceRid;
                Vector3 position = cameraRoot.ChunkOriginToRenderPos(kvp.Key);
                RenderingServer.InstanceSetTransform(instanceRid, new Transform3D(Basis.Identity, position));
            }
        }

        public void ReleaseChunk(ChunkCoord3D coord)
        {
            if (_activeChunks.TryGetValue(coord, out PoolEntry? entry))
            {
                _activeChunks.Remove(coord);
                _pool.Push(entry);
                
                // Делаем инстанс невидимым
                RenderingServer.InstanceSetVisible(entry.InstanceRid, false);
            }
        }

        public void ReleaseAllChunks()
        {
            foreach (var kvp in _activeChunks)
            {
                _pool.Push(kvp.Value);
                RenderingServer.InstanceSetVisible(kvp.Value.InstanceRid, false);
            }
            _activeChunks.Clear();
        }

        public void Dispose()
        {
            ReleaseAllChunks();
            
            // Освобождаем ресурсы
            foreach (PoolEntry entry in _pool)
            {
                if (entry.MeshRid.IsValid)
                {
                    RenderingServer.FreeRid(entry.MeshRid);
                }
                if (entry.InstanceRid.IsValid)
                {
                    RenderingServer.FreeRid(entry.InstanceRid);
                }
            }
            _pool.Clear();
        }
    }
}