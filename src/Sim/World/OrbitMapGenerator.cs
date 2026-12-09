using System.Collections.Generic;
using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// The Earth's orbit, the map of age 2 (docs/design/design-age2-planetaire.md, section 0), drawn from the match's seed
/// (lot E1, conception-cartes-age2-age3.md): the globe in the middle with its orbit lanes and geostationary slots, the
/// players' Docks far out on a ring, each in its own start zone, and in every gap between two neighbouring seats a Moon
/// with its L1 (the Sunshade's square, and the Petal slot of the seat before the gap). The Moons' distance, size and angle,
/// the asteroid fields and the rich fields toward the globe change from one seed to the next; every seat gets the same
/// kit, turned (<see cref="SeatRotation"/>), seated by team as on the Earth (allies side by side).
/// Its own random stream, from the seed: an age 1 match consumes exactly the draws it always did.
/// Terrain is read in space terms: Grass is open space, Rock is the globe, the Moons and the map's edge.
/// </summary>
public static class OrbitMapGenerator
{
    public const int EarthRadius = 20;
    public const int LowOrbitRadius = 31;
    public const int MediumOrbitRadius = 43;
    public const int GeostationaryRadius = 56;

    public const int DockSize = 5;
    public const int GeostationarySiteSize = 3;
    public const int SunshadeSiteSize = 4;
    public const int PetalSiteSize = 3;
    /// <summary>Side of each start zone, centred on its Dock: room to build that no other player may take.</summary>
    public const int ZoneSize = 24;
    /// <summary>Distance from an L1 to the Petal slot beside it.</summary>
    private const int PetalOffset = 10;
    /// <summary>L1 stands this far in front of its Moon's edge, toward the globe.</summary>
    private const int L1BeforeMoon = 12;

    /// <summary>The metal asteroids toward the globe (lot E2): the orbit's own Advanced materials, where plain asteroids give Orbital mass.</summary>
    public const string MetalNode = "metal_asteroid";

    /// <summary>Mixed into the seed so that the orbit draws from a stream of its own ("orbit" in ASCII).</summary>
    private const ulong Stream = 0x6F72626974UL;

    /// <summary>
    /// Side of the square map for the Earth's size chosen in the menu: 272 tiles for a small Earth, 336 for a medium one
    /// (one and a half times the 220 x 200 of lot 3), 400 and 496 beyond. A sandbox Earth smaller than the small size gets the small orbit.
    /// </summary>
    public static int SideFor(int mapSize) => 2 * System.Math.Max(mapSize, MapSizes.Small) + 80;

    /// <summary>The orbit for these players (their team numbers, in player order), from the match's seed and Earth size.</summary>
    public static TheatreLayout Generate(IReadOnlyList<int> teams, ulong seed, int mapSize)
    {
        var rng = new DetRandom(seed ^ Stream);
        var turn = new SeatRotation(SideFor(mapSize), teams.Count);
        var seats = MapGenerator.SeatsByTeam(teams);
        // A kit whose turned copies collide (a field on a Moon, two zones overlapping) is drawn again: rare, and the
        // same on every machine since it only depends on the seed.
        for (int attempt = 0; attempt < 500; attempt++)
            if (Lay(Draw(rng, turn), turn, seats) is { } layout) return layout;
        throw new System.InvalidOperationException($"No orbit fits {teams.Count} players on {turn.Side} tiles.");
    }

    /// <summary>What a seed draws for slot 0 and the gap after it, in map coordinates; every other slot is a turned copy.</summary>
    private sealed record Kit(
        FixVec2 Dock, FixVec2 Moon, int MoonRadius, FixVec2 Sunshade, FixVec2 Petal, List<FixVec2> Geostationary,
        List<(string Key, FixVec2 At, bool Home)> Nodes);

    private static Kit Draw(DetRandom rng, SeatRotation turn)
    {
        var c = turn.Centre;
        int n = turn.Count, reach = turn.Side / 2 - 8;
        long axis = rng.Next(360) * 1000L, half = SeatRotation.FullTurn / (2 * n), gap = axis + half;

        var dock = SeatRotation.Polar(c, axis, reach * rng.Range(62, 76) / 100);
        int moonRadius = rng.Range(6, 11);
        int nearest = GeostationaryRadius + 8 + L1BeforeMoon + moonRadius;
        int moonDistance = System.Math.Max(nearest, reach * rng.Range(50, 80) / 100);
        long moonAngle = gap + half * rng.Range(-35, 36) / 100;
        var moon = SeatRotation.Polar(c, moonAngle, moonDistance);
        var l1 = SeatRotation.Polar(c, moonAngle, moonDistance - moonRadius - L1BeforeMoon);
        var petal = SeatRotation.Along(l1, moonAngle, 0, PetalOffset);

        var geostationary = new List<FixVec2>();
        for (int i = -2; i < 2; i++) geostationary.Add(SeatRotation.Polar(c, axis + (2 * i + 1) * SeatRotation.FullTurn / (8 * n), GeostationaryRadius));

        var nodes = new List<(string, FixVec2, bool)>();
        // Asteroids near the Dock: two clusters of three, anywhere around it, a short trip away, as many as the fixed orbit
        // of lot 3 gave each player; more of them, or nearer, sped the orbit's economy so much that the Petal ended
        // matches before any fight.
        for (int i = 0; i < 2; i++)
            Cluster(nodes, "asteroid", SeatRotation.Polar(dock, rng.Next(360) * 1000L, rng.Range(22, 33)), rng.Next(360) * 1000L, 3, home: true);
        // Regolith on each face of the Moon turned to a neighbour, and the larger field on its far side, shared.
        foreach (int side in new[] { 1, -1 })
            foreach (var (a, b) in NearFace) nodes.Add(("regolith", SeatRotation.Along(moon, moonAngle, a, side * (moonRadius + b)), false));
        foreach (var (a, b) in FarSide) nodes.Add(("regolith", SeatRotation.Along(moon, moonAngle, moonRadius + a, b), false));
        // A contested asteroid field out in the gap, and metal asteroids toward the globe, on the other side of the gap
        // from the Moon: the orbit's only Advanced materials, to dispute (lot E2).
        long open = gap - (moonAngle - gap);
        Cluster(nodes, "asteroid", SeatRotation.Polar(c, open, reach * rng.Range(55, 85) / 100), open, rng.Range(4, 6), home: false);
        Cluster(nodes, MetalNode, SeatRotation.Polar(c, open + half * rng.Range(-15, 16) / 100, GeostationaryRadius + rng.Range(10, 24)), open, 4, home: false);
        // Two lone pairs scattered over the seat's sector, out of its zone: found by scouting rather than at the Dock's door (lot E2).
        for (int i = 0; i < 2; i++)
        {
            long at = axis + half * rng.Range(-85, 86) / 100;
            Cluster(nodes, "asteroid", SeatRotation.Polar(c, at, reach * rng.Range(40, 96) / 100), rng.Next(360) * 1000L, 2, home: false);
        }
        return new Kit(dock, moon, moonRadius, l1, petal, geostationary, nodes);
    }

    private static void Cluster(List<(string, FixVec2, bool)> nodes, string key, FixVec2 at, long angle, int count, bool home)
    {
        for (int i = 0; i < count; i++) nodes.Add((key, SeatRotation.Along(at, angle, ClusterShape[i].Along, ClusterShape[i].Aside), home));
    }

    /// <summary>Turns the kit to every slot and checks it: null when two things overlap or something lands on rock.</summary>
    private static TheatreLayout? Lay(Kit kit, SeatRotation turn, List<int> seats)
    {
        int n = turn.Count, side = turn.Side;
        var moons = new List<FixVec2>();
        for (int k = 0; k < n; k++) moons.Add(turn.Turn(kit.Moon, k));
        var map = new Map(side, side);
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                if (IsSolid(x, y, side, moons, kit.MoonRadius)) map.SetTerrain(x, y, Terrain.Rock);

        var zones = new StartZone[n];
        var sites = new List<TheatreSite>();
        var nodes = new List<NodeSpot>();
        var check = new LayoutCheck(map);
        for (int k = 0; k < n; k++)
        {
            var (dx, dy) = turn.Footprint(kit.Dock, DockSize, k);
            var (zx, zy) = turn.Footprint(kit.Dock, ZoneSize, k);
            zones[seats[k]] = new StartZone(new TileRect(zx, zy, ZoneSize, ZoneSize), dx, dy);
            if (!check.Claim(zx, zy, ZoneSize, ZoneSize, k)) return null;
        }
        for (int k = 0; k < n; k++)
        {
            foreach (var g in kit.Geostationary) sites.Add(Site(SiteKind.Geostationary, turn, g, GeostationarySiteSize, k, -1));
            sites.Add(Site(SiteKind.LagrangeCentre, turn, kit.Sunshade, SunshadeSiteSize, k, -1));
            sites.Add(Site(SiteKind.LagrangePetal, turn, kit.Petal, PetalSiteSize, k, seats[k]));
        }
        foreach (var s in sites)
            if (!check.Claim(s.TileX - 1, s.TileY - 1, s.Size + 2, s.Size + 2, -1)) return null;
        for (int k = 0; k < n; k++)
            foreach (var (key, at, home) in kit.Nodes)
            {
                var (x, y) = turn.Footprint(at, 1, k);
                if (!check.Node(x, y, home ? k : -1, zones[seats[k]].AnchorX, zones[seats[k]].AnchorY, DockSize)) return null;
                nodes.Add(new NodeSpot(key, x, y));
            }
        return new TheatreLayout(map, nodes, zones, sites, (side / 2, side / 2));
    }

    private static TheatreSite Site(SiteKind kind, SeatRotation turn, FixVec2 centre, int size, int k, int seat)
    {
        var (x, y) = turn.Footprint(centre, size, k);
        return new TheatreSite(kind, x, y, size, seat);
    }

    /// <summary>The map's border, the globe and the Moons. The globe is centred on a tile corner and computed in half tiles, exact under every turn.</summary>
    private static bool IsSolid(int x, int y, int side, List<FixVec2> moons, int moonRadius)
    {
        if (x == 0 || y == 0 || x == side - 1 || y == side - 1) return true;
        long dx = 2 * x + 1 - side, dy = 2 * y + 1 - side;
        if (dx * dx + dy * dy <= 4L * EarthRadius * EarthRadius) return true;
        foreach (var m in moons)
            if (SeatRotation.InDisk(x, y, m, moonRadius)) return true;
        return false;
    }

    /// <summary>Five regolith tiles on a Moon's face, in its ray's frame: along the ray, then aside past its radius.</summary>
    private static readonly (int Along, int Aside)[] NearFace = [(-2, 3), (0, 4), (2, 3), (-1, 5), (1, 5)];

    /// <summary>The far side's larger field, beyond the Moon's radius on its ray.</summary>
    private static readonly (int Along, int Aside)[] FarSide = [(3, 0), (5, 2), (5, -2)];

    /// <summary>Up to six resources of a cluster, in its own frame.</summary>
    private static readonly (int Along, int Aside)[] ClusterShape = [(0, 0), (2, -2), (-1, 2), (2, 1), (-2, -1), (0, 3)];
}
