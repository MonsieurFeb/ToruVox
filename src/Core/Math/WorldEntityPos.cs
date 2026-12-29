using System;
using System.Numerics;

namespace ToruVox.Core.Math
{
    // Double-precision (double) world entity coordinates with relative float conversion
    public readonly record struct WorldEntityPos(double X, double Y, double Z)
    {
        public static WorldEntityPos operator +(WorldEntityPos a, WorldEntityPos b) => new WorldEntityPos(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static WorldEntityPos operator -(WorldEntityPos a, WorldEntityPos b) => new WorldEntityPos(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static WorldEntityPos operator *(WorldEntityPos a, double scalar) => new WorldEntityPos(a.X * scalar, a.Y * scalar, a.Z * scalar);

        public WorldBlockPos ToBlockPos() => new WorldBlockPos((long)System.Math.Floor(X), (long)System.Math.Floor(Y), (long)System.Math.Floor(Z));

        public Vector3 ToRelativeFloat(WorldEntityPos origin) => new Vector3((float)(X - origin.X), (float)(Y - origin.Y), (float)(Z - origin.Z));
    }
}