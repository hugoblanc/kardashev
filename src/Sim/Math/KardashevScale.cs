namespace Kardashev.Sim.Math;

/// <summary>
/// Sagan's interpolation K = (log10(P) - 6) / 10, P in watts, computed in fixed point.
/// One game MW stands for 2.5e11 real watts, so that 20 MW (start) reads 0.67, 400 MW reads 0.80
/// and type I (1.00) would be 40 000 MW: K = (log10(MW) + 5.39794) / 10.
/// </summary>
public static class KardashevScale
{
    private static readonly Fix Log10Of2 = Fix.Ratio(30103, 100_000);
    private static readonly Fix Offset = Fix.Ratio(539_794, 100_000);

    public static Fix Index(int megawatts)
    {
        if (megawatts < 1) megawatts = 1;
        return (Log2(Fix.FromInt(megawatts)) * Log10Of2 + Offset) / 10;
    }

    /// <summary>Binary logarithm by repeated squaring: integer-only, identical on every CPU.</summary>
    public static Fix Log2(Fix x)
    {
        if (x.Raw <= 0) return Fix.MinValue;
        int msb = 63 - System.Numerics.BitOperations.LeadingZeroCount((ulong)x.Raw);
        long y = msb >= Fix.FractionBits ? x.Raw >> (msb - Fix.FractionBits) : x.Raw << (Fix.FractionBits - msb);
        long result = (long)(msb - Fix.FractionBits) << Fix.FractionBits;
        for (int bit = Fix.FractionBits - 1; bit >= 0; bit--)
        {
            y = (y * y) >> Fix.FractionBits;
            if (y < 2 * Fix.OneRaw) continue;
            y >>= 1;
            result |= 1L << bit;
        }
        return Fix.FromRaw(result);
    }
}
