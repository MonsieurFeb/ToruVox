using System;

namespace ToruVox.Core.Blocks
{
    /// <summary>
    /// Defines an item drop entry with quantity range and drop probability.
    /// </summary>
    public readonly record struct BlockDropEntry(
        string ItemId,
        int MinCount = 1,
        int MaxCount = 1,
        float Chance = 1.0f);

    /// <summary>
    /// Immutable block metadata: ID, solidity, opacity, 6-face texture keys, and mining progression properties.
    /// </summary>
    public sealed class BlockDefinition
    {
        public string Id { get; init; } = string.Empty;
        public uint RuntimeId { get; internal set; }
        public bool IsSolid { get; init; } = true;
        public bool IsOpaque { get; init; } = true;
        public string[] TextureKeys { get; init; } = Array.Empty<string>();
        public VoxelShape Shape { get; init; } = VoxelShape.FullCube;
        public RenderPassType RenderPass { get; init; } = RenderPassType.Opaque;
        public byte LightEmission { get; init; } = 0;
        public byte LightOpacity { get; init; } = 15;
        public CollapseProperties? Collapse { get; init; } = null;
        public DecayProperties? Decay { get; init; } = null;
        public MediumPhysics Medium { get; init; } = MediumPhysics.Air;
        public Func<uint, VoxelShape>? DynamicShape { get; init; } = null;
        public Func<uint, double>? MediumFillHeight { get; init; } = null;

        // Mining and tool progression properties
        public float Hardness { get; init; } = 1.0f; // Base break time in seconds; < 0 = unbreakable
        public string? EffectiveToolTag { get; init; } = null; // e.g., "core:pickaxes"
        public int MinToolTier { get; init; } = 0; // Minimum tool tier required to drop items (0 = hand)
        public BlockDropEntry[] DropTable { get; init; } = Array.Empty<BlockDropEntry>();

        public BlockDefinition()
        {
        }

        public BlockDefinition(string id, bool isSolid = true, bool isOpaque = true, params string[] textureKeys)
        {
            Id = id;
            IsSolid = isSolid;
            IsOpaque = isOpaque;
            TextureKeys = textureKeys;
            if (!isSolid && Shape == VoxelShape.FullCube)
            {
                Shape = VoxelShape.Empty;
            }
            LightOpacity = IsOpaque ? (byte)15 : (byte)1;
        }
    }
}
