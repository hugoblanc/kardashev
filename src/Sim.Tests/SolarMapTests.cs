using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The solar system map, drawn from the match's seed since lot E1 (conception-cartes-age2-age3.md): the same kit for
/// every seat turned around the Sun, from two to eight players (an exact half turn in a duel, a quarter at four), nothing
/// off the board, a capture disk around the Sun where every player's twenty Segments and Great Beam fit, and a board that
/// changes with the seed and grows with the Earth's size.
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

    public static TheatreLayout Generate(int[] teams, ulong seed = 1, int? size = null) =>
        SolarMapGenerator.Generate(teams, seed, size ?? MapSizes.MinFor(teams.Length));

    private static FixVec2 Sun(TheatreLayout layout) => FixVec2.FromInts(layout.Hub.X, layout.Hub.Y);
    private static FixVec2 Centre(int x, int y, int size) => new(Fix.FromInt(x) + Fix.Ratio(size, 2), Fix.FromInt(y) + Fix.Ratio(size, 2));
    private static FixVec2 Forge(TheatreLayout layout, int p) => Centre(layout.StartZones[p].AnchorX, layout.StartZones[p].AnchorY, SolarMapGenerator.ForgeSize);

    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_seat_gets_its_forge_far_out_with_its_deposits_and_nothing_overlaps(int[] teams)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var layout = Generate(teams, seed);
            var map = layout.Map;
            var disk = layout.Solar!;
            int n = teams.Length;
            Assert.Equal(n, layout.StartZones.Count);
            Assert.Empty(layout.Sites);
            Assert.Equal((map.Width / 2, map.Height / 2), layout.Hub);
            Assert.Equal(Terrain.Rock, map.GetTerrain(layout.Hub.X, layout.Hub.Y));
            Assert.Equal((SolarMapGenerator.CaptureInner, SolarMapGenerator.CaptureOuterFor(n)), (disk.CaptureInner, disk.CaptureOuter));
            Assert.Equal(0, layout.Nodes.Count % n);
            Assert.All(layout.Nodes, node => Assert.Equal(Terrain.Grass, map.GetTerrain(node.X, node.Y)));
            Assert.Equal(layout.Nodes.Count, layout.Nodes.Select(node => (node.X, node.Y)).Distinct().Count());
            // No deposit in the capture disk: it is the Segments' own.
            Assert.All(layout.Nodes, node => Assert.True(FixVec2.Distance(FixVec2.TileCenter(node.X, node.Y), Sun(layout)) > Fix.FromInt(disk.CaptureOuter), $"{node.NodeKey} at {node.X},{node.Y}"));
            for (int i = 0; i < n; i++)
            {
                Assert.True(map.CanPlace(layout.StartZones[i].AnchorX - 1, layout.StartZones[i].AnchorY - 1, SolarMapGenerator.ForgeSize + 2));
                Assert.True(FixVec2.Distance(Forge(layout, i), Sun(layout)) > Fix.FromInt(disk.CaptureOuter + 25), $"Forge {i} too near the Sun");
                for (int j = i + 1; j < n; j++)
                {
                    var b = layout.StartZones[j].Area;
                    Assert.False(layout.StartZones[i].Area.Overlaps(b.X, b.Y, b.Width), $"zones {i} and {j} overlap");
                }
            }
            var reached = OrbitRingTests.Flood(map, layout.StartZones[0].AnchorX - 1, layout.StartZones[0].AnchorY);
            Assert.All(layout.StartZones, z => Assert.Contains((z.AnchorX - 1, z.AnchorY), reached));
        }
    }

    [Theory]
    [MemberData(nameof(Seatings))]
    public void No_planet_nor_moon_leaves_the_board_or_enters_the_capture_disk(int[] teams)
    {
        var layout = Generate(teams, seed: 4);
        var disk = layout.Solar!;
        int side = layout.Map.Width;
        Assert.Equal(1, disk.Bodies.Count(b => b.Kind == SolarBodyKind.Sun));
        Assert.All(disk.Bodies.Where(b => b.Kind != SolarBodyKind.Sun), b =>
        {
            var near = Fix.FromInt(2 + b.Radius);
            var far = Fix.FromInt(side - 2 - b.Radius);
            Assert.True(b.Centre.X >= near && b.Centre.Y >= near && b.Centre.X <= far && b.Centre.Y <= far, $"{b.Kind} {b.Gap} at {b.Centre}");
            Assert.True(FixVec2.Distance(b.Centre, Sun(layout)) - Fix.FromInt(b.Radius) > Fix.FromInt(disk.CaptureOuter), $"{b.Kind} {b.Gap} in the capture disk");
        });
    }

    /// <summary>
    /// Each seat sees the same board from its Forge: as far from the Sun, the nearest planets and its nearest deposits of
    /// each kind. Exact at two and four players (whole turns of the grid); otherwise both ends of a distance round to a
    /// tile, and a few tiles of difference remain.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_seat_stands_as_far_from_the_sun_the_planets_and_the_deposits(int[] teams)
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
        var forge = Forge(layout, p);
        var bodies = layout.Solar!.Bodies;
        List<Fix> Sorted(IEnumerable<FixVec2> points) => points.Select(q => FixVec2.Distance(forge, q)).Order().ToList();
        List<Fix> Nearest(string key, int count) => Sorted(layout.Nodes.Where(node => node.NodeKey == key).Select(node => FixVec2.TileCenter(node.X, node.Y))).Take(count).ToList();
        return new()
        {
            ["sun"] = [FixVec2.Distance(forge, Sun(layout))],
            ["rocky planet"] = Sorted(bodies.Where(b => b.Kind == SolarBodyKind.Rocky).Select(b => b.Centre)).Take(1).ToList(),
            ["gas giant"] = Sorted(bodies.Where(b => b.Kind == SolarBodyKind.Giant).Select(b => b.Centre)).Take(1).ToList(),
            ["belt"] = Nearest(SolarMapGenerator.BeltNode, 6),
            ["planet ore"] = Nearest(SolarMapGenerator.PlanetNode, 4),
            ["helium-3"] = Nearest(SolarMapGenerator.HeliumNode, 3),
        };
    }

    /// <summary>The duel is its own image by a half turn around the Sun, tile for tile.</summary>
    [Fact]
    public void The_duel_is_symmetric_by_a_half_turn()
    {
        var layout = Generate([0, 1], seed: 6);
        var map = layout.Map;
        int s = map.Width;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
                Assert.Equal(map.GetTerrain(x, y), map.GetTerrain(s - 1 - x, s - 1 - y));
        var nodes = layout.Nodes.Select(n => (n.NodeKey, n.X, n.Y)).ToHashSet();
        Assert.All(layout.Nodes, n => Assert.Contains((n.NodeKey, s - 1 - n.X, s - 1 - n.Y), nodes));
        var (a, b) = (layout.StartZones[0], layout.StartZones[1]);
        Assert.Equal((s - a.AnchorX - SolarMapGenerator.ForgeSize, s - a.AnchorY - SolarMapGenerator.ForgeSize), (b.AnchorX, b.AnchorY));
    }

    /// <summary>The same seed lays the same system; other seeds other ones; and the system follows the Earth's size from the menu.</summary>
    [Fact]
    public void The_system_changes_with_the_seed_and_grows_with_the_earth()
    {
        int[] duel = [0, 1];
        var a = Generate(duel, 1);
        Assert.Equal(a.Nodes, Generate(duel, 1).Nodes);
        Assert.Equal(a.StartZones, Generate(duel, 1).StartZones);
        Assert.Equal(a.Solar!.Bodies, Generate(duel, 1).Solar!.Bodies);
        foreach (ulong seed in new ulong[] { 2, 3, 4 })
        {
            var b = Generate(duel, seed);
            Assert.NotEqual(a.StartZones, b.StartZones);
            Assert.NotEqual(a.Solar!.Bodies, b.Solar!.Bodies);
            Assert.NotEqual(SpaceTestUtil.Shape(a), SpaceTestUtil.Shape(b));
        }
        Assert.True(Generate(duel, 1, MapSizes.Large).Map.Width > Generate(duel, 1, MapSizes.Medium).Map.Width);
    }

    /// <summary>
    /// At eight players every player raises its twenty Segments in the capture disk, the nearest its own side, and still
    /// finds room for its Great Beam: the disk widens with the players (SolarMapGenerator.CaptureOuterFor).
    /// </summary>
    [Fact]
    public void At_eight_players_everyone_raises_twenty_segments_and_a_great_beam_in_the_disk()
    {
        var sim = Simulation.CreateSandbox(8, 64);
        int solar = sim.SandboxAddSolar(swarms: 0);
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey].Index;
        for (int round = 1; round <= 20; round++)
            for (int p = 0; p < 8; p++) sim.RaiseSegments(p, round);
        for (int p = 0; p < 8; p++)
        {
            Assert.Equal(20, sim.Entities.Count(e => e.Owner == p && e.Kind == EntityKind.Building && e.DefIndex == segment));
            var (x, y) = sim.CaptureSpot(p, GameContent.GreatBeamKey);
            Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.GreatBeamKey, p, x, y, solar));
        }
    }

    /// <summary>The worst path search of the bare map stays well under the theatre's budget (a sweep over the map).</summary>
    [Theory]
    [InlineData(2, MapSizes.Small)]
    [InlineData(3, MapSizes.Medium)]
    [InlineData(4, MapSizes.Medium)]
    [InlineData(8, MapSizes.Large)]
    public void Ship_paths_across_the_system_stay_within_the_budget(int players, int size)
    {
        var layout = Generate(Enumerable.Range(0, players).ToArray(), 1, size);
        var map = layout.Map;
        var def = new GameContent().Theatres[GameContent.SolarTheatre];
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
