using System;
using System.Runtime.CompilerServices;

namespace Kardashev.Sim.Math;

/// <summary>
/// Signed fixed-point number, 48.16 bits in a long.
/// The simulation never uses float or double: IEEE results can differ between
/// ARM (Apple Silicon) and x86 (Windows), which would desync lockstep multiplayer.
/// </summary>
public readonly struct Fix : IEquatable<Fix>, IComparable<Fix>
{
    public const int FractionBits = 16;
    public const long OneRaw = 1L << FractionBits;

    public readonly long Raw;

    private Fix(long raw) => Raw = raw;

    public static Fix FromRaw(long raw) => new(raw);
    public static Fix FromInt(int value) => new((long)value << FractionBits);
    /// <summary>numerator / denominator, e.g. Ratio(3, 2) = 1.5. Exact for designer-authored constants.</summary>
    public static Fix Ratio(long numerator, long denominator) => new((numerator << FractionBits) / denominator);
    /// <summary>Hundredths, e.g. Cents(125) = 1.25.</summary>
    public static Fix Cents(long hundredths) => Ratio(hundredths, 100);

    public static readonly Fix Zero = new(0);
    public static readonly Fix One = new(OneRaw);
    public static readonly Fix Half = new(OneRaw / 2);
    public static readonly Fix MaxValue = new(long.MaxValue);
    public static readonly Fix MinValue = new(long.MinValue);

    public int ToIntFloor() => (int)(Raw >> FractionBits);
    public int ToIntRound() => (int)((Raw + OneRaw / 2) >> FractionBits);
    /// <summary>Only for rendering and debugging. Never feed the result back into the simulation.</summary>
    public double ToDoubleForDisplay() => Raw / (double)OneRaw;

    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Fix operator +(Fix a, Fix b) => new(a.Raw + b.Raw);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Fix operator -(Fix a, Fix b) => new(a.Raw - b.Raw);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Fix operator -(Fix a) => new(-a.Raw);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Fix operator *(Fix a, Fix b) => new((a.Raw * b.Raw) >> FractionBits);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Fix operator *(Fix a, int b) => new(a.Raw * b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Fix operator /(Fix a, int b) => new(a.Raw / b);
    public static Fix operator /(Fix a, Fix b)
    {
        if (b.Raw == 0) throw new DivideByZeroException();
        return new((a.Raw << FractionBits) / b.Raw);
    }

    public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
    public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;
    public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
    public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
    public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
    public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;

    public static Fix Abs(Fix a) => a.Raw < 0 ? new(-a.Raw) : a;
    public static Fix Min(Fix a, Fix b) => a.Raw < b.Raw ? a : b;
    public static Fix Max(Fix a, Fix b) => a.Raw > b.Raw ? a : b;
    public static Fix Clamp(Fix v, Fix lo, Fix hi) => v < lo ? lo : (v > hi ? hi : v);

    /// <summary>Integer square root on the raw value: bit-exact on every platform.</summary>
    public static Fix Sqrt(Fix a)
    {
        if (a.Raw <= 0) return Zero;
        ulong n = (ulong)a.Raw << FractionBits;
        ulong x = n;
        ulong y = (x + 1) >> 1;
        while (y < x)
        {
            x = y;
            y = (x + n / x) >> 1;
        }
        return new((long)x);
    }

    public bool Equals(Fix other) => Raw == other.Raw;
    public override bool Equals(object? obj) => obj is Fix f && f.Raw == Raw;
    public override int GetHashCode() => Raw.GetHashCode();
    public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);
    public override string ToString() => (Raw / (double)OneRaw).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
