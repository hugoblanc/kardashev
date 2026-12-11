using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Core;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The seed changes the Earth from one match to the next (Hugo, 11/12: "the trees and mines are always in the same place, I
/// always start top left"): the corner of each player, the start kit, the contested fields and the land. Within one match,
/// every seat still gets the same kit, mirrored toward the centre, and allies stay neighbours.
/// </summary>
public class MapVarietyTests
{
    private static MatchSetup Setup(int[] teams, MapType type, ulong seed) => MultiplayerTests.Setup(teams, type, seed: seed);

    private static MapGenerator.Result Generate(MatchSetup setup) => MapGenerator.Generate(setup, new DetRandom(setup.Seed));

    [Fact]
    public void Player_zero_starts_in_every_corner_over_the_seeds()
    {
        var corners = new HashSet<(int, int)>();
        for (ulong seed = 1; seed <= 40; seed++) corners.Add(Generate(Setup([0, 1], MapType.Continent, seed)).Starts[0]);
        Assert.Equal(4, corners.Count);
    }

    [Fact]
    public void Different_seeds_give_different_start_kits()
    {
        var kits = new HashSet<string>();
        var shapes = new HashSet<(MapGenerator.KitSide, MapGenerator.KitSide)>();
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var kit = MapGenerator.BuildStartKit(new DetRandom(seed));
            kits.Add(string.Join(";", kit.Nodes.Select(n => $"{n.Key}{n.Ox},{n.Oy}")));
            shapes.Add((kit.MainOre, kit.SecondOre));
        }
        Assert.Equal(30, kits.Count);
        // Main ore on either flank or behind, the second on another side: seven pairs in all.
        Assert.True(shapes.Count >= 5, $"only {shapes.Count} ore layouts in 30 seeds");
    }

    [Theory]
    [InlineData(MapType.Continent)]
    [InlineData(MapType.Highlands)]
    [InlineData(MapType.Archipelago)]
    public void The_same_seed_gives_exactly_the_same_map(MapType type)
    {
        var setup = Setup([0, 1, 2, 3], type, 9);
        var a = Generate(setup);
        var b = Generate(setup);
        Assert.Equal(a.Starts, b.Starts);
        Assert.Equal(a.Nodes, b.Nodes);
        Assert.Equal(Tiles(a.Map), Tiles(b.Map));
    }

    /// <summary>Beyond the start kits, the contested fields and the land change with the seed, on every map type.</summary>
    [Theory]
    [InlineData(MapType.Continent)]
    [InlineData(MapType.Lakes)]
    [InlineData(MapType.Highlands)]
    [InlineData(MapType.Desert)]
    [InlineData(MapType.Tundra)]
    [InlineData(MapType.Jungle)]
    [InlineData(MapType.Savanna)]
    [InlineData(MapType.Archipelago)]
    [InlineData(MapType.Pangaea)]
    public void Different_seeds_give_different_fields_and_land(MapType type)
    {
        var a = Generate(Setup([0, 1], type, 1));
        var b = Generate(Setup([0, 1], type, 2));
        var fieldsA = Contested(a);
        var fieldsB = Contested(b);
        int shared = fieldsA.Intersect(fieldsB).Count();
        Assert.True(shared * 2 < System.Math.Min(fieldsA.Count, fieldsB.Count), $"{type}: {shared} of {fieldsA.Count} contested deposits in the same place");
        var tilesA = Tiles(a.Map);
        var tilesB = Tiles(b.Map);
        int same = tilesA.Zip(tilesB).Count(p => p.First == p.Second);
        Assert.True(same < tilesA.Count * 95 / 100, $"{type}: {same} of {tilesA.Count} tiles alike");
    }

    public static IEnumerable<object[]> EveryCountAndType() => MultiplayerTests.EveryCountAndType();

    /// <summary>Every deposit of the kit stands at every start, at the same offset once mirrored toward the centre.</summary>
    [Theory]
    [MemberData(nameof(EveryCountAndType))]
    public void Every_player_gets_the_whole_kit_mirrored(int players, MapType type)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3, 4 })
        {
            var setup = Setup(Enumerable.Range(0, players).ToArray(), type, seed);
            var gen = Generate(setup);
            var kit = gen.Kit;
            var placed = gen.Nodes.Select(n => (n.NodeKey, n.X, n.Y)).ToHashSet();
            for (int p = 0; p < players; p++)
            {
                var (sx, sy) = gen.Starts[p];
                var (dx, dy) = MapGenerator.KitMirror(setup.MapSize, sx, sy);
                var missing = kit.Nodes.Where(k => !placed.Contains((k.Key, sx + k.Ox * dx, sy + k.Oy * dy))).ToList();
                Assert.True(missing.Count == 0, $"{players} players, {type}, seed {seed}: p{p} misses {missing.Count} of {kit.Nodes.Count} kit deposits");
            }
        }
    }

    [Theory]
    [InlineData(new[] { 0, 0, 1, 1 })]
    [InlineData(new[] { 0, 1, 0, 1 })]
    [InlineData(new[] { 0, 0, 0, 1, 1, 1 })]
    [InlineData(new[] { 0, 0, 1, 1, 2, 2, 3, 3 })]
    [InlineData(new[] { 0, 1, 1, 0, 2 })]
    public void Allies_stay_neighbours_however_the_ring_is_turned(int[] teams)
    {
        int n = teams.Length;
        for (int quarter = 0; quarter < 4; quarter++)
            for (int shift = 0; shift < n; shift++)
                foreach (bool backward in new[] { false, true })
                {
                    var layout = new MapGenerator.StartLayout(quarter, shift, backward);
                    var starts = MapGenerator.StartPositions(MapSizes.MinFor(n), teams, layout);
                    MultiplayerTests.AssertAlliesSideBySide(teams, starts, layout.ToString());
                }
    }

    /// <summary>
    /// Every kit the seed may draw leaves room around the HQ, stays inside the start zone that terrain never touches, keeps a
    /// free tile around each deposit, and never walls the base in: the HQ reaches the open land toward the centre.
    /// </summary>
    [Fact]
    public void Every_kit_leaves_room_and_a_way_out()
    {
        const int half = 30;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var kit = MapGenerator.BuildStartKit(new DetRandom(seed * 2654435761UL));
            var ore = kit.Nodes.Where(n => n.Key == "ore").ToList();
            int trees = kit.Nodes.Count - ore.Count;
            Assert.Contains(ore.Count, new[] { 11, 14 });
            Assert.InRange(trees, 25, 55);
            Assert.Equal(kit.Nodes.Count, kit.Nodes.Select(n => (n.Ox, n.Oy)).Distinct().Count());
            foreach (var (key, x, y) in kit.Nodes)
            {
                Assert.True(System.Math.Max(System.Math.Abs(x), System.Math.Abs(y)) >= MapGenerator.KitInner, $"seed {seed}: {key} at {x},{y} too close to the HQ");
                Assert.True(x * x + y * y < MapGenerator.ClearRadius * MapGenerator.ClearRadius, $"seed {seed}: {key} at {x},{y} outside the start zone");
                Assert.True(x >= 1 - MapGenerator.StartInset && y >= 1 - MapGenerator.StartInset, $"seed {seed}: {key} at {x},{y} off the map");
                if (key == "forest")
                    Assert.DoesNotContain(ore, o => System.Math.Abs(o.Ox - x) <= 1 && System.Math.Abs(o.Oy - y) <= 1);
            }

            var blocked = kit.Nodes.Select(n => (n.Ox, n.Oy)).ToHashSet();
            var seen = new HashSet<(int, int)> { (2, 2) };
            var queue = new Queue<(int X, int Y)>(seen);
            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                foreach (var next in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (System.Math.Abs(next.Item1) > half || System.Math.Abs(next.Item2) > half || next.Item1 < 1 - MapGenerator.StartInset || next.Item2 < 1 - MapGenerator.StartInset) continue;
                    if (blocked.Contains(next) || !seen.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }
            Assert.True(seen.Contains((half, half)), $"seed {seed}: the base is walled in by its kit");
        }
    }

    private static HashSet<(string, int, int)> Contested(MapGenerator.Result gen) =>
        gen.Nodes.Where(n => gen.Starts.All(s => (n.X - s.X) * (n.X - s.X) + (n.Y - s.Y) * (n.Y - s.Y) > (MapGenerator.ClearRadius + 4) * (MapGenerator.ClearRadius + 4)))
            .Select(n => (n.NodeKey, n.X, n.Y)).ToHashSet();

    private static List<(Terrain, int, Biome)> Tiles(Map map)
    {
        var tiles = new List<(Terrain, int, Biome)>();
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++) tiles.Add((map.GetTerrain(x, y), map.Elevation(x, y), map.BiomeAt(x, y)));
        return tiles;
    }
}
