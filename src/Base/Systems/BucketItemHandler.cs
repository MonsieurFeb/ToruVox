using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.World;

namespace ToruVox.Base.Systems
{
    public static class BucketItemHandler
    {
        public static bool TryUseBucket(GameContentContext context, WorldInstance world, WorldBlockPos hitBlockPos, WorldBlockPos normal, bool isFilledBucket)
        {
            if (isFilledBucket)
            {
                // Если ведро полное — ставим "base:water_source" в hitBlockPos.Offset(...)
                // если там 0 или "base:water_flowing"
                var targetPos = hitBlockPos.Offset((int)normal.X, (int)normal.Y, (int)normal.Z);
                uint targetVoxel = world.GetVoxel(targetPos);
                uint targetRuntimeId = Chunk3D.ExtractRuntimeId(targetVoxel);
                
                // Проверяем, что в целевой позиции либо воздух, либо текущая вода
                if (targetRuntimeId == 0 || context.Blocks.GetRuntimeId("base:water_flowing") == targetRuntimeId)
                {
                    uint newVoxel = context.Blocks.GetRuntimeId("base:water_source");
                    world.SetVoxel(targetPos, newVoxel);
                    context.NotifyBlockChanged(world, targetPos, targetVoxel, newVoxel);
                    return true;
                }
            }
            else
            {
                // Если ведро пустое — проверяем, есть ли вода в hitBlockPos или в соседнем блоке
                uint sourceVoxel = world.GetVoxel(hitBlockPos);
                uint sourceRuntimeId = Chunk3D.ExtractRuntimeId(sourceVoxel);
                
                // Проверяем, является ли текущий блок источником воды
                if (sourceRuntimeId == context.Blocks.GetRuntimeId("base:water_source"))
                {
                    // Заменяем его на воздух
                    world.SetVoxel(hitBlockPos, 0u);
                    context.NotifyBlockChanged(world, hitBlockPos, sourceVoxel, 0u);
                    return true;
                }
                
                // Проверяем соседний блок (в направлении normal)
                var neighborPos = hitBlockPos.Offset((int)normal.X, (int)normal.Y, (int)normal.Z);
                uint neighborVoxel = world.GetVoxel(neighborPos);
                uint neighborRuntimeId = Chunk3D.ExtractRuntimeId(neighborVoxel);
                
                // Проверяем, является ли соседний блок источником воды
                if (neighborRuntimeId == context.Blocks.GetRuntimeId("base:water_source"))
                {
                    // Заменяем его на воздух
                    world.SetVoxel(neighborPos, 0u);
                    context.NotifyBlockChanged(world, neighborPos, neighborVoxel, 0u);
                    return true;
                }
            }
            
            return false;
        }
    }
}