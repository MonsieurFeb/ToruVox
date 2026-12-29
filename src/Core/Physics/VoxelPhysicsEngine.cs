using System;
using System.Numerics;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Core.Blocks;

namespace ToruVox.Core.Physics
{
    // Player AABB voxel collision checks and integer 3D DDA raycasting
    public static class VoxelPhysicsEngine
    {
        public const double PlayerWidth = 0.6;
        public const double PlayerHeight = 1.8;
        public const double EyeHeight = 1.62;

        public static bool CheckPlayerCollision(WorldInstance world, WorldEntityPos feetPos)
        {
            long minX = (long)System.Math.Floor(feetPos.X - 0.3);
            long maxX = (long)System.Math.Floor(feetPos.X + 0.3);
            long minY = (long)System.Math.Floor(feetPos.Y);
            long maxY = (long)System.Math.Floor(feetPos.Y + 1.8);
            long minZ = (long)System.Math.Floor(feetPos.Z - 0.3);
            long maxZ = (long)System.Math.Floor(feetPos.Z + 0.3);

            for (long x = minX; x <= maxX; x++)
            {
                for (long y = minY; y <= maxY; y++)
                {
                    for (long z = minZ; z <= maxZ; z++)
                    {
                        uint voxel = world.GetVoxel(new WorldBlockPos(x, y, z));
                        uint id = Chunk3D.ExtractRuntimeId(voxel);
                        if (world.BlockRegistry.Get(id).IsSolid)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static bool IntersectsBlock(WorldEntityPos feetPos, WorldBlockPos blockPos)
        {
            // AABB of player: [X-0.3..X+0.3, Y..Y+1.8, Z-0.3..Z+0.3]
            double playerMinX = feetPos.X - 0.3;
            double playerMaxX = feetPos.X + 0.3;
            double playerMinY = feetPos.Y;
            double playerMaxY = feetPos.Y + 1.8;
            double playerMinZ = feetPos.Z - 0.3;
            double playerMaxZ = feetPos.Z + 0.3;

            // AABB of block: [blockPos.X..blockPos.X+1, blockPos.Y..blockPos.Y+1, blockPos.Z..blockPos.Z+1]
            double blockMinX = blockPos.X;
            double blockMaxX = blockPos.X + 1;
            double blockMinY = blockPos.Y;
            double blockMaxY = blockPos.Y + 1;
            double blockMinZ = blockPos.Z;
            double blockMaxZ = blockPos.Z + 1;

            return playerMinX <= blockMaxX && playerMaxX >= blockMinX &&
                   playerMinY <= blockMaxY && playerMaxY >= blockMinY &&
                   playerMinZ <= blockMaxZ && playerMaxZ >= blockMinZ;
        }

        public static VoxelHit Raycast(WorldInstance world, WorldEntityPos origin, Vector3 direction, double maxDistance = 6.5)
            => Raycast(world.GetVoxel, origin, direction, maxDistance);

        public static VoxelHit Raycast(Func<WorldBlockPos, uint> getVoxel, WorldEntityPos origin, Vector3 direction, double maxDistance = 6.5)
        {
            double length = direction.Length();
            if (System.Math.Abs(length) < 1e-10)
                return new VoxelHit(false, default, default, 0);

            direction = Vector3.Normalize(direction);
            long x = (long)System.Math.Floor(origin.X);
            long y = (long)System.Math.Floor(origin.Y);
            long z = (long)System.Math.Floor(origin.Z);

            int stepX = System.Math.Sign(direction.X);
            int stepY = System.Math.Sign(direction.Y);
            int stepZ = System.Math.Sign(direction.Z);

            double tDeltaX = stepX != 0 ? System.Math.Abs(1.0 / direction.X) : double.MaxValue;
            double tDeltaY = stepY != 0 ? System.Math.Abs(1.0 / direction.Y) : double.MaxValue;
            double tDeltaZ = stepZ != 0 ? System.Math.Abs(1.0 / direction.Z) : double.MaxValue;

            double tMaxX = stepX > 0 ? (x + 1.0 - origin.X) * tDeltaX : (origin.X - x) * tDeltaX;
            double tMaxY = stepY > 0 ? (y + 1.0 - origin.Y) * tDeltaY : (origin.Y - y) * tDeltaY;
            double tMaxZ = stepZ > 0 ? (z + 1.0 - origin.Z) * tDeltaZ : (origin.Z - z) * tDeltaZ;

            WorldBlockPos normal = default;

            while (true)
            {
                if (tMaxX < tMaxY && tMaxX < tMaxZ)
                {
                    if (tMaxX > maxDistance) return new VoxelHit(false, default, default, 0);
                    x += stepX; tMaxX += tDeltaX; normal = new WorldBlockPos(-stepX, 0, 0);
                }
                else if (tMaxY < tMaxZ)
                {
                    if (tMaxY > maxDistance) return new VoxelHit(false, default, default, 0);
                    y += stepY; tMaxY += tDeltaY; normal = new WorldBlockPos(0, -stepY, 0);
                }
                else
                {
                    if (tMaxZ > maxDistance) return new VoxelHit(false, default, default, 0);
                    z += stepZ; tMaxZ += tDeltaZ; normal = new WorldBlockPos(0, 0, -stepZ);
                }

                var pos = new WorldBlockPos(x, y, z);
                uint id = Chunk3D.ExtractRuntimeId(getVoxel(pos));
                if (id != CoreBlocks.AirRuntimeId)
                    return new VoxelHit(true, pos, normal, id);
            }
        }
    }
}