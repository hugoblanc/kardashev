using System;

namespace Kardashev.Sim.Math;

public readonly struct FixVec2 : IEquatable<FixVec2>
{
    public readonly Fix X;
    public readonly Fix Y;

    public FixVec2(Fix x, Fix y) { X = x; Y = y; }

    public static FixVec2 FromInts(int x, int y) => new(Fix.FromInt(x), Fix.FromInt(y));
    /// <summary>Centre of a map tile.</summary>
    public static FixVec2 TileCenter(int tx, int ty) => new(Fix.FromInt(tx) + Fix.Half, Fix.FromInt(ty) + Fix.Half);

    public static readonly FixVec2 Zero = new(Fix.Zero, Fix.Zero);

    public static FixVec2 operator +(FixVec2 a, FixVec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static FixVec2 operator -(FixVec2 a, FixVec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static FixVec2 operator *(FixVec2 a, Fix s) => new(a.X * s, a.Y * s);
    public static FixVec2 operator /(FixVec2 a, int s) => new(a.X / s, a.Y / s);
    public static bool operator ==(FixVec2 a, FixVec2 b) => a.X == b.X && a.Y == b.Y;
    public static bool operator !=(FixVec2 a, FixVec2 b) => !(a == b);

    public Fix LengthSquared() => X * X + Y * Y;
    public Fix Length() => Fix.Sqrt(LengthSquared());

    public static Fix DistanceSquared(FixVec2 a, FixVec2 b) => (a - b).LengthSquared();
    public static Fix Distance(FixVec2 a, FixVec2 b) => (a - b).Length();

    /// <summary>Unit vector, or zero when the vector is too short to normalise.</summary>
    public FixVec2 Normalized()
    {
        Fix len = Length();
        if (len.Raw < 16) return Zero;
        return new(X / len, Y / len);
    }

    public int TileX => X.ToIntFloor();
    public int TileY => Y.ToIntFloor();

    public bool Equals(FixVec2 other) => this == other;
    public override bool Equals(object? obj) => obj is FixVec2 v && v == this;
    public override int GetHashCode() => HashCode.Combine(X.Raw, Y.Raw);
    public override string ToString() => $"({X}, {Y})";
}
