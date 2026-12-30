using System;
using ToruVox.Core.Registries;
using ToruVox.Core.Blocks;

namespace ToruVox.Core.Blocks
{
    // Registers built-in engine blocks (core:air)
    public static class CoreBlocks
    {
        public const string AirId = "core:air";
        public const uint AirRuntimeId = 0;

        public static void Register(Registry<BlockDefinition> blockRegistry)
        {
            var airBlock = new BlockDefinition(AirId, false, false)
            {
                Shape = VoxelShape.Empty,
                LightOpacity = 0
            };
            uint runtimeId = blockRegistry.Register(AirId, airBlock);
            
            if (runtimeId != AirRuntimeId)
            {
                throw new InvalidOperationException($"Air block must have runtime ID {AirRuntimeId}, but got {runtimeId}");
            }
        }
    }
}