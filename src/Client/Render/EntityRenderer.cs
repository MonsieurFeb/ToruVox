using System;
using System.Collections.Generic;
using Godot;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;

namespace ToruVox.Client.Render;

/// <summary>
/// Renders world-dropped item entities with bobbing animation, rotation, and camera-relative coordinate offset.
/// </summary>
public sealed class EntityRenderer : IDisposable
{
    private sealed class VisualEntry
    {
        public Rid InstanceRid;
        public Rid MeshRid;
        public WorldEntityPos WorldPos;
        public float Phase;
    }

    private readonly Rid _scenarioRid;
    private readonly ImageTexture _atlasTexture;
    private readonly IReadOnlyDictionary<string, int> _textureKeyToSlot;
    private readonly StandardMaterial3D _material;
    private readonly Dictionary<int, VisualEntry> _entities = new();
    private float _elapsedTime;

    public EntityRenderer(
        Rid scenarioRid,
        ImageTexture atlasTexture,
        IReadOnlyDictionary<string, int> textureKeyToSlot)
    {
        _scenarioRid = scenarioRid;
        _atlasTexture = atlasTexture;
        _textureKeyToSlot = textureKeyToSlot;

        _material = new StandardMaterial3D
        {
            AlbedoTexture = _atlasTexture,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel
        };
    }

    public void SpawnOrUpdate(int entityId, string entityType, WorldEntityPos position, ItemStack stack)
    {
        if (_entities.TryGetValue(entityId, out VisualEntry? existing))
        {
            existing.WorldPos = position;
            return;
        }

        Rid meshRid = BuildItemQuadMesh(stack);
        Rid instanceRid = RenderingServer.InstanceCreate();
        RenderingServer.InstanceSetScenario(instanceRid, _scenarioRid);
        RenderingServer.InstanceSetBase(instanceRid, meshRid);

        _entities[entityId] = new VisualEntry
        {
            InstanceRid = instanceRid,
            MeshRid = meshRid,
            WorldPos = position,
            Phase = (entityId * 1.37f) % (MathF.PI * 2f)
        };
    }

    public void UpdatePosition(int entityId, WorldEntityPos position)
    {
        if (_entities.TryGetValue(entityId, out VisualEntry? entry))
        {
            entry.WorldPos = position;
        }
    }

    public void RemoveEntity(int entityId)
    {
        if (_entities.Remove(entityId, out VisualEntry? entry))
        {
            if (entry.InstanceRid.IsValid)
                RenderingServer.FreeRid(entry.InstanceRid);
            if (entry.MeshRid.IsValid)
                RenderingServer.FreeRid(entry.MeshRid);
        }
    }

    public void UpdateAllTransforms(CameraRelativeRoot cameraRoot, float delta)
    {
        _elapsedTime += delta;

        foreach (VisualEntry entry in _entities.Values)
        {
            if (!entry.InstanceRid.IsValid)
                continue;

            Vector3 baseRenderPos = cameraRoot.WorldPosToRenderPos(entry.WorldPos);
            float bobOffset = MathF.Sin(_elapsedTime * 3.0f + entry.Phase) * 0.06f + 0.18f;
            float angle = (_elapsedTime * 1.6f + entry.Phase) % (MathF.PI * 2f);

            Basis basis = Basis.FromEuler(new Vector3(0f, angle, 0f));
            Transform3D transform = new(basis, baseRenderPos + new Vector3(0f, bobOffset, 0f));
            RenderingServer.InstanceSetTransform(entry.InstanceRid, transform);
        }
    }

    private Rid BuildItemQuadMesh(ItemStack stack)
    {
        int slot = (int)(stack.RuntimeItemId % (TextureAtlasGenerator.Columns * TextureAtlasGenerator.Rows));
        if (_textureKeyToSlot.Count > 0 && stack.RuntimeItemId == 0 && _textureKeyToSlot.TryGetValue("base:dirt", out int fallbackSlot))
            slot = fallbackSlot;

        int col = slot % TextureAtlasGenerator.Columns;
        int row = slot / TextureAtlasGenerator.Columns;

        float du = 1.0f / TextureAtlasGenerator.Columns;
        float dv = 1.0f / TextureAtlasGenerator.Rows;
        float u0 = col * du;
        float v0 = row * dv;
        float u1 = u0 + du;
        float v1 = v0 + dv;

        const float half = 0.16f;

        Vector3[] vertices =
        {
            new(-half, -half, 0f),
            new( half, -half, 0f),
            new( half,  half, 0f),
            new(-half,  half, 0f)
        };

        Vector3[] normals =
        {
            Vector3.Back,
            Vector3.Back,
            Vector3.Back,
            Vector3.Back
        };

        Vector2[] uvs =
        {
            new(u0, v1),
            new(u1, v1),
            new(u1, v0),
            new(u0, v0)
        };

        int[] indices = { 0, 1, 2, 0, 2, 3 };

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        Rid meshRid = RenderingServer.MeshCreate();
        RenderingServer.MeshAddSurfaceFromArrays(meshRid, RenderingServer.PrimitiveType.Triangles, arrays);
        RenderingServer.MeshSurfaceSetMaterial(meshRid, 0, _material.GetRid());
        return meshRid;
    }

    public void Dispose()
    {
        foreach (VisualEntry entry in _entities.Values)
        {
            if (entry.InstanceRid.IsValid)
                RenderingServer.FreeRid(entry.InstanceRid);
            if (entry.MeshRid.IsValid)
                RenderingServer.FreeRid(entry.MeshRid);
        }
        _entities.Clear();
    }
}
