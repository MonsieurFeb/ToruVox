using System.Numerics;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Physics
{
    public static class PlayerInteractionHelper
    {
        public static Vector3 GetLookDirection(float yaw, float pitch) => new(
            (float)(-System.Math.Sin(yaw) * System.Math.Cos(pitch)),
            (float)System.Math.Sin(pitch),
            (float)(-System.Math.Cos(yaw) * System.Math.Cos(pitch))
        );

        public static BreakBlockCommand? TryCreateBreakCommand(
            IBlockAccessor world,
            WorldEntityPos eyePos,
            float yaw,
            float pitch,
            double maxDistance = 6.5)
            => TryCreateBreakCommand(world.GetVoxel, world.BlockRegistry, eyePos, yaw, pitch, maxDistance);

        public static BreakBlockCommand? TryCreateBreakCommand(
            Func<WorldBlockPos, uint> getVoxel,
            Registry<BlockDefinition> blocks,
            WorldEntityPos eyePos,
            float yaw,
            float pitch,
            double maxDistance = 6.5)
        {
            var hit = VoxelPhysicsEngine.Raycast(getVoxel, blocks, eyePos, GetLookDirection(yaw, pitch), maxDistance, hitLiquids: false);
            return hit.Hit ? new BreakBlockCommand(hit.BlockPos) : null;
        }

        public static PlaceBlockCommand? TryCreatePlaceCommand(
            IBlockAccessor world,
            WorldEntityPos feetPos,
            float yaw,
            float pitch,
            uint selectedBlockRuntimeId,
            double maxDistance = 6.5)
            => TryCreatePlaceCommand(world.GetVoxel, world.BlockRegistry, feetPos, yaw, pitch, selectedBlockRuntimeId, maxDistance);

        public static PlaceBlockCommand? TryCreatePlaceCommand(
            Func<WorldBlockPos, uint> getVoxel,
            Registry<BlockDefinition> blocks,
            WorldEntityPos feetPos,
            float yaw,
            float pitch,
            uint selectedBlockRuntimeId,
            double maxDistance = 6.5)
        {
            if (selectedBlockRuntimeId == 0)
                return null;

            var eyePos = new WorldEntityPos(feetPos.X, feetPos.Y + VoxelPhysicsEngine.EyeHeight, feetPos.Z);
            var hit = VoxelPhysicsEngine.Raycast(getVoxel, blocks, eyePos, GetLookDirection(yaw, pitch), maxDistance, hitLiquids: false);
            if (!hit.Hit)
                return null;

            var placePos = hit.BlockPos.Offset((int)hit.Normal.X, (int)hit.Normal.Y, (int)hit.Normal.Z);
            uint existingId = Chunk3D.ExtractRuntimeId(getVoxel(placePos));
            bool canReplace = existingId == CoreBlocks.AirRuntimeId || blocks.Get(existingId).Medium.IsLiquid;

            if (!canReplace)
                return null;

            var blockDef = blocks.Get(selectedBlockRuntimeId);
            if (!VoxelPhysicsEngine.CanPlaceBlock(feetPos, placePos, blockDef, selectedBlockRuntimeId))
                return null;

            return new PlaceBlockCommand(placePos, selectedBlockRuntimeId);
        }
    }
}
