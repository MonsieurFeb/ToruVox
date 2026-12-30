using System;
using System.Collections.Generic;
using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Core.Lighting;

public sealed class LightEngine3D
{
    private readonly BfsLightPropagator _propagator = new();

    private static readonly (int dx, int dy, int dz)[] Directions =
    {
        (1, 0, 0), (-1, 0, 0),
        (0, 1, 0), (0, -1, 0),
        (0, 0, 1), (0, 0, -1)
    };

    public void OnChunkGenerated(Chunk3D chunk, ChunkColumn column, WorldInstance world)
    {
        var skyQueue = new Queue<BfsLightPropagator.LightNode>();
        var blockQueue = new Queue<BfsLightPropagator.LightNode>();

        long baseX = chunk.Coord.Cx * 16L;
        long baseY = chunk.Coord.Cy * 16L;
        long baseZ = chunk.Coord.Cz * 16L;

        for (int lx = 0; lx < 16; lx++)
        {
            for (int lz = 0; lz < 16; lz++)
            {
                long surfaceY = column.GetSurfaceHeight(lx, lz);
                for (int ly = 0; ly < 16; ly++)
                {
                    long wx = baseX + lx;
                    long wy = baseY + ly;
                    long wz = baseZ + lz;

                    uint voxel = chunk.GetVoxel(lx, ly, lz);
                    var def = world.BlockRegistry.Get(Chunk3D.ExtractRuntimeId(voxel));

                    if (wy > surfaceY && def.LightOpacity == 0)
                    {
                        chunk.SetSkyLight(lx, ly, lz, 15);
                        skyQueue.Enqueue(new BfsLightPropagator.LightNode(wx, wy, wz, 15));
                    }

                    if (def.LightEmission > 0)
                    {
                        chunk.SetBlockLight(lx, ly, lz, def.LightEmission);
                        blockQueue.Enqueue(new BfsLightPropagator.LightNode(wx, wy, wz, def.LightEmission));
                    }

                    // Проверяем соседей за границами чанка (независимо по каждой оси для рёбер и углов)
                    if (lx == 0) EnqueueBorderNeighbor(world, wx - 1, wy, wz, skyQueue, blockQueue);
                    else if (lx == 15) EnqueueBorderNeighbor(world, wx + 1, wy, wz, skyQueue, blockQueue);

                    if (ly == 0) EnqueueBorderNeighbor(world, wx, wy - 1, wz, skyQueue, blockQueue);
                    else if (ly == 15) EnqueueBorderNeighbor(world, wx, wy + 1, wz, skyQueue, blockQueue);

                    if (lz == 0) EnqueueBorderNeighbor(world, wx, wy, wz - 1, skyQueue, blockQueue);
                    else if (lz == 15) EnqueueBorderNeighbor(world, wx, wy, wz + 1, skyQueue, blockQueue);
                }
            }
        }

        _propagator.PropagateSkyLight(world, skyQueue);
        _propagator.PropagateBlockLight(world, blockQueue);
    }

    private static void EnqueueBorderNeighbor(
        WorldInstance world, long nx, long ny, long nz,
        Queue<BfsLightPropagator.LightNode> skyQueue,
        Queue<BfsLightPropagator.LightNode> blockQueue)
    {
        var nPos = new WorldBlockPos(nx, ny, nz);
        if (!world.TryGetChunk(nPos.ChunkCoord, out _))
            return;

        byte nSky = world.GetSkyLight(nPos);
        if (nSky > 1)
            skyQueue.Enqueue(new BfsLightPropagator.LightNode(nx, ny, nz, nSky));

        byte nBlock = world.GetBlockLight(nPos);
        if (nBlock > 1)
            blockQueue.Enqueue(new BfsLightPropagator.LightNode(nx, ny, nz, nBlock));
    }

    public void OnBlockChanged(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel)
    {
        byte oldSky = world.GetSkyLight(pos);
        byte oldBlock = world.GetBlockLight(pos);

        world.SetRawLight(pos, 0);

        if (oldSky > 0)
            _propagator.RemoveSkyLight(world, pos, oldSky);

        if (oldBlock > 0)
            _propagator.RemoveBlockLight(world, pos, oldBlock);

        var newDef = world.BlockRegistry.Get(Chunk3D.ExtractRuntimeId(newVoxel));
        if (newDef.LightEmission > 0)
        {
            byte curSky = world.GetSkyLight(pos);
            world.SetRawLight(pos, (byte)((curSky << 4) | (newDef.LightEmission & 0x0F)));
            var emitQueue = new Queue<BfsLightPropagator.LightNode>();
            emitQueue.Enqueue(new BfsLightPropagator.LightNode(pos.X, pos.Y, pos.Z, newDef.LightEmission));
            _propagator.PropagateBlockLight(world, emitQueue);
        }

        var skyQueue = new Queue<BfsLightPropagator.LightNode>();
        var blockQueue = new Queue<BfsLightPropagator.LightNode>();

        for (int i = 0; i < 6; i++)
        {
            var (dx, dy, dz) = Directions[i];
            var nPos = new WorldBlockPos(pos.X + dx, pos.Y + dy, pos.Z + dz);
            if (!world.TryGetChunk(nPos.ChunkCoord, out _))
                continue;

            byte nSky = world.GetSkyLight(nPos);
            if (nSky > 1)
                skyQueue.Enqueue(new BfsLightPropagator.LightNode(nPos.X, nPos.Y, nPos.Z, nSky));

            byte nBlock = world.GetBlockLight(nPos);
            if (nBlock > 1)
                blockQueue.Enqueue(new BfsLightPropagator.LightNode(nPos.X, nPos.Y, nPos.Z, nBlock));
        }

        _propagator.PropagateSkyLight(world, skyQueue);
        _propagator.PropagateBlockLight(world, blockQueue);

        // Помечаем текущий и все затронутые соседние чанки как грязные (учитывая рёбра и углы)
        MarkDirty(world, pos.ChunkCoord);
        if (pos.LocalX == 0) MarkDirty(world, new ChunkCoord3D(pos.ChunkCoord.Cx - 1, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz));
        else if (pos.LocalX == 15) MarkDirty(world, new ChunkCoord3D(pos.ChunkCoord.Cx + 1, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz));

        if (pos.LocalY == 0) MarkDirty(world, new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy - 1, pos.ChunkCoord.Cz));
        else if (pos.LocalY == 15) MarkDirty(world, new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy + 1, pos.ChunkCoord.Cz));

        if (pos.LocalZ == 0) MarkDirty(world, new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz - 1));
        else if (pos.LocalZ == 15) MarkDirty(world, new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz + 1));
    }

    private static void MarkDirty(WorldInstance world, ChunkCoord3D coord)
    {
        if (world.TryGetChunk(coord, out var chunk) && chunk != null)
            chunk.IsDirty = true;
    }
}
