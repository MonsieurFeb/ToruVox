using System;
using System.Collections.Generic;
using ToruVox.Core.Blocks;
using ToruVox.Core.Containers;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Registries;

namespace ToruVox.Core.World
{
    /// <summary>
    /// Thread-safe container of loaded columns, cubic chunks, block entities, and world rules.
    /// </summary>
    public sealed class WorldInstance : IBlockAccessor
    {
        public int Seed { get; }
        public Registry<BlockDefinition> BlockRegistry { get; }
        public Registry<ItemDefinition> ItemRegistry { get; }
        public WorldRules Rules { get; } = new WorldRules();
        public WorldTime Time { get; } = new WorldTime();

        private readonly Dictionary<ChunkCoord3D, Chunk3D> _chunks;
        private readonly Dictionary<(int Cx, int Cz), ChunkColumn> _columns;

        public WorldInstance(
            int seed,
            Registry<BlockDefinition> blockRegistry,
            Registry<ItemDefinition> itemRegistry)
        {
            Seed = seed;
            BlockRegistry = blockRegistry;
            ItemRegistry = itemRegistry;
            _chunks = new Dictionary<ChunkCoord3D, Chunk3D>();
            _columns = new Dictionary<(int Cx, int Cz), ChunkColumn>();
        }

        public bool TryGetColumn(int cx, int cz, out ChunkColumn? column)
        {
            return _columns.TryGetValue((cx, cz), out column);
        }

        public void AddColumn(ChunkColumn column)
        {
            _columns[(column.Cx, column.Cz)] = column;
        }

        public bool TryGetChunk(ChunkCoord3D coord, out Chunk3D? chunk)
        {
            return _chunks.TryGetValue(coord, out chunk);
        }

        public void AddChunk(Chunk3D chunk)
        {
            _chunks[chunk.Coord] = chunk;
        }

        public bool RemoveChunk(ChunkCoord3D coord)
        {
            if (_chunks.Remove(coord, out Chunk3D? removedChunk))
            {
                foreach (BlockEntity entity in removedChunk.BlockEntities.Values)
                {
                    entity.OnRemoved(this);
                }
                removedChunk.BlockEntities.Clear();
                return true;
            }

            return false;
        }

        public IEnumerable<ChunkCoord3D> LoadedChunkCoords => _chunks.Keys;

        public IEnumerable<Chunk3D> LoadedChunks => _chunks.Values;

        public uint GetVoxel(WorldBlockPos pos)
        {
            var chunkCoord = pos.ChunkCoord;
            if (!_chunks.TryGetValue(chunkCoord, out var chunk))
            {
                return CoreBlocks.AirRuntimeId;
            }

            return chunk.GetVoxel(pos.LocalX, pos.LocalY, pos.LocalZ);
        }

        public bool SetVoxel(WorldBlockPos pos, uint voxel)
        {
            var chunkCoord = pos.ChunkCoord;
            if (!_chunks.TryGetValue(chunkCoord, out var chunk))
            {
                return false;
            }

            uint previousVoxel = chunk.GetVoxel(pos.LocalX, pos.LocalY, pos.LocalZ);
            chunk.SetVoxel(pos.LocalX, pos.LocalY, pos.LocalZ, voxel);
            chunk.IsDirty = true;

            // Remove attached BlockEntity if the block type changed
            if (Chunk3D.ExtractRuntimeId(previousVoxel) != Chunk3D.ExtractRuntimeId(voxel))
            {
                RemoveBlockEntity(pos);
            }

            return true;
        }

        public BlockEntity? GetBlockEntity(WorldBlockPos pos)
        {
            if (!_chunks.TryGetValue(pos.ChunkCoord, out Chunk3D? chunk))
            {
                return null;
            }

            return chunk.GetBlockEntity(pos.LocalX, pos.LocalY, pos.LocalZ);
        }

        public void SetBlockEntity(WorldBlockPos pos, BlockEntity entity)
        {
            if (!_chunks.TryGetValue(pos.ChunkCoord, out Chunk3D? chunk))
            {
                return;
            }

            if (chunk.RemoveBlockEntity(pos.LocalX, pos.LocalY, pos.LocalZ, out BlockEntity? existing))
            {
                existing?.OnRemoved(this);
            }

            chunk.SetBlockEntity(pos.LocalX, pos.LocalY, pos.LocalZ, entity);
        }

        public bool RemoveBlockEntity(WorldBlockPos pos)
        {
            if (!_chunks.TryGetValue(pos.ChunkCoord, out Chunk3D? chunk))
            {
                return false;
            }

            if (chunk.RemoveBlockEntity(pos.LocalX, pos.LocalY, pos.LocalZ, out BlockEntity? removed))
            {
                removed?.OnRemoved(this);
                return true;
            }

            return false;
        }

        public byte GetRawLight(WorldBlockPos pos)
        {
            var chunkCoord = pos.ChunkCoord;
            if (!_chunks.TryGetValue(chunkCoord, out var chunk))
            {
                return 0;
            }

            return chunk.GetRawLight(pos.LocalX, pos.LocalY, pos.LocalZ);
        }

        public byte GetSkyLight(WorldBlockPos pos)
        {
            var chunkCoord = pos.ChunkCoord;
            if (!_chunks.TryGetValue(chunkCoord, out var chunk))
            {
                return 15;
            }

            return chunk.GetSkyLight(pos.LocalX, pos.LocalY, pos.LocalZ);
        }

        public byte GetBlockLight(WorldBlockPos pos)
        {
            var chunkCoord = pos.ChunkCoord;
            if (!_chunks.TryGetValue(chunkCoord, out var chunk))
            {
                return 0;
            }

            return chunk.GetBlockLight(pos.LocalX, pos.LocalY, pos.LocalZ);
        }

        public void SetRawLight(WorldBlockPos pos, byte rawLight)
        {
            var chunkCoord = pos.ChunkCoord;
            if (!_chunks.TryGetValue(chunkCoord, out var chunk))
            {
                return;
            }

            chunk.SetRawLight(pos.LocalX, pos.LocalY, pos.LocalZ, rawLight);
            chunk.IsDirty = true;
        }

        public bool AreAllNeighborsLoaded(ChunkCoord3D coord)
        {
            if (!_chunks.ContainsKey(coord))
            {
                return false;
            }

            foreach (var neighbor in coord.GetAllNeighbors())
            {
                if (!_chunks.ContainsKey(neighbor))
                {
                    return false;
                }
            }

            return true;
        }

        public ChunkSnapshot CreateSnapshot(ChunkCoord3D coord)
        {
            var snapshot = new ChunkSnapshot(coord);

            for (int dx = -1; dx <= 1; dx++)
            {
                int pxStart = dx == -1 ? 0 : (dx == 0 ? 1 : 17);
                int pxEnd   = dx == -1 ? 0 : (dx == 0 ? 16 : 17);
                int lxOffset = dx == -1 ? 15 : (dx == 0 ? -1 : -17);

                for (int dy = -1; dy <= 1; dy++)
                {
                    int pyStart = dy == -1 ? 0 : (dy == 0 ? 1 : 17);
                    int pyEnd   = dy == -1 ? 0 : (dy == 0 ? 16 : 17);
                    int lyOffset = dy == -1 ? 15 : (dy == 0 ? -1 : -17);

                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int pzStart = dz == -1 ? 0 : (dz == 0 ? 1 : 17);
                        int pzEnd   = dz == -1 ? 0 : (dz == 0 ? 16 : 17);
                        int lzOffset = dz == -1 ? 15 : (dz == 0 ? -1 : -17);

                        var targetCoord = new ChunkCoord3D(coord.Cx + dx, coord.Cy + dy, coord.Cz + dz);
                        if (!_chunks.TryGetValue(targetCoord, out var targetChunk))
                        {
                            byte defaultRawLight = 0xF0;

                            for (int px = pxStart; px <= pxEnd; px++)
                            {
                                for (int py = pyStart; py <= pyEnd; py++)
                                {
                                    for (int pz = pzStart; pz <= pzEnd; pz++)
                                    {
                                        snapshot.SetVoxel(px, py, pz, 0);
                                        snapshot.SetRawLight(px, py, pz, defaultRawLight);
                                    }
                                }
                            }
                        }
                        else
                        {
                            for (int px = pxStart; px <= pxEnd; px++)
                            {
                                int lx = px + lxOffset;
                                for (int py = pyStart; py <= pyEnd; py++)
                                {
                                    int ly = py + lyOffset;
                                    for (int pz = pzStart; pz <= pzEnd; pz++)
                                    {
                                        snapshot.SetVoxel(px, py, pz, targetChunk.GetVoxel(lx, ly, pz + lzOffset));
                                        snapshot.SetRawLight(px, py, pz, targetChunk.GetRawLight(lx, ly, pz + lzOffset));
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return snapshot;
        }
    }
}
