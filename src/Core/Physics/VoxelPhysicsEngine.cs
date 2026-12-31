using System;
using System.Numerics;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Physics
{
    public readonly record struct PhysicsStepInput(
        float MoveForward,
        float MoveRight,
        float Yaw,
        bool Jump,
        bool Sneak,
        bool IsFlying,
        float DeltaTime);

    public readonly record struct PhysicsStepResult(
        WorldEntityPos Position,
        double VelX,
        double VelY,
        double VelZ,
        bool IsGrounded,
        bool IsInLiquid);

    // Player AABB voxel collision checks, sub-stepped movement, and integer 3D DDA raycasting
    public static class VoxelPhysicsEngine
    {
        public const double PlayerWidth = 0.6;
        public const double PlayerHeight = 1.8;
        public const double EyeHeight = 1.62;

         private const double HalfPlayerWidth = PlayerWidth * 0.5;
        private const double SkinEpsilon = 0.001;

        public static bool CheckPlayerCollision(IBlockAccessor world, WorldEntityPos feetPos)
        {
            return HasVoxelCollision(world.GetVoxel, world.BlockRegistry, feetPos);
        }

        public static bool IntersectsBlock(WorldEntityPos feetPos, WorldBlockPos blockPos)
        {
            double playerMinX = feetPos.X - HalfPlayerWidth;
            double playerMaxX = feetPos.X + HalfPlayerWidth;
            double playerMinY = feetPos.Y;
            double playerMaxY = feetPos.Y + PlayerHeight;
            double playerMinZ = feetPos.Z - HalfPlayerWidth;
            double playerMaxZ = feetPos.Z + HalfPlayerWidth;

            return playerMinX < blockPos.X + 1 && playerMaxX > blockPos.X &&
                   playerMinY < blockPos.Y + 1 && playerMaxY > blockPos.Y &&
                   playerMinZ < blockPos.Z + 1 && playerMaxZ > blockPos.Z;
        }

        /// <summary>
        /// Проверяет, может ли игрок поставить указанный блок в позицию <paramref name="blockPos"/>.
        /// Учитывает реальный <see cref="VoxelShape"/> блока и допускает небольшое нависание краем ботинка (<see cref="EdgeBuildMargin"/>) при строительстве под ногами.
        /// </summary>
        public static bool CanPlaceBlock(WorldEntityPos feetPos, WorldBlockPos blockPos, BlockDefinition def, uint voxel)
        {
            if (!def.IsSolid)
                return true;

            var shape = GetEffectiveShape(def, voxel);
            if (shape.Boxes.Length == 0)
                return true;

            double pMinX = feetPos.X - HalfPlayerWidth - blockPos.X;
            double pMaxX = feetPos.X + HalfPlayerWidth - blockPos.X;
            double pMinY = feetPos.Y + 0.02 - blockPos.Y;
            double pMaxY = feetPos.Y + PlayerHeight - 0.02 - blockPos.Y;
            double pMinZ = feetPos.Z - HalfPlayerWidth - blockPos.Z;
            double pMaxZ = feetPos.Z + HalfPlayerWidth - blockPos.Z;

            foreach (var box in shape.Boxes)
            {
                if (!box.Intersects(pMinX, pMinY, pMinZ, pMaxX, pMaxY, pMaxZ))
                    continue;

                // Если верхняя грань устанавливаемого блока находится не выше подошвы игрока (с учётом погрешности 0.05),
                // игрок окажется НА блоке сверху, а не застрянет внутри него — разрешаем установку без лимита нависания.
                bool isFloorOrBelow = (feetPos.Y - blockPos.Y) >= box.MaxY - 0.05;
                if (isFloorOrBelow)
                    continue;

                return false;
            }

            return true;
        }

        private static double GetMaxHorizontalPenetration(Func<WorldBlockPos, uint> getVoxel, Registry<BlockDefinition> blocks, WorldEntityPos feetPos)
        {
            double minX = feetPos.X - HalfPlayerWidth;
            double maxX = feetPos.X + HalfPlayerWidth;
            double minY = feetPos.Y + SkinEpsilon;
            double maxY = feetPos.Y + PlayerHeight - SkinEpsilon;
            double minZ = feetPos.Z - HalfPlayerWidth;
            double maxZ = feetPos.Z + HalfPlayerWidth;

            long minBx = (long)System.Math.Floor(minX);
            long maxBx = (long)System.Math.Floor(maxX);
            long minBy = (long)System.Math.Floor(minY);
            long maxBy = (long)System.Math.Floor(maxY);
            long minBz = (long)System.Math.Floor(minZ);
            long maxBz = (long)System.Math.Floor(maxZ);

            double maxPen = 0.0;

            for (long bx = minBx; bx <= maxBx; bx++)
            {
                for (long by = minBy; by <= maxBy; by++)
                {
                    for (long bz = minBz; bz <= maxBz; bz++)
                    {
                        uint voxel = getVoxel(new WorldBlockPos(bx, by, bz));
                        uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);
                        if (runtimeId == CoreBlocks.AirRuntimeId)
                            continue;

                        var def = blocks.Get(runtimeId);
                        if (!def.IsSolid)
                            continue;

                        var shape = GetEffectiveShape(def, voxel);
                        foreach (var box in shape.Boxes)
                        {
                            double pMinX = minX - bx, pMaxX = maxX - bx;
                            double pMinY = minY - by, pMaxY = maxY - by;
                            double pMinZ = minZ - bz, pMaxZ = maxZ - bz;

                            if (!box.Intersects(pMinX, pMinY, pMinZ, pMaxX, pMaxY, pMaxZ))
                                continue;

                            double penX = System.Math.Min(pMaxX, box.MaxX) - System.Math.Max(pMinX, box.MinX);
                            double penZ = System.Math.Min(pMaxZ, box.MaxZ) - System.Math.Max(pMinZ, box.MinZ);
                            double minHorizPen = System.Math.Min(penX, penZ);
                            if (minHorizPen > maxPen)
                                maxPen = minHorizPen;
                        }
                    }
                }
            }

            return maxPen;
        }

        public static bool IsSupported(IBlockAccessor world, WorldEntityPos feetPos)
            => IsSupported(world.GetVoxel, world.BlockRegistry, feetPos);

        public static bool IsSupported(Func<WorldBlockPos, uint> getVoxel, Registry<BlockDefinition> blocks, WorldEntityPos feetPos)
        {
            return HasVoxelCollision(getVoxel, blocks, new WorldEntityPos(feetPos.X, feetPos.Y - 0.05, feetPos.Z));
        }

        public static bool HasVoxelCollision(IBlockAccessor world, WorldEntityPos feetPos)
            => HasVoxelCollision(world.GetVoxel, world.BlockRegistry, feetPos);

        public static bool HasVoxelCollision(Func<WorldBlockPos, uint> getVoxel, Registry<BlockDefinition> blocks, WorldEntityPos feetPos)
        {
            double minX = feetPos.X - HalfPlayerWidth;
            double maxX = feetPos.X + HalfPlayerWidth;
            double minY = feetPos.Y + SkinEpsilon;
            double maxY = feetPos.Y + PlayerHeight - SkinEpsilon;
            double minZ = feetPos.Z - HalfPlayerWidth;
            double maxZ = feetPos.Z + HalfPlayerWidth;

            long minBx = (long)System.Math.Floor(minX);
            long maxBx = (long)System.Math.Floor(maxX);
            long minBy = (long)System.Math.Floor(minY);
            long maxBy = (long)System.Math.Floor(maxY);
            long minBz = (long)System.Math.Floor(minZ);
            long maxBz = (long)System.Math.Floor(maxZ);

            for (long bx = minBx; bx <= maxBx; bx++)
            {
                for (long by = minBy; by <= maxBy; by++)
                {
                    for (long bz = minBz; bz <= maxBz; bz++)
                    {
                        uint voxel = getVoxel(new WorldBlockPos(bx, by, bz));
                        uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);
                        if (runtimeId == CoreBlocks.AirRuntimeId)
                            continue;

                        var def = blocks.Get(runtimeId);
                        if (!def.IsSolid)
                            continue;

                        var shape = GetEffectiveShape(def, voxel);
                        foreach (var box in shape.Boxes)
                        {
                            if (box.Intersects(minX - bx, minY - by, minZ - bz, maxX - bx, maxY - by, maxZ - bz))
                                return true;
                        }
                    }
                }
            }

            return false;
        }

        public static PhysicsStepResult StepPlayer(
            Func<WorldBlockPos, uint> getVoxel,
            Registry<BlockDefinition> blocks,
            WorldEntityPos startPos,
            double velX,
            double velY,
            double velZ,
            bool wasGrounded,
            PhysicsStepInput input)
        {
            // Проверяем среду по объёму хитбокса игрока (подошва и туловище), чтобы не выпадать из жидкости раньше реальной поверхности
            var feetMedium = GetMediumInPlayerBox(getVoxel, blocks, startPos, 0.01);
            var bodyMedium = GetMediumInPlayerBox(getVoxel, blocks, startPos, PlayerHeight * 0.5);
            var subFeetMedium = GetMediumInPlayerBox(getVoxel, blocks, startPos, -0.08);
            var medium = bodyMedium.IsLiquid ? bodyMedium : feetMedium;
            bool isInLiquid = medium.IsLiquid;
            bool isSkimmingLiquid = !isInLiquid && !wasGrounded && subFeetMedium.IsLiquid;

            double dt = System.Math.Clamp(input.DeltaTime, 0.0, 0.1);
            if (dt <= 0.0)
                return new PhysicsStepResult(startPos, velX, velY, velZ, wasGrounded, isInLiquid);

            double sin = System.Math.Sin(input.Yaw);
            double cos = System.Math.Cos(input.Yaw);
            double wishX = -sin * input.MoveForward + cos * input.MoveRight;
            double wishZ = -cos * input.MoveForward - sin * input.MoveRight;
            double wishLen = System.Math.Sqrt(wishX * wishX + wishZ * wishZ);
            if (wishLen > 1e-6)
            {
                wishX /= wishLen;
                wishZ /= wishLen;
            }

            double effectiveDrag = isSkimmingLiquid ? subFeetMedium.Drag : medium.Drag;
            double maxSpeed = input.IsFlying ? 14.0 : ((isInLiquid || isSkimmingLiquid) ? 3.1 : (input.Sneak ? 2.2 : 5.4));
            double accel = input.IsFlying ? 25.0 : ((isInLiquid || isSkimmingLiquid) ? 10.0 : (wasGrounded ? 45.0 : 12.0));
            double blend = System.Math.Clamp(accel * (1.0 - effectiveDrag * 0.5) * dt, 0.0, 1.0);

            velX += (wishX * maxSpeed - velX) * blend;
            velZ += (wishZ * maxSpeed - velZ) * blend;

            if (input.IsFlying)
            {
                double up = (input.Jump ? 1.0 : 0.0) - (input.Sneak ? 1.0 : 0.0);
                velY = up * 11.0;
            }
            else if (isInLiquid)
            {
                velY -= 6.0 * dt;
                if (input.Jump)
                {
                    bool hittingShore = wishLen > 1e-6
                        && HasVoxelCollision(getVoxel, blocks, new WorldEntityPos(startPos.X + wishX * 0.35, startPos.Y, startPos.Z + wishZ * 0.35))
                        && !HasVoxelCollision(getVoxel, blocks, new WorldEntityPos(startPos.X + wishX * 0.35, startPos.Y + 1.05, startPos.Z + wishZ * 0.35));

                    if (hittingShore)
                    {
                        velY = 7.2;
                    }
                    else
                    {
                        // Плавный демпфированный подъём к равновесной точке у поверхности воды (без осцилляций)
                        bool deepSubmerged = GetMediumInPlayerBox(getVoxel, blocks, startPos, 0.25).IsLiquid;
                        if (deepSubmerged)
                        {
                            double targetSpeed = 2.6 * (medium.Buoyancy / 0.35);
                            velY += (targetSpeed - velY) * System.Math.Clamp(12.0 * dt, 0.0, 1.0);
                        }
                        else
                        {
                            // У самой поверхности плавно гасим вертикальную скорость к нулю (держимся на плаву ровно)
                            velY += (0.15 - velY) * System.Math.Clamp(10.0 * dt, 0.0, 1.0);
                        }
                    }
                }
                velY *= System.Math.Max(0.0, 1.0 - medium.Drag * dt * 2.0);
                if (velY < -3.5) velY = -3.5;
            }
            else
            {
                if (wasGrounded && input.Jump)
                    velY = 8.2;
                // При скольжении по самой поверхности воды смягчаем гравитацию для плавного покачивания
                velY -= (isSkimmingLiquid ? 9.0 : 24.0) * dt;
            }

            double dx = velX * dt;
            double dy = velY * dt;
            double dz = velZ * dt;

            double maxDelta = System.Math.Max(System.Math.Abs(dx), System.Math.Max(System.Math.Abs(dy), System.Math.Abs(dz)));
            int steps = System.Math.Max(1, (int)System.Math.Ceiling(maxDelta / 0.25));
            double stepX = dx / steps;
            double stepY = dy / steps;
            double stepZ = dz / steps;

            var pos = startPos;
            bool isGrounded = false;

            for (int i = 0; i < steps; i++)
            {
                if (stepY != 0.0)
                {
                    var nextY = new WorldEntityPos(pos.X, pos.Y + stepY, pos.Z);
                    if (!HasVoxelCollision(getVoxel, blocks, nextY))
                    {
                        pos = nextY;
                    }
                    else
                    {
                        if (stepY < 0.0)
                            isGrounded = true;
                        velY = 0.0;
                        stepY = 0.0;
                    }
                }

                bool canEdgeGuard = !input.IsFlying && input.Sneak && (wasGrounded || isGrounded);

                if (stepX != 0.0)
                {
                    var nextX = new WorldEntityPos(pos.X + stepX, pos.Y, pos.Z);
                    double curPen = GetMaxHorizontalPenetration(getVoxel, blocks, pos);
                    double nextPen = GetMaxHorizontalPenetration(getVoxel, blocks, nextX);
                    bool blockedByVoxel = nextPen > 0.0 && !(curPen > 0.0 && nextPen <= curPen);

                    if ((canEdgeGuard && !IsSupported(getVoxel, blocks, nextX)) || blockedByVoxel)
                    {
                        velX = 0.0;
                        stepX = 0.0;
                    }
                    else
                    {
                        pos = nextX;
                    }
                }

                if (stepZ != 0.0)
                {
                    var nextZ = new WorldEntityPos(pos.X, pos.Y, pos.Z + stepZ);
                    double curPen = GetMaxHorizontalPenetration(getVoxel, blocks, pos);
                    double nextPen = GetMaxHorizontalPenetration(getVoxel, blocks, nextZ);
                    bool blockedByVoxel = nextPen > 0.0 && !(curPen > 0.0 && nextPen <= curPen);

                    if ((canEdgeGuard && !IsSupported(getVoxel, blocks, nextZ)) || blockedByVoxel)
                    {
                        velZ = 0.0;
                        stepZ = 0.0;
                    }
                    else
                    {
                        pos = nextZ;
                    }
                }
            }

            if (!isGrounded && velY <= 0.0 && IsSupported(getVoxel, blocks, pos))
                isGrounded = true;

            return new PhysicsStepResult(pos, velX, velY, velZ, isGrounded, isInLiquid);
        }

        public static VoxelHit Raycast(IBlockAccessor world, WorldEntityPos origin, Vector3 direction, double maxDistance = 6.5, bool hitLiquids = false)
            => Raycast(world.GetVoxel, world.BlockRegistry, origin, direction, maxDistance, hitLiquids);

        public static VoxelHit Raycast(Func<WorldBlockPos, uint> getVoxel, WorldEntityPos origin, Vector3 direction, double maxDistance = 6.5, bool hitLiquids = false)
            => Raycast(getVoxel, null, origin, direction, maxDistance, hitLiquids);

        public static VoxelHit Raycast(
            Func<WorldBlockPos, uint> getVoxel,
            Registry<BlockDefinition>? blockRegistry,
            WorldEntityPos origin,
            Vector3 direction,
            double maxDistance = 6.5,
            bool hitLiquids = false)
        {
            double dirX = direction.X;
            double dirY = direction.Y;
            double dirZ = direction.Z;
            double length = System.Math.Sqrt(dirX * dirX + dirY * dirY + dirZ * dirZ);
            if (length < 1e-10)
                return new VoxelHit(false, default, default, 0);

            dirX /= length;
            dirY /= length;
            dirZ /= length;

            long x = (long)System.Math.Floor(origin.X);
            long y = (long)System.Math.Floor(origin.Y);
            long z = (long)System.Math.Floor(origin.Z);

            int stepX = System.Math.Sign(dirX);
            int stepY = System.Math.Sign(dirY);
            int stepZ = System.Math.Sign(dirZ);

            double tDeltaX = stepX != 0 ? System.Math.Abs(1.0 / dirX) : double.MaxValue;
            double tDeltaY = stepY != 0 ? System.Math.Abs(1.0 / dirY) : double.MaxValue;
            double tDeltaZ = stepZ != 0 ? System.Math.Abs(1.0 / dirZ) : double.MaxValue;

            double tMaxX = stepX > 0 ? (x + 1.0 - origin.X) * tDeltaX : (origin.X - x) * tDeltaX;
            double tMaxY = stepY > 0 ? (y + 1.0 - origin.Y) * tDeltaY : (origin.Y - y) * tDeltaY;
            double tMaxZ = stepZ > 0 ? (z + 1.0 - origin.Z) * tDeltaZ : (origin.Z - z) * tDeltaZ;

            // 1. Проверяем стартовый воксель (на случай, если камера находится внутри неполного блока: ступеньки, плиты, факела)
            var startPos = new WorldBlockPos(x, y, z);
            if (TryHitVoxel(getVoxel, blockRegistry, origin, dirX, dirY, dirZ, maxDistance, hitLiquids, startPos, default, isStartVoxel: true, out var startHit))
                return startHit;

            WorldBlockPos normal = default;

            // 2. Основной цикл 3D DDA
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
                if (TryHitVoxel(getVoxel, blockRegistry, origin, dirX, dirY, dirZ, maxDistance, hitLiquids, pos, normal, isStartVoxel: false, out var hit))
                    return hit;
            }
        }

        private static bool TryHitVoxel(
            Func<WorldBlockPos, uint> getVoxel,
            Registry<BlockDefinition>? blockRegistry,
            WorldEntityPos origin,
            double dirX,
            double dirY,
            double dirZ,
            double maxDistance,
            bool hitLiquids,
            WorldBlockPos pos,
            WorldBlockPos ddaNormal,
            bool isStartVoxel,
            out VoxelHit hit)
        {
            hit = default;
            uint voxel = getVoxel(pos);
            uint id = Chunk3D.ExtractRuntimeId(voxel);
            if (id == CoreBlocks.AirRuntimeId)
                return false;

            if (blockRegistry == null)
            {
                if (isStartVoxel)
                    return false;
                hit = new VoxelHit(true, pos, ddaNormal, id);
                return true;
            }

            var def = blockRegistry.Get(id);
            if (def.Medium.IsLiquid)
            {
                if (hitLiquids && !isStartVoxel)
                {
                    hit = new VoxelHit(true, pos, ddaNormal, id);
                    return true;
                }
                return false;
            }

            var shape = GetEffectiveShape(def, voxel);
            if (shape.Boxes.Length == 0)
                return false;

            // Для полного куба DDA даёт точное попадание (если камера не застряла внутри него)
            if (shape == VoxelShape.FullCube)
            {
                if (isStartVoxel)
                    return false;
                hit = new VoxelHit(true, pos, ddaNormal, id);
                return true;
            }

            double localOx = origin.X - pos.X;
            double localOy = origin.Y - pos.Y;
            double localOz = origin.Z - pos.Z;

            WorldBlockPos bestNormal = ddaNormal;
            double bestT = double.MaxValue;
            bool hitAny = false;

            foreach (var box in shape.Boxes)
            {
                if (SlabIntersect(localOx, localOy, localOz, dirX, dirY, dirZ, box, maxDistance, out double hitT, out WorldBlockPos boxNormal) && hitT < bestT)
                {
                    bestT = hitT;
                    bestNormal = boxNormal;
                    hitAny = true;
                }
            }

            if (hitAny)
            {
                hit = new VoxelHit(true, pos, bestNormal, id);
                return true;
            }

            return false;
        }

        private static bool SlabIntersect(
            double ox, double oy, double oz,
            double dx, double dy, double dz,
            AabbBox box, double maxDist,
            out double hitT, out WorldBlockPos normal)
        {
            hitT = 0;
            normal = default;

            double tMin = double.NegativeInfinity;
            double tMax = maxDist;
            int hitAxis = -1;
            int hitSign = 0;

            for (int axis = 0; axis < 3; axis++)
            {
                double o = axis == 0 ? ox : (axis == 1 ? oy : oz);
                double d = axis == 0 ? dx : (axis == 1 ? dy : dz);
                double minB = axis == 0 ? box.MinX : (axis == 1 ? box.MinY : box.MinZ);
                double maxB = axis == 0 ? box.MaxX : (axis == 1 ? box.MaxY : box.MaxZ);

                if (System.Math.Abs(d) < 1e-12)
                {
                    if (o < minB || o > maxB)
                        return false;
                    continue;
                }

                double invD = 1.0 / d;
                double t1 = (minB - o) * invD;
                double t2 = (maxB - o) * invD;
                int sign = -1;

                if (t1 > t2)
                {
                    (t1, t2) = (t2, t1);
                    sign = 1;
                }

                if (t1 > tMin)
                {
                    tMin = t1;
                    hitAxis = axis;
                    hitSign = sign;
                }
                if (t2 < tMax)
                    tMax = t2;

                if (tMin > tMax)
                    return false;
            }

            if (tMax < 0.0 || tMin > maxDist)
                return false;

            // Если луч стартует внутри AABB (tMin < 0), считаем дистанцию 0, но сохраняем вычисленную нормаль ближайшей входной грани
            hitT = System.Math.Max(0.0, tMin);
            normal = hitAxis switch
            {
                0 => new WorldBlockPos(hitSign, 0, 0),
                1 => new WorldBlockPos(0, hitSign, 0),
                2 => new WorldBlockPos(0, 0, hitSign),
                _ => new WorldBlockPos(0, 1, 0)
            };
            return true;
        }

        public static VoxelShape GetEffectiveShape(BlockDefinition def, uint voxel)
        {
            return def.DynamicShape != null ? def.DynamicShape(voxel) : def.Shape;
        }

        private static MediumPhysics GetMediumInPlayerBox(
            Func<WorldBlockPos, uint> getVoxel,
            Registry<BlockDefinition> blocks,
            WorldEntityPos feetPos,
            double heightOffset)
        {
            double wy = feetPos.Y + heightOffset;
            double sampleOffset = HalfPlayerWidth * 0.85;

            var center = GetMediumAt(getVoxel, blocks, feetPos.X, wy, feetPos.Z);
            if (center.IsLiquid)
                return center;

            var m1 = GetMediumAt(getVoxel, blocks, feetPos.X - sampleOffset, wy, feetPos.Z - sampleOffset);
            if (m1.IsLiquid) return m1;

            var m2 = GetMediumAt(getVoxel, blocks, feetPos.X + sampleOffset, wy, feetPos.Z - sampleOffset);
            if (m2.IsLiquid) return m2;

            var m3 = GetMediumAt(getVoxel, blocks, feetPos.X - sampleOffset, wy, feetPos.Z + sampleOffset);
            if (m3.IsLiquid) return m3;

            var m4 = GetMediumAt(getVoxel, blocks, feetPos.X + sampleOffset, wy, feetPos.Z + sampleOffset);
            if (m4.IsLiquid) return m4;

            return center;
        }

        private static MediumPhysics GetMediumAt(Func<WorldBlockPos, uint> getVoxel, Registry<BlockDefinition> blocks, double wx, double wy, double wz)
        {
            var blockPos = new WorldEntityPos(wx, wy, wz).ToBlockPos();
            uint voxel = getVoxel(blockPos);
            uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);
            if (runtimeId == CoreBlocks.AirRuntimeId)
                return MediumPhysics.Air;

            var def = blocks.Get(runtimeId);
            if (!def.Medium.IsLiquid)
                return def.Medium;

            // Если сверху тоже жидкость, текущий воксель заполнен на всю высоту (1.0)
            uint aboveVoxel = getVoxel(blockPos.Offset(0, 1, 0));
            uint aboveId = Chunk3D.ExtractRuntimeId(aboveVoxel);
            bool hasLiquidAbove = aboveId != CoreBlocks.AirRuntimeId && blocks.Get(aboveId).Medium.IsLiquid;

            double surfaceHeight = hasLiquidAbove ? 1.0 : (def.MediumFillHeight?.Invoke(voxel) ?? 1.0);
            double localY = wy - System.Math.Floor(wy);
            return localY < surfaceHeight ? def.Medium : MediumPhysics.Air;
        }
    }
}
