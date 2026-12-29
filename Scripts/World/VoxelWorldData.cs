using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public struct VoxelHit
    {
        public bool IsHit;
        public Vector3I BlockPos;
        public Vector3I Normal;
        public byte BlockId;
    }

    public sealed class VoxelWorldData
    {
        public int WorldSeed { get; set; }
        
        public ConcurrentDictionary<Vector2I, byte[]> ChunkVoxels { get; } = new ConcurrentDictionary<Vector2I, byte[]>();
        public Dictionary<Vector3I, byte> ModifiedBlocks { get; } = new Dictionary<Vector3I, byte>();
        
        private readonly Dictionary<Vector3I, double> _dirtGrowQueue = new Dictionary<Vector3I, double>();

        public static Vector2I WorldToChunkCoord(int wx, int wz)
        {
            return new Vector2I(Mathf.FloorToInt((float)wx / ItemRegistry.ChunkSize), Mathf.FloorToInt((float)wz / ItemRegistry.ChunkSize));
        }

        public byte[] GetChunkVoxels(Vector2I chunkCoord)
        {
            return ChunkVoxels.TryGetValue(chunkCoord, out var v) ? v : null;
        }

        public byte GetVoxel(int wx, int wy, int wz)
        {
            if (wy < 0 || wy >= ItemRegistry.ChunkHeight) return 0;
            
            int x = Mathf.FloorToInt(wx);
            int z = Mathf.FloorToInt(wz);
            
            Vector2I chunkCoord = WorldToChunkCoord(x, z);
            byte[] v = ChunkVoxels.TryGetValue(chunkCoord, out var voxels) ? voxels : null;
            if (v == null) return 0;
            
            int lx = ((x % ItemRegistry.ChunkSize) + ItemRegistry.ChunkSize) % ItemRegistry.ChunkSize;
            int lz = ((z % ItemRegistry.ChunkSize) + ItemRegistry.ChunkSize) % ItemRegistry.ChunkSize;
            
            int voxelIndex = TerrainGenerator.VoxelIndex(lx, wy, lz);
            return v[voxelIndex];
        }

        public List<Vector2I> SetVoxel(int wx, int wy, int wz, byte voxelValue)
        {
            if (wy < 0 || wy >= ItemRegistry.ChunkHeight) return new List<Vector2I>();
            
            int x = Mathf.FloorToInt(wx);
            int z = Mathf.FloorToInt(wz);
            
            Vector2I chunkCoord = WorldToChunkCoord(x, z);
            byte[] v = ChunkVoxels.TryGetValue(chunkCoord, out var voxels) ? voxels : null;
            if (v == null) return new List<Vector2I>();
            
            int lx = ((x % ItemRegistry.ChunkSize) + ItemRegistry.ChunkSize) % ItemRegistry.ChunkSize;
            int lz = ((z % ItemRegistry.ChunkSize) + ItemRegistry.ChunkSize) % ItemRegistry.ChunkSize;
            
            int voxelIndex = TerrainGenerator.VoxelIndex(lx, wy, lz);
            v[voxelIndex] = voxelValue;
            
            Vector3I blockPos = new Vector3I(x, wy, z);
            ModifiedBlocks[blockPos] = voxelValue;
            
            List<Vector2I> dirtyChunks = new List<Vector2I>();
            dirtyChunks.Add(chunkCoord);
            
            if (lx == 0)
            {
                dirtyChunks.Add(new Vector2I(chunkCoord.X - 1, chunkCoord.Y));
            }
            else if (lx == ItemRegistry.ChunkSize - 1)
            {
                dirtyChunks.Add(new Vector2I(chunkCoord.X + 1, chunkCoord.Y));
            }
            
            if (lz == 0)
            {
                dirtyChunks.Add(new Vector2I(chunkCoord.X, chunkCoord.Y - 1));
            }
            else if (lz == ItemRegistry.ChunkSize - 1)
            {
                dirtyChunks.Add(new Vector2I(chunkCoord.X, chunkCoord.Y + 1));
            }
            
            return dirtyChunks;
        }

        public void ClearAll()
        {
            ChunkVoxels.Clear();
            _dirtGrowQueue.Clear();
        }

        public void EnqueueDirtGrow(int wx, int wy, int wz, double nowSeconds)
        {
            if (wy >= 0 && wy < ItemRegistry.ChunkHeight - 1)
            {
                byte blockId = GetVoxel(wx, wy, wz);
                if (ItemRegistry.BaseBlockId(blockId) == 2 && GetVoxel(wx, wy + 1, wz) == 0)
                {
                    _dirtGrowQueue[new Vector3I(wx, wy, wz)] = nowSeconds + 5.0;
                }
            }
        }

        public void RemoveDirtGrow(Vector3I pos)
        {
            _dirtGrowQueue.Remove(pos);
        }

        public List<Vector2I> ProcessDirtGrowQueue(double nowSeconds)
        {
            List<Vector2I> dirtyChunks = new List<Vector2I>();
            if (_dirtGrowQueue.Count == 0) return dirtyChunks;

            List<Vector3I> expired = null;
            foreach (var kvp in _dirtGrowQueue)
            {
                if (nowSeconds >= kvp.Value)
                {
                    expired ??= new List<Vector3I>();
                    expired.Add(kvp.Key);
                }
            }

            if (expired != null)
            {
                foreach (var pos in expired)
                {
                    _dirtGrowQueue.Remove(pos);
                    byte blockId = GetVoxel(pos.X, pos.Y, pos.Z);
                    if (ItemRegistry.BaseBlockId(blockId) == 2 && GetVoxel(pos.X, pos.Y + 1, pos.Z) == 0)
                    {
                        dirtyChunks.AddRange(SetVoxel(pos.X, pos.Y, pos.Z, ItemRegistry.PackVoxel(1)));
                    }
                }
            }

            return dirtyChunks;
        }

        public bool CheckCollision(Vector3 pos)
        {
            int minX = Mathf.FloorToInt(pos.X - 0.3f);
            int maxX = Mathf.FloorToInt(pos.X + 0.3f);
            int minY = Mathf.FloorToInt(pos.Y - 1.6f);
            int maxY = Mathf.FloorToInt(pos.Y + 0.2f);
            int minZ = Mathf.FloorToInt(pos.Z - 0.3f);
            int maxZ = Mathf.FloorToInt(pos.Z + 0.3f);
            
            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        if (GetVoxel(x, y, z) != 0)
                        {
                            return true;
                        }
                    }
                }
            }
            
            return false;
        }

        public VoxelHit RaycastVoxel(Vector3 origin, Vector3 forwardDir, float maxDistance = 6.5f)
        {
            int x = Mathf.FloorToInt(origin.X);
            int y = Mathf.FloorToInt(origin.Y);
            int z = Mathf.FloorToInt(origin.Z);
            
            int sX = forwardDir.X > 0 ? 1 : -1;
            int sY = forwardDir.Y > 0 ? 1 : -1;
            int sZ = forwardDir.Z > 0 ? 1 : -1;
            
            float dX = forwardDir.X != 0 ? Mathf.Abs(1.0f / forwardDir.X) : float.PositiveInfinity;
            float dY = forwardDir.Y != 0 ? Mathf.Abs(1.0f / forwardDir.Y) : float.PositiveInfinity;
            float dZ = forwardDir.Z != 0 ? Mathf.Abs(1.0f / forwardDir.Z) : float.PositiveInfinity;
            
            float mX = forwardDir.X > 0 ? (x + 1 - origin.X) * dX : (origin.X - x) * dX;
            float mY = forwardDir.Y > 0 ? (y + 1 - origin.Y) * dY : (origin.Y - y) * dY;
            float mZ = forwardDir.Z > 0 ? (z + 1 - origin.Z) * dZ : (origin.Z - z) * dZ;
            
            int[] normal = new int[3];
            float dist = 0;
            
            while (dist <= maxDistance)
            {
                byte rawVoxel = GetVoxel(x, y, z);
                if (rawVoxel != 0)
                {
                    VoxelHit hit = new VoxelHit
                    {
                        IsHit = true,
                        BlockPos = new Vector3I(x, y, z),
                        Normal = new Vector3I(normal[0], normal[1], normal[2]),
                        BlockId = ItemRegistry.BaseBlockId(rawVoxel)
                    };
                    return hit;
                }
                
                if (mX < mY && mX < mZ)
                {
                    x += sX;
                    dist = mX;
                    mX += dX;
                    normal[0] = -sX;
                    normal[1] = 0;
                    normal[2] = 0;
                }
                else if (mY < mZ)
                {
                    y += sY;
                    dist = mY;
                    mY += dY;
                    normal[0] = 0;
                    normal[1] = -sY;
                    normal[2] = 0;
                }
                else
                {
                    z += sZ;
                    dist = mZ;
                    mZ += dZ;
                    normal[0] = 0;
                    normal[1] = 0;
                    normal[2] = -sZ;
                }
            }
            
            return new VoxelHit { IsHit = false };
        }
    }
}