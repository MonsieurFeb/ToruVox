using ToruVox.Core.Modding;
using ToruVox.Core.World;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;

namespace ToruVox.Base.Systems;

public sealed class BlockPhysicsSystem
{
    private readonly GameContentContext _context;
    private readonly uint _torchId;
    private readonly uint _saplingId;
    private readonly uint _logId;
    private readonly uint _leavesId;

    public BlockPhysicsSystem(GameContentContext context)
    {
        _context = context;
        
        _torchId = context.Blocks.GetRuntimeId("base:torch");
        _saplingId = context.Blocks.GetRuntimeId("base:sapling");
        _logId = context.Blocks.GetRuntimeId("base:log");
        _leavesId = context.Blocks.GetRuntimeId("base:leaves");
        
        _context.OnBlockChanged += OnBlockChanged;
        _context.OnScheduledTick += OnScheduledTick;
    }

    private void SetBlockAndNotify(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel)
    {
        world.SetVoxel(pos, newVoxel);
        _context.NotifyBlockChanged(world, pos, oldVoxel, newVoxel);
        
        // Пометить затронутый чанк как измененный
        if (world.TryGetChunk(pos.ChunkCoord, out var chunk))
        {
            chunk?.IsDirty = true;
            
            // Пометить соседние чанки, если позиция находится на границе
            if (pos.LocalX == 0 || pos.LocalX == 15 ||
                pos.LocalY == 0 || pos.LocalY == 15 ||
                pos.LocalZ == 0 || pos.LocalZ == 15)
            {
                // Проверяем соседние чанки и помечаем их как измененные
                var neighbors = new[]
                {
                    new ChunkCoord3D(pos.ChunkCoord.Cx - 1, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz),
                    new ChunkCoord3D(pos.ChunkCoord.Cx + 1, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz),
                    new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy - 1, pos.ChunkCoord.Cz),
                    new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy + 1, pos.ChunkCoord.Cz),
                    new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz - 1),
                    new ChunkCoord3D(pos.ChunkCoord.Cx, pos.ChunkCoord.Cy, pos.ChunkCoord.Cz + 1)
                };
                
                foreach (var neighborCoord in neighbors)
                {
                    if (world.TryGetChunk(neighborCoord, out var neighborChunk))
                    {
                        neighborChunk?.IsDirty = true;
                    }
                }
            }
        }
    }

    private void OnBlockChanged(WorldInstance world, WorldBlockPos pos, uint oldVoxel, uint newVoxel)
    {
        // Запланировать тик для самой позиции и всех 6 соседей
        _context.ScheduleBlockTick?.Invoke(pos, 2);
        
        var neighbors = new[]
        {
            pos.Offset(1, 0, 0),
            pos.Offset(-1, 0, 0),
            pos.Offset(0, 1, 0),
            pos.Offset(0, -1, 0),
            pos.Offset(0, 0, 1),
            pos.Offset(0, 0, -1)
        };
        
        foreach (var neighbor in neighbors)
        {
            _context.ScheduleBlockTick?.Invoke(neighbor, 2);
        }
    }

    private void OnScheduledTick(WorldInstance world, WorldBlockPos pos)
    {
        var voxel = world.GetVoxel(pos);
        var id = Chunk3D.ExtractRuntimeId(voxel);
        
        if (id == 0)
            return;
            
        var def = world.BlockRegistry.Get(id);
        
        // Проверка опоры для факелов и саженцев
        if (id == _torchId || id == _saplingId)
        {
            var belowPos = pos.Offset(0, -1, 0);
            var belowVoxel = world.GetVoxel(belowPos);
            var belowId = Chunk3D.ExtractRuntimeId(belowVoxel);
            var belowDef = world.BlockRegistry.Get(belowId);
            
            if (!belowDef.IsSolid)
            {
                // Удалить блок (заменить на воздух)
                SetBlockAndNotify(world, pos, voxel, 0);
                return;
            }
        }
        
        // Сыпучесть (игнорируем CollapseProperties.None, где и VerticalFall=false, и HorizontalSlideRadius=0)
        if (def.Collapse is { } collapse && (collapse.VerticalFall || collapse.HorizontalSlideRadius > 0))

        {
            var downPos = pos.Offset(0, -1, 0);
            var downId = Chunk3D.ExtractRuntimeId(world.GetVoxel(downPos));
            var downDef = world.BlockRegistry.Get(downId);
            
            // Если под блоком воздух или жидкость
            if (downId == 0 || downDef.RenderPass == RenderPassType.Liquid)
            {
                // Переместить блок вниз
                SetBlockAndNotify(world, pos, voxel, 0);
                SetBlockAndNotify(world, downPos, world.GetVoxel(downPos), voxel);
                
                // Запланировать тик на новую позицию
                _context.ScheduleBlockTick?.Invoke(downPos, 2);
                return;
            }
            
            // Если есть горизонтальное смещение (песок, ил)
            if (collapse.HorizontalSlideRadius > 0)
            {
                // Проверить 4 горизонтальных направления
                var directions = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
                
                foreach (var (dx, dz) in directions)
                {
                    var sidePos = pos.Offset(dx, 0, dz);
                    var sideVoxel = world.GetVoxel(sidePos);
                    var sideId = Chunk3D.ExtractRuntimeId(sideVoxel);
                    var sideDef = world.BlockRegistry.Get(sideId);
                    
                    // Проверить, что сбоку пусто или вода
                    if (!sideDef.IsSolid &&
                        sideDef.RenderPass != RenderPassType.Cutout &&
                        sideDef.RenderPass != RenderPassType.NonFull)
                    {
                        var diagPos = pos.Offset(dx, -1, dz);
                        var diagVoxel = world.GetVoxel(diagPos);
                        var diagId = Chunk3D.ExtractRuntimeId(diagVoxel);
                        var diagDef = world.BlockRegistry.Get(diagId);
                        
                        // Проверить, что по диагонали снизу тоже пусто или жидкость
                        if (diagId == 0 || diagDef.RenderPass == RenderPassType.Liquid)
                        {
                            // Переместить блок на диагональную позицию
                            SetBlockAndNotify(world, pos, voxel, 0);
                            SetBlockAndNotify(world, diagPos, diagVoxel, voxel);
                            
                            // Запланировать тик на новую позицию
                            _context.ScheduleBlockTick?.Invoke(diagPos, 2);
                            return;
                        }
                    }
                }
            }
        }
        
        // Обработка увядания листвы
        if (def.Decay != null)
        {
            string requiredTag = def.Decay.Value.RequiredSourceTag;
            int maxRadius = def.Decay.Value.MaxRadius;
            
            // Ограниченный BFS от pos в радиусе maxRadius
            var queue = new Queue<(WorldBlockPos Pos, int Dist)>();
            var visited = new HashSet<WorldBlockPos>();
            
            queue.Enqueue((pos, 0));
            visited.Add(pos);
            
            bool hasSupport = false;
            
            while (queue.Count > 0)
            {
                var (currentPos, dist) = queue.Dequeue();
                
                // Если превышен максимальный радиус, пропустить
                if (dist >= maxRadius)
                    continue;
                
                // Проверяем 6 соседей (±X, ±Y, ±Z)
                var neighbors = new[]
                {
                    currentPos.Offset(1, 0, 0),
                    currentPos.Offset(-1, 0, 0),
                    currentPos.Offset(0, 1, 0),
                    currentPos.Offset(0, -1, 0),
                    currentPos.Offset(0, 0, 1),
                    currentPos.Offset(0, 0, -1)
                };
                
                foreach (var nPos in neighbors)
                {
                    // Если уже в visited или dist + 1 > maxRadius, пропустить
                    if (visited.Contains(nPos) || dist + 1 > maxRadius)
                        continue;
                    
                    visited.Add(nPos);
                    
                    uint nId = Chunk3D.ExtractRuntimeId(world.GetVoxel(nPos));
                    var nDef = world.BlockRegistry.Get(nId);
                    
                    // Проверяем, является ли сосед источником древесины
                    if (_context.Tags.HasTag(requiredTag, nDef.Id) || nId == _logId)
                    {
                        hasSupport = true;
                        break;
                    }
                    
                    // Если сосед — листва (с увяданием), добавляем в очередь BFS
                    if (nDef.Decay != null)
                    {
                        queue.Enqueue((nPos, dist + 1));
                    }
                }
                
                if (hasSupport)
                    break;
            }
            
            // Если не найдено поддержки, удаляем листву
            if (!hasSupport)
            {
                SetBlockAndNotify(world, pos, voxel, 0);
            }
        }
        
        // Обработка роста саженца
        if (id == _saplingId)
        {
            // Проверка опоры для саженцев
            var belowPos = pos.Offset(0, -1, 0);
            var belowVoxel = world.GetVoxel(belowPos);
            var belowId = Chunk3D.ExtractRuntimeId(belowVoxel);
            var belowDef = world.BlockRegistry.Get(belowId);
            
            if (!belowDef.IsSolid)
            {
                // Удалить саженец (заменить на воздух)
                SetBlockAndNotify(world, pos, voxel, 0);
                return;
            }
            
            // Проверка уровня небесного света
            byte skyLight = world.GetSkyLight(pos);
            if (skyLight >= 9)
            {
                // Случайный рост саженца
                if (Random.Shared.Next(20) == 0)
                {
                    // Проверка, что 5 блоков вверх над pos свободны (воздух)
                    bool canGrow = true;
                    for (int y = 1; y <= 5; y++)
                    {
                        var checkPos = pos.Offset(0, y, 0);
                        uint checkId = Chunk3D.ExtractRuntimeId(world.GetVoxel(checkPos));
                        if (checkId != 0)
                        {
                            canGrow = false;
                            break;
                        }
                    }
                    
                    if (canGrow)
                    {
                        // Построить ствол из _logId высотой 4 блока вверх (y = 0..3 от pos)
                        for (int y = 0; y < 4; y++)
                        {
                            var logPos = pos.Offset(0, y, 0);
                            SetBlockAndNotify(world, logPos, 0, _logId);
                        }
                        
                        // Построить крону из _leavesId на уровнях y = 2..4 от pos
                        // y = 2 и y = 3: квадрат 3x3 вокруг ствола
                        for (int y = 2; y <= 3; y++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                for (int dz = -1; dz <= 1; dz++)
                                {
                                    if (dx == 0 && dz == 0) continue; // Пропустить центральный блок (ствол)
                                    
                                    var leavesPos = pos.Offset(dx, y, dz);
                                    SetBlockAndNotify(world, leavesPos, 0, _leavesId);
                                }
                            }
                        }
                        
                        // y = 4: крест 3x3 по осям ±X, ±Z и верхушка над стволом
                        // Верхушка над стволом
                        var topPos = pos.Offset(0, 4, 0);
                        SetBlockAndNotify(world, topPos, 0, _leavesId);
                        
                        // Крест по осям ±X, ±Z
                        for (int dx = -1; dx <= 1; dx += 2) // Только ±1 по X
                        {
                            var leavesPos = pos.Offset(dx, 4, 0);
                            SetBlockAndNotify(world, leavesPos, 0, _leavesId);
                        }
                        
                        for (int dz = -1; dz <= 1; dz += 2) // Только ±1 по Z
                        {
                            var leavesPos = pos.Offset(0, 4, dz);
                            SetBlockAndNotify(world, leavesPos, 0, _leavesId);
                        }
                    }
                }
                else
                {
                    // Запланировать повторный тик, если саженец еще не вырос
                    _context.ScheduleBlockTick?.Invoke(pos, 40);
                }
            }
            else
            {
                // Если уровень небесного света меньше 9, запланировать повторный тик
                _context.ScheduleBlockTick?.Invoke(pos, 40);
            }
        }
    }
}