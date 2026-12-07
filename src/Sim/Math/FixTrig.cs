namespace Kardashev.Sim.Math;

/// <summary>
/// Sine and cosine in fixed point, from a Taylor series on integers: bit-exact on every platform.
/// Precise to about 1e-4, enough for map layout; not meant for per-tick movement.
/// </summary>
public static class FixTrig
{
    private const long FullTurn = 360_000;
    /// <summary>Pi as a 48.16 raw value.</summary>
    private static readonly Fix Pi = Fix.FromRaw(205_887);

    /// <summary>Sine of an angle in thousandths of a degree.</summary>
    public static Fix Sin(long milliDegrees)
    {
        long a = ((milliDegrees % FullTurn) + FullTurn) % FullTurn;
        if (a > FullTurn / 2) a -= FullTurn;              // (-180, 180]
        if (a > FullTurn / 4) a = FullTurn / 2 - a;       // fold into [-90, 90]
        else if (a < -FullTurn / 4) a = -FullTurn / 2 - a;
        var x = Pi * Fix.Ratio(a, FullTurn / 2);
        var x2 = x * x;
        // x - x^3/3! + x^5/5! - x^7/7! + x^9/9!, evaluated from the inside out.
        var sum = Fix.One - x2 / 72;
        sum = Fix.One - x2 * sum / 42;
        sum = Fix.One - x2 * sum / 20;
        sum = Fix.One - x2 * sum / 6;
        return x * sum;
    }

    public static Fix Cos(long milliDegrees) => Sin(milliDegrees + FullTurn / 4);
}
