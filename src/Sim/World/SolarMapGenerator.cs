using System.Collections.Generic;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>What a body of the solar system map is: each one is a solid disk, nothing orbits.</summary>
public enum SolarBodyKind : byte { Sun, Rocky, Giant, Moon }

/// <summary>A body of the solar system map: its disk (centre in tiles, unrounded) and the gap between two seats it stands in (-1 for the Sun).</summary>
public readonly record struct SolarBody(SolarBodyKind Kind, FixVec2 Centre, int Radius, int Gap);

/// <summary>
/// The inner solar system, the map of age 3 (docs/design/design-age3-stellaire.md, section 1), fixed and without
/// randomness like the orbit. The Sun in the middle; around it the capture ring, where each seat owns an arc of
/// Segment slots and the Great Beam slot at the edge of its arc that faces an enemy neighbour; each seat's Stellar
/// Forge just beyond its arc; in every gap between two neighbouring seats a rocky planet and a gas giant with two
/// moons; the asteroid belt in front of each seat. Symmetric by rotation for every count of players from two to eight:
/// at two, a half turn (Hugo, 8 December 2026), so the two Great Beams stand on either side of the Sun.
/// Terrain is read in space terms: Grass is open space, Rock the bodies and the map's edge.
/// All figures are provisional, to tune once ships fly on it (lots 6a to 6c of plan-technique-age3.md).
/// </summary>
public static class SolarMapGenerator
{
    /// <summary>Side of the square map, in tiles; the Sun's centre is the map's centre, a tile corner.</summary>
    public const int Size = 240;
    public const int Centre = Size / 2;
    public const int SunRadius = 12;
    /// <summary>The capture ring, between these distances from the Sun's centre: every Segment slot stands inside it.</summary>
    public const int RingInner = 16;
    public const int RingOuter = 32;
    public const int ForgeSize = 5;
    /// <summary>Distance from the Sun's centre to each Forge's centre, just beyond its arc of the ring.</summary>
    public const int ForgeDistance = 42;
    /// <summary>Side of each start zone, centred on its Forge: at eight players it clears the ring and the neighbouring zones.</summary>
    public const int ZoneSize = 12;
    public const int SegmentSiteSize = 2;
    public const int GreatBeamSiteSize = 4;
    public const int SegmentsPerSeat = 20;
    public const int RockyDistance = 56;
    public const int RockyRadius = 3;
    public const int BeltDistance = 75;
    public const int GiantDistance = 95;
    public const int GiantRadius = 7;
    public const int MoonRadius = 1;

    private const long FullTurn = 360_000;
    /// <summary>Seat 0 sits north of the Sun, like player 0 of the other maps; the next seats follow clockwise on screen.</summary>
    private const long FirstSeatAngle = 270_000;
    /// <summary>Thousandths of a degree in one radian, to turn a length along a circle into an angle with integers.</summary>
    private const long MilliDegreesPerRadian = 57_296;

    /// <summary>
    /// The Segment slots of one seat, in its own frame: a row at each distance from the Sun (tenths of a tile), and
    /// along it each slot's offset from the seat's axis (tenths of a tile, positive toward its Great Beam). Rows three
    /// and a half tiles apart, slots three tiles apart along them: neighbours may touch but never overlap, and the outer rows
    /// step away from the Great Beam's edge so that it fits beside them at eight players with a free lane between arcs.
    /// </summary>
    private static readonly (int Radius, int[] Offsets)[] SegmentRows =
    [
        (170, [-30, 0, 30]),
        (205, [-45, -15, 15, 45]),
        (240, [-70, -40, -10, 20, 50]),
        (275, [-75, -45, -15, 15]),
        (310, [-75, -45, -15, 15]),
    ];

    /// <summary>The Great Beam slot: its distance from the Sun, and how far back from the edge of its seat's arc (tenths of a tile).</summary>
    private const int BeamRadius = 290;
    private const int BeamFromEdge = 40;

    /// <summary>Three asteroids, in the frame of their seat's ray (along it, then aside), as on the orbit.</summary>
    private static readonly (int Along, int Aside)[] AsteroidCluster = [(0, 0), (2, -2), (-1, 2)];
    /// <summary>Ore around a rocky planet, two on each neighbour's side, in the gap's frame.</summary>
    private static readonly (int Along, int Aside)[] PlanetOre = [(2, 5), (-2, 5), (2, -5), (-2, -5)];
    /// <summary>A moon of the giant on each neighbour's side, a little toward the Sun, in the gap's frame (aside for the side of smaller angles).</summary>
    private const int MoonAlong = -2, MoonAside = 10;
    /// <summary>Helium-3 by each moon, toward the Sun, in the gap's frame for the moon on the side of smaller angles; mirrored for the other.</summary>
    private static readonly (int Along, int Aside)[] HeliumCluster = [(-5, 10), (-5, 12), (-4, 8)];

    public const string BeltNode = "belt_asteroid";
    public const string PlanetNode = "planet_ore";
    public const string HeliumNode = "helium_cloud";

    /// <summary>The system for these players (their team numbers, in player order), two to eight; allies sit side by side.</summary>
    public static TheatreLayout Generate(IReadOnlyList<int> teams)
    {
        int n = teams.Count;
        var bodies = Bodies(n);
        var map = new Map(Size, Size);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (IsSolid(x, y, bodies)) map.SetTerrain(x, y, Terrain.Rock);

        var seats = MapGenerator.SeatsByTeam(teams);
        var zones = new StartZone[n];
        var nodes = new List<NodeSpot>();
        var sites = new List<TheatreSite>();
        // In a duel, seat 1 and gap 1 are seat 0 and gap 0 turned by exactly half a turn, tile for tile: rounding each
        // point on its own would round a whole number of tiles one way on one side and the other way on the other.
        int drawn = n == 2 ? 1 : n;
        for (int k = 0; k < drawn; k++)
        {
            zones[seats[k]] = Seat(k, n, seats[k], BeamSide(teams, seats, k), sites, nodes);
            foreach (var body in bodies)
                if (body.Gap == k) AddDeposits(body, n, nodes);
        }
        if (n == 2)
        {
            var z = zones[seats[0]];
            var (ax, ay) = HalfTurn(z.AnchorX, z.AnchorY, ForgeSize);
            var (zx, zy) = HalfTurn(z.Area.X, z.Area.Y, ZoneSize);
            zones[seats[1]] = new StartZone(new TileRect(zx, zy, ZoneSize, ZoneSize), ax, ay);
            foreach (var site in sites.ToArray())
            {
                var (x, y) = HalfTurn(site.TileX, site.TileY, site.Size);
                sites.Add(site with { TileX = x, TileY = y, Seat = seats[1] });
            }
            foreach (var node in nodes.ToArray())
            {
                var (x, y) = HalfTurn(node.X, node.Y, 1);
                nodes.Add(node with { X = x, Y = y });
            }
        }
        return new TheatreLayout(map, nodes, zones, sites, (Centre, Centre));
    }

    /// <summary>Seat slot k: its Segment slots and Great Beam slot, its share of the belt; returns its start zone.</summary>
    private static StartZone Seat(int k, int n, int seat, int side, List<TheatreSite> sites, List<NodeSpot> nodes)
    {
        long axis = SeatAngle(k, n);
        foreach (var (radius, offsets) in SegmentRows)
            foreach (int offset in offsets)
                sites.Add(Site(SiteKind.SwarmSegment, Polar(axis + side * offset * MilliDegreesPerRadian / radius, radius), SegmentSiteSize, seat));
        long edge = FullTurn / (2 * n) - BeamFromEdge * MilliDegreesPerRadian / BeamRadius;
        sites.Add(Site(SiteKind.GreatBeam, Polar(axis + side * edge, BeamRadius), GreatBeamSiteSize, seat));
        // Three clusters in front of the seat, spread over 0.55 of half its arc, as in the mock-up.
        long spread = 99_000 / n;
        for (int f = -1; f <= 1; f++)
        {
            long at = axis + f * spread;
            var cluster = Polar(at, BeltDistance * 10);
            foreach (var (a, b) in AsteroidCluster) nodes.Add(Node(BeltNode, Along(cluster, at, a, b)));
        }
        return StartZoneAt(Polar(axis, ForgeDistance * 10));
    }

    /// <summary>Ore around a rocky planet, Helium-3 by each moon of a giant: the same on both neighbours' sides.</summary>
    private static void AddDeposits(SolarBody body, int n, List<NodeSpot> nodes)
    {
        long gap = GapAngle(body.Gap, n);
        if (body.Kind == SolarBodyKind.Rocky)
            foreach (var (a, b) in PlanetOre) nodes.Add(Node(PlanetNode, Along(body.Centre, gap, a, b)));
        if (body.Kind == SolarBodyKind.Giant)
            foreach (int s in new[] { 1, -1 })
                foreach (var (a, b) in HeliumCluster) nodes.Add(Node(HeliumNode, Along(body.Centre, gap, a, s * b)));
    }

    /// <summary>Top-left tile of a footprint of <paramref name="size"/> turned half a turn around the Sun's centre.</summary>
    public static (int X, int Y) HalfTurn(int x, int y, int size) => (Size - x - size, Size - y - size);

    /// <summary>
    /// The Sun, then in each gap k (between seat slots k and k + 1) a rocky planet and a gas giant flanked by two moons,
    /// for the map and for the client that draws it. Unrounded centres: each gap holds the same disks, turned; in a
    /// duel the second gap is the first one turned exactly half a turn.
    /// </summary>
    public static List<SolarBody> Bodies(int players)
    {
        var sun = new FixVec2(Fix.FromInt(Centre), Fix.FromInt(Centre));
        var bodies = new List<SolarBody> { new(SolarBodyKind.Sun, sun, SunRadius, -1) };
        for (int k = 0; k < (players == 2 ? 1 : players); k++)
        {
            long gap = GapAngle(k, players);
            bodies.Add(new SolarBody(SolarBodyKind.Rocky, Polar(gap, RockyDistance * 10), RockyRadius, k));
            var giant = Polar(gap, GiantDistance * 10);
            bodies.Add(new SolarBody(SolarBodyKind.Giant, giant, GiantRadius, k));
            foreach (int s in new[] { 1, -1 })
                bodies.Add(new SolarBody(SolarBodyKind.Moon, Along(giant, gap, MoonAlong, s * MoonAside), MoonRadius, k));
        }
        if (players == 2)
            foreach (var b in bodies.GetRange(1, bodies.Count - 1))
                bodies.Add(b with { Centre = new FixVec2(sun.X * 2 - b.Centre.X, sun.Y * 2 - b.Centre.Y), Gap = 1 });
        return bodies;
    }

    /// <summary>Angle of seat slot k's axis, in thousandths of a degree.</summary>
    public static long SeatAngle(int k, int n) => FirstSeatAngle + k * FullTurn / n;

    /// <summary>Angle of gap k, halfway between seat slots k and k + 1.</summary>
    public static long GapAngle(int k, int n) => FirstSeatAngle + (2 * k + 1) * FullTurn / (2 * n);

    /// <summary>
    /// Which edge of its arc seat slot k turns its Great Beam to: +1 toward slot k + 1, -1 toward slot k - 1. Toward
    /// an enemy neighbour, the next one first; toward the next one when both are allies. At two, both face the next
    /// seat, which is a half turn, so the two Beams stand on either side of the Sun.
    /// </summary>
    private static int BeamSide(IReadOnlyList<int> teams, List<int> seats, int k)
    {
        int n = seats.Count, team = teams[seats[k]];
        bool nextEnemy = teams[seats[(k + 1) % n]] != team, previousEnemy = teams[seats[(k + n - 1) % n]] != team;
        return nextEnemy || !previousEnemy ? 1 : -1;
    }

    /// <summary>The point at this angle and distance from the Sun's centre (tenths of a tile), in tiles, unrounded.</summary>
    private static FixVec2 Polar(long angle, int tenths) => new(
        Fix.FromInt(Centre) + FixTrig.Cos(angle) * tenths / 10,
        Fix.FromInt(Centre) + FixTrig.Sin(angle) * tenths / 10);

    /// <summary>
    /// The point <paramref name="along"/> tiles further out on the ray at <paramref name="angle"/>, and <paramref name="aside"/>
    /// tiles to the side of smaller angles, as on the orbit (OrbitMapGenerator).
    /// </summary>
    private static FixVec2 Along(FixVec2 from, long angle, int along, int aside)
    {
        Fix cos = FixTrig.Cos(angle), sin = FixTrig.Sin(angle);
        return new FixVec2(from.X + cos * along + sin * aside, from.Y + sin * along - cos * aside);
    }

    /// <summary>Top-left tile of the footprint of <paramref name="size"/> whose centre is nearest to <paramref name="centre"/>.</summary>
    private static (int X, int Y) Footprint(FixVec2 centre, int size) =>
        ((centre.X - Fix.Ratio(size, 2)).ToIntRound(), (centre.Y - Fix.Ratio(size, 2)).ToIntRound());

    private static NodeSpot Node(string key, FixVec2 at)
    {
        var (x, y) = Footprint(at, 1);
        return new NodeSpot(key, x, y);
    }

    private static TheatreSite Site(SiteKind kind, FixVec2 centre, int size, int seat)
    {
        var (x, y) = Footprint(centre, size);
        return new TheatreSite(kind, x, y, size, seat);
    }

    private static StartZone StartZoneAt(FixVec2 forge)
    {
        var (x, y) = Footprint(forge, ForgeSize);
        var (zx, zy) = Footprint(forge, ZoneSize);
        return new StartZone(new TileRect(zx, zy, ZoneSize, ZoneSize), x, y);
    }

    /// <summary>The map's border and every body. The Sun is centred on a tile corner and computed in half tiles, exact under every quarter turn.</summary>
    private static bool IsSolid(int x, int y, List<SolarBody> bodies)
    {
        if (x == 0 || y == 0 || x == Size - 1 || y == Size - 1) return true;
        long dx = 2 * x + 1 - 2 * Centre, dy = 2 * y + 1 - 2 * Centre;
        if (dx * dx + dy * dy <= 4L * SunRadius * SunRadius) return true;
        var tile = FixVec2.TileCenter(x, y);
        foreach (var b in bodies)
            if (b.Kind != SolarBodyKind.Sun && FixVec2.DistanceSquared(tile, b.Centre) <= Fix.FromInt(b.Radius * b.Radius)) return true;
        return false;
    }
}
