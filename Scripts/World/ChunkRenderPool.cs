using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public sealed class ChunkRenderPool : IDisposable
    {
        private readonly Rid _scenarioRid;
        private readonly ShaderMaterial _opaqueMaterial;
        private readonly ShaderMaterial _glassMaterial;
        private MultiMesh _cloudMultiMesh;
        private BoxMesh _cloudBoxMesh;
        private StandardMaterial3D _cloudMaterial;
        private Rid _cloudInstanceRid;
        private float _cloudDrift;
        private readonly (float bx, float by, float bz, int sx, float sy, int sz)[] _cloudData;
        private readonly Dictionary<Vector2I, ActiveChunkRender> _activeChunks;
        private readonly Stack<PoolEntry> _solidPool;
        private readonly Stack<PoolEntry> _glassPool;

        public ChunkRenderPool(Rid worldScenarioRid, ImageTexture atlasTexture)
        {
            _scenarioRid = worldScenarioRid;
            _activeChunks = new Dictionary<Vector2I, ActiveChunkRender>();
            _solidPool = new Stack<PoolEntry>();
            _glassPool = new Stack<PoolEntry>();

            var opaqueShader = new Shader();
            opaqueShader.Code = @"
                shader_type spatial;
                render_mode unshaded, cull_back;

                uniform sampler2D uAtlas : filter_nearest, repeat_disable;
                uniform vec3 uFogColor = vec3(0.529, 0.808, 0.922);
                uniform float uFogNear = 28.0;
                uniform float uFogFar = 64.0;

                varying vec2 vLocalUV;
                varying float vTexId;
                varying float vShade;
                varying float vFogDepth;

                void vertex()
                {
                    vTexId = COLOR.r * 63.0;
                    vShade = COLOR.g;
                    vLocalUV = UV;
                    vFogDepth = -(MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z;
                }

                void fragment()
                {
                    vec2 t = fract(vLocalUV);
                    if (vLocalUV.x > 0.0 && t.x < 0.001) t.x = 0.999;
                    if (vLocalUV.y > 0.0 && t.y < 0.001) t.y = 0.999;
                    float id = floor(vTexId + 0.5);
                    vec2 uv = (vec2(mod(id, 7.0), floor(id / 7.0)) + clamp(t, 0.035, 0.965)) / vec2(7.0, 6.0);
                    vec4 texel = texture(uAtlas, uv);

                    if (texel.a < 0.5)
                        discard;

                    vec3 color = texel.rgb * vShade;
                    float fogFactor = smoothstep(uFogNear, uFogFar, vFogDepth);
                    ALBEDO = mix(color, uFogColor, fogFactor);
                }
            ";

            _opaqueMaterial = new ShaderMaterial();
            _opaqueMaterial.Shader = opaqueShader;
            _opaqueMaterial.SetShaderParameter("uAtlas", atlasTexture);

            var glassShader = new Shader();
            glassShader.Code = @"
                shader_type spatial;
                render_mode unshaded, cull_back;

                uniform sampler2D uAtlas : filter_nearest, repeat_disable;
                uniform vec3 uFogColor = vec3(0.529, 0.808, 0.922);
                uniform float uFogNear = 28.0;
                uniform float uFogFar = 64.0;

                varying vec2 vLocalUV;
                varying float vTexId;
                varying float vShade;
                varying float vFogDepth;

                void vertex()
                {
                    vTexId = COLOR.r * 63.0;
                    vShade = COLOR.g;
                    vLocalUV = UV;
                    vFogDepth = -(MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z;
                }

                void fragment()
                {
                    vec2 t = fract(vLocalUV);
                    if (vLocalUV.x > 0.0 && t.x < 0.001) t.x = 0.999;
                    if (vLocalUV.y > 0.0 && t.y < 0.001) t.y = 0.999;
                    float id = floor(vTexId + 0.5);
                    vec2 uv = (vec2(mod(id, 7.0), floor(id / 7.0)) + clamp(t, 0.035, 0.965)) / vec2(7.0, 6.0);
                    vec4 texel = texture(uAtlas, uv);

                    if (texel.a < 0.05)
                        discard;

                    vec3 color = texel.rgb * vShade;
                    float fogFactor = smoothstep(uFogNear, uFogFar, vFogDepth);
                    ALBEDO = mix(color, uFogColor, fogFactor);
                    ALPHA = texel.a;
                }
            ";

            _glassMaterial = new ShaderMaterial();
            _glassMaterial.Shader = glassShader;
            _glassMaterial.SetShaderParameter("uAtlas", atlasTexture);

            _cloudMaterial = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(1f, 1f, 1f, 0.82f)
            };

            _cloudBoxMesh = new BoxMesh
            {
                Size = Vector3.One,
                Material = _cloudMaterial
            };

            _cloudMultiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                InstanceCount = 36,
                Mesh = _cloudBoxMesh
            };

            _cloudData = new (float, float, float, int, float, int)[36];
            var rng = new Random(42);
            for (int i = 0; i < 36; i++)
            {
                _cloudData[i] = (
                    (float)(rng.NextDouble() - 0.5) * 140f,
                    52f + (float)rng.NextDouble() * 4f,
                    (float)(rng.NextDouble() - 0.5) * 140f,
                    6 + rng.Next(8),
                    1.4f,
                    4 + rng.Next(6)
                );
            }

            _cloudInstanceRid = RenderingServer.InstanceCreate2(_cloudMultiMesh.GetRid(), worldScenarioRid);
            RenderingServer.InstanceSetVisible(_cloudInstanceRid, true);
        }

        public void ApplyChunkMesh(Vector2I chunkCoord, ChunkMeshBuffers solidBuffers, ChunkMeshBuffers glassBuffers)
        {
            ReleaseChunk(chunkCoord);

            PoolEntry solidEntry = null;
            PoolEntry glassEntry = null;
            var worldPos = new Vector3(chunkCoord.X * ItemRegistry.ChunkSize, 0f, chunkCoord.Y * ItemRegistry.ChunkSize);
            var chunkTransform = new Transform3D(Basis.Identity, worldPos);
            var chunkAabb = new Aabb(Vector3.Zero, new Vector3(ItemRegistry.ChunkSize, ItemRegistry.ChunkHeight, ItemRegistry.ChunkSize));

            if (solidBuffers != null && !solidBuffers.IsEmpty)
            {
                solidEntry = AcquirePoolEntry(false);
                ApplyBuffers(solidEntry, solidBuffers, false);
                RenderingServer.MeshSetCustomAabb(solidEntry.MeshRid, chunkAabb);
                RenderingServer.InstanceSetTransform(solidEntry.InstanceRid, chunkTransform);
                RenderingServer.InstanceSetVisible(solidEntry.InstanceRid, true);
            }

            if (glassBuffers != null && !glassBuffers.IsEmpty)
            {
                glassEntry = AcquirePoolEntry(true);
                ApplyBuffers(glassEntry, glassBuffers, true);
                RenderingServer.MeshSetCustomAabb(glassEntry.MeshRid, chunkAabb);
                RenderingServer.InstanceSetTransform(glassEntry.InstanceRid, chunkTransform);
                RenderingServer.InstanceSetVisible(glassEntry.InstanceRid, true);
            }

            if (solidEntry != null || glassEntry != null)
            {
                _activeChunks[chunkCoord] = new ActiveChunkRender
                {
                    SolidEntry = solidEntry,
                    GlassEntry = glassEntry
                };
            }
        }

        public void ReleaseChunk(Vector2I chunkCoord)
        {
            if (_activeChunks.TryGetValue(chunkCoord, out var entry))
            {
                if (entry.SolidEntry != null)
                    ReleasePoolEntry(entry.SolidEntry, false);

                if (entry.GlassEntry != null)
                    ReleasePoolEntry(entry.GlassEntry, true);

                _activeChunks.Remove(chunkCoord);
            }
        }

        public void ReleaseAllChunks()
        {
            foreach (var kvp in _activeChunks)
            {
                if (kvp.Value.SolidEntry != null)
                    ReleasePoolEntry(kvp.Value.SolidEntry, false);

                if (kvp.Value.GlassEntry != null)
                    ReleasePoolEntry(kvp.Value.GlassEntry, true);
            }

            _activeChunks.Clear();
        }

        public void UpdateClouds(float delta, Vector3 playerPos)
        {
            _cloudDrift = (_cloudDrift + delta * 1.2f) % 140f;
            for (int i = 0; i < _cloudData.Length; i++)
            {
                var c = _cloudData[i];
                float wx = playerPos.X + (((c.bx + _cloudDrift - playerPos.X + 70f) % 140f) + 140f) % 140f - 70f;
                float wz = playerPos.Z + (((c.bz - playerPos.Z + 70f) % 140f) + 140f) % 140f - 70f;
                var xform = new Transform3D(Basis.Identity.Scaled(new Vector3(c.sx, c.sy, c.sz)), new Vector3(wx, c.by, wz));
                _cloudMultiMesh.SetInstanceTransform(i, xform);
            }
        }

        public void Dispose()
        {
            ReleaseAllChunks();

            while (_solidPool.Count > 0)
            {
                var entry = _solidPool.Pop();
                if (entry.MeshRid.IsValid) RenderingServer.FreeRid(entry.MeshRid);
                if (entry.InstanceRid.IsValid) RenderingServer.FreeRid(entry.InstanceRid);
            }

            while (_glassPool.Count > 0)
            {
                var entry = _glassPool.Pop();
                if (entry.MeshRid.IsValid) RenderingServer.FreeRid(entry.MeshRid);
                if (entry.InstanceRid.IsValid) RenderingServer.FreeRid(entry.InstanceRid);
            }

            if (_cloudInstanceRid.IsValid)
                RenderingServer.FreeRid(_cloudInstanceRid);
        }

        private PoolEntry AcquirePoolEntry(bool isGlass)
        {
            var pool = isGlass ? _glassPool : _solidPool;
            if (pool.Count > 0)
                return pool.Pop();

            var meshRid = RenderingServer.MeshCreate();
            var instanceRid = RenderingServer.InstanceCreate2(meshRid, _scenarioRid);

            return new PoolEntry
            {
                MeshRid = meshRid,
                InstanceRid = instanceRid
            };
        }

        private void ApplyBuffers(PoolEntry entry, ChunkMeshBuffers buffers, bool isGlass)
        {
            RenderingServer.MeshClear(entry.MeshRid);
            RenderingServer.MeshAddSurfaceFromArrays(entry.MeshRid, RenderingServer.PrimitiveType.Triangles, buffers.ToGodotMeshArrays());

            var material = isGlass ? _glassMaterial : _opaqueMaterial;
            RenderingServer.MeshSurfaceSetMaterial(entry.MeshRid, 0, material.GetRid());
        }

        private void ReleasePoolEntry(PoolEntry entry, bool isGlass)
        {
            RenderingServer.InstanceSetVisible(entry.InstanceRid, false);
            RenderingServer.MeshClear(entry.MeshRid);

            if (isGlass)
                _glassPool.Push(entry);
            else
                _solidPool.Push(entry);
        }

        private sealed class PoolEntry
        {
            public Rid MeshRid;
            public Rid InstanceRid;
        }

        private sealed class ActiveChunkRender
        {
            public PoolEntry SolidEntry;
            public PoolEntry GlassEntry;
        }
    }
}
