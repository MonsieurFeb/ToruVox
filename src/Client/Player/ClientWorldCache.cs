using System.Collections.Generic;
using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Client.Player;

// Client-side voxel cache of loaded chunks for instant raycasting and collision
public sealed class ClientWorldCache
{
    private readonly Dictionary<ChunkCoord3D, uint[]> _chunks = new();
    public bool IsChunkLoaded(ChunkCoord3D coord) => _chunks.ContainsKey(coord);

    public void UpdateFromSnapshot(ChunkSnapshot snapshot)
    {
        if (!_chunks.TryGetValue(snapshot.Coord, out var blocks))
        {
            blocks = new uint[4096];
            _chunks[snapshot.Coord] = blocks;
        }
        for (int ly = 0; ly < 16; ly++)
            for (int lz = 0; lz < 16; lz++)
                for (int lx = 0; lx < 16; lx++)
                    blocks[lx + lz * 16 + ly * 256] = snapshot.GetVoxel(lx + 1, ly + 1, lz + 1);
    }

    public void SetBlockLocal(WorldBlockPos pos, uint voxel)
    {
        if (_chunks.TryGetValue(pos.ChunkCoord, out var blocks))
            blocks[pos.LocalX + pos.LocalZ * 16 + pos.LocalY * 256] = voxel;
    }

    public void RemoveChunk(ChunkCoord3D coord) => _chunks.Remove(coord);

    public uint GetVoxel(WorldBlockPos pos)
    {
        return _chunks.TryGetValue(pos.ChunkCoord, out var blocks)
            ? blocks[pos.LocalX + pos.LocalZ * 16 + pos.LocalY * 256]
            : 0u;
    }
}