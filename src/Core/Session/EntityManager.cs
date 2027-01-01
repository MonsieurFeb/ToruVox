using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;
using ToruVox.Core.Registries;
using ToruVox.Core.World;

namespace ToruVox.Core.Session
{
    /// <summary>
    /// Manages world-dropped item entities, their AABB physics, magnetic pickup, and pouch merging.
    /// </summary>
    public sealed class EntityManager
    {
        private const double GravityPerSecond = 18.0;
        private const double AirDrag = 0.98;
        private const double GroundFriction = 0.75;
        private const double MagnetRadius = 2.5;
        private const double PickupRadius = 1.1;
        private const double MagnetAcceleration = 14.0;

        private readonly WorldInstance _world;
        private readonly Registry<ItemDefinition> _items;
        private readonly ConcurrentQueue<ISessionEvent> _eventQueue;
        private readonly List<ThrownItemEntity> _thrownItems = new();
        private int _nextEntityId = 1;

        /// <summary>
        /// Callback invoked when clustered dropped items should be consolidated into a pouch block.
        /// </summary>
        public Action<WorldInstance, WorldEntityPos, List<ItemStack>>? OnMergeToPouch { get; set; }

        public IReadOnlyList<ThrownItemEntity> ThrownItems => _thrownItems;

        public EntityManager(
            WorldInstance world,
            Registry<ItemDefinition> items,
            ConcurrentQueue<ISessionEvent> eventQueue)
        {
            _world = world;
            _items = items;
            _eventQueue = eventQueue;
        }

        public ThrownItemEntity SpawnThrownItem(
            ItemStack stack,
            WorldEntityPos position,
            double velX = 0,
            double velY = 0,
            double velZ = 0,
            int pickupDelayTicks = ThrownItemEntity.DefaultPickupDelayTicks)
        {
            var entity = new ThrownItemEntity
            {
                EntityId = _nextEntityId++,
                Stack = stack,
                Position = position,
                VelX = velX,
                VelY = velY,
                VelZ = velZ,
                PickupDelayTicks = pickupDelayTicks
            };

            _thrownItems.Add(entity);
            _eventQueue.Enqueue(new EntitySpawnedEvent(
                entity.EntityId,
                "thrown_item",
                entity.Position,
                entity.Stack));

            return entity;
        }

        public void Tick(PlayerEntity player)
        {
            if (_thrownItems.Count == 0)
                return;

            const double dt = 0.05; // 20 TPS
            WorldEntityPos playerTarget = new(
                player.Position.X,
                player.Position.Y + VoxelPhysicsEngine.PlayerHeight * 0.5,
                player.Position.Z);

            for (int i = _thrownItems.Count - 1; i >= 0; i--)
            {
                ThrownItemEntity item = _thrownItems[i];
                item.AgeTicks++;

                if (item.AgeTicks >= ThrownItemEntity.DefaultMaxAgeTicks || item.Stack.IsEmpty)
                {
                    RemoveEntityAt(i);
                    continue;
                }

                if (item.PickupDelayTicks > 0)
                    item.PickupDelayTicks--;

                WorldEntityPos prevPos = item.Position;

                // Magnetic attraction toward alive player
                if (item.CanBePickedUp && !player.IsDead)
                {
                    double dx = playerTarget.X - item.Position.X;
                    double dy = playerTarget.Y - item.Position.Y;
                    double dz = playerTarget.Z - item.Position.Z;
                    double distSq = dx * dx + dy * dy + dz * dz;

                    if (distSq <= PickupRadius * PickupRadius)
                    {
                        ItemStack remainder = player.Inventory.AddItem(item.Stack, _items);
                        if (remainder.IsEmpty)
                        {
                            RemoveEntityAt(i);
                            _eventQueue.Enqueue(new InventoryUpdatedEvent(
                                (ItemStack[])player.Inventory.Slots.Clone(),
                                player.CursorStack,
                                player.SelectedHotbarSlot));
                            continue;
                        }

                        if (remainder.Count != item.Stack.Count)
                        {
                            item.Stack = remainder;
                            _eventQueue.Enqueue(new InventoryUpdatedEvent(
                                (ItemStack[])player.Inventory.Slots.Clone(),
                                player.CursorStack,
                                player.SelectedHotbarSlot));
                        }
                    }
                    else if (distSq <= MagnetRadius * MagnetRadius && distSq > 1e-6)
                    {
                        double dist = System.Math.Sqrt(distSq);
                        item.VelX += (dx / dist) * MagnetAcceleration * dt;
                        item.VelY += (dy / dist) * MagnetAcceleration * dt;
                        item.VelZ += (dz / dist) * MagnetAcceleration * dt;
                    }
                }

                StepItemPhysics(item, dt);

                double movedSq =
                    (item.Position.X - prevPos.X) * (item.Position.X - prevPos.X) +
                    (item.Position.Y - prevPos.Y) * (item.Position.Y - prevPos.Y) +
                    (item.Position.Z - prevPos.Z) * (item.Position.Z - prevPos.Z);

                if (movedSq > 1e-6)
                {
                    _eventQueue.Enqueue(new EntityMovedEvent(item.EntityId, item.Position));
                }
            }

            TryMergeClusteredItemsIntoPouch();
        }

        private void StepItemPhysics(ThrownItemEntity item, double dt)
        {
            item.VelY -= GravityPerSecond * dt;

            double nextX = item.Position.X + item.VelX * dt;
            double nextY = item.Position.Y + item.VelY * dt;
            double nextZ = item.Position.Z + item.VelZ * dt;

            // Horizontal X collision
            if (IsSolidAt(nextX, item.Position.Y + 0.1, item.Position.Z))
            {
                item.VelX = 0;
                nextX = item.Position.X;
            }

            // Horizontal Z collision
            if (IsSolidAt(nextX, item.Position.Y + 0.1, nextZ))
            {
                item.VelZ = 0;
                nextZ = item.Position.Z;
            }

            // Vertical Y collision
            if (item.VelY < 0 && IsSolidAt(nextX, nextY, nextZ))
            {
                item.VelY = 0;
                item.IsGrounded = true;
                nextY = System.Math.Floor(nextY) + 1.0;
            }
            else if (item.VelY > 0 && IsSolidAt(nextX, nextY + 0.25, nextZ))
            {
                item.VelY = 0;
                nextY = item.Position.Y;
            }
            else
            {
                item.IsGrounded = false;
            }

            double damping = item.IsGrounded ? GroundFriction : AirDrag;
            item.VelX *= damping;
            item.VelZ *= damping;

            item.Position = new WorldEntityPos(nextX, nextY, nextZ);
        }

        private bool IsSolidAt(double x, double y, double z)
        {
            var pos = new WorldBlockPos(
                (long)System.Math.Floor(x),
                (long)System.Math.Floor(y),
                (long)System.Math.Floor(z));

            uint voxel = _world.GetVoxel(pos);
            uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);
            if (runtimeId == CoreBlocks.AirRuntimeId)
                return false;

            return _world.BlockRegistry.Get(runtimeId).IsSolid;
        }

        private void TryMergeClusteredItemsIntoPouch()
        {
            if (OnMergeToPouch == null || _thrownItems.Count <= _world.Rules.PouchMergeThresholdCount)
                return;

            double radius = _world.Rules.PouchMergeRadiusBlocks;
            double radiusSq = radius * radius;
            int threshold = _world.Rules.PouchMergeThresholdCount;

            for (int i = 0; i < _thrownItems.Count; i++)
            {
                ThrownItemEntity anchor = _thrownItems[i];
                if (!anchor.IsGrounded)
                    continue;

                var clusterIndices = new List<int> { i };

                for (int j = i + 1; j < _thrownItems.Count; j++)
                {
                    ThrownItemEntity other = _thrownItems[j];
                    double dx = other.Position.X - anchor.Position.X;
                    double dy = other.Position.Y - anchor.Position.Y;
                    double dz = other.Position.Z - anchor.Position.Z;

                    if (dx * dx + dy * dy + dz * dz <= radiusSq)
                    {
                        clusterIndices.Add(j);
                    }
                }

                if (clusterIndices.Count > threshold)
                {
                    var stacks = new List<ItemStack>(clusterIndices.Count);
                    for (int k = clusterIndices.Count - 1; k >= 0; k--)
                    {
                        int idx = clusterIndices[k];
                        stacks.Add(_thrownItems[idx].Stack);
                        RemoveEntityAt(idx);
                    }

                    OnMergeToPouch.Invoke(_world, anchor.Position, stacks);
                    return;
                }
            }
        }

        private void RemoveEntityAt(int index)
        {
            int id = _thrownItems[index].EntityId;
            _thrownItems.RemoveAt(index);
            _eventQueue.Enqueue(new EntityRemovedEvent(id));
        }
    }
}
