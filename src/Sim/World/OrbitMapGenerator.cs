using System.Collections.Generic;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// The Earth's orbit, the map of age 2 (docs/design/design-age2-planetaire.md, section 0): the globe to the
/// west, the Moon to the east, the Earth-Moon axis across the middle. Fixed and without randomness, so it
/// draws nothing from the match's generator and an age 1 match consumes exactly the draws it always did.
/// Player 0 holds the north half, player 1 its mirror image across the axis (tile row y becomes Height - 1 - y).
/// From three players on, the map is a ring instead (<see cref="GenerateRing"/>): the globe in the middle, one Moon
/// between each two neighbouring Docks, symmetric by rotation like the Earth's map at N players.
/// Terrain is read in space terms: Grass is open space, Rock is the globe, the Moon and the map's edge.
/// The rings are zones, not terrain: being in one will give an effect (slots, debris), not a trajectory.
/// All figures are provisional, to tune once ships fly on it (lots 6a to 6c).
/// </summary>
public static class OrbitMapGenerator
{
    public const int Width = 220;
    public const int Height = 200;
    /// <summary>The Earth-Moon axis runs between tile rows AxisY - 1 and AxisY.</summary>
    public const int AxisY = Height / 2;

    /// <summary>Centre of the globe, on the axis, in tiles (a tile corner).</summary>
    public const int EarthX = 70;
    public const int EarthRadius = 20;
    public const int LowOrbitRadius = 31;
    public const int MediumOrbitRadius = 43;
    public const int GeostationaryRadius = 56;
    public const int MoonX = 186;
    public const int MoonRadius = 8;
    /// <summary>L1, between the Earth and the Moon, on the axis.</summary>
    public const int L1X = 150;

    public const int DockSize = 5;
    public const int GeostationarySiteSize = 3;
    public const int SunshadeSiteSize = 4;
    public const int PetalSiteSize = 3;

    /// <summary>The orbit for these players (their team numbers, in player order): the duel map for two, the ring beyond.</summary>
    public static TheatreLayout Generate(IReadOnlyList<int> teams) => teams.Count <= 2 ? Generate() : GenerateRing(teams);

    /// <summary>The duel map, for two players: unchanged since lot 3, so the replays and measures of 1v1 still hold.</summary>
    public static TheatreLayout Generate()
    {
        var map = new Map(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (IsSolid(x, y)) map.SetTerrain(x, y, Terrain.Rock);

        var nodes = new List<NodeSpot>();
        foreach (var (key, x, y) in NorthNodes)
        {
            nodes.Add(new NodeSpot(key, x, y));
            nodes.Add(new NodeSpot(key, x, MirrorY(y, 1)));
        }
        foreach (var (x, y) in FarSideRegolith) nodes.Add(new NodeSpot("regolith", x, y));

        return new TheatreLayout(map, nodes, StartZones(), Sites(), (EarthX, AxisY));
    }

    /// <summary>Row of the top-left tile of a footprint of <paramref name="size"/> mirrored across the axis.</summary>
    public static int MirrorY(int y, int size) => Height - y - size;

    /// <summary>Globe, Moon, and a border of one tile so that nothing leaves the map.</summary>
    private static bool IsSolid(int x, int y) =>
        x == 0 || y == 0 || x == Width - 1 || y == Height - 1
        || InDisk(x, y, EarthX, EarthRadius) || InDisk(x, y, MoonX, MoonRadius);

    /// <summary>
    /// Is the centre of tile (x, y) inside the disk centred on the axis at column cx? Computed in half tiles,
    /// integers only, so the disk is exactly symmetric across the axis.
    /// </summary>
    private static bool InDisk(int x, int y, int cx, int radius)
    {
        long dx = 2 * x + 1 - 2 * cx, dy = 2 * y + 1 - 2 * AxisY;
        return dx * dx + dy * dy <= 4L * radius * radius;
    }

    /// <summary>Docks in the low orbit, above each player's region of the globe; the zone around keeps room to build.</summary>
    private static List<StartZone> StartZones()
    {
        const int dockX = EarthX - DockSize / 2, dockY = AxisY - LowOrbitRadius - DockSize / 2 - 1;
        var area = new TileRect(EarthX - 11, dockY - 6, 22, 18);
        return
        [
            new StartZone(area, dockX, dockY),
            new StartZone(area with { Y = MirrorY(area.Y, area.Height) }, dockX, MirrorY(dockY, DockSize)),
        ];
    }

    private static List<TheatreSite> Sites()
    {
        var sites = new List<TheatreSite>();
        // Eight geostationary slots, at 22.5 + 45 k degrees around the globe: (52, 21) and (21, 52) tiles
        // from its centre are 56 tiles away, the ring's radius. The four of the north half, then their mirrors.
        (int Dx, int Dy)[] north = [(-52, -21), (-21, -52), (21, -52), (52, -21)];
        foreach (var (dx, dy) in north)
        {
            int x = EarthX + dx - GeostationarySiteSize / 2, y = AxisY + dy - GeostationarySiteSize / 2;
            sites.Add(new TheatreSite(SiteKind.Geostationary, x, y, GeostationarySiteSize));
            sites.Add(new TheatreSite(SiteKind.Geostationary, x, MirrorY(y, GeostationarySiteSize), GeostationarySiteSize));
        }
        sites.Add(new TheatreSite(SiteKind.LagrangeCentre, L1X - SunshadeSiteSize / 2, AxisY - SunshadeSiteSize / 2, SunshadeSiteSize));
        int petalX = L1X - PetalSiteSize / 2, petalY = AxisY - 10;
        sites.Add(new TheatreSite(SiteKind.LagrangePetal, petalX, petalY, PetalSiteSize, Seat: 0));
        sites.Add(new TheatreSite(SiteKind.LagrangePetal, petalX, MirrorY(petalY, PetalSiteSize), PetalSiteSize, Seat: 1));
        return sites;
    }

    /// <summary>
    /// Resources of the north half, mirrored for the south: a regolith field on the Moon's face turned to
    /// the player, and small asteroids in the two corners of its half.
    /// </summary>
    private static readonly (string Key, int X, int Y)[] NorthNodes =
    [
        ("regolith", 177, 88), ("regolith", 179, 87), ("regolith", 181, 88), ("regolith", 178, 90), ("regolith", 180, 90),
        ("asteroid", 10, 12), ("asteroid", 12, 10), ("asteroid", 13, 13),
        ("asteroid", 207, 10), ("asteroid", 209, 12), ("asteroid", 206, 13),
    ];

    /// <summary>The richer field on the far side of the Moon, at the end of the axis: shared, so symmetric by itself.</summary>
    private static readonly (int X, int Y)[] FarSideRegolith =
    [
        (197, 99), (197, 100), (199, 97), (199, 102), (200, 99), (200, 100),
    ];

    // The ring, three players and more --------------------------------------------------------------

    /// <summary>Side of the square ring map, in tiles; the globe's centre is the map's centre.</summary>
    public const int RingSize = 240;
    public const int RingCentre = RingSize / 2;
    /// <summary>Distance from the globe's centre to each Moon's centre, and to each L1 between the globe and a Moon.</summary>
    public const int RingMoonDistance = 100;
    public const int RingL1Distance = 75;
    /// <summary>Distance from the globe's centre to the centre of each Dock, in the low orbit.</summary>
    public const int RingDockDistance = 32;
    /// <summary>Side of each start zone, centred on its Dock: at eight players, neighbouring zones still leave a gap.</summary>
    public const int RingZoneSize = 16;
    /// <summary>Distance from an L1 to the Petal slot beside it, as on the duel map.</summary>
    private const int PetalOffset = 10;
    private const int RingAsteroidDistance = 105;
    private const long FullTurn = 360_000;
    /// <summary>The first slot points north of the globe, like player 0 of the duel; the next ones follow clockwise on screen.</summary>
    private const long FirstSlotAngle = 270_000;

    /// <summary>
    /// The orbit for three to eight players, symmetric by rotation around the globe. Docks sit evenly on the low orbit,
    /// seated by team as on the Earth (allies side by side). Between slots k and k + 1 stands a Moon, with its L1 on
    /// the way from the globe: the Sunshade's square on the line, and slot k's Petal beside it on slot k's side, as
    /// player 0's Petal stands beside the duel's L1. Each slot also gets four geostationary sites around its Dock, a
    /// regolith field on the near face of its Moon, a share of that Moon's far side, and two asteroid clusters.
    /// Positions come from fixed-point sine and cosine rounded to tiles: the rotation is exact to a tile.
    /// </summary>
    public static TheatreLayout GenerateRing(IReadOnlyList<int> teams)
    {
        int n = teams.Count;
        var map = new Map(RingSize, RingSize);
        var moons = new List<FixVec2>();
        for (int k = 0; k < n; k++) moons.Add(Polar(GapAngle(k, n), RingMoonDistance));
        for (int y = 0; y < RingSize; y++)
            for (int x = 0; x < RingSize; x++)
                if (IsRingSolid(x, y, moons)) map.SetTerrain(x, y, Terrain.Rock);

        var seats = MapGenerator.SeatsByTeam(teams);
        var zones = new StartZone[n];
        var nodes = new List<NodeSpot>();
        var sites = new List<TheatreSite>();
        for (int k = 0; k < n; k++)
        {
            long slot = SlotAngle(k, n), gap = GapAngle(k, n);
            zones[seats[k]] = RingStartZone(Polar(slot, RingDockDistance));
            for (int i = -2; i < 2; i++)
                sites.Add(Site(SiteKind.Geostationary, Polar(slot + (2 * i + 1) * FullTurn / (8 * n), GeostationaryRadius), GeostationarySiteSize));
            var l1 = Polar(gap, RingL1Distance);
            sites.Add(Site(SiteKind.LagrangeCentre, l1, SunshadeSiteSize));
            sites.Add(Site(SiteKind.LagrangePetal, Along(l1, gap, 0, PetalOffset), PetalSiteSize, seats[k]));
            foreach (var (a, b) in NearFace) nodes.Add(Node("regolith", Along(moons[k], gap, a, b)));
            foreach (var (a, b) in FarSide) nodes.Add(Node("regolith", Along(moons[k], gap, a, b)));
            foreach (long side in new[] { -1L, 1L })
            {
                var cluster = Polar(slot + side * FullTurn / (4 * n), RingAsteroidDistance);
                foreach (var (a, b) in AsteroidCluster) nodes.Add(Node("asteroid", Along(cluster, slot, a, b)));
            }
        }
        return new TheatreLayout(map, nodes, zones, sites, (RingCentre, RingCentre));
    }

    private static long SlotAngle(int k, int n) => FirstSlotAngle + k * FullTurn / n;
    private static long GapAngle(int k, int n) => FirstSlotAngle + (2 * k + 1) * FullTurn / (2 * n);

    /// <summary>The point at this angle and distance from the globe's centre, in tiles, unrounded.</summary>
    private static FixVec2 Polar(long angle, int distance) => new(
        Fix.FromInt(RingCentre) + FixTrig.Cos(angle) * distance,
        Fix.FromInt(RingCentre) + FixTrig.Sin(angle) * distance);

    /// <summary>
    /// The point <paramref name="along"/> tiles further out on the ray at <paramref name="angle"/>, and <paramref name="aside"/>
    /// tiles to the side of the slot before the ray (toward smaller angles): the duel's frame, where the ray points
    /// east and player 0's side is north.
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

    private static TheatreSite Site(SiteKind kind, FixVec2 centre, int size, int seat = -1)
    {
        var (x, y) = Footprint(centre, size);
        return new TheatreSite(kind, x, y, size, seat);
    }

    private static StartZone RingStartZone(FixVec2 dock)
    {
        var (x, y) = Footprint(dock, DockSize);
        var (zx, zy) = Footprint(dock, RingZoneSize);
        return new StartZone(new TileRect(zx, zy, RingZoneSize, RingZoneSize), x, y);
    }

    /// <summary>The map's border, the globe and the Moons. The Moons' centres are unrounded: each is the same disk, turned.</summary>
    private static bool IsRingSolid(int x, int y, List<FixVec2> moons)
    {
        if (x == 0 || y == 0 || x == RingSize - 1 || y == RingSize - 1) return true;
        if (InDisk(x, y, RingCentre, RingCentre, EarthRadius)) return true;
        var tile = FixVec2.TileCenter(x, y);
        foreach (var m in moons)
            if (FixVec2.DistanceSquared(tile, m) <= Fix.FromInt(MoonRadius * MoonRadius)) return true;
        return false;
    }

    /// <summary>Is the centre of tile (x, y) inside the disk centred on the tile corner (cx, cy)? Half tiles, integers only.</summary>
    private static bool InDisk(int x, int y, int cx, int cy, int radius)
    {
        long dx = 2 * x + 1 - 2 * cx, dy = 2 * y + 1 - 2 * cy;
        return dx * dx + dy * dy <= 4L * radius * radius;
    }

    /// <summary>The duel's near-face field of player 0, relative to the Moon's centre (along the ray, to the slot's side).</summary>
    private static readonly (int Along, int Aside)[] NearFace = [(-9, 12), (-7, 13), (-5, 12), (-8, 10), (-6, 10)];

    /// <summary>Half the duel's far-side field: each Moon of the ring is shared by two neighbours, not by every player.</summary>
    private static readonly (int Along, int Aside)[] FarSide = [(12, 0), (14, 2), (14, -2)];

    /// <summary>Three asteroids, in the frame of their slot's ray (along it, then aside).</summary>
    private static readonly (int Along, int Aside)[] AsteroidCluster = [(0, 0), (2, -2), (-1, 2)];
}
