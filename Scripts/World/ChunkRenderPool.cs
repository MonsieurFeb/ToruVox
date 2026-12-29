using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox;

/// <summary>Manages RenderingServer RID mesh/instance pools for solid/glass chunks and moving cloud MultiMesh.</summary>
public sealed class ChunkRenderPool : IDisposable
{
    private const float CloudRange = 140f;
    private const float CloudHalfRange = 70f;
    private const int CloudCount = 36;

    private readonly Rid _scenarioRid;
    private readonly ShaderMaterial _opaqueMaterial;
    private readonly ShaderMaterial _glassMaterial;
    private readonly MultiMesh _cloudMultiMesh;
    private readonly Rid _cloudInstanceRid;
    private readonly (float bx, float by, float bz, int sx, float sy, int sz)[] _cloudData = new (float, float, float, int, float, int)[CloudCount];
    private readonly Dictionary<Vector2I, ActiveChunkRender> _activeChunks = new();
    private readonly Stack<PoolEntry> _solidPool = new();
    private readonly Stack<PoolEntry> _glassPool = new();
    private float _cloudDrift;

    public ChunkRenderPool(Rid worldScenarioRid, ImageTexture atlasTexture)
    {
        _scenarioRid = worldScenarioRid;
        _opaqueMaterial = CreateVoxelMaterial(atlasTexture, isGlass: false);
        _glassMaterial = CreateVoxelMaterial(atlasTexture, isGlass: true);

        var cloudMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1f, 1f, 1f, 0.82f)
        };

        _cloudMultiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            InstanceCount = CloudCount,
            Mesh = new BoxMesh { Size = Vector3.One, Material = cloudMat }
        };

        var rng = new Random(42);
        for (int i = 0; i < CloudCount; i++)
        {
            _cloudData[i] = (
                (float)(rng.NextDouble() - 0.5) * CloudRange,
                52f + (float)rng.NextDouble() * 4f,
                (float)(rng.NextDouble() - 0.5) * CloudRange,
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

        var worldPos = new Vector3(chunkCoord.X * ItemRegistry.ChunkSize, 0f, chunkCoord.Y * ItemRegistry.ChunkSize);
        var xform = new Transform3D(Basis.Identity, worldPos);
        var aabb = new Aabb(Vector3.Zero, new Vector3(ItemRegistry.ChunkSize, ItemRegistry.ChunkHeight, ItemRegistry.ChunkSize));

        PoolEntry solidEntry = SetupPass(solidBuffers, isGlass: false, xform, aabb);
        PoolEntry glassEntry = SetupPass(glassBuffers, isGlass: true, xform, aabb);

        if (solidEntry != null || glassEntry != null)
            _activeChunks[chunkCoord] = new ActiveChunkRender { SolidEntry = solidEntry, GlassEntry = glassEntry };
    }

    public void ReleaseChunk(Vector2I chunkCoord)
    {
        if (!_activeChunks.TryGetValue(chunkCoord, out var entry)) return;
        if (entry.SolidEntry != null) ReleasePoolEntry(entry.SolidEntry, isGlass: false);
        if (entry.GlassEntry != null) ReleasePoolEntry(entry.GlassEntry, isGlass: true);
        _activeChunks.Remove(chunkCoord);
    }

    public void ReleaseAllChunks()
    {
        foreach (var entry in _activeChunks.Values)
        {
            if (entry.SolidEntry != null) ReleasePoolEntry(entry.SolidEntry, isGlass: false);
            if (entry.GlassEntry != null) ReleasePoolEntry(entry.GlassEntry, isGlass: true);
        }
        _activeChunks.Clear();
    }

    public void UpdateClouds(float delta, Vector3 playerPos)
    {
        _cloudDrift = (_cloudDrift + delta * 1.2f) % CloudRange;
        for (int i = 0; i < _cloudData.Length; i++)
        {
            var c = _cloudData[i];
            float wx = playerPos.X + (((c.bx + _cloudDrift - playerPos.X + CloudHalfRange) % CloudRange) + CloudRange) % CloudRange - CloudHalfRange;
            float wz = playerPos.Z + (((c.bz - playerPos.Z + CloudHalfRange) % CloudRange) + CloudRange) % CloudRange - CloudHalfRange;
            var xform = new Transform3D(Basis.Identity.Scaled(new Vector3(c.sx, c.sy, c.sz)), new Vector3(wx, c.by, wz));
            _cloudMultiMesh.SetInstanceTransform(i, xform);
        }
    }

    public void Dispose()
    {
        ReleaseAllChunks();
        FreePool(_solidPool);
        FreePool(_glassPool);
        if (_cloudInstanceRid.IsValid) RenderingServer.FreeRid(_cloudInstanceRid);
    }

    private PoolEntry SetupPass(ChunkMeshBuffers buffers, bool isGlass, Transform3D xform, Aabb aabb)
    {
        if (buffers == null || buffers.IsEmpty) return null;

        var entry = AcquirePoolEntry(isGlass);
        RenderingServer.MeshClear(entry.MeshRid);
        RenderingServer.MeshAddSurfaceFromArrays(entry.MeshRid, RenderingServer.PrimitiveType.Triangles, buffers.ToGodotMeshArrays());
        RenderingServer.MeshSurfaceSetMaterial(entry.MeshRid, 0, (isGlass ? _glassMaterial : _opaqueMaterial).GetRid());
        RenderingServer.MeshSetCustomAabb(entry.MeshRid, aabb);
        RenderingServer.InstanceSetTransform(entry.InstanceRid, xform);
        RenderingServer.InstanceSetVisible(entry.InstanceRid, true);
        return entry;
    }

    private PoolEntry AcquirePoolEntry(bool isGlass)
    {
        var pool = isGlass ? _glassPool : _solidPool;
        if (pool.Count > 0) return pool.Pop();

        var meshRid = RenderingServer.MeshCreate();
        return new PoolEntry { MeshRid = meshRid, InstanceRid = RenderingServer.InstanceCreate2(meshRid, _scenarioRid) };
    }

    private void ReleasePoolEntry(PoolEntry entry, bool isGlass)
    {
        RenderingServer.InstanceSetVisible(entry.InstanceRid, false);
        RenderingServer.MeshClear(entry.MeshRid);
        (isGlass ? _glassPool : _solidPool).Push(entry);
    }

    private static void FreePool(Stack<PoolEntry> pool)
    {
        while (pool.Count > 0)
        {
            var entry = pool.Pop();
            if (entry.MeshRid.IsValid) RenderingServer.FreeRid(entry.MeshRid);
            if (entry.InstanceRid.IsValid) RenderingServer.FreeRid(entry.InstanceRid);
        }
    }

    private static ShaderMaterial CreateVoxelMaterial(ImageTexture atlasTexture, bool isGlass)
    {
        string alphaThreshold = isGlass ? "0.05" : "0.5";
        string alphaOutput = isGlass ? "ALPHA = texel.a;" : "";
        var shader = new Shader
        {
            Code = $@"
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
void vertex() {{
    vTexId = COLOR.r * 63.0;
    vShade = COLOR.g;
    vLocalUV = UV;
    vFogDepth = -(MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z;
}}
void fragment() {{
    vec2 t = fract(vLocalUV);
    if (vLocalUV.x > 0.0 && t.x < 0.001) t.x = 0.999;
    if (vLocalUV.y > 0.0 && t.y < 0.001) t.y = 0.999;
    float id = floor(vTexId + 0.5);
    vec2 uv = (vec2(mod(id, 7.0), floor(id / 7.0)) + clamp(t, 0.035, 0.965)) / vec2(7.0, 6.0);
    vec4 texel = texture(uAtlas, uv);
    if (texel.a < {alphaThreshold}) discard;
    ALBEDO = mix(texel.rgb * vShade, uFogColor, smoothstep(uFogNear, uFogFar, vFogDepth));
    {alphaOutput}
}}"
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("uAtlas", atlasTexture);
        return mat;
    }

    private sealed class PoolEntry { public Rid MeshRid; public Rid InstanceRid; }
    private sealed class ActiveChunkRender { public PoolEntry SolidEntry; public PoolEntry GlassEntry; }
}
