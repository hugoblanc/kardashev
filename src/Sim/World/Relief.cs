using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// Units and shapes of the Earth's relief. An elevation is an integer per tile; the client draws one unit as
/// <c>GroundHeight.MetresPerUnit</c> (10 cm). Walkable neighbours never differ by more than <see cref="MaxClimb"/>: a steeper
/// step is a cliff, painted as rock by the generator.
/// </summary>
public static class Relief
{
    /// <summary>Largest difference of elevation between two walkable tiles side by side: beyond, the higher one is a cliff.</summary>
    public const int MaxClimb = 6;
    /// <summary>Largest difference of elevation under one building.</summary>
    public const int BuildSpan = 3;
    /// <summary>An eye stands this much above its tile: a fold of ground lower than that hides nothing.</summary>
    public const int EyeHeight = 4;

    /// <summary>
    /// Smooth value noise, 0 to <paramref name="amplitude"/>, laid on a lattice of <paramref name="cell"/> tiles and, when
    /// <paramref name="symmetry"/> is above 1, averaged over that many turns around the map centre then stretched back to
    /// the full amplitude: the starts sit on a ring at the same turns, so each seat gets the same hills.
    /// </summary>
    public static int[] Noise(DetRandom rng, int size, int cell, int amplitude, int symmetry)
    {
        // The lattice covers the map turned around its centre: the corners of a turned square reach 0.21 sizes out.
        int margin = size / 4 + 2 * cell;
        int nodes = (size + 2 * margin) / cell + 3;
        var lattice = new int[nodes * nodes];
        for (int i = 0; i < lattice.Length; i++) lattice[i] = rng.Next(1025);

        var raw = new int[size * size];
        var centre = Fix.Ratio(size, 2);
        int turns = System.Math.Max(1, symmetry);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var px = Fix.FromInt(x) + Fix.Half - centre;
                var py = Fix.FromInt(y) + Fix.Half - centre;
                long sum = 0;
                for (int k = 0; k < turns; k++)
                {
                    long angle = 360_000L * k / turns;
                    var cos = FixTrig.Cos(angle);
                    var sin = FixTrig.Sin(angle);
                    var sx = px * cos - py * sin + centre + Fix.FromInt(margin);
                    var sy = px * sin + py * cos + centre + Fix.FromInt(margin);
                    sum += Sample(lattice, nodes, cell, sx, sy);
                }
                raw[y * size + x] = (int)(sum / turns);
            }
        return Stretch(raw, amplitude);
    }

    /// <summary>Bilinear between the four lattice nodes around the point, eased by a smoothstep (values 0 to 1024).</summary>
    private static int Sample(int[] lattice, int nodes, int cell, Fix x, Fix y)
    {
        var gx = x / cell;
        var gy = y / cell;
        int ix = System.Math.Min(System.Math.Max(gx.ToIntFloor(), 0), nodes - 2);
        int iy = System.Math.Min(System.Math.Max(gy.ToIntFloor(), 0), nodes - 2);
        var fx = Smooth(Fix.Clamp(gx - Fix.FromInt(ix), Fix.Zero, Fix.One));
        var fy = Smooth(Fix.Clamp(gy - Fix.FromInt(iy), Fix.Zero, Fix.One));
        var a = Lerp(lattice[iy * nodes + ix], lattice[iy * nodes + ix + 1], fx);
        var b = Lerp(lattice[(iy + 1) * nodes + ix], lattice[(iy + 1) * nodes + ix + 1], fx);
        return (a + (b - a) * fy).ToIntRound();
    }

    private static Fix Smooth(Fix t) => t * t * (Fix.FromInt(3) - t * 2);
    private static Fix Lerp(int a, int b, Fix t) => Fix.FromInt(a) + Fix.FromInt(b - a) * t;

    /// <summary>Stretches the values linearly so that they span 0 to <paramref name="amplitude"/>.</summary>
    private static int[] Stretch(int[] values, int amplitude)
    {
        int lo = int.MaxValue, hi = int.MinValue;
        foreach (int v in values) { if (v < lo) lo = v; if (v > hi) hi = v; }
        int span = System.Math.Max(1, hi - lo);
        var result = new int[values.Length];
        for (int i = 0; i < values.Length; i++) result[i] = (int)((long)(values[i] - lo) * amplitude / span);
        return result;
    }
}
