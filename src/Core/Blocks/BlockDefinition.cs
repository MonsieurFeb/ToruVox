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

        public BlockDefinition()
        {
        }

        public BlockDefinition(string id, bool isSolid = true, bool isOpaque = true, params string[] textureKeys)
        {
            Id = id;
            IsSolid = isSolid;
            IsOpaque = isOpaque;
            TextureKeys = textureKeys;
        }
    }
}