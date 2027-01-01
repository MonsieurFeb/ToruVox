using Godot;
using System;
using System.Collections.Generic;
using ToruVox.Core.Math;

namespace ToruVox.Client.Render
{
    // Object pool of RenderingServer mesh/instance RIDs with custom atlas and fog shader
    public sealed class ChunkRenderPool : IDisposable
    {
        private readonly Rid _scenarioRid;
        private readonly ShaderMaterial _opaqueMaterial;
        private readonly ShaderMaterial _waterMaterial;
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

            // Создаем материал для непрозрачных блоков (uFogNear=44, uFogFar=64 под HorizontalRadius=5)
            Shader opaqueShader = new Shader();
            opaqueShader.Code = @"
    shader_type spatial;
    render_mode unshaded, cull_back;
    uniform sampler2D uAtlas : filter_nearest, repeat_disable;
    uniform vec2 uAtlasGrid = vec2(10.0, 10.0);
    uniform vec3 uFogColor = vec3(0.58, 0.78, 0.92);
    uniform float uFogNear = 44.0;
    uniform float uFogFar = 64.0;
    uniform float sky_light_multiplier : hint_range(0.0, 1.0) = 1.0;
    varying vec2 vLocalUV;
    varying float vTexId;
    varying float vFogDepth;
    void vertex() {
        vTexId = COLOR.r * 255.0;
        vLocalUV = UV;
        vec3 viewPos = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
        vFogDepth = length(viewPos);
    }
    void fragment() {
        vec2 t = fract(vLocalUV);
        if (vLocalUV.x > 0.0 && t.x < 0.001) t.x = 0.999;
        if (vLocalUV.y > 0.0 && t.y < 0.001) t.y = 0.999;
        float id = floor(vTexId + 0.5);
        vec2 uv = (vec2(mod(id, uAtlasGrid.x), floor(id / uAtlasGrid.x)) + clamp(t, 0.035, 0.965)) / uAtlasGrid;
        vec4 texel = texture(uAtlas, uv);
        if (texel.a < 0.5) discard;

        float sky = COLOR.g * sky_light_multiplier;
        float block = COLOR.b;
        float light_level = max(sky, block);
        light_level = max(light_level, 0.04);
        vec3 final_color = texel.rgb * (vec3(1.0, 0.92, 0.78) * block * 0.25 + 0.75) * light_level;
        final_color *= COLOR.a;

        float fogFactor = smoothstep(uFogNear, uFogFar, vFogDepth);
        fogFactor = fogFactor * fogFactor * (3.0 - 2.0 * fogFactor);
        ALBEDO = mix(final_color, uFogColor, fogFactor);
    }
    ";
            _opaqueMaterial = new ShaderMaterial();
            _opaqueMaterial.Shader = opaqueShader;
            _opaqueMaterial.SetShaderParameter("uAtlas", atlasTexture);
            _opaqueMaterial.SetShaderParameter("uAtlasGrid", new Vector2(TextureAtlasGenerator.Columns, TextureAtlasGenerator.Rows));

            // Создаем материал для воды
            Shader waterShader = new Shader();
            waterShader.Code = @"
    shader_type spatial;
    render_mode blend_mix, depth_draw_always, cull_back;
    uniform sampler2D uAtlas : filter_nearest, repeat_disable;
    uniform vec2 uAtlasGrid = vec2(10.0, 10.0);
    uniform vec3 uFogColor = vec3(0.58, 0.78, 0.92);
    uniform float uFogNear = 44.0;
    uniform float uFogFar = 64.0;
    uniform float sky_light_multiplier : hint_range(0.0, 1.0) = 1.0;
    varying vec2 vLocalUV;
    varying float vTexId;
    varying float vFogDepth;
    void vertex() {
        vTexId = COLOR.r * 255.0;
        vLocalUV = UV;
        vec3 viewPos = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
        vFogDepth = length(viewPos);
    }
    void fragment() {
        vec2 t = fract(vLocalUV);
        if (vLocalUV.x > 0.0 && t.x < 0.001) t.x = 0.999;
        if (vLocalUV.y > 0.0 && t.y < 0.001) t.y = 0.999;
        float id = floor(vTexId + 0.5);
        vec2 uv = (vec2(mod(id, uAtlasGrid.x), floor(id / uAtlasGrid.x)) + clamp(t, 0.035, 0.965)) / uAtlasGrid;
        vec4 texel = texture(uAtlas, uv);

        float sky = COLOR.g * sky_light_multiplier;
        float block = COLOR.b;
        float light_level = max(sky, block);
        light_level = max(light_level, 0.04);
        vec3 final_color = texel.rgb * (vec3(1.0, 0.92, 0.78) * block * 0.25 + 0.75) * light_level;
        final_color *= COLOR.a;

        float fogFactor = smoothstep(uFogNear, uFogFar, vFogDepth);
        fogFactor = fogFactor * fogFactor * (3.0 - 2.0 * fogFactor);
        ALBEDO = mix(final_color, uFogColor, fogFactor);
        ALPHA = clamp(texel.a * 0.78, 0.2, 0.9);
    }
    ";
            _waterMaterial = new ShaderMaterial();
            _waterMaterial.Shader = waterShader;
            _waterMaterial.SetShaderParameter("uAtlas", atlasTexture);
            _waterMaterial.SetShaderParameter("uAtlasGrid", new Vector2(TextureAtlasGenerator.Columns, TextureAtlasGenerator.Rows));
        }

        public void ApplyChunkMesh(ChunkCoord3D coord, ChunkMeshBuffers buffers, CameraRelativeRoot cameraRoot)
        {
            ApplyChunkMesh(coord, buffers, null, cameraRoot);
        }

        public void ApplyChunkMesh(ChunkCoord3D coord, ChunkMeshBuffers opaqueBuffers, ChunkMeshBuffers? nonFullBuffers, CameraRelativeRoot cameraRoot)
        {
            ApplyChunkMesh(coord, opaqueBuffers, nonFullBuffers, null, cameraRoot);
        }

        public void ApplyChunkMesh(ChunkCoord3D coord, ChunkMeshBuffers opaqueBuffers, ChunkMeshBuffers? nonFullBuffers, ChunkMeshBuffers? waterBuffers, CameraRelativeRoot cameraRoot)
        {
            ReleaseChunk(coord);

            if (opaqueBuffers != null && !opaqueBuffers.IsEmpty)
            {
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

                RenderingServer.MeshClear(meshRid);
                RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, opaqueBuffers.ToGodotMeshArrays());
                RenderingServer.MeshSurfaceSetMaterial(meshRid, 0, _opaqueMaterial.GetRid());

                int surfaceIdx = 1;
                if (nonFullBuffers != null && !nonFullBuffers.IsEmpty)
                {
                    RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, nonFullBuffers.ToGodotMeshArrays());
                    RenderingServer.MeshSurfaceSetMaterial(meshRid, surfaceIdx, _opaqueMaterial.GetRid());
                    surfaceIdx++;
                }

                if (waterBuffers != null && !waterBuffers.IsEmpty)
                {
                    RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, waterBuffers.ToGodotMeshArrays());
                    RenderingServer.MeshSurfaceSetMaterial(meshRid, surfaceIdx, _waterMaterial.GetRid());
                }

                RenderingServer.MeshSetCustomAabb(meshRid, new Aabb(Vector3.Zero, new Vector3(16f, 16f, 16f)));

                Vector3 position = cameraRoot.ChunkOriginToRenderPos(coord);
                RenderingServer.InstanceSetTransform(instanceRid, new Transform3D(Basis.Identity, position));
                RenderingServer.InstanceSetVisible(instanceRid, true);

                _activeChunks[coord] = entry;
            }
            else if (nonFullBuffers != null && !nonFullBuffers.IsEmpty)
            {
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

                RenderingServer.MeshClear(meshRid);
                RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, nonFullBuffers.ToGodotMeshArrays());
                RenderingServer.MeshSurfaceSetMaterial(meshRid, 0, _opaqueMaterial.GetRid());
                RenderingServer.MeshSetCustomAabb(meshRid, new Aabb(Vector3.Zero, new Vector3(16f, 16f, 16f)));

                Vector3 position = cameraRoot.ChunkOriginToRenderPos(coord);
                RenderingServer.InstanceSetTransform(instanceRid, new Transform3D(Basis.Identity, position));
                RenderingServer.InstanceSetVisible(instanceRid, true);

                _activeChunks[coord] = entry;
            }
            else if (waterBuffers != null && !waterBuffers.IsEmpty)
            {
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

                RenderingServer.MeshClear(meshRid);
                RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, waterBuffers.ToGodotMeshArrays());
                RenderingServer.MeshSurfaceSetMaterial(meshRid, 0, _waterMaterial.GetRid());
                RenderingServer.MeshSetCustomAabb(meshRid, new Aabb(Vector3.Zero, new Vector3(16f, 16f, 16f)));

                Vector3 position = cameraRoot.ChunkOriginToRenderPos(coord);
                RenderingServer.InstanceSetTransform(instanceRid, new Transform3D(Basis.Identity, position));
                RenderingServer.InstanceSetVisible(instanceRid, true);

                _activeChunks[coord] = entry;
            }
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

        public void SetSkyLightMultiplier(float multiplier)
        {
            RenderingServer.MaterialSetParam(_opaqueMaterial.GetRid(), "sky_light_multiplier", multiplier);
            RenderingServer.MaterialSetParam(_waterMaterial.GetRid(), "sky_light_multiplier", multiplier);
        }

        public void SetFogColor(Color fogColor)
        {
            RenderingServer.MaterialSetParam(_opaqueMaterial.GetRid(), "uFogColor", new Vector3(fogColor.R, fogColor.G, fogColor.B));
            RenderingServer.MaterialSetParam(_waterMaterial.GetRid(), "uFogColor", new Vector3(fogColor.R, fogColor.G, fogColor.B));
        }

        public void SetFogRange(float nearBlocks, float farBlocks)
        {
            RenderingServer.MaterialSetParam(_opaqueMaterial.GetRid(), "uFogNear", nearBlocks);
            RenderingServer.MaterialSetParam(_opaqueMaterial.GetRid(), "uFogFar", farBlocks);
            RenderingServer.MaterialSetParam(_waterMaterial.GetRid(), "uFogNear", nearBlocks);
            RenderingServer.MaterialSetParam(_waterMaterial.GetRid(), "uFogFar", farBlocks);
        }

        public void Dispose()
        {
            ReleaseAllChunks();

            foreach (PoolEntry entry in _pool)
            {
                if (entry.MeshRid.IsValid)
                    RenderingServer.FreeRid(entry.MeshRid);
                if (entry.InstanceRid.IsValid)
                    RenderingServer.FreeRid(entry.InstanceRid);
            }
            _pool.Clear();
        }
    }
}
