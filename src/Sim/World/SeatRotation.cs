using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// The symmetry of the maps beyond the Earth: what a generator draws for slot 0 is copied to every slot, turned around
/// the map's centre, so that every seat gets the same kit (lot E1). At two and four slots the turns are exact on tiles
/// (a half or a quarter turn), so the copies match tile for tile; from three on they are turned in fixed point and
/// rounded to the nearest tile, which the fairness check of the headless measures (TeamsMode, --fairness).
/// </summary>
internal sealed class SeatRotation
{
    public const long FullTurn = 360_000;

    public int Side { get; }
    public int Count { get; }
    /// <summary>The map's centre, a tile corner: the side is even.</summary>
    public FixVec2 Centre { get; }
    /// <summary>Quarter turns from one slot to the next when they are exact: 2 at two slots, 1 at four, 0 otherwise.</summary>
    private readonly int _quarters;

    public SeatRotation(int side, int count)
    {
        if (side % 2 != 0) throw new System.ArgumentException($"The side of a turned map must be even ({side}).");
        Side = side;
        Count = count;
        Centre = FixVec2.FromInts(side / 2, side / 2);
        _quarters = count == 2 ? 2 : count == 4 ? 1 : 0;
    }

    /// <summary>Angle from slot 0 to slot k, in thousandths of a degree.</summary>
    public long SlotTurn(int k) => k * FullTurn / Count;

    /// <summary>The point of slot 0 turned to slot k around the centre.</summary>
    public FixVec2 Turn(FixVec2 p, int k)
    {
        var d = p - Centre;
        if (_quarters > 0)
        {
            for (int q = 0; q < _quarters * k % 4; q++) d = new FixVec2(-d.Y, d.X);
            return Centre + d;
        }
        Fix cos = FixTrig.Cos(SlotTurn(k)), sin = FixTrig.Sin(SlotTurn(k));
        return Centre + new FixVec2(d.X * cos - d.Y * sin, d.X * sin + d.Y * cos);
    }

    /// <summary>Top-left tile of the footprint of <paramref name="size"/> centred on <paramref name="centre"/> (slot 0), turned to slot k.</summary>
    public (int X, int Y) Footprint(FixVec2 centre, int size, int k)
    {
        if (_quarters == 0) return Round(Turn(centre, k), size);
        var (x, y) = Round(centre, size);
        for (int q = 0; q < _quarters * k % 4; q++) (x, y) = (Side - y - size, x);
        return (x, y);
    }

    /// <summary>Top-left tile of the footprint of <paramref name="size"/> whose centre is nearest to <paramref name="centre"/>.</summary>
    public static (int X, int Y) Round(FixVec2 centre, int size) =>
        ((centre.X - Fix.Ratio(size, 2)).ToIntRound(), (centre.Y - Fix.Ratio(size, 2)).ToIntRound());

    /// <summary>The point at this angle (thousandths of a degree) and distance (tiles) from <paramref name="from"/>.</summary>
    public static FixVec2 Polar(FixVec2 from, long angle, Fix distance) =>
        new(from.X + FixTrig.Cos(angle) * distance, from.Y + FixTrig.Sin(angle) * distance);

    public static FixVec2 Polar(FixVec2 from, long angle, int distance) => Polar(from, angle, Fix.FromInt(distance));

    /// <summary>
    /// The point <paramref name="along"/> tiles further out on the ray at <paramref name="angle"/>, and <paramref name="aside"/>
    /// tiles to the side of smaller angles (toward the slot before the ray, when the ray is a gap between two slots).
    /// </summary>
    public static FixVec2 Along(FixVec2 from, long angle, int along, int aside)
    {
        Fix cos = FixTrig.Cos(angle), sin = FixTrig.Sin(angle);
        return new FixVec2(from.X + cos * along + sin * aside, from.Y + sin * along - cos * aside);
    }

    /// <summary>Is the centre of tile (x, y) inside the disk of this centre (unrounded) and radius?</summary>
    public static bool InDisk(int x, int y, FixVec2 centre, int radius) =>
        FixVec2.DistanceSquared(FixVec2.TileCenter(x, y), centre) <= Fix.FromInt(radius * radius);
}
