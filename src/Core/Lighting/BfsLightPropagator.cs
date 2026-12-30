using System;
using System.Collections.Generic;
using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Core.Lighting;

public sealed class BfsLightPropagator
{
    public readonly record struct LightNode(long X, long Y, long Z, byte Level);

    private static readonly (int dx, int dy, int dz)[] Directions =
    {
        (1, 0, 0), (-1, 0, 0),
        (0, 1, 0), (0, -1, 0),
        (0, 0, 1), (0, 0, -1)
    };

    public void PropagateSkyLight(WorldInstance world, Queue<LightNode> queue)
    {
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();

            for (int i = 0; i < 6; i++)
            {
                var (dx, dy, dz) = Directions[i];
                var nPos = new WorldBlockPos(node.X + dx, node.Y + dy, node.Z + dz);

                if (!world.TryGetChunk(nPos.ChunkCoord, out var chunk) || chunk == null)
                    continue;

                uint voxel = chunk.GetVoxel(nPos.LocalX, nPos.LocalY, nPos.LocalZ);
                var def = world.BlockRegistry.Get(Chunk3D.ExtractRuntimeId(voxel));
                if (def.LightOpacity >= 15)
                    continue;

                byte attenuation = def.LightOpacity == 0 && dy == -1 && node.Level == 15 ? (byte)0 : System.Math.Max((byte)1, def.LightOpacity);
                if (node.Level <= attenuation)
                    continue;

                byte newLevel = (byte)(node.Level - attenuation);
                if (newLevel > world.GetSkyLight(nPos))
                {
                    byte blockLight = world.GetBlockLight(nPos);
                    world.SetRawLight(nPos, (byte)((newLevel << 4) | (blockLight & 0x0F)));
                    queue.Enqueue(new LightNode(nPos.X, nPos.Y, nPos.Z, newLevel));
                }
            }
        }
    }

    public void PropagateBlockLight(WorldInstance world, Queue<LightNode> queue)
    {
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();

            for (int i = 0; i < 6; i++)
            {
                var (dx, dy, dz) = Directions[i];
                var nPos = new WorldBlockPos(node.X + dx, node.Y + dy, node.Z + dz);

                if (!world.TryGetChunk(nPos.ChunkCoord, out var chunk) || chunk == null)
                    continue;

                uint voxel = chunk.GetVoxel(nPos.LocalX, nPos.LocalY, nPos.LocalZ);
                var def = world.BlockRegistry.Get(Chunk3D.ExtractRuntimeId(voxel));
                if (def.LightOpacity >= 15)
                    continue;

                byte attenuation = System.Math.Max((byte)1, def.LightOpacity);
                if (node.Level <= attenuation)
                    continue;

                byte newLevel = (byte)(node.Level - attenuation);
                if (newLevel > world.GetBlockLight(nPos))
                {
                    byte skyLight = world.GetSkyLight(nPos);
                    world.SetRawLight(nPos, (byte)((skyLight << 4) | (newLevel & 0x0F)));
                    queue.Enqueue(new LightNode(nPos.X, nPos.Y, nPos.Z, newLevel));
                }
            }
        }
    }

    public void RemoveSkyLight(WorldInstance world, WorldBlockPos startPos, byte oldSkyLight)
    {
        var removalQueue = new Queue<LightNode>();
        var borderCandidates = new HashSet<WorldBlockPos>();

        world.SetRawLight(startPos, (byte)(world.GetBlockLight(startPos) & 0x0F));
        removalQueue.Enqueue(new LightNode(startPos.X, startPos.Y, startPos.Z, oldSkyLight));

        while (removalQueue.Count > 0)
        {
            var node = removalQueue.Dequeue();

            for (int i = 0; i < 6; i++)
            {
                var (dx, dy, dz) = Directions[i];
                var nPos = new WorldBlockPos(node.X + dx, node.Y + dy, node.Z + dz);

                if (!world.TryGetChunk(nPos.ChunkCoord, out _))
                    continue;

                byte nSky = world.GetSkyLight(nPos);
                if (nSky == 0)
                    continue;

                bool isUnderBlockedSunlight = (dy == -1 && node.Level == 15);

                if (isUnderBlockedSunlight || nSky < node.Level)
                {
                    world.SetRawLight(nPos, (byte)(world.GetBlockLight(nPos) & 0x0F));
                    removalQueue.Enqueue(new LightNode(nPos.X, nPos.Y, nPos.Z, nSky));
                }
                else
                {
                    // Запоминаем как кандидата на границу освещения, но проверим ПОСЛЕ полной очистки
                    borderCandidates.Add(nPos);
                }
            }
        }

        var refillQueue = new Queue<LightNode>();
        foreach (var candPos in borderCandidates)
        {
            byte remainingSky = world.GetSkyLight(candPos);
            if (remainingSky > 0)
            {
                refillQueue.Enqueue(new LightNode(candPos.X, candPos.Y, candPos.Z, remainingSky));
            }
        }

        PropagateSkyLight(world, refillQueue);
    }

    public void RemoveBlockLight(WorldInstance world, WorldBlockPos startPos, byte oldBlockLight)
    {
        var removalQueue = new Queue<LightNode>();
        var borderCandidates = new HashSet<WorldBlockPos>();

        world.SetRawLight(startPos, (byte)(world.GetSkyLight(startPos) << 4));
        removalQueue.Enqueue(new LightNode(startPos.X, startPos.Y, startPos.Z, oldBlockLight));

        while (removalQueue.Count > 0)
        {
            var node = removalQueue.Dequeue();

            for (int i = 0; i < 6; i++)
            {
                var (dx, dy, dz) = Directions[i];
                var nPos = new WorldBlockPos(node.X + dx, node.Y + dy, node.Z + dz);

                if (!world.TryGetChunk(nPos.ChunkCoord, out _))
                    continue;

                byte nBlock = world.GetBlockLight(nPos);
                if (nBlock == 0)
                    continue;

                if (nBlock < node.Level)
                {
                    world.SetRawLight(nPos, (byte)(world.GetSkyLight(nPos) << 4));
                    removalQueue.Enqueue(new LightNode(nPos.X, nPos.Y, nPos.Z, nBlock));
                }
                else
                {
                    borderCandidates.Add(nPos);
                }
            }
        }

        var refillQueue = new Queue<LightNode>();
        foreach (var candPos in borderCandidates)
        {
            byte remainingBlock = world.GetBlockLight(candPos);
            if (remainingBlock > 0)
            {
                refillQueue.Enqueue(new LightNode(candPos.X, candPos.Y, candPos.Z, remainingBlock));
            }
        }

        PropagateBlockLight(world, refillQueue);
    }
}
