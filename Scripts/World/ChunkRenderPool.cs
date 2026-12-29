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
        private readonly Dictionary<Vector2I, ActiveChunkRender> _activeChunks;
        private readonly Stack<PoolEntry> _solidPool;
        private readonly Stack<PoolEntry> _glassPool;

        public ChunkRenderPool(Rid worldScenarioRid, ImageTexture atlasTexture)
        {
            _scenarioRid = worldScenarioRid;
            _activeChunks = new Dictionary<Vector2I, ActiveChunkRender>();
            _solidPool = new Stack<PoolEntry>();
            _glassPool = new Stack<PoolEntry>();

            // Create shader materials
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

            // Initialize cloud MultiMesh
            _cloudMaterial = new StandardMaterial3D()
            {
                AlbedoColor = new Color(1f, 1f, 1f, 0.82f),
                RenderPriority = 1
            };
            
            _cloudBoxMesh = new BoxMesh()
            {
                Size = Vector3.One,
                Material = _cloudMaterial
            };
            
            _cloudMultiMesh = new MultiMesh()
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                InstanceCount = 36,
                Mesh = _cloudBoxMesh
            };
            
            _cloudInstanceRid = RenderingServer.InstanceCreate2(_cloudMultiMesh.GetRid(), worldScenarioRid);
            RenderingServer.InstanceSetVisible(_cloudInstanceRid, true);
        }

        public void ApplyChunkMesh(Vector2I chunkCoord, ChunkMeshBuffers solidBuffers, ChunkMeshBuffers glassBuffers)
        {
            // Release existing entry for this chunk
            ReleaseChunk(chunkCoord);

            PoolEntry solidEntry = null;
            PoolEntry glassEntry = null;

            if (!solidBuffers.IsEmpty)
            {
                solidEntry = AcquirePoolEntry(false);
                ApplyBuffers(solidEntry, solidBuffers, false);
                _solidPool.Push(solidEntry);
            }

            if (!glassBuffers.IsEmpty)
            {
                glassEntry = AcquirePoolEntry(true);
                ApplyBuffers(glassEntry, glassBuffers, true);
                _glassPool.Push(glassEntry);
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
                {
                    ReleasePoolEntry(entry.SolidEntry);
                }

                if (entry.GlassEntry != null)
                {
                    ReleasePoolEntry(entry.GlassEntry);
                }

                _activeChunks.Remove(chunkCoord);
            }
        }

        public void ReleaseAllChunks()
        {
            foreach (var kvp in _activeChunks)
            {
                if (kvp.Value.SolidEntry != null)
                {
                    ReleasePoolEntry(kvp.Value.SolidEntry);
                }

                if (kvp.Value.GlassEntry != null)
                {
                    ReleasePoolEntry(kvp.Value.GlassEntry);
                }
            }

            _activeChunks.Clear();
        }

        public void UpdateClouds(float delta, Vector3 playerPos)
        {
            // This is a simplified version of the JavaScript implementation
            // In a real implementation, you would need to maintain cloud data and update transforms
            // For now, we'll just demonstrate the structure
            var cloudData = new List<(float bx, float by, float bz, int sx, int sy, int sz)>();
            
            for (int i = 0; i < 36; i++)
            {
                cloudData.Add((
                    (i * 10) % 140 - 70,
                    52 + (i * 5) % 4,
                    (i * 15) % 140 - 70,
                    6 + i % 8,
                    1,
                    4 + i % 6
                ));
            }

            for (int i = 0; i < cloudData.Count; i++)
            {
                var c = cloudData[i];
                var x = playerPos.X + ((c.bx - playerPos.X + 70) % 140 + 140) % 140 - 70;
                var z = playerPos.Z + ((c.bz - playerPos.Z + 70) % 140 + 140) % 140 - 70;
                
                var transform = new Transform3D(
                    new Basis(),
                    new Vector3(x, c.by, z)
                );
                
                transform = transform.Scaled(new Vector3(c.sx, c.sy, c.sz));
                _cloudMultiMesh.SetInstanceTransform(i, transform);
            }
        }

        public void Dispose()
        {
            ReleaseAllChunks();
            
            // Free all pooled Rid entries
            while (_solidPool.Count > 0)
            {
                var entry = _solidPool.Pop();
                RenderingServer.FreeRid(entry.MeshRid);
                RenderingServer.FreeRid(entry.InstanceRid);
            }
            
            while (_glassPool.Count > 0)
            {
                var entry = _glassPool.Pop();
                RenderingServer.FreeRid(entry.MeshRid);
                RenderingServer.FreeRid(entry.InstanceRid);
            }
            
            // Free materials
            RenderingServer.FreeRid(_opaqueMaterial.Shader.GetRid());
            RenderingServer.FreeRid(_glassMaterial.Shader.GetRid());
            
            // Free cloud resources - only free RIDs created via RenderingServer.MeshCreate() or RenderingServer.InstanceCreate2()
            // _cloudMultiMesh is a managed resource, so we don't call FreeRid on it
            RenderingServer.FreeRid(_cloudInstanceRid);
        }

        private PoolEntry AcquirePoolEntry(bool isGlass)
        {
            if (isGlass)
            {
                if (_glassPool.Count > 0)
                {
                    return _glassPool.Pop();
                }
            }
            else
            {
                if (_solidPool.Count > 0)
                {
                    return _solidPool.Pop();
                }
            }

            // Create new entry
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

        private void ReleasePoolEntry(PoolEntry entry)
        {
            RenderingServer.InstanceSetVisible(entry.InstanceRid, false);
            RenderingServer.MeshClear(entry.MeshRid);
            
            // Return to pool
            _glassPool.Push(entry);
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