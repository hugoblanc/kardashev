using System.Collections.Generic;
using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// Deterministic map generation. Starts sit on a ring around the centre, the same walk apart, allies side by side;
/// every player gets the same start kit (resources at the same relative offsets, mirrored toward
/// the map centre), so starts are fair by construction. The map type only shapes the land between bases.
/// </summary>
internal static class MapGenerator
{
    public const int StartInset = 14;
    // Covers the whole start kit, so terrain never eats a resource of one player only.
    private const int ClearRadius = 22;
    private const long FullTurn = 360_000;
    // The first start sits toward the top-left corner (tile 0, 0), the next ones follow around the ring.
    private const long FirstStartAngle = 225_000;

    public sealed record NodePlacement(string NodeKey, int X, int Y);

    public sealed record Result(Map Map, List<(int X, int Y)> Starts, List<NodePlacement> Nodes);

    public static Result Generate(MatchSetup setup, DetRandom rng)
    {
        int size = setup.MapSize;
        var map = new Map(size, size);
        var teams = new List<int>();
        foreach (var p in setup.Players) teams.Add(p.Team);
        var starts = StartPositions(size, teams);
        var nodes = new List<NodePlacement>();
        var taken = new bool[size * size];

        // 1. Land between the bases.
        switch (setup.MapType)
        {
            case MapType.Lakes: PaintLakes(map, rng, starts); break;
            case MapType.Highlands: PaintHighlands(map, rng, starts, taken); break;
            default: PaintContinent(map, rng, starts); break;
        }
        // Map border is rock, so units never walk off the edge.
        for (int i = 0; i < size; i++)
        {
            map.SetTerrain(i, 0, Terrain.Rock); map.SetTerrain(i, size - 1, Terrain.Rock);
            map.SetTerrain(0, i, Terrain.Rock); map.SetTerrain(size - 1, i, Terrain.Rock);
        }

        // 2. Identical start kit for each player, mirrored toward the centre.
        var kit = BuildStartKit(rng);
        foreach (var (sx, sy) in starts)
        {
            int dirX = sx < size / 2 ? 1 : -1;
            int dirY = sy < size / 2 ? 1 : -1;
            foreach (var (key, ox, oy) in kit)
                TryPlace(map, nodes, taken, key, sx + ox * dirX, sy + oy * dirY);
        }

        // 3. Contested resources in the open field.
        int fields = size / 12;
        for (int i = 0; i < fields; i++)
        {
            int cx = rng.Range(8, size - 8), cy = rng.Range(8, size - 8);
            if (NearAnyStart(starts, cx, cy, ClearRadius + 4)) continue;
            bool forest = rng.Chance(60);
            int count = forest ? rng.Range(10, 22) : rng.Range(4, 8);
            for (int k = 0; k < count; k++)
                TryPlace(map, nodes, taken, forest ? "forest" : "ore", cx + rng.Range(-3, 4), cy + rng.Range(-3, 4));
        }

        // 4. Every base must reach every other on foot.
        ConnectStarts(map, nodes, starts);
        return new Result(map, starts, nodes);
    }

    // Starts -----------------------------------------------------------------------------------

    /// <summary>
    /// On a ring around the centre, as far out as the inset square allows, so every player has the
    /// same distance to the centre and to both neighbours (on foot for three players, see
    /// <see cref="SlotAngles"/>). Players are seated by
    /// team, so allies are neighbours: 2v2 and 3v3 become side against side. Two or four players
    /// land exactly in the corners.
    /// </summary>
    internal static List<(int X, int Y)> StartPositions(int size, IReadOnlyList<int> teams)
    {
        int n = teams.Count;
        var half = Fix.Ratio(size - 1 - 2 * StartInset, 2);
        var centre = Fix.Ratio(size - 1, 2);
        var angles = SlotAngles(n);
        // The ring radius is set by the slot that hits the inset square first.
        var widest = Fix.Zero;
        foreach (long a in angles)
            widest = Fix.Max(widest, Fix.Max(Fix.Abs(FixTrig.Cos(a)), Fix.Abs(FixTrig.Sin(a))));
        var radius = half / widest;

        var seats = SeatsByTeam(teams);
        var starts = new (int X, int Y)[n];
        for (int k = 0; k < n; k++)
        {
            int x = (centre + radius * FixTrig.Cos(angles[k])).ToIntRound();
            int y = (centre + radius * FixTrig.Sin(angles[k])).ToIntRound();
            starts[seats[k]] = (x, y);
        }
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
    private static long[] SlotAngles(int n)
    {
        var angles = new long[n];
        for (int k = 0; k < n; k++) angles[k] = FirstStartAngle + k * FullTurn / n;
        if (n != 3) return angles;
        // The walk from seat 0 to seat 1 grows with the gap, the walk from seat 1 to seat 2 shrinks.
        long lo = FullTurn / 4, hi = FullTurn / 3;
        while (hi - lo > 1)
        {
            long gap = (lo + hi) / 2;
            if (GridWalk(FirstStartAngle, FirstStartAngle + gap) < GridWalk(FirstStartAngle + gap, FirstStartAngle + FullTurn - gap)) lo = gap;
            else hi = gap;
        }
        angles[1] = FirstStartAngle + lo;
        angles[2] = FirstStartAngle + FullTurn - lo;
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

    /// <summary>Offsets relative to the HQ corner, expressed for a player whose centre direction is (+1, +1).</summary>
    private static List<(string Key, int Ox, int Oy)> BuildStartKit(DetRandom rng)
    {
        var kit = new List<(string, int, int)>();
        // Ore cluster beside the base.
        for (int i = 0; i < 6; i++) kit.Add(("ore", 9 + i % 3, -2 + i / 3));
        // Two forest groves.
        for (int i = 0; i < 26; i++) kit.Add(("forest", -3 + rng.Range(0, 6), 8 + rng.Range(0, 5)));
        for (int i = 0; i < 20; i++) kit.Add(("forest", 10 + rng.Range(0, 5), 9 + rng.Range(0, 5)));
        // Second ore patch, further out.
        for (int i = 0; i < 5; i++) kit.Add(("ore", -4 + i % 3, 14 + i / 3));
        return kit;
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

    /// <summary>
    /// A rocky ridge between each pair of neighbouring bases, from near the centre to the map edge,
    /// crossed by one narrow pass at the same distance on every ridge, plus a rocky massif in the
    /// middle. Fights happen at the passes.
    /// </summary>
    private static void PaintHighlands(Map map, DetRandom rng, List<(int X, int Y)> starts, bool[] taken)
    {
        int size = map.Width, n = starts.Count;
        var centre = Fix.Ratio(size - 1, 2);
        PaintBlob(map, rng, size / 2, size / 2, size / 14, Terrain.Rock, starts);
        int inner = size / 7, outer = size;
        // Pass centred between the massif and the ring of bases, seven tiles long.
        int passAt = size * 2 / 7, passHalf = 3;
        var slots = SlotAngles(n);
        for (int k = 0; k < n; k++)
        {
            long next = k + 1 < n ? slots[k + 1] : slots[0] + FullTurn;
            long angle = (slots[k] + next) / 2;
            var cos = FixTrig.Cos(angle);
            var sin = FixTrig.Sin(angle);
            for (int step = inner * 2; step <= outer * 2; step++)
            {
                var r = Fix.Ratio(step, 2);
                int x = (centre + r * cos).ToIntRound(), y = (centre + r * sin).ToIntRound();
                bool pass = step >= (passAt - passHalf) * 2 && step <= (passAt + passHalf) * 2;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int tx = x + dx, ty = y + dy;
                        if (!map.InBounds(tx, ty)) continue;
                        // The pass stays clear of trees too, or a forest field could plug it.
                        if (pass) { taken[ty * size + tx] = true; map.SetTerrain(tx, ty, Terrain.Grass); continue; }
                        if (!NearAnyStart(starts, tx, ty, ClearRadius) && !taken[ty * size + tx]) map.SetTerrain(tx, ty, Terrain.Rock);
                    }
            }
        }
        int outcrops = size * size / 1800;
        for (int i = 0; i < outcrops; i++)
        {
            int cx = rng.Range(4, size - 4), cy = rng.Range(4, size - 4);
            PaintBlob(map, rng, cx, cy, rng.Range(2, 4), Terrain.Rock, starts);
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
        if (taken[i] || map.GetTerrain(x, y) != Terrain.Grass) return;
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
