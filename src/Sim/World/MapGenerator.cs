using System.Collections.Generic;
using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// Deterministic map generation. Starts sit on a ring around the centre, the same walk apart, allies side by side;
/// every player gets the same start kit (resources at the same relative offsets, mirrored toward
/// the map centre), so starts are fair by construction. The map type only shapes the land between bases.
/// The seed turns the ring, seats the players at a different place on it and draws the kit (MapGenerator.StartKit.cs):
/// no two matches start alike, and within a match every seat gets the same kit, turned toward the centre. Beyond four
/// players the ring itself is not quite even (corners against edges, decision 93 of the session).
/// </summary>
internal static partial class MapGenerator
{
    public const int StartInset = 14;
    // Covers the whole start kit, so terrain never eats a resource of one player only.
    internal const int ClearRadius = 22;
    private const long FullTurn = 360_000;
    // Without a turn, the first slot sits toward the top-left corner (tile 0, 0), the next ones follow around the ring.
    private const long FirstStartAngle = 225_000;

    public sealed record NodePlacement(string NodeKey, int X, int Y);

    /// <param name="Starts">In player order.</param>
    /// <param name="Objectives">The neutral objectives (MapGenerator.Objectives.cs), by kind then by ring slot.</param>
    public sealed record Result(Map Map, List<(int X, int Y)> Starts, List<NodePlacement> Nodes, StartKit Kit, List<ObjectiveSite> Objectives);

    public static Result Generate(MatchSetup setup, DetRandom rng)
    {
        int size = setup.MapSize;
        var map = new Map(size, size);
        var teams = new List<int>();
        foreach (var p in setup.Players) teams.Add(p.Team);
        var layout = StartLayout.Draw(rng, teams.Count);
        // The land is drawn around the ring's slots, in ring order; the match reads the starts in player order.
        var ring = RingPositions(size, teams.Count, layout.FirstAngle);
        var starts = SeatPlayers(ring, teams, layout);
        var nodes = new List<NodePlacement>();
        var taken = new bool[size * size];

        // 1. Land between the bases; a map with relief gets its elevations, cliffs and climates here.
        var fields = FieldStyle.Default;
        switch (setup.MapType)
        {
            case MapType.Continent: PaintContinent(map, rng, ring); break;
            case MapType.Lakes: PaintLakes(map, rng, ring); break;
            default: fields = PaintBiomeMap(setup.MapType, map, rng, ring, layout.FirstAngle, taken, nodes); break;
        }
        // Map border is rock, so units never walk off the edge.
        for (int i = 0; i < size; i++)
        {
            map.SetTerrain(i, 0, Terrain.Rock); map.SetTerrain(i, size - 1, Terrain.Rock);
            map.SetTerrain(0, i, Terrain.Rock); map.SetTerrain(size - 1, i, Terrain.Rock);
        }

        // 2. Identical start kit for each player, mirrored toward the centre.
        var kit = BuildStartKit(rng);
        foreach (var (sx, sy) in ring)
        {
            foreach (var (key, ox, oy) in kit.Nodes)
            {
                var (x, y) = KitTile(size, sx, sy, ox, oy);
                TryPlace(map, nodes, taken, key, x, y);
            }
        }

        // 3. Contested resources in the open field.
        int count = size / fields.Divisor;
        for (int i = 0; i < count; i++)
        {
            int cx = rng.Range(8, size - 8), cy = rng.Range(8, size - 8);
            if (NearAnyStart(ring, cx, cy, ClearRadius + 4 + 2 * (fields.Spread - FieldStyle.Default.Spread))) continue;
            bool forest = rng.Chance(fields.ForestPercent);
            int trees = forest ? rng.Range(fields.ForestMin, fields.ForestMax) : rng.Range(4, 8);
            for (int k = 0; k < trees; k++)
                TryPlace(map, nodes, taken, forest ? "forest" : "ore", cx + rng.Range(-fields.Spread, fields.Spread + 1), cy + rng.Range(-fields.Spread, fields.Spread + 1));
        }

        // 4. Every base must reach every other on foot.
        ConnectStarts(map, nodes, ring);
        // 5. The neutral objectives, on open ground every base reaches, between every two neighbouring seats.
        var objectives = PlaceObjectives(map, nodes, ring, layout.FirstAngle);
        return new Result(map, starts, nodes, kit, objectives);
    }

    /// <summary>
    /// Where the kit's offset (ox, oy) falls for the start at (sx, sy): mirrored on each axis toward the map centre, and for a
    /// start farther from the centre in y than in x, x and y swapped first. The kit's x flank is then always the one that
    /// turns toward the centre: at three players and beyond, a start on the side of the map and one at its top see their
    /// flanks alike (a mirror alone sent one's metal toward the centre and the other's along the edge).
    /// </summary>
    internal static (int X, int Y) KitTile(int size, int sx, int sy, int ox, int oy)
    {
        int fromX = System.Math.Abs(2 * sx - (size - 1)), fromY = System.Math.Abs(2 * sy - (size - 1));
        if (fromY > fromX) (ox, oy) = (oy, ox);
        return (sx + (sx < size / 2 ? ox : -ox), sy + (sy < size / 2 ? oy : -oy));
    }

    // Starts -----------------------------------------------------------------------------------

    /// <summary>
    /// Where the seed puts the ring and the players on it. The square map looks the same turned a quarter around its
    /// centre, so the ring may start in any corner; the players then take the ring's slots from any of them, in either
    /// direction. Allies stay neighbours: the order around the ring is only turned or read backward. At 2, 4 and 8 players
    /// the quarter turn lands on the same slots as a shift; it matters for the other rings (3, 5, 6, 7).
    /// </summary>
    internal readonly record struct StartLayout(int Quarter, int Shift, bool Backward)
    {
        public long FirstAngle => FirstStartAngle + Quarter * (FullTurn / 4);

        public static StartLayout Draw(DetRandom rng, int players) => new(rng.Next(4), rng.Next(players), rng.Chance(50));
    }

    /// <summary>
    /// On a ring around the centre, as far out as the inset square allows, so every player has the
    /// same distance to the centre and to both neighbours (on foot for three players, see
    /// <see cref="SlotAngles"/>). Players are seated by
    /// team, so allies are neighbours: 2v2 and 3v3 become side against side. Two or four players
    /// land exactly in the corners. In player order.
    /// </summary>
    internal static List<(int X, int Y)> StartPositions(int size, IReadOnlyList<int> teams, StartLayout layout = default) =>
        SeatPlayers(RingPositions(size, teams.Count, layout.FirstAngle), teams, layout);

    /// <summary>The ring's slots, in ring order, the first one at <paramref name="first"/> (thousandths of a degree).</summary>
    private static List<(int X, int Y)> RingPositions(int size, int n, long first)
    {
        var centre = Fix.Ratio(size - 1, 2);
        var angles = SlotAngles(n, first);
        var radius = RingRadius(size, angles);

        var ring = new List<(int X, int Y)>(n);
        foreach (long a in angles)
            ring.Add(((centre + radius * FixTrig.Cos(a)).ToIntRound(), (centre + radius * FixTrig.Sin(a)).ToIntRound()));
        return ring;
    }

    /// <summary>Distance from the map centre to the ring's slots: set by the slot that hits the inset square first.</summary>
    private static Fix RingRadius(int size, long[] angles)
    {
        var half = Fix.Ratio(size - 1 - 2 * StartInset, 2);
        var widest = Fix.Zero;
        foreach (long a in angles)
            widest = Fix.Max(widest, Fix.Max(Fix.Abs(FixTrig.Cos(a)), Fix.Abs(FixTrig.Sin(a))));
        return half / widest;
    }

    /// <summary>The start of each player, in player order: the team order of <see cref="SeatsByTeam"/>, turned and maybe read backward.</summary>
    private static List<(int X, int Y)> SeatPlayers(List<(int X, int Y)> ring, IReadOnlyList<int> teams, StartLayout layout)
    {
        int n = teams.Count;
        var seats = SeatsByTeam(teams);
        var starts = new (int X, int Y)[n];
        for (int k = 0; k < n; k++)
            starts[seats[k]] = ring[((layout.Backward ? -k : k) + layout.Shift + n) % n];
        return new List<(int X, int Y)>(starts);
    }

    /// <summary>
    /// Angles of the ring slots, in thousandths of a degree: evenly spaced, except for three players.
    /// Units walk on an eight-direction grid (a diagonal step costs 1.4), so a straight line is longer
    /// on foot at 20 degrees than along an axis or a diagonal. Evenly spaced, the first of three seats
    /// sits in the corner and the road between the other two runs along the diagonal: they were
    /// 5 tiles closer on foot to each other than to the first seat, which won 31 bot matches out of
    /// 288. Seats 1 and 2 slide toward seat 0, symmetrically, until the three walks match.
    /// The same rule at 5, 6 and 7 players made bot results less even (measured), so it stays at three.
    /// </summary>
    private static long[] SlotAngles(int n, long first)
    {
        var angles = new long[n];
        for (int k = 0; k < n; k++) angles[k] = first + k * FullTurn / n;
        if (n != 3) return angles;
        // The walk from seat 0 to seat 1 grows with the gap, the walk from seat 1 to seat 2 shrinks.
        long lo = FullTurn / 4, hi = FullTurn / 3;
        while (hi - lo > 1)
        {
            long gap = (lo + hi) / 2;
            if (GridWalk(first, first + gap) < GridWalk(first + gap, first + FullTurn - gap)) lo = gap;
            else hi = gap;
        }
        angles[1] = first + lo;
        angles[2] = first + FullTurn - lo;
        return angles;
    }

    /// <summary>Length on foot (eight directions, diagonal 1.4) of the chord between two angles of the unit circle.</summary>
    private static Fix GridWalk(long from, long to)
    {
        var dx = Fix.Abs(FixTrig.Cos(to) - FixTrig.Cos(from));
        var dy = Fix.Abs(FixTrig.Sin(to) - FixTrig.Sin(from));
        return Fix.Max(dx, dy) + Fix.Min(dx, dy) * Fix.Ratio(2, 5);
    }

    /// <summary>Player index for each ring slot: teams in order of first appearance, players in index order.</summary>
    internal static List<int> SeatsByTeam(IReadOnlyList<int> teams)
    {
        var order = new List<int>();
        var seated = new bool[teams.Count];
        for (int i = 0; i < teams.Count; i++)
        {
            if (seated[i]) continue;
            for (int j = i; j < teams.Count; j++)
                if (!seated[j] && teams[j] == teams[i]) { seated[j] = true; order.Add(j); }
        }
        return order;
    }

    // Map types --------------------------------------------------------------------------------

    private static void PaintContinent(Map map, DetRandom rng, List<(int X, int Y)> starts)
    {
        int size = map.Width;
        int blobs = size * size / 900;
        for (int i = 0; i < blobs; i++)
        {
            var terrain = rng.Chance(55) ? Terrain.Water : Terrain.Rock;
            int cx = rng.Range(4, size - 4), cy = rng.Range(4, size - 4);
            int radius = rng.Range(2, 5);
            PaintBlob(map, rng, cx, cy, radius, terrain, starts);
        }
    }

    /// <summary>A big lake in the middle and many smaller ones: armies walk around the water.</summary>
    private static void PaintLakes(Map map, DetRandom rng, List<(int X, int Y)> starts)
    {
        int size = map.Width;
        PaintBlob(map, rng, size / 2, size / 2, size / 9, Terrain.Water, starts);
        int lakes = size * size / 700;
        for (int i = 0; i < lakes; i++)
        {
            int cx = rng.Range(4, size - 4), cy = rng.Range(4, size - 4);
            PaintBlob(map, rng, cx, cy, rng.Range(3, 7), Terrain.Water, starts);
        }
    }

    // Connectivity -----------------------------------------------------------------------------

    /// <summary>
    /// Opens a three-tile corridor from each base the first base cannot reach, to the map centre and
    /// from there to the first base. Terrain and resources on the corridor are cleared.
    /// </summary>
    private static void ConnectStarts(Map map, List<NodePlacement> nodes, List<(int X, int Y)> starts)
    {
        var reach = Reachable(map, nodes, starts[0]);
        var corridor = new bool[map.Width * map.Height];
        bool carved = false;
        for (int i = 1; i < starts.Count; i++)
        {
            if (reach[starts[i].Y * map.Width + starts[i].X]) continue;
            Carve(map, starts[i], corridor);
            carved = true;
        }
        if (!carved) return;
        Carve(map, starts[0], corridor);
        // Start kits stay whole: inside ClearRadius the land is already open, only trees could block.
        nodes.RemoveAll(n => corridor[n.Y * map.Width + n.X] && !NearAnyStart(starts, n.X, n.Y, ClearRadius));
    }

    private static void Carve(Map map, (int X, int Y) from, bool[] corridor)
    {
        int c = map.Width / 2;
        int x = from.X, y = from.Y;
        while (true)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int tx = x + dx, ty = y + dy;
                    if (tx < 1 || ty < 1 || tx >= map.Width - 1 || ty >= map.Height - 1) continue;
                    map.SetTerrain(tx, ty, Terrain.Grass);
                    if (map.HasFeatures) map.SetFeature(tx, ty, TileFeature.None);
                    corridor[ty * map.Width + tx] = true;
                }
            if (x == c && y == c) return;
            if (x != c) x += x < c ? 1 : -1;
            if (y != c) y += y < c ? 1 : -1;
        }
    }

    /// <summary>Flood fill over walkable land (grass without a resource), four neighbours.</summary>
    internal static bool[] Reachable(Map map, List<NodePlacement> nodes, (int X, int Y) from)
    {
        int w = map.Width;
        var blocked = new bool[w * map.Height];
        foreach (var n in nodes) blocked[n.Y * w + n.X] = true;
        var seen = new bool[w * map.Height];
        var queue = new Queue<(int X, int Y)>();
        seen[from.Y * w + from.X] = true;
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            Visit(x + 1, y); Visit(x - 1, y); Visit(x, y + 1); Visit(x, y - 1);
        }
        return seen;

        void Visit(int x, int y)
        {
            if (!map.InBounds(x, y)) return;
            int i = y * w + x;
            if (seen[i] || blocked[i] || map.GetTerrain(x, y) != Terrain.Grass) return;
            seen[i] = true;
            queue.Enqueue((x, y));
        }
    }

    // Painting ---------------------------------------------------------------------------------

    private static void TryPlace(Map map, List<NodePlacement> nodes, bool[] taken, string key, int x, int y)
    {
        if (x < 1 || y < 1 || x >= map.Width - 1 || y >= map.Height - 1) return;
        int i = y * map.Width + x;
        if (taken[i] || map.GetTerrain(x, y) != Terrain.Grass || map.FeatureAt(x, y) != TileFeature.None) return;
        taken[i] = true;
        nodes.Add(new NodePlacement(key, x, y));
    }

    private static void PaintBlob(Map map, DetRandom rng, int cx, int cy, int radius, Terrain terrain, List<(int X, int Y)> starts)
    {
        for (int y = cy - radius - 1; y <= cy + radius + 1; y++)
            for (int x = cx - radius - 1; x <= cx + radius + 1; x++)
            {
                if (!map.InBounds(x, y)) continue;
                int dx = x - cx, dy = y - cy;
                int jitter = rng.Range(-1, 2);
                if (dx * dx + dy * dy > (radius + jitter) * (radius + jitter)) continue;
                if (NearAnyStart(starts, x, y, ClearRadius)) continue;
                map.SetTerrain(x, y, terrain);
            }
    }

    private static bool NearAnyStart(List<(int X, int Y)> starts, int x, int y, int radius)
    {
        foreach (var (sx, sy) in starts)
            if ((x - sx) * (x - sx) + (y - sy) * (y - sy) <= radius * radius) return true;
        return false;
    }
}
