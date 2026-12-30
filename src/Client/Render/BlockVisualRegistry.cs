using System.Collections.Generic;
using ToruVox.Core.Blocks;
using ToruVox.Core.Registries;

namespace ToruVox.Client.Render;

// Client lookup cache for block opacity and per-face atlas slot indices
public readonly record struct BlockVisualData(
    bool IsOpaque,
    RenderPassType RenderPass,
    VoxelShape Shape,
    byte LightOpacity,
    byte LightEmission,
    int TexPosX,
    int TexNegX,
    int TexPosY,
    int TexNegY,
    int TexPosZ,
    int TexNegZ
);

public sealed class BlockVisualRegistry
{
    private readonly BlockVisualData[] _byRuntimeId;

    public BlockVisualRegistry(Registry<BlockDefinition> blocks, IReadOnlyDictionary<string, int> textureKeyToSlot)
    {
        _byRuntimeId = new BlockVisualData[blocks.Count + 16];
        foreach (var def in blocks.AllByRuntimeId)
        {
            uint id = blocks.GetRuntimeId(def.Id);
            if (id >= _byRuntimeId.Length) continue;
            int Slot(int idx) => def.TextureKeys != null && idx < def.TextureKeys.Length && textureKeyToSlot.TryGetValue(def.TextureKeys[idx], out var s) ? s : 3;
            _byRuntimeId[id] = new BlockVisualData(
                def.IsOpaque,
                def.RenderPass,
                def.Shape,
                def.LightOpacity,
                def.LightEmission,
                Slot(0),
                Slot(1),
                Slot(2),
                Slot(3),
                Slot(4),
                Slot(5)
            );
        }
    }

    public BlockVisualData Get(uint runtimeId) => runtimeId < _byRuntimeId.Length ? _byRuntimeId[runtimeId] : default;

    public int GetFaceTexture(uint runtimeId, int faceIdx)
    {
        var v = Get(runtimeId);
        return faceIdx switch { 0 => v.TexPosX, 1 => v.TexNegX, 2 => v.TexPosY, 3 => v.TexNegY, 4 => v.TexPosZ, _ => v.TexNegZ };
    }
}