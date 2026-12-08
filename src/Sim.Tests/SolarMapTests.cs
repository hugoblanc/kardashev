using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The solar system map (plan-technique-age3.md, lot 3; design-age3-stellaire.md, section 1): symmetric by rotation
/// from two to eight players (a half turn in a duel), the same slots, deposits and planets for every seat, nothing off
/// the board, and room for every seat's 20 Segments and Great Beam at eight players with free lanes left.
/// </summary>
public class SolarMapTests
{
    public static TheoryData<int[]> Seatings => new()
    {
        new[] { 0, 1 },
        new[] { 0, 1, 2 },
        new[] { 0, 1, 2, 3 },
        new[] { 0, 1, 0, 1 },
        new[] { 0, 1, 2, 3, 4 },
        new[] { 0, 0, 0, 1, 1, 1 },
        new[] { 0, 1, 2, 3, 4, 5, 6 },
        new[] { 0, 1, 2, 3, 4, 5, 6, 7 },
        new[] { 0, 1, 0, 1, 0, 1, 0, 1 },
        new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
    };

    private static readonly FixVec2 Sun = new(Fix.FromInt(SolarMapGenerator.Centre), Fix.FromInt(SolarMapGenerator.Centre));
    private static FixVec2 Centre(int x, int y, int size) => new(Fix.FromInt(x) + Fix.Ratio(size, 2), Fix.FromInt(y) + Fix.Ratio(size, 2));
    private static FixVec2 Forge(TheatreLayout layout, int p) => Centre(layout.StartZones[p].AnchorX, layout.StartZones[p].AnchorY, SolarMapGenerator.ForgeSize);
    private static FixVec2 CentreOf(TheatreSite s) => Centre(s.TileX, s.TileY, s.Size);
    private static IEnumerable<TheatreSite> SitesOf(TheatreLayout layout, SiteKind kind, int seat) => layout.Sites.Where(s => s.Kind == kind && s.Seat == seat);

    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_seat_gets_its_forge_its_slots_and_a_planet_of_each_kind_in_each_gap(int[] teams)
    {
        var layout = SolarMapGenerator.Generate(teams);
        var map = layout.Map;
        int n = teams.Length;
        Assert.Equal((SolarMapGenerator.Size, SolarMapGenerator.Size), (map.Width, map.Height));
        Assert.Equal((SolarMapGenerator.Centre, SolarMapGenerator.Centre), layout.Hub);
        Assert.Equal(n, layout.StartZones.Count);
        for (int p = 0; p < n; p++)
        {
            Assert.Equal(SolarMapGenerator.SegmentsPerSeat, SitesOf(layout, SiteKind.SwarmSegment, p).Count());
            Assert.Single(SitesOf(layout, SiteKind.GreatBeam, p));
        }
        Assert.Equal(n * (SolarMapGenerator.SegmentsPerSeat + 1), layout.Sites.Count);

        // A rocky planet and a gas giant with two moons in each gap, and nothing else but the Sun.
        var bodies = SolarMapGenerator.Bodies(n);
        Assert.Single(bodies, b => b.Kind == SolarBodyKind.Sun);
        for (int gap = 0; gap < n; gap++)
        {
            Assert.Single(bodies, b => b.Kind == SolarBodyKind.Rocky && b.Gap == gap);
            Assert.Single(bodies, b => b.Kind == SolarBodyKind.Giant && b.Gap == gap);
            Assert.Equal(2, bodies.Count(b => b.Kind == SolarBodyKind.Moon && b.Gap == gap));
        }
        Assert.Equal(1 + 4 * n, bodies.Count);

        // Every slot inside the capture ring, free, apart from the others and from every start zone.
        Assert.All(layout.Sites.Where(s => s.Kind == SiteKind.SwarmSegment), s =>
        {
            var r = FixVec2.Distance(CentreOf(s), Sun);
            Assert.True(r >= Fix.FromInt(SolarMapGenerator.RingInner) && r <= Fix.FromInt(SolarMapGenerator.RingOuter), $"slot at {s.TileX},{s.TileY}: {r} from the Sun");
        });
        Assert.All(layout.Sites, s => Assert.True(map.CanPlace(s.TileX, s.TileY, s.Size), $"{s.Kind} at {s.TileX},{s.TileY}"));
        for (int i = 0; i < layout.Sites.Count; i++)
            for (int j = i + 1; j < layout.Sites.Count; j++)
            {
                var (a, b) = (layout.Sites[i], layout.Sites[j]);
                Assert.False(new TileRect(a.TileX, a.TileY, a.Size, a.Size).Overlaps(b.TileX, b.TileY, b.Size), $"{a} overlaps {b}");
            }
        Assert.All(layout.Sites, s => Assert.DoesNotContain(layout.StartZones, z => z.Area.Overlaps(s.TileX, s.TileY, s.Size)));
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                var b = layout.StartZones[j].Area;
                Assert.False(layout.StartZones[i].Area.Overlaps(b.X, b.Y, b.Width), $"zones {i} and {j} overlap");
            }
        Assert.All(layout.StartZones, z => Assert.True(map.CanPlace(z.AnchorX - 1, z.AnchorY - 1, SolarMapGenerator.ForgeSize + 2)));

        // Deposits on open space, one per tile, the same count for each seat.
        Assert.All(layout.Nodes, node => Assert.Equal(Terrain.Grass, map.GetTerrain(node.X, node.Y)));
        Assert.Equal(layout.Nodes.Count, layout.Nodes.Select(node => (node.X, node.Y)).Distinct().Count());
        Assert.Equal(9 * n, layout.Nodes.Count(node => node.NodeKey == SolarMapGenerator.BeltNode));
        Assert.Equal(4 * n, layout.Nodes.Count(node => node.NodeKey == SolarMapGenerator.PlanetNode));
        Assert.Equal(6 * n, layout.Nodes.Count(node => node.NodeKey == SolarMapGenerator.HeliumNode));
    }

    /// <summary>
    /// Nothing off the board: no body beyond 105 tiles from the Sun, none nearer than 8 tiles to an edge, on the axes
    /// included (design, section 1.1); every deposit inside too.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seatings))]
    public void No_planet_nor_moon_leaves_the_board(int[] teams)
    {
        var limit = Fix.FromInt(105);
        Assert.All(SolarMapGenerator.Bodies(teams.Length), b =>
        {
            Assert.True(FixVec2.Distance(b.Centre, Sun) + Fix.FromInt(b.Radius) <= limit, $"{b.Kind} {b.Gap} reaches beyond 105 tiles");
            var near = Fix.FromInt(8 + b.Radius);
            var far = Fix.FromInt(SolarMapGenerator.Size - 8 - b.Radius);
            Assert.True(b.Centre.X >= near && b.Centre.Y >= near && b.Centre.X <= far && b.Centre.Y <= far, $"{b.Kind} {b.Gap} at {b.Centre}");
        });
        var layout = SolarMapGenerator.Generate(teams);
        Assert.All(layout.Nodes, node => Assert.True(FixVec2.Distance(FixVec2.TileCenter(node.X, node.Y), Sun) <= limit));
    }

    /// <summary>
    /// Each seat sees the same board from its Forge: as far from the Sun, from its own slots and Great Beam, from the
    /// nearest rocky planet and gas giant, and from its nearest deposits of each kind. A turn by other than a quarter
    /// lands between tiles, and both ends of a distance are rounded to a tile (up to half a tile on each axis): distances
    /// match to two tiles, half a second of a Construction swarm.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_seat_stands_as_far_from_the_sun_its_slots_the_planets_and_the_deposits(int[] teams)
    {
        var layout = SolarMapGenerator.Generate(teams);
        var bodies = SolarMapGenerator.Bodies(teams.Length);
        var tolerance = Fix.FromInt(2);
        var views = Enumerable.Range(0, teams.Length).Select(p => View(layout, bodies, p)).ToList();
        foreach (var name in views[0].Keys)
            for (int i = 0; i < views[0][name].Count; i++)
            {
                var values = views.Select(v => v[name][i]).ToList();
                Assert.True(values.Max() - values.Min() <= tolerance, $"{name} #{i}: " + string.Join(", ", values));
            }
    }

    private static Dictionary<string, List<Fix>> View(TheatreLayout layout, List<SolarBody> bodies, int p)
    {
        var forge = Forge(layout, p);
        List<Fix> Sorted(IEnumerable<FixVec2> points) => points.Select(q => FixVec2.Distance(forge, q)).Order().ToList();
        List<Fix> Nearest(string key, int count) => Sorted(layout.Nodes.Where(node => node.NodeKey == key).Select(node => FixVec2.TileCenter(node.X, node.Y))).Take(count).ToList();
        return new()
        {
            ["sun"] = [FixVec2.Distance(forge, Sun)],
            ["own slots"] = Sorted(SitesOf(layout, SiteKind.SwarmSegment, p).Select(CentreOf)),
            ["great beam"] = Sorted(SitesOf(layout, SiteKind.GreatBeam, p).Select(CentreOf)),
            ["rocky planets"] = Sorted(bodies.Where(b => b.Kind == SolarBodyKind.Rocky).Select(b => b.Centre)).Take(2).ToList(),
            ["gas giants"] = Sorted(bodies.Where(b => b.Kind == SolarBodyKind.Giant).Select(b => b.Centre)).Take(2).ToList(),
            ["belt"] = Nearest(SolarMapGenerator.BeltNode, 9),
            ["planet ore"] = Nearest(SolarMapGenerator.PlanetNode, 4),
            ["helium-3"] = Nearest(SolarMapGenerator.HeliumNode, 6),
        };
    }

    /// <summary>The duel is its own image by a half turn around the Sun, tile for tile (Hugo, 8 December 2026).</summary>
    [Fact]
    public void The_duel_is_symmetric_by_a_half_turn_and_its_great_beams_stand_on_either_side_of_the_sun()
    {
        var layout = SolarMapGenerator.Generate([0, 1]);
        var map = layout.Map;
        int last = SolarMapGenerator.Size - 1;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                Assert.Equal(map.GetTerrain(x, y), map.GetTerrain(last - x, last - y));
        (int X, int Y) Turn(int x, int y, int size) => (SolarMapGenerator.Size - x - size, SolarMapGenerator.Size - y - size);

        var nodes = layout.Nodes.Select(node => (node.NodeKey, node.X, node.Y)).ToHashSet();
        Assert.All(layout.Nodes, node => Assert.Contains((node.NodeKey, last - node.X, last - node.Y), nodes));
        var sites = layout.Sites.Select(s => (s.Kind, s.TileX, s.TileY, s.Seat)).ToHashSet();
        Assert.All(layout.Sites, s =>
        {
            var (x, y) = Turn(s.TileX, s.TileY, s.Size);
            Assert.Contains((s.Kind, x, y, 1 - s.Seat), sites);
        });
        var z0 = layout.StartZones[0];
        Assert.Equal(Turn(z0.AnchorX, z0.AnchorY, SolarMapGenerator.ForgeSize), (layout.StartZones[1].AnchorX, layout.StartZones[1].AnchorY));

        // Player 0 north, player 1 south; the two Great Beams east and west of the Sun, not side by side.
        Assert.True(Forge(layout, 0).Y < Sun.Y && Forge(layout, 1).Y > Sun.Y);
        var beam0 = CentreOf(SitesOf(layout, SiteKind.GreatBeam, 0).Single());
        var beam1 = CentreOf(SitesOf(layout, SiteKind.GreatBeam, 1).Single());
        Assert.True(beam0.X > Sun.X && beam1.X < Sun.X, $"beams at {beam0} and {beam1}");
        Assert.True(FixVec2.Distance(beam0, beam1) > Fix.FromInt(50), $"beams at {beam0} and {beam1}");
    }

    /// <summary>
    /// Each Great Beam faces an enemy neighbour when the seat has one, never an ally then (design, section 6.2). A seat
    /// between two allies (the middle of a team of three or four) has no enemy beside it: its Beam then faces an ally,
    /// the fallback the design leaves to Hugo with its question 3.
    /// </summary>
    [Theory]
    [InlineData(new[] { 0, 1 })]
    [InlineData(new[] { 0, 1, 0, 1 })]
    [InlineData(new[] { 0, 1, 2 })]
    [InlineData(new[] { 0, 0, 1, 1, 2, 2, 3, 3 })]
    [InlineData(new[] { 0, 0, 0, 1, 1, 1 })]
    [InlineData(new[] { 0, 0, 0, 0, 1, 1, 1, 1 })]
    public void Each_great_beam_faces_an_enemy_neighbour_when_the_seat_has_one(int[] teams)
    {
        var layout = SolarMapGenerator.Generate(teams);
        int n = teams.Length, checkedSeats = 0;
        for (int p = 0; p < n; p++)
        {
            var neighbours = Enumerable.Range(0, n).Where(q => q != p).OrderBy(q => FixVec2.Distance(Forge(layout, p), Forge(layout, q))).Take(System.Math.Min(2, n - 1));
            if (neighbours.All(q => teams[q] == teams[p])) continue;
            var beam = CentreOf(SitesOf(layout, SiteKind.GreatBeam, p).Single());
            var nearest = Enumerable.Range(0, n).Where(q => q != p).MinBy(q => FixVec2.Distance(beam, Forge(layout, q)));
            Assert.NotEqual(teams[p], teams[nearest]);
            checkedSeats++;
        }
        Assert.True(checkedSeats >= n / 2, $"{checkedSeats} seats with an enemy neighbour");
    }

    /// <summary>
    /// The place test of the plan: at eight players, every seat's 20 Segments stand on its slots and its Great Beam slot
    /// stays free, and the ring keeps free lanes: every Forge reaches every other one and the lane round the Sun, every
    /// Segment keeps a free tile beside it that its builders reach, and each gap between two arcs crosses the ring by itself.
    /// </summary>
    [Theory]
    [InlineData(new[] { 0, 1, 2, 3, 4, 5, 6, 7 })]
    [InlineData(new[] { 0, 1, 0, 1, 0, 1, 0, 1 })]
    [InlineData(new[] { 0, 1, 2 })]
    [InlineData(new[] { 0, 1 })]
    public void Twenty_segments_and_the_great_beam_fit_every_seat_with_free_lanes(int[] teams)
    {
        var layout = SolarMapGenerator.Generate(teams);
        var map = layout.Map;
        var blocked = new bool[map.Width, map.Height];
        foreach (var s in layout.Sites)
            for (int y = s.TileY; y < s.TileY + s.Size; y++)
                for (int x = s.TileX; x < s.TileX + s.Size; x++)
                    blocked[x, y] = true;
        var z0 = layout.StartZones[0];
        var reached = Flood(map, blocked, z0.AnchorX - 1, z0.AnchorY - 1);

        Assert.All(layout.StartZones, z => Assert.True(reached[z.AnchorX - 1, z.AnchorY - 1], $"Forge at {z.AnchorX},{z.AnchorY} cut off"));
        int c = SolarMapGenerator.Centre, lane = SolarMapGenerator.SunRadius + 1;
        foreach (var (x, y) in new[] { (c, c - lane - 1), (c + lane, c), (c, c + lane), (c - lane - 1, c) })
            Assert.True(reached[x, y], $"the lane round the Sun is cut at {x},{y}");
        Assert.All(layout.Sites, s => Assert.True(Beside(s).Any(t => reached[t.X, t.Y]), $"{s.Kind} of seat {s.Seat} at {s.TileX},{s.TileY} walled in"));

        // Every gap between two arcs is a lane across the ring on its own: from outside the ring to the lane round
        // the Sun without leaving the sector around that gap (half an arc on each side).
        int n = teams.Length;
        for (int gap = 0; gap < n; gap++)
        {
            double angle = (270 + (2 * gap + 1) * 180.0 / n) * System.Math.PI / 180, half = System.Math.PI / n;
            (int X, int Y) At(double r) => ((int)System.Math.Floor(c + r * System.Math.Cos(angle)), (int)System.Math.Floor(c + r * System.Math.Sin(angle)));
            bool InSector(int x, int y)
            {
                double dx = x + 0.5 - c, dy = y + 0.5 - c, d = System.Math.Atan2(dy, dx) - angle;
                d = System.Math.IEEERemainder(d, 2 * System.Math.PI);
                return System.Math.Abs(d) <= half && dx * dx + dy * dy <= 36 * 36;
            }
            var outside = At(35);
            var sector = Flood(map, blocked, outside.X, outside.Y, InSector);
            var inner = At(SolarMapGenerator.SunRadius + 2);
            Assert.True(sector[inner.X, inner.Y], $"gap {gap}: no lane across the ring from {outside} to {inner}");
        }
    }

    private static IEnumerable<(int X, int Y)> Beside(TheatreSite s)
    {
        for (int i = 0; i < s.Size; i++)
        {
            yield return (s.TileX + i, s.TileY - 1);
            yield return (s.TileX + i, s.TileY + s.Size);
            yield return (s.TileX - 1, s.TileY + i);
            yield return (s.TileX + s.Size, s.TileY + i);
        }
    }

    /// <summary>Open tiles reached from (x, y) by the four straight steps, the strictest way through a gap.</summary>
    private static bool[,] Flood(Map map, bool[,] blocked, int x, int y, System.Func<int, int, bool>? within = null)
    {
        var reached = new bool[map.Width, map.Height];
        var queue = new Queue<(int X, int Y)>();
        reached[x, y] = true;
        queue.Enqueue((x, y));
        while (queue.Count > 0)
        {
            var (cx, cy) = queue.Dequeue();
            foreach (var (nx, ny) in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) })
            {
                if (!map.IsWalkable(nx, ny) || blocked[nx, ny] || reached[nx, ny] || within?.Invoke(nx, ny) == false) continue;
                reached[nx, ny] = true;
                queue.Enqueue((nx, ny));
            }
        }
        return reached;
    }

    /// <summary>Through the real rules, at eight players: each player raises its 20 Segments on its own slots, never on another's.</summary>
    [Fact]
    public void At_eight_players_each_player_builds_its_twenty_segments_on_its_own_slots_only()
    {
        var sim = Simulation.CreateSandbox(8, 64);
        int solar = sim.SandboxAddSolar(swarms: 0);
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey].Index;
        var slots = sim.Theatres[solar].Sites.Where(s => s.Kind == SiteKind.SwarmSegment).ToList();
        foreach (var s in slots)
        {
            Assert.True(sim.CanBuildAt(s.Seat, solar, segment, s.TileX, s.TileY), $"seat {s.Seat} at {s.TileX},{s.TileY}");
            Assert.False(sim.CanBuildAt((s.Seat + 1) % 8, solar, segment, s.TileX, s.TileY));
        }
        foreach (var s in slots) Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, s.Seat, s.TileX, s.TileY, solar));
        for (int p = 0; p < 8; p++)
            Assert.Equal(SolarMapGenerator.SegmentsPerSeat, sim.Entities.Count(e => e.Owner == p && e.Kind == EntityKind.Building && e.DefIndex == segment));
        Assert.All(sim.Theatres[solar].Sites.Where(s => s.Kind == SiteKind.GreatBeam), s => Assert.True(sim.Theatres[solar].Map.CanPlace(s.TileX, s.TileY, s.Size)));
    }

    /// <summary>The worst path search of the bare map stays well under the theatre's budget (a sweep over the map).</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    public void Ship_paths_across_the_system_stay_within_the_budget(int players)
    {
        var map = SolarMapGenerator.Generate(Enumerable.Range(0, players).ToArray()).Map;
        var def = new GameContent().Theatres[GameContent.SolarTheatre];
        long worst = 0;
        string at = "";
        int c = SolarMapGenerator.Centre;
        for (int sx = 4; sx < map.Width; sx += 29)
            for (int sy = 4; sy < map.Height; sy += 29)
                foreach (var (gx, gy) in new[] { (map.Width - 1 - sx, map.Height - 1 - sy), (c, c), (c + 95, c), (c, c - 95) })
                {
                    if (!map.IsWalkable(sx, sy)) continue;
                    var pf = new Pathfinder(map, def.PathSearchBudget, def.BlockedGoalRings);
                    var path = pf.FindPath(sx, sy, gx, gy);
                    if (pf.Expanded > worst) { worst = pf.Expanded; at = $"{sx},{sy} to {gx},{gy}"; }
                    if (map.IsWalkable(gx, gy)) Assert.Equal((gx, gy), path[^1]);
                }
        Assert.True(worst * 3 / 2 < def.PathSearchBudget, $"worst {worst} nodes, {at}");
    }
}
