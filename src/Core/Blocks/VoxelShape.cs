using System;
using System.Collections.Generic;
using System.Linq;

namespace ToruVox.Core.Blocks;

public readonly record struct AabbBox(float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ)
{
    public bool Intersects(double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        return maxX > MinX && minX < MaxX &&
               maxY > MinY && minY < MaxY &&
               maxZ > MinZ && minZ < MaxZ;
    }
}

public sealed class VoxelShape
{
    public readonly AabbBox[] Boxes;
    public readonly bool IsFullCube;

    private VoxelShape(AabbBox[] boxes, bool isFullCube)
    {
        Boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
        IsFullCube = isFullCube;
    }

    public static readonly VoxelShape Empty = new(Array.Empty<AabbBox>(), false);
    public static readonly VoxelShape FullCube = new([new AabbBox(0f, 0f, 0f, 1f, 1f, 1f)], true);
    public static readonly VoxelShape SlabBottom = new([new AabbBox(0f, 0f, 0f, 1f, 0.5f, 1f)], false);
    public static readonly VoxelShape SlabTop = new([new AabbBox(0f, 0.5f, 0f, 1f, 1f, 1f)], false);
    public static readonly VoxelShape TorchFloor = new([new AabbBox(0.4375f, 0f, 0.4375f, 0.5625f, 0.625f, 0.5625f)], false);

    public static VoxelShape GetStairsShape(int rotation, bool upsideDown)
    {
        var boxes = new List<AabbBox>();

        if (upsideDown)
        {
            // Верхняя сплошная плита + нижняя ступенька на северной стороне (Z: 0..0.5)
            boxes.Add(new AabbBox(0f, 0.5f, 0f, 1f, 1f, 1f));
            boxes.Add(new AabbBox(0f, 0f, 0f, 1f, 0.5f, 0.5f));
        }
        else
        {
            // Нижняя сплошная плита + верхняя ступенька на северной стороне (Z: 0..0.5)
            boxes.Add(new AabbBox(0f, 0f, 0f, 1f, 0.5f, 1f));
            boxes.Add(new AabbBox(0f, 0.5f, 0f, 1f, 1f, 0.5f));
        }

        // Поворот: 0 = север (-Z), 1 = восток (+X), 2 = юг (+Z), 3 = запад (-X)
        switch (rotation & 3)
        {
            case 0: // Север
                break;
            case 1: // Восток
                boxes = boxes.Select(b => new AabbBox(1f - b.MaxZ, b.MinY, b.MinX, 1f - b.MinZ, b.MaxY, b.MaxX)).ToList();
                break;
            case 2: // Юг
                boxes = boxes.Select(b => new AabbBox(1f - b.MaxX, b.MinY, 1f - b.MaxZ, 1f - b.MinX, b.MaxY, 1f - b.MinZ)).ToList();
                break;
            case 3: // Запад
                boxes = boxes.Select(b => new AabbBox(b.MinZ, b.MinY, 1f - b.MaxX, b.MaxZ, b.MaxY, 1f - b.MinX)).ToList();
                break;
        }

        return new VoxelShape(boxes.ToArray(), false);
    }

    public static VoxelShape GetVerticalSlabShape(int rotation)
    {
        // Вертикальная плита: 0 = север, 1 = восток, 2 = юг, 3 = запад
        var boxes = new List<AabbBox>();
        
        switch (rotation)
        {
            case 0: // Север
                boxes.Add(new AabbBox(0f, 0f, 0f, 1f, 1f, 0.5f));
                break;
            case 1: // Восток
                boxes.Add(new AabbBox(0.5f, 0f, 0f, 1f, 1f, 1f));
                break;
            case 2: // Юг
                boxes.Add(new AabbBox(0f, 0f, 0.5f, 1f, 1f, 1f));
                break;
            case 3: // Запад
                boxes.Add(new AabbBox(0f, 0f, 0f, 0.5f, 1f, 1f));
                break;
        }

        return new VoxelShape(boxes.ToArray(), false);
    }
}