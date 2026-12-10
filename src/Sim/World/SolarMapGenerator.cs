using System.Collections.Generic;
using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>What a body of the solar system map is: each one is a solid disk, nothing orbits.</summary>
public enum SolarBodyKind : byte { Sun, Rocky, Giant, Moon }

/// <summary>A body of the solar system map: its disk (centre in tiles, unrounded) and the gap between two seats it stands in (-1 for the Sun).</summary>
public readonly record struct SolarBody(SolarBodyKind Kind, FixVec2 Centre, int Radius, int Gap);

/// <summary>
/// The inner solar system, the map of age 3 (docs/design/design-age3-stellaire.md, section 1), drawn from the match's
/// seed (lot E1, conception-cartes-age2-age3.md). The Sun in the middle, inside the capture disk where the Swarm segments
/// stand freely, anywhere, the nearer the Sun the more Flux (Simulation.SegmentYieldPercent), and the Great Beam with
/// them. Each seat's Stellar Forge far out on a ring, in its own start zone, with a cluster of asteroids beside it and its
/// share of the asteroid belt in front. In every gap between two neighbouring seats a rocky planet with its ore and a gas
/// giant with its moons and Helium-3, at distances and angles that change from one seed to the next, never in line.
/// Every seat gets the same kit, turned (<see cref="SeatRotation"/>), seated by team (allies side by side).
/// Its own random stream from the seed, like the orbit. Terrain is read in space terms: Grass is open space, Rock the bodies.
/// </summary>
public static class SolarMapGenerator
{
    public const int SunRadius = 12;
    /// <summary>The capture disk starts here, a few tiles off the Sun's surface, so that ships can pass between them.</summary>
    public const int CaptureInner = SunRadius + 3;
    public const int ForgeSize = 5;
    /// <summary>Side of each start zone, centred on its Forge.</summary>
    public const int ZoneSize = 20;
    public const int SegmentSize = 2;
    public const int GreatBeamSize = 4;

    public const string BeltNode = "belt_asteroid";
    public const string PlanetNode = "planet_ore";
    public const string HeliumNode = "helium_cloud";
    /// <summary>The rich deposits by the capture disk, one field in each gap (lot E2).</summary>
    public const string CoreNode = "metal_core";

    /// <summary>Mixed into the seed so that the system draws from a stream of its own ("solar" in ASCII).</summary>
    private const ulong Stream = 0x736F6C6172UL;

    /// <summary>Side of the square map for the Earth's size chosen in the menu: 240 tiles for a small Earth (lot 3's), 304, 368 and 464 beyond.</summary>
    public static int SideFor(int mapSize) => 2 * System.Math.Max(mapSize, MapSizes.Small) + 48;

    /// <summary>
    /// Outer radius of the capture disk: 32 tiles in a duel, as the ring of lot 3, and wider with every player, so that
    /// each one keeps room for about forty Segments at the minimum spacing (Simulation.SegmentSpacing).
    /// </summary>
    public static int CaptureOuterFor(int players) => Fix.Sqrt(Fix.FromInt(32 * 32 + 200 * (players - 2))).ToIntRound();

    /// <summary>The system for these players (their team numbers, in player order), from the match's seed and Earth size.</summary>
    public static TheatreLayout Generate(IReadOnlyList<int> teams, ulong seed, int mapSize)
    {
        var rng = new DetRandom(seed ^ Stream);
        var turn = new SeatRotation(SideFor(mapSize), teams.Count);
        var seats = MapGenerator.SeatsByTeam(teams);
        for (int attempt = 0; attempt < 500; attempt++)
            if (Lay(Draw(rng, turn), turn, seats) is { } layout) return layout;
        throw new System.InvalidOperationException($"No solar system fits {teams.Count} players on {turn.Side} tiles.");
    }

    /// <summary>What a seed draws for slot 0 and the gap after it, in map coordinates; every other slot is a turned copy.</summary>
    private sealed record Kit(FixVec2 Forge, int BeltRadius, List<SolarBody> Bodies, List<(string Key, FixVec2 At, bool Home)> Nodes);

    private static Kit Draw(DetRandom rng, SeatRotation turn)
    {
        var c = turn.Centre;
        int n = turn.Count, reach = turn.Side / 2 - 8, capture = CaptureOuterFor(n);
        long axis = rng.Next(360) * 1000L, half = SeatRotation.FullTurn / (2 * n), gap = axis + half;
        int forgeDistance = System.Math.Max(capture + 30, reach * rng.Range(66, 79) / 100);
        var forge = SeatRotation.Polar(c, axis, forgeDistance);
        int belt = rng.Range(capture + 14, forgeDistance - 13);

        var nodes = new List<(string, FixVec2, bool)>();
        Cluster(nodes, BeltNode, SeatRotation.Polar(forge, rng.Next(360) * 1000L, rng.Range(10, 14)), rng.Next(360) * 1000L, 3, home: true);
        for (int i = 0; i < 3; i++)
        {
            long at = axis + half * rng.Range(-75, 76) / 100;
            Cluster(nodes, BeltNode, SeatRotation.Polar(c, at, belt + rng.Range(-3, 4)), at, 3, home: false);
        }

        // Metal cores just off the capture disk, in the gap between two seats: the richest Advanced materials of the
        // system, where the fleets meet over the Segments (lot E2).
        long coreAngle = gap + half * rng.Range(-30, 31) / 100;
        Cluster(nodes, CoreNode, SeatRotation.Polar(c, coreAngle, capture + rng.Range(8, 13)), coreAngle, 3, home: false);

        var bodies = new List<SolarBody>();
        long rockyAngle = gap + half * rng.Range(-45, 46) / 100;
        int rockyRadius = rng.Range(3, 6);
        var rocky = SeatRotation.Polar(c, rockyAngle, rng.Range(capture + 10, forgeDistance - 4));
        bodies.Add(new SolarBody(SolarBodyKind.Rocky, rocky, rockyRadius, 0));
        foreach (var (a, b) in PlanetOre) nodes.Add((PlanetNode, SeatRotation.Along(rocky, rockyAngle, a, b * (rockyRadius + 2) / System.Math.Abs(b)), false));

        long giantAngle = gap + half * rng.Range(-45, 46) / 100;
        int giantRadius = rng.Range(6, 10);
        var giant = SeatRotation.Polar(c, giantAngle, rng.Range(forgeDistance - 12, reach - giantRadius - 4));
        bodies.Add(new SolarBody(SolarBodyKind.Giant, giant, giantRadius, 0));
        int moons = rng.Range(1, 3), moonSide = rng.Chance(50) ? 1 : -1;
        for (int m = 0; m < moons; m++)
            bodies.Add(new SolarBody(SolarBodyKind.Moon, SeatRotation.Along(giant, giantAngle, rng.Range(-4, 3), (m == 0 ? moonSide : -moonSide) * (giantRadius + 4)), 1, 0));
        // Helium-3 on both flanks of the giant, toward the Sun: one field for each neighbouring seat.
        foreach (int s in new[] { 1, -1 })
            foreach (var (a, b) in HeliumCluster) nodes.Add((HeliumNode, SeatRotation.Along(giant, giantAngle, -(giantRadius + a), s * b), false));
        return new Kit(forge, belt, bodies, nodes);
    }

    private static void Cluster(List<(string, FixVec2, bool)> nodes, string key, FixVec2 at, long angle, int count, bool home)
    {
        for (int i = 0; i < count; i++) nodes.Add((key, SeatRotation.Along(at, angle, ClusterShape[i].Along, ClusterShape[i].Aside), home));
    }

    /// <summary>Turns the kit to every slot and checks it: null when two things overlap, or anything but space stands in the capture disk.</summary>
    private static TheatreLayout? Lay(Kit kit, SeatRotation turn, List<int> seats)
    {
        int n = turn.Count, side = turn.Side, capture = CaptureOuterFor(n);
        var sun = turn.Centre;
        var bodies = new List<SolarBody> { new(SolarBodyKind.Sun, sun, SunRadius, -1) };
        for (int k = 0; k < n; k++)
            foreach (var b in kit.Bodies)
                bodies.Add(b with { Centre = turn.Turn(b.Centre, k), Gap = k });
        // Bodies keep clear of the capture disk, of each other and of the map's edge.
        for (int i = 1; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (FixVec2.Distance(b.Centre, sun) < Fix.FromInt(capture + b.Radius + 6)) return null;
            if (b.Centre.X < Fix.FromInt(b.Radius + 4) || b.Centre.Y < Fix.FromInt(b.Radius + 4)
                || b.Centre.X > Fix.FromInt(side - b.Radius - 4) || b.Centre.Y > Fix.FromInt(side - b.Radius - 4)) return null;
            for (int j = 1; j < i; j++)
                if (FixVec2.Distance(b.Centre, bodies[j].Centre) < Fix.FromInt(b.Radius + bodies[j].Radius + 3)) return null;
        }

        var map = new Map(side, side);
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                if (IsSolid(x, y, side, bodies)) map.SetTerrain(x, y, Terrain.Rock);

        var check = new LayoutCheck(map);
        var zones = new StartZone[n];
        for (int k = 0; k < n; k++)
        {
            var (fx, fy) = turn.Footprint(kit.Forge, ForgeSize, k);
            var (zx, zy) = turn.Footprint(kit.Forge, ZoneSize, k);
            zones[seats[k]] = new StartZone(new TileRect(zx, zy, ZoneSize, ZoneSize), fx, fy);
            if (!check.Claim(zx, zy, ZoneSize, ZoneSize, k)) return null;
        }
        var nodes = new List<NodeSpot>();
        for (int k = 0; k < n; k++)
            foreach (var (key, at, home) in kit.Nodes)
            {
                var (x, y) = turn.Footprint(at, 1, k);
                var zone = zones[seats[k]];
                if (FixVec2.DistanceSquared(FixVec2.TileCenter(x, y), sun) <= Fix.FromInt((capture + 3) * (capture + 3))) return null;
                if (!check.Node(x, y, home ? k : -1, zone.AnchorX, zone.AnchorY, ForgeSize)) return null;
                nodes.Add(new NodeSpot(key, x, y));
            }
        var geometry = new SolarGeometry(bodies, CaptureInner, capture, kit.BeltRadius);
        // The capture disk is the system's only star disk (Simulation.Capture.cs), around the Sun's centre, a tile corner.
        StarDisk[] stars = [new(StarKind.Sun, FixVec2.FromInts(side / 2, side / 2), SunRadius, CaptureInner, capture, 100)];
        return new TheatreLayout(map, nodes, zones, [], (side / 2, side / 2), geometry, stars);
    }

    /// <summary>The map's border and every body. The Sun is centred on a tile corner and computed in half tiles, exact under every turn.</summary>
    private static bool IsSolid(int x, int y, int side, List<SolarBody> bodies)
    {
        if (x == 0 || y == 0 || x == side - 1 || y == side - 1) return true;
        long dx = 2 * x + 1 - side, dy = 2 * y + 1 - side;
        if (dx * dx + dy * dy <= 4L * SunRadius * SunRadius) return true;
        foreach (var b in bodies)
            if (b.Kind != SolarBodyKind.Sun && SeatRotation.InDisk(x, y, b.Centre, b.Radius)) return true;
        return false;
    }

    /// <summary>Ore around a rocky planet, two on each neighbour's side, in the gap's frame (the aside is pushed past the radius).</summary>
    private static readonly (int Along, int Aside)[] PlanetOre = [(2, 1), (-2, 1), (2, -1), (-2, -1)];
    /// <summary>Helium-3 on a flank of a giant: how far toward the Sun past its radius, and how far aside.</summary>
    private static readonly (int Along, int Aside)[] HeliumCluster = [(2, 3), (3, 5), (2, 7)];
    /// <summary>Up to six resources of a cluster, in its own frame.</summary>
    private static readonly (int Along, int Aside)[] ClusterShape = [(0, 0), (2, -2), (-1, 2), (2, 1), (-2, -1), (0, 3)];
}
