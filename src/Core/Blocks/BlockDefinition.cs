using System;

namespace ToruVox.Core.Blocks
{
    // Immutable block metadata: ID, solidity, opacity, and 6-face texture keys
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

        public BlockDefinition()
        {
        }

        public BlockDefinition(string id, bool isSolid = true, bool isOpaque = true, params string[] textureKeys)
        {
            Id = id;
            IsSolid = isSolid;
            IsOpaque = isOpaque;
            TextureKeys = textureKeys;
            // Если блок не твёрдый, но форма не задана явно - используем пустую форму
            if (!isSolid && Shape == VoxelShape.FullCube)
            {
                Shape = VoxelShape.Empty;
            }
            // Установка LightOpacity по умолчанию
            if (IsOpaque)
            {
                LightOpacity = 15;
            }
            else
            {
                LightOpacity = 1; // или 0, если нужен полный прозрачный светопропуск
            }
        }
    }
}