using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.World;

namespace ToruVox.Base.Systems
{
    public sealed class WaterSimulationSystem
    {
        private readonly GameContentContext _context;
        private readonly uint _sourceId;
        private readonly uint _flowingId;

        private static readonly (int dx, int dz)[] HorizontalDirs =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1)
        };

        public WaterSimulationSystem(GameContentContext context)
        {
            _context = context;
            _sourceId = context.Blocks.GetRuntimeId("base:water_source");
            _flowingId = context.Blocks.GetRuntimeId("base:water_flowing");

            _context.OnBlockChanged += OnBlockChanged;
            _context.OnScheduledTick += OnScheduledTick;
        }

        public static uint EncodeWater(uint runtimeId, int level) => runtimeId | ((uint)(level & 0x7) << 20);

        public static int GetWaterLevel(uint voxel) => (int)((voxel >> 20) & 0x7);

        public static int GetEffectiveLevel(uint voxel, uint runtimeId, uint sourceId, uint flowingId)
        {
            if (runtimeId == sourceId)
                return 5;
            if (runtimeId == flowingId)
                return GetWaterLevel(voxel);
            return 0;
        }

        private void OnBlockChanged(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel)
        {
            uint runtimeId = Chunk3D.ExtractRuntimeId(newVoxel);
            if (runtimeId == _sourceId || runtimeId == _flowingId)
                _context.ScheduleBlockTick?.Invoke(pos, 5);

            var neighbors = new[]
            {
                pos.Offset(1, 0, 0),
                pos.Offset(-1, 0, 0),
                pos.Offset(0, 1, 0),
                pos.Offset(0, -1, 0),
                pos.Offset(0, 0, 1),
                pos.Offset(0, 0, -1)
            };

            foreach (var neighborPos in neighbors)
            {
                uint nId = Chunk3D.ExtractRuntimeId(world.GetVoxel(neighborPos));
                if (nId == _sourceId || nId == _flowingId)
                    _context.ScheduleBlockTick?.Invoke(neighborPos, 5);
            }
        }

        private void OnScheduledTick(WorldInstance world, WorldBlockPos pos)
        {
            uint voxel = world.GetVoxel(pos);
            uint runtimeId = Chunk3D.ExtractRuntimeId(voxel);

            if (runtimeId != _sourceId && runtimeId != _flowingId)
                return;

            int currentLevel = GetEffectiveLevel(voxel, runtimeId, _sourceId, _flowingId);

            // 1. Проверка питания для течения (flowing):
            // блок живёт только если сверху или сбоку есть сосед со строго более высоким уровнем
            if (runtimeId == _flowingId)
            {
                int maxFeederLevel = 0;

                uint upVoxel = world.GetVoxel(pos.Offset(0, 1, 0));
                uint upId = Chunk3D.ExtractRuntimeId(upVoxel);
                int upLevel = GetEffectiveLevel(upVoxel, upId, _sourceId, _flowingId);
                if (upLevel > maxFeederLevel)
                    maxFeederLevel = upLevel;

                foreach (var (dx, dz) in HorizontalDirs)
                {
                    uint nVoxel = world.GetVoxel(pos.Offset(dx, 0, dz));
                    uint nId = Chunk3D.ExtractRuntimeId(nVoxel);
                    int nLevel = GetEffectiveLevel(nVoxel, nId, _sourceId, _flowingId);
                    if (nLevel > maxFeederLevel)
                        maxFeederLevel = nLevel;
                }

                if (maxFeederLevel <= currentLevel)
                {
                    uint nextVoxel = currentLevel > 1 ? EncodeWater(_flowingId, currentLevel - 1) : 0u;
                    SetWaterBlock(world, pos, voxel, nextVoxel);

                    if (nextVoxel != 0)
                        _context.ScheduleBlockTick?.Invoke(pos, 5);

                    foreach (var (dx, dz) in HorizontalDirs)
                        _context.ScheduleBlockTick?.Invoke(pos.Offset(dx, 0, dz), 5);

                    _context.ScheduleBlockTick?.Invoke(pos.Offset(0, -1, 0), 5);
                    return;
                }
            }

            if (currentLevel <= 1)
                return;

            int nextLevel = currentLevel - 1;

            // 2. Поток вниз (без сброса уровня в 5 — общий хвост от источника не превышает 5 блоков)
            var downPos = pos.Offset(0, -1, 0);
            uint downVoxel = world.GetVoxel(downPos);
            uint downId = Chunk3D.ExtractRuntimeId(downVoxel);

            if (downId == 0 || (downId == _flowingId && GetWaterLevel(downVoxel) < nextLevel))
            {
                uint newDownVoxel = EncodeWater(_flowingId, nextLevel);
                SetWaterBlock(world, downPos, downVoxel, newDownVoxel);
                _context.ScheduleBlockTick?.Invoke(downPos, 5);
            }

            // 3. Поток в стороны (если под водой твёрдый блок)
            var belowDef = world.BlockRegistry.Get(downId);
            if (belowDef.IsSolid)
            {
                foreach (var (dx, dz) in HorizontalDirs)
                {
                    var nPos = pos.Offset(dx, 0, dz);
                    uint nVoxel = world.GetVoxel(nPos);
                    uint nId = Chunk3D.ExtractRuntimeId(nVoxel);

                    if (nId == 0 || (nId == _flowingId && GetWaterLevel(nVoxel) < nextLevel))
                    {
                        uint newVoxel = EncodeWater(_flowingId, nextLevel);
                        SetWaterBlock(world, nPos, nVoxel, newVoxel);
                        _context.ScheduleBlockTick?.Invoke(nPos, 5);
                    }
                }
            }
        }

        private void SetWaterBlock(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel)
        {
            world.SetVoxel(pos, newVoxel);
            _context.NotifyBlockChanged(world, pos, oldVoxel, newVoxel);

            if (world.TryGetChunk(pos.ChunkCoord, out var chunk) && chunk != null)
                chunk.IsDirty = true;
            if (pos.LocalX == 0 && world.TryGetChunk(pos.ChunkCoord with { Cx = pos.ChunkCoord.Cx - 1 }, out var cx0) && cx0 != null) cx0.IsDirty = true;
            if (pos.LocalX == 15 && world.TryGetChunk(pos.ChunkCoord with { Cx = pos.ChunkCoord.Cx + 1 }, out var cx1) && cx1 != null) cx1.IsDirty = true;
            if (pos.LocalY == 0 && world.TryGetChunk(pos.ChunkCoord with { Cy = pos.ChunkCoord.Cy - 1 }, out var cy0) && cy0 != null) cy0.IsDirty = true;
            if (pos.LocalY == 15 && world.TryGetChunk(pos.ChunkCoord with { Cy = pos.ChunkCoord.Cy + 1 }, out var cy1) && cy1 != null) cy1.IsDirty = true;
            if (pos.LocalZ == 0 && world.TryGetChunk(pos.ChunkCoord with { Cz = pos.ChunkCoord.Cz - 1 }, out var cz0) && cz0 != null) cz0.IsDirty = true;
            if (pos.LocalZ == 15 && world.TryGetChunk(pos.ChunkCoord with { Cz = pos.ChunkCoord.Cz + 1 }, out var cz1) && cz1 != null) cz1.IsDirty = true;
        }
    }
}
