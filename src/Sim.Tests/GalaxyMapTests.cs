using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The galactic arm, drawn from the match's seed (lot 3 of plan-technique-age4.md): the same kit for every seat turned around
/// the black hole, from two to eight players and in teams, four stars per seat, nothing off the board, every start reachable,
/// a board that changes with the seed and grows with the Earth, and ship paths around the black hole within the budget.
/// </summary>
public class GalaxyMapTests
{
    public static TheoryData<int[]> Seatings => SolarMapTests.Seatings;

    public static TheatreLayout Generate(int[] teams, ulong seed = 1, int? size = null) =>
        GalaxyMapGenerator.Generate(teams, seed, size ?? MapSizes.MinFor(teams.Length));

    /// <summary>
    /// Simulation.Create generates the galaxy for every match of age 4: every player count fits at every map size it may
    /// pick, from the smallest to Huge, whatever the seed.
    /// </summary>
    [Fact]
    public void Every_player_count_fits_at_every_map_size()
    {
        foreach (int n in Enumerable.Range(MatchSetup.MinPlayers, MatchSetup.MaxPlayers - MatchSetup.MinPlayers + 1))
            foreach (int size in new[] { MapSizes.Small, MapSizes.Medium, MapSizes.Large, MapSizes.Huge }.Where(s => s >= MapSizes.MinFor(n)))
                for (ulong seed = 1; seed <= 8; seed++)
                    Assert.Equal(n, Generate(Enumerable.Range(0, n).ToArray(), seed, size).StartZones.Count);
    }

    private static FixVec2 Centre(TheatreLayout layout) => FixVec2.FromInts(layout.Hub.X, layout.Hub.Y);
    private static FixVec2 Citadel(TheatreLayout layout, int p) =>
        new(Fix.FromInt(layout.StartZones[p].AnchorX) + Fix.Ratio(GalaxyMapGenerator.CitadelSize, 2),
            Fix.FromInt(layout.StartZones[p].AnchorY) + Fix.Ratio(GalaxyMapGenerator.CitadelSize, 2));

    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_seat_gets_its_citadel_its_three_stars_and_its_ruin_and_nothing_overlaps(int[] teams)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var layout = Generate(teams, seed);
            var map = layout.Map;
            var galaxy = layout.Galaxy!;
            int n = teams.Length;
            Assert.Equal(n, layout.StartZones.Count);
            Assert.Equal((map.Width / 2, map.Height / 2), layout.Hub);
            Assert.Equal(Terrain.Rock, map.GetTerrain(layout.Hub.X, layout.Hub.Y));
            // Four stars per seat (design, section 1.2): its home, two near ones, and the blue giant of the gap that follows it.
            Assert.Equal(4 * n, layout.Stars!.Count);
            Assert.Equal(n, layout.Stars.Count(s => s.Kind == StarKind.BlueGiant && s.Seat < 0));
            Assert.Equal(n, galaxy.DeadStars.Count);
            for (int p = 0; p < n; p++)
            {
                var own = layout.Stars.Where(s => s.Seat == p).Select(s => s.Kind).Order().ToList();
                Assert.Equal([StarKind.RedDwarf, StarKind.YellowDwarf, StarKind.YellowDwarf], own);
                Assert.Single(layout.Sites, s => s.Kind == SiteKind.Ruin && s.Seat == p);
                var zone = layout.StartZones[p];
                Assert.True(map.CanPlace(zone.AnchorX - 1, zone.AnchorY - 1, GalaxyMapGenerator.CitadelSize + 2), $"Citadel {p}");
                // The zone holds its stars and its ruin, and touches no one else's.
                Assert.All(layout.Stars.Where(s => s.Seat == p), s => Assert.True(zone.Overlaps(s.Centre.X.ToIntFloor(), s.Centre.Y.ToIntFloor(), 1)));
                for (int q = 0; q < n; q++)
                    if (q != p)
                        Assert.All(layout.Stars.Where(s => s.Seat == q), s => Assert.False(zone.Overlaps(s.Centre.X.ToIntFloor(), s.Centre.Y.ToIntFloor(), 1), $"zone {p} on a star of {q}"));
            }
            // One ruin per seat in its zone, one per gap, and by the accretion disk one for two seats (one per seat at odd counts).
            Assert.Equal(2 * n + (n % 2 == 1 ? n : n / 2), layout.Sites.Count(s => s.Kind == SiteKind.Ruin));
            Assert.All(layout.Sites, s => Assert.True(map.CanPlace(s.TileX, s.TileY, s.Size), $"ruin at {s.TileX},{s.TileY}"));
            Assert.All(layout.Nodes, node => Assert.Equal(Terrain.Grass, map.GetTerrain(node.X, node.Y)));
            Assert.Equal(layout.Nodes.Count, layout.Nodes.Select(node => (node.X, node.Y)).Distinct().Count());
            Assert.Equal(3 * n, layout.Nodes.Count(node => node.NodeKey == GalaxyMapGenerator.DeadStarNode));
            Assert.Equal(2 * n, layout.Nodes.Count(node => node.NodeKey == GalaxyMapGenerator.AccretionNode));
            Assert.All(layout.Nodes.Where(node => node.NodeKey == GalaxyMapGenerator.AccretionNode), node =>
                Assert.InRange(FixVec2.Distance(FixVec2.TileCenter(node.X, node.Y), Centre(layout)).ToIntRound(), GalaxyMapGenerator.AccretionInner, GalaxyMapGenerator.AccretionOuter));
            Assert.InRange(galaxy.Nebulae.Count, 3 * n, 6 * n);
            Assert.Contains(Enumerable.Range(0, map.Width), x => map.IsSlow(x, x) || Enumerable.Range(0, map.Height).Any(y => map.IsSlow(x, y)));
            var reached = OrbitRingTests.Flood(map, layout.StartZones[0].AnchorX - 1, layout.StartZones[0].AnchorY);
            Assert.All(layout.StartZones, z => Assert.Contains((z.AnchorX - 1, z.AnchorY), reached));
            Assert.All(layout.Nodes, node => Assert.Contains((node.X, node.Y), reached));
        }
    }

    [Theory]
    [MemberData(nameof(Seatings))]
    public void Nothing_leaves_the_board_nor_lands_in_the_accretion_disk(int[] teams)
    {
        var layout = Generate(teams, seed: 4);
        int side = layout.Map.Width;
        var things = layout.Stars!.Select(s => (s.Centre, s.Outer)).Concat(layout.Galaxy!.DeadStars.Select(d => (d.Centre, d.Radius)))
            .Concat(layout.Galaxy.Nebulae.Select(d => (d.Centre, d.Radius)));
        Assert.All(things, t =>
        {
            Assert.True(t.Centre.X > Fix.FromInt(t.Item2 + 2) && t.Centre.Y > Fix.FromInt(t.Item2 + 2)
                        && t.Centre.X < Fix.FromInt(side - 2 - t.Item2) && t.Centre.Y < Fix.FromInt(side - 2 - t.Item2), $"at {t.Centre}");
            Assert.True(FixVec2.Distance(t.Centre, Centre(layout)) - Fix.FromInt(t.Item2) > Fix.FromInt(GalaxyMapGenerator.AccretionOuter), $"at {t.Centre}");
        });
        // A star's disk is open space around its body: no deposit, ruin nor rock of anything else in it.
        foreach (var s in layout.Stars!)
        {
            for (int y = s.Centre.Y.ToIntFloor() - s.Outer; y <= s.Centre.Y.ToIntFloor() + s.Outer; y++)
                for (int x = s.Centre.X.ToIntFloor() - s.Outer; x <= s.Centre.X.ToIntFloor() + s.Outer; x++)
                    if (SeatRotation.InDisk(x, y, s.Centre, s.Outer) && !SeatRotation.InDisk(x, y, s.Centre, s.Body))
                        Assert.Equal(Terrain.Grass, layout.Map.GetTerrain(x, y));
            Assert.DoesNotContain(layout.Nodes, node => SeatRotation.InDisk(node.X, node.Y, s.Centre, s.Outer + 1));
            Assert.DoesNotContain(layout.Sites, r => new TileDisk(s.Centre, s.Outer).Touches(r.TileX, r.TileY, r.Size));
        }
    }

    /// <summary>
    /// Each seat sees the same board from its Citadel: as far from the black hole, from its own stars and ruin, from the
    /// nearest giants and dead stars, deposits and ruins. Exact at two and four players (whole turns of the grid); otherwise
    /// both ends of a distance round to a tile, and a few tiles of difference remain.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_seat_stands_as_far_from_the_centre_the_stars_and_the_deposits(int[] teams)
    {
        var layout = Generate(teams, seed: 2);
        var tolerance = Fix.FromInt(teams.Length is 2 or 4 ? 0 : 3);
        var views = Enumerable.Range(0, teams.Length).Select(p => View(layout, p)).ToList();
        foreach (var name in views[0].Keys)
            for (int i = 0; i < views[0][name].Count; i++)
            {
                var values = views.Select(v => v[name][i]).ToList();
                Assert.True(values.Max() - values.Min() <= tolerance + Fix.One, $"{name} #{i}: " + string.Join(", ", values));
            }
    }

    private static Dictionary<string, List<Fix>> View(TheatreLayout layout, int p)
    {
        var citadel = Citadel(layout, p);
        List<Fix> Sorted(IEnumerable<FixVec2> points) => points.Select(q => FixVec2.Distance(citadel, q)).Order().ToList();
        List<Fix> Nearest(string key, int count) => Sorted(layout.Nodes.Where(node => node.NodeKey == key).Select(node => FixVec2.TileCenter(node.X, node.Y))).Take(count).ToList();
        return new()
        {
            ["centre"] = [FixVec2.Distance(citadel, Centre(layout))],
            ["own stars"] = Sorted(layout.Stars!.Where(s => s.Seat == p).Select(s => s.Centre)),
            ["blue giants"] = Sorted(layout.Stars!.Where(s => s.Kind == StarKind.BlueGiant).Select(s => s.Centre)).Take(2).ToList(),
            ["dead stars"] = Sorted(layout.Galaxy!.DeadStars.Select(d => d.Centre)).Take(2).ToList(),
            ["dead star matter"] = Nearest(GalaxyMapGenerator.DeadStarNode, 6),
            ["accretion matter"] = Nearest(GalaxyMapGenerator.AccretionNode, 4),
            ["own ruin"] = Sorted(layout.Sites.Where(s => s.Seat == p).Select(s => FixVec2.TileCenter(s.TileX + 1, s.TileY + 1))),
        };
    }

    /// <summary>The duel is its own image by a half turn around the black hole, tile for tile, nebulae included.</summary>
    [Fact]
    public void The_duel_is_symmetric_by_a_half_turn()
    {
        var layout = Generate([0, 1], seed: 6);
        var map = layout.Map;
        int s = map.Width;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Assert.Equal(map.GetTerrain(x, y), map.GetTerrain(s - 1 - x, s - 1 - y));
                Assert.Equal(map.IsSlow(x, y), map.IsSlow(s - 1 - x, s - 1 - y));
            }
        var nodes = layout.Nodes.Select(n => (n.NodeKey, n.X, n.Y)).ToHashSet();
        Assert.All(layout.Nodes, n => Assert.Contains((n.NodeKey, s - 1 - n.X, s - 1 - n.Y), nodes));
        var (a, b) = (layout.StartZones[0], layout.StartZones[1]);
        Assert.Equal((s - a.AnchorX - GalaxyMapGenerator.CitadelSize, s - a.AnchorY - GalaxyMapGenerator.CitadelSize), (b.AnchorX, b.AnchorY));
    }

    /// <summary>The same seed lays the same galaxy; other seeds other ones; and the galaxy follows the Earth's size from the menu.</summary>
    [Fact]
    public void The_galaxy_changes_with_the_seed_and_grows_with_the_earth()
    {
        int[] duel = [0, 1];
        var a = Generate(duel, 1);
        var again = Generate(duel, 1);
        Assert.Equal(a.Nodes, again.Nodes);
        Assert.Equal(a.Stars, again.Stars);
        Assert.Equal(a.Sites, again.Sites);
        Assert.Equal(a.Galaxy!.Nebulae, again.Galaxy!.Nebulae);
        foreach (ulong seed in new ulong[] { 2, 3, 4 })
        {
            var b = Generate(duel, seed);
            Assert.NotEqual(a.Stars, b.Stars);
            Assert.NotEqual(SpaceTestUtil.Shape(a), SpaceTestUtil.Shape(b));
        }
        Assert.Equal(OrbitMapGenerator.SideFor(MapSizes.Medium), Generate(duel, 1, MapSizes.Medium).Map.Width);
        Assert.True(Generate(duel, 1, MapSizes.Large).Map.Width > Generate(duel, 1, MapSizes.Medium).Map.Width);
    }

    /// <summary>
    /// How many Collectors a star holds, at the minimum spacing (design, section 1.1): a red dwarf 3 to 4, a yellow one 6 to 8,
    /// a blue giant 10 to 12. Raised greedily, ring by ring from the star, as a player fills a disk.
    /// </summary>
    [Fact]
    public void A_red_dwarf_holds_a_few_collectors_a_yellow_one_more_and_a_blue_giant_the_most()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int galaxy = sim.SandboxAddGalaxy(replicators: 0);
        var t = sim.Theatres[galaxy];
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var counts = new Dictionary<StarKind, List<int>>();
        foreach (var star in t.Stars)
        {
            int raised = 0, cx = star.Centre.X.ToIntFloor(), cy = star.Centre.Y.ToIntFloor();
            for (int ring = 0; ring <= star.Outer + 1; ring++)
                for (int y = cy - ring; y <= cy + ring; y++)
                    for (int x = cx - ring; x <= cx + ring; x++)
                        if (System.Math.Max(System.Math.Abs(x - cx), System.Math.Abs(y - cy)) == ring && sim.CanBuildAt(star.Seat < 0 ? 0 : star.Seat, galaxy, collector.Index, x, y))
                        {
                            sim.SandboxSpawnBuilding(GameContent.StellarCollectorKey, star.Seat < 0 ? 0 : star.Seat, x, y, galaxy);
                            raised++;
                        }
            (counts.TryGetValue(star.Kind, out var list) ? list : counts[star.Kind] = []).Add(raised);
        }
        Assert.All(counts[StarKind.RedDwarf], c => Assert.InRange(c, 3, 4));
        Assert.All(counts[StarKind.YellowDwarf], c => Assert.InRange(c, 6, 8));
        Assert.All(counts[StarKind.BlueGiant], c => Assert.InRange(c, 10, 12));
    }

    /// <summary>The worst path search of the bare map stays well under the theatre's budget (a sweep across the black hole).</summary>
    [Theory]
    [InlineData(2, MapSizes.Small)]
    [InlineData(3, MapSizes.Medium)]
    [InlineData(4, MapSizes.Medium)]
    [InlineData(8, MapSizes.Large)]
    public void Ship_paths_across_the_galaxy_stay_within_the_budget(int players, int size)
    {
        var layout = Generate(Enumerable.Range(0, players).ToArray(), 1, size);
        var map = layout.Map;
        var def = new GameContent().Theatres[GameContent.GalaxyTheatre];
        int budget = Theatre.SearchBudget(def, map), step = map.Width / 8;
        var (c, cy) = layout.Hub;
        long worst = 0;
        string at = "";
        for (int sx = 4; sx < map.Width; sx += step)
            for (int sy = 4; sy < map.Height; sy += step)
                foreach (var (gx, gy) in new[] { (map.Width - 1 - sx, map.Height - 1 - sy), (c, cy), (map.Width - 5, cy), (c, 4) })
                {
                    if (!map.IsWalkable(sx, sy)) continue;
                    var pf = new Pathfinder(map, budget, def.BlockedGoalRings);
                    var path = pf.FindPath(sx, sy, gx, gy);
                    if (pf.Expanded > worst) { worst = pf.Expanded; at = $"{sx},{sy} to {gx},{gy}"; }
                    if (map.IsWalkable(gx, gy)) Assert.Equal((gx, gy), path[^1]);
                }
        Assert.True(worst * 3 / 2 < budget, $"worst {worst} nodes, {at}");
    }
}
