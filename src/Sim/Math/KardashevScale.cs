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

    /// <summary>log10(3.8e24) - 6: one Swarm segment captures 1 % of the Sun's 3.8e26 W.</summary>
    private static readonly Fix SegmentOffset = Fix.Ratio(185_797_836, 10_000_000);

    /// <summary>
    /// The index of a player whose Swarm segments capture N % of the Sun (design-age3-stellaire.md, section 3.2):
    /// 1.86 with one, 1.99 with twenty, 2.00 (type II) from twenty-seven.
    /// </summary>
    public static Fix IndexOfSegments(int segments) => (Log2(Fix.FromInt(segments)) * Log10Of2 + SegmentOffset) / 10;

    /// <summary>
    /// The index of a team that holds <paramref name="held"/> stars of the galaxy, when <paramref name="threshold"/> of them
    /// make the Type III (lot 4 of plan-technique-age4.md, section 3.4): exactly 3.00 at the threshold, a tenth of a decade
    /// of power per factor of ten, as Sagan's scale: 2.93 for one star of five.
    /// </summary>
    public static Fix IndexOfStars(int held, int threshold)
    {
        if (held < 1) held = 1;
        if (threshold < 1) threshold = 1;
        return Fix.FromInt(3) + (Log2(Fix.FromInt(held)) - Log2(Fix.FromInt(threshold))) * Log10Of2 / 10;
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
