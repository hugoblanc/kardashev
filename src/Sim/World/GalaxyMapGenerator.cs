using System.Collections.Generic;
using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// The galactic arm, the map of age 4 (design-age4-galactique.md, section 1; lot 3 of plan-technique-age4.md), drawn from
/// the match's seed like the orbit and the system (lot E1). A black hole in the middle, its accretion disk with the richest
/// Exotic matter deposits. Its start zones are the exits of the Grand Faisceau's wormhole (decision 84), twice as many as
/// players and six at least: the simulation draws each player's when it arrives (Simulation.Wormhole.cs), so the board
/// says nothing of where anyone comes out. Each exit has a Citadel's spot beside its home star (a yellow dwarf), with two
/// near stars (a red and a yellow dwarf) and a ruin, all in its zone, which only the player who came out there may build
/// in. In every gap between two neighbouring exits a blue giant (the best Flux of the map), a dead star with its deposits,
/// farther from the centre, and a ruin; one more ruin by the accretion disk for every two exits (for every exit at an odd
/// count, so that every exit has the same). Nebulae, open space that slows ships, between the exits and the centre. No
/// names, no coloured zones: only what the map holds. Every exit gets the same kit, turned (<see cref="SeatRotation"/>),
/// from a random stream of its own. Terrain is read in space terms: Grass is open space, Rock the black hole, the stars and
/// the map's edge.
/// </summary>
public static class GalaxyMapGenerator
{
    public const int BlackHoleRadius = 10;
    /// <summary>The accretion disk around the black hole, where its deposits lie.</summary>
    public const int AccretionInner = 12, AccretionOuter = 20;
    public const int CitadelSize = 5;
    /// <summary>Side of the square of the start zone around the Citadel; its stars and its ruin add their disks to it.</summary>
    public const int ZoneSize = 13;
    public const int RuinSize = 3;
    public const int DeadStarRadius = 3;
    /// <summary>A star's disk in its start zone, and the free tiles kept around every star's disk.</summary>
    private const int StarMargin = 2;

    public const string DeadStarNode = "dead_star_matter";
    public const string AccretionNode = "accretion_matter";

    /// <summary>What a type of star is: its body (solid), its disk (where Collectors stand, from Body + 2 to Outer) and its yield.</summary>
    public readonly record struct StarType(StarKind Kind, int Body, int Outer, int YieldPercent)
    {
        public int Inner => Body + 2;
    }

    // Design, section 1.1: the disk's radius and the Flux of each type.
    public static readonly StarType RedDwarf = new(StarKind.RedDwarf, 1, 5, 70);
    public static readonly StarType YellowDwarf = new(StarKind.YellowDwarf, 2, 7, 100);
    public static readonly StarType BlueGiant = new(StarKind.BlueGiant, 4, 9, 150);

    /// <summary>Mixed into the seed so that the galaxy draws from a stream of its own ("galaxy" in ASCII).</summary>
    private const ulong Stream = 0x67616C617879UL;

    /// <summary>
    /// How many wormhole exits the galaxy has for this many players (decision 84): twice as many, and at least six, so that
    /// where a player comes out cannot be read from its seat, even in a duel; each exit has the same kit, so one is as good as another.
    /// </summary>
    public static int ExitCount(int players) => System.Math.Max(2 * players, 6);

    /// <summary>
    /// Side of the square map: the orbit's for the Earth's size chosen in the menu (272 to 496 tiles, design, section 1.1),
    /// grown when its exits need more room: the smallest side where every seed lays them, with a margin (measured from 24 seeds).
    /// </summary>
    public static int SideFor(int mapSize, int players) => System.Math.Max(OrbitMapGenerator.SideFor(mapSize), MinSide(ExitCount(players)));

    private static int MinSide(int exits) => exits switch { <= 4 => 0, <= 6 => 320, <= 8 => 352, <= 10 => 400, <= 12 => 448, <= 14 => 480, _ => 512 };

    /// <summary>The galaxy for this many players, from the match's seed and Earth size: its start zones are its wormhole exits, in ring order.</summary>
    public static TheatreLayout Generate(int players, ulong seed, int mapSize) => Generate(seed, SideFor(mapSize, players), ExitCount(players));

    internal static TheatreLayout Generate(ulong seed, int side, int exits)
    {
        var rng = new DetRandom(seed ^ Stream);
        var turn = new SeatRotation(side, exits);
        for (int attempt = 0; attempt < 1000; attempt++)
            if (Lay(Draw(rng, turn), turn) is { } layout) return layout;
        throw new System.InvalidOperationException($"No galaxy fits {exits} exits on {side} tiles.");
    }

    private sealed record Star(StarType Type, FixVec2 At, bool Home);

    /// <summary>What a seed draws for exit 0 and the gap after it, in map coordinates; every other exit is a turned copy.</summary>
    private sealed record Kit(
        FixVec2 Citadel, List<Star> Stars, FixVec2 HomeRuin, FixVec2 GapRuin, FixVec2 CentreRuin, FixVec2 DeadStar,
        List<(string Key, FixVec2 At)> Nodes, List<TileDisk> Nebulae);

    private static Kit Draw(DetRandom rng, SeatRotation turn)
    {
        var c = turn.Centre;
        int n = turn.Count, reach = turn.Side / 2 - 8;
        long axis = rng.Next(360) * 1000L, half = SeatRotation.FullTurn / (2 * n), gap = axis + half, inward = axis + SeatRotation.FullTurn / 2;

        int homeDistance = reach * rng.Range(62, 75) / 100;
        var home = SeatRotation.Polar(c, axis, homeDistance);
        // The Citadel beside its star, on the side away from the centre: its guns cover the star's near side.
        var citadel = SeatRotation.Polar(home, axis + rng.Range(-50, 51) * 1000L, YellowDwarf.Outer + StarMargin + 5);
        var stars = new List<Star> { new(YellowDwarf, home, true) };
        // The two near stars toward the centre, one on each side, no farther aside than the exit's half of the ring allows.
        int aside = (Fix.FromInt(homeDistance) * FixTrig.Sin(half)).ToIntFloor();
        int far = System.Math.Min(System.Math.Max(aside - 12, 30), 60);
        foreach (int side in new[] { -1, 1 })
        {
            long toward = inward + side * rng.Range(35, 75) * 1000L;
            stars.Add(new(side < 0 ? RedDwarf : YellowDwarf, SeatRotation.Polar(home, toward, rng.Range(30, far + 1)), true));
        }
        var homeRuin = SeatRotation.Polar(home, inward + rng.Range(-25, 26) * 1000L, rng.Range(16, 25));

        int giantDistance = rng.Range(AccretionOuter + 22, homeDistance + 1);
        stars.Add(new(BlueGiant, SeatRotation.Polar(c, gap + half * rng.Range(-40, 41) / 100, giantDistance), false));
        long deadAngle = gap + half * rng.Range(-40, 41) / 100;
        var dead = SeatRotation.Polar(c, deadAngle, rng.Range(giantDistance + 16, reach - 6));
        var nodes = new List<(string, FixVec2)>();
        // Three deposits on the dead star's face toward the centre, one for each neighbour and one between (design, section 3.2).
        foreach (int s in new[] { -3, 0, 3 }) nodes.Add((DeadStarNode, SeatRotation.Along(dead, deadAngle, -(DeadStarRadius + 2), s)));
        var gapRuin = SeatRotation.Polar(c, gap + half * rng.Range(-60, 61) / 100, rng.Range(AccretionOuter + 12, reach - 6));
        // Two deposits of the accretion disk for each exit, in the gap, and a ruin by its edge.
        long accretionAngle = gap + half * rng.Range(-50, 51) / 100;
        var accretion = SeatRotation.Polar(c, accretionAngle, rng.Range(AccretionInner + 3, AccretionOuter - 3));
        nodes.Add((AccretionNode, accretion));
        nodes.Add((AccretionNode, SeatRotation.Along(accretion, accretionAngle, 0, 2)));
        // One ruin by the black hole for two exits at an even count: right between them, so that both walk as far to it.
        int ruinShift = rng.Range(-60, 61);
        var centreRuin = SeatRotation.Polar(c, n % 2 == 0 ? gap : gap + half * ruinShift / 100, AccretionOuter + 7);

        var nebulae = new List<TileDisk>();
        int nearest = AccretionOuter + 12, farthest = System.Math.Max(nearest + 1, homeDistance - 16);
        for (int i = rng.Range(3, 7); i > 0; i--)
            nebulae.Add(new TileDisk(SeatRotation.Polar(c, axis + half * rng.Range(-85, 86) / 100, rng.Range(nearest, farthest)), rng.Range(3, 7)));
        return new Kit(citadel, stars, homeRuin, gapRuin, centreRuin, dead, nodes, nebulae);
    }

    /// <summary>A disk around a thing of the map that no other thing's disk may overlap.</summary>
    private readonly record struct Keep(FixVec2 Centre, int Radius);

    /// <summary>Turns the kit to every slot and checks it: null when two things overlap, or anything leaves the board.</summary>
    private static TheatreLayout? Lay(Kit kit, SeatRotation turn)
    {
        int n = turn.Count, side = turn.Side;
        var c = turn.Centre;
        bool centreRuins(int k) => n % 2 == 1 || k % 2 == 0;

        var keeps = new List<Keep> { new(c, AccretionOuter + 3) };
        for (int k = 0; k < n; k++)
        {
            foreach (var s in kit.Stars) keeps.Add(new(turn.Turn(s.At, k), s.Type.Outer + StarMargin));
            keeps.Add(new(turn.Turn(kit.Citadel, k), 4));
            keeps.Add(new(turn.Turn(kit.HomeRuin, k), 3));
            keeps.Add(new(turn.Turn(kit.GapRuin, k), 3));
            keeps.Add(new(turn.Turn(kit.DeadStar, k), DeadStarRadius + 4));
            if (centreRuins(k)) keeps.Add(new(turn.Turn(kit.CentreRuin, k), 3));
            foreach (var neb in kit.Nebulae) keeps.Add(new(turn.Turn(neb.Centre, k), neb.Radius + 2));
        }
        foreach (var a in keeps)
            if (a.Centre.X < Fix.FromInt(a.Radius + 3) || a.Centre.Y < Fix.FromInt(a.Radius + 3)
                || a.Centre.X > Fix.FromInt(side - a.Radius - 3) || a.Centre.Y > Fix.FromInt(side - a.Radius - 3)) return null;
        for (int i = 0; i < keeps.Count; i++)
            for (int j = 0; j < i; j++)
                if (FixVec2.DistanceSquared(keeps[i].Centre, keeps[j].Centre) < Fix.FromInt((keeps[i].Radius + keeps[j].Radius) * (keeps[i].Radius + keeps[j].Radius))) return null;

        var stars = new List<StarDisk>();
        var deadStars = new List<TileDisk>();
        var nebulae = new List<TileDisk>();
        for (int k = 0; k < n; k++)
        {
            foreach (var s in kit.Stars)
                stars.Add(new StarDisk(s.Type.Kind, turn.Turn(s.At, k), s.Type.Body, s.Type.Inner, s.Type.Outer, s.Type.YieldPercent, s.Home ? k : -1));
            deadStars.Add(new TileDisk(turn.Turn(kit.DeadStar, k), DeadStarRadius));
            foreach (var neb in kit.Nebulae) nebulae.Add(neb with { Centre = turn.Turn(neb.Centre, k) });
        }

        var map = new Map(side, side);
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                if (IsBorderOrBlackHole(x, y, side)) map.SetTerrain(x, y, Terrain.Rock);
        foreach (var s in stars) Fill(map, new TileDisk(s.Centre, s.Body), slow: false);
        foreach (var d in deadStars) Fill(map, d, slow: false);
        foreach (var neb in nebulae) Fill(map, neb, slow: true);

        var check = new LayoutCheck(map);
        var zones = new StartZone[n];
        var sites = new List<TheatreSite>();
        for (int k = 0; k < n; k++)
        {
            var (ax, ay) = turn.Footprint(kit.Citadel, CitadelSize, k);
            var (zx, zy) = turn.Footprint(kit.Citadel, ZoneSize, k);
            if (!check.Claim(zx, zy, ZoneSize, ZoneSize, k)) return null;
            var disks = new List<TileDisk>();
            foreach (var s in kit.Stars)
                if (s.Home) disks.Add(new TileDisk(turn.Turn(s.At, k), s.Type.Outer + StarMargin));
            var (rx, ry) = turn.Footprint(kit.HomeRuin, RuinSize, k);
            disks.Add(new TileDisk(turn.Turn(kit.HomeRuin, k), RuinSize));
            foreach (var d in disks)
                if (!check.ClaimDisk(d, k)) return null;
            zones[k] = new StartZone(new TileRect(zx, zy, ZoneSize, ZoneSize), ax, ay, disks);
            sites.Add(new TheatreSite(SiteKind.Ruin, rx, ry, RuinSize, k));
        }
        for (int k = 0; k < n; k++)
        {
            foreach (var s in kit.Stars)
                if (!s.Home && !check.ClaimDisk(new TileDisk(turn.Turn(s.At, k), s.Type.Outer + StarMargin), -1)) return null;
            sites.Add(Site(turn, kit.GapRuin, k));
            if (centreRuins(k)) sites.Add(Site(turn, kit.CentreRuin, k));
        }
        foreach (var s in sites)
        {
            if (!map.CanPlace(s.TileX, s.TileY, s.Size)) return null;
            if (s.Seat < 0 && !check.Claim(s.TileX - 1, s.TileY - 1, s.Size + 2, s.Size + 2, -1)) return null;
        }
        var nodes = new List<NodeSpot>();
        for (int k = 0; k < n; k++)
            foreach (var (key, at) in kit.Nodes)
            {
                var (x, y) = turn.Footprint(at, 1, k);
                var zone = zones[k];
                if (!check.Node(x, y, -1, zone.AnchorX, zone.AnchorY, CitadelSize)) return null;
                nodes.Add(new NodeSpot(key, x, y));
            }
        foreach (var neb in nebulae)
            if (!check.Clear(neb.Centre, neb.Radius)) return null;
        var geometry = new GalaxyGeometry(BlackHoleRadius, AccretionInner, AccretionOuter, deadStars, nebulae);
        return new TheatreLayout(map, nodes, zones, sites, (side / 2, side / 2), Stars: stars, Galaxy: geometry, DrawsExits: true);
    }

    private static TheatreSite Site(SeatRotation turn, FixVec2 centre, int k)
    {
        var (x, y) = turn.Footprint(centre, RuinSize, k);
        return new TheatreSite(SiteKind.Ruin, x, y, RuinSize);
    }

    /// <summary>The map's border and the black hole, centred on a tile corner and computed in half tiles, exact under every turn.</summary>
    private static bool IsBorderOrBlackHole(int x, int y, int side)
    {
        if (x == 0 || y == 0 || x == side - 1 || y == side - 1) return true;
        long dx = 2 * x + 1 - side, dy = 2 * y + 1 - side;
        return dx * dx + dy * dy <= 4L * BlackHoleRadius * BlackHoleRadius;
    }

    /// <summary>Every tile of the disk becomes solid (a star's body, a dead star), or slow when it is open space (a nebula).</summary>
    private static void Fill(Map map, TileDisk disk, bool slow)
    {
        int cx = disk.Centre.X.ToIntFloor(), cy = disk.Centre.Y.ToIntFloor(), r = disk.Radius + 1;
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (!map.InBounds(x, y) || !disk.Covers(x, y)) continue;
                if (!slow) map.SetTerrain(x, y, Terrain.Rock);
                else if (map.GetTerrain(x, y) == Terrain.Grass) map.SetSlow(x, y);
            }
    }
}
