using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The orbit generated from the match's seed (lot E1): one Dock and one Petal slot per player, the same kit for every
/// seat turned around the globe, seats by team; a map that changes with the seed and grows with the Earth's size; and
/// the opening, the returns and the Petal in matches of three, four and 2v2.
/// </summary>
public class OrbitRingTests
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
        new[] { 0, 1, 0, 1, 0, 1, 0, 1 },
    };

    private static FixVec2 Centre(int x, int y, int size) => new(Fix.FromInt(x) + Fix.Ratio(size, 2), Fix.FromInt(y) + Fix.Ratio(size, 2));
    private static FixVec2 Globe(TheatreLayout layout) => FixVec2.FromInts(layout.Hub.X, layout.Hub.Y);

    public static TheatreLayout Generate(int[] teams, ulong seed = 1, int? size = null) =>
        OrbitMapGenerator.Generate(teams, seed, size ?? MapSizes.MinFor(teams.Length));

    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_player_gets_a_dock_and_a_petal_slot_at_the_same_distances(int[] teams)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var layout = Generate(teams, seed);
            var map = layout.Map;
            int n = teams.Length;
            Assert.Equal(n, layout.StartZones.Count);
            Assert.Equal(Enumerable.Range(0, n), layout.Sites.Where(s => s.Kind == SiteKind.LagrangePetal).Select(s => s.Seat).Order());
            Assert.Equal(n, layout.Sites.Count(s => s.Kind == SiteKind.LagrangeCentre));
            Assert.Equal(4 * n, layout.Sites.Count(s => s.Kind == SiteKind.Geostationary));
            Assert.Equal((map.Width / 2, map.Height / 2), layout.Hub);
            Assert.Equal(Terrain.Rock, map.GetTerrain(layout.Hub.X, layout.Hub.Y));
            Assert.Equal(0, layout.Nodes.Count % n);

            // Free tiles everywhere they are needed, nothing on top of anything else.
            Assert.All(layout.Sites, s => Assert.True(map.CanPlace(s.TileX, s.TileY, s.Size), $"{s.Kind} at {s.TileX},{s.TileY}"));
            Assert.All(layout.Nodes, n => Assert.Equal(Terrain.Grass, map.GetTerrain(n.X, n.Y)));
            Assert.Equal(layout.Nodes.Count, layout.Nodes.Select(n => (n.X, n.Y)).Distinct().Count());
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
            Assert.All(layout.StartZones, z => Assert.True(map.CanPlace(z.AnchorX - 1, z.AnchorY - 1, OrbitMapGenerator.DockSize + 2)));

            // Every Dock as far from the globe, every Petal as far from its own Dock, to a tile or two.
            var dockRadii = layout.StartZones.Select(z => FixVec2.Distance(Centre(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize), Globe(layout))).ToList();
            Assert.True(dockRadii.Max() - dockRadii.Min() <= Fix.One, string.Join(", ", dockRadii));
            var toPetal = Enumerable.Range(0, n).Select(p => DockToPetal(layout, p)).ToList();
            Assert.True(toPetal.Max() - toPetal.Min() <= Fix.FromInt(2), string.Join(", ", toPetal));
        }
    }

    /// <summary>
    /// Decision 79: every player arrives on its own zone, far from the others. Two Docks stand at least a fifth of the
    /// map's side apart, and every Dock and resource lies on one piece of open space.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_dock_arrives_far_from_the_others_on_one_piece_of_open_space(int[] teams)
    {
        var layout = Generate(teams, seed: 5);
        var docks = layout.StartZones.Select(z => Centre(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize)).ToList();
        for (int i = 0; i < docks.Count; i++)
            for (int j = i + 1; j < docks.Count; j++)
                Assert.True(FixVec2.Distance(docks[i], docks[j]) > Fix.FromInt(layout.Map.Width / 5), $"docks {i} and {j}: {FixVec2.Distance(docks[i], docks[j])}");
        var reached = Flood(layout.Map, layout.StartZones[0].AnchorX - 1, layout.StartZones[0].AnchorY);
        Assert.All(layout.StartZones, z => Assert.Contains((z.AnchorX - 1, z.AnchorY), reached));
        Assert.All(layout.Nodes, n => Assert.True(reached.Contains((n.X + 1, n.Y)) || reached.Contains((n.X - 1, n.Y)) || reached.Contains((n.X, n.Y + 1)) || reached.Contains((n.X, n.Y - 1)), $"{n.NodeKey} at {n.X},{n.Y}"));
    }

    public static HashSet<(int, int)> Flood(Map map, int x, int y)
    {
        var seen = new HashSet<(int, int)> { (x, y) };
        var todo = new Queue<(int X, int Y)>([(x, y)]);
        while (todo.Count > 0)
        {
            var (cx, cy) = todo.Dequeue();
            foreach (var (nx, ny) in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) })
                if (map.IsWalkable(nx, ny) && seen.Add((nx, ny))) todo.Enqueue((nx, ny));
        }
        return seen;
    }

    /// <summary>The same seed lays the same orbit; another seed another one; and the orbit follows the Earth's size from the menu.</summary>
    [Fact]
    public void The_orbit_changes_with_the_seed_and_grows_with_the_earth()
    {
        int[] duel = [0, 1];
        var a = Generate(duel, 1);
        Assert.Equal(a.Nodes, Generate(duel, 1).Nodes);
        Assert.Equal(a.StartZones, Generate(duel, 1).StartZones);
        foreach (ulong seed in new ulong[] { 2, 3, 4 })
        {
            var b = Generate(duel, seed);
            Assert.NotEqual(a.StartZones, b.StartZones);
            Assert.NotEqual(a.Nodes, b.Nodes);
            Assert.NotEqual(SpaceTestUtil.Shape(a), SpaceTestUtil.Shape(b));
        }
        // Medium Earth: at least one and a half times the 220 x 200 of lot 3, on each side.
        Assert.True(Generate(duel, 1, MapSizes.Medium).Map.Width * 2 >= 220 * 3);
        Assert.True(Generate(duel, 1, MapSizes.Large).Map.Width > Generate(duel, 1, MapSizes.Medium).Map.Width);
        Assert.True(Generate(duel, 1, MapSizes.Medium).Map.Width > a.Map.Width);
    }

    /// <summary>At two and four players the copies are exact turns of the map, tile for tile: the terrain too.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void At_two_and_four_players_the_orbit_is_an_exact_turn_of_itself(int players)
    {
        var layout = Generate(Enumerable.Range(0, players).ToArray(), seed: 9);
        var map = layout.Map;
        int s = map.Width;
        (int, int) Turn(int x, int y) => players == 2 ? (s - 1 - x, s - 1 - y) : (s - 1 - y, x);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                var (tx, ty) = Turn(x, y);
                Assert.Equal(map.GetTerrain(x, y), map.GetTerrain(tx, ty));
            }
        var nodes = layout.Nodes.Select(n => (n.NodeKey, n.X, n.Y)).ToHashSet();
        Assert.All(layout.Nodes, n => { var (tx, ty) = Turn(n.X, n.Y); Assert.Contains((n.NodeKey, tx, ty), nodes); });
    }

    /// <summary>
    /// Through the path search the ships use, each Dock reaches its own Petal in the same time, and each team has the
    /// same walks to the nearest enemy Petal. Exact at two and four players, whose copies are exact turns of the grid.
    /// Otherwise the grid's eight directions make a walk at 22.5 degrees 8 % longer than along an axis: the walks match
    /// to 14 % with the rounding of footprints to tiles (a few seconds of a Cargo, for a four-minute Petal). The Earth's
    /// map has the same limit beyond three players (MapGenerator.SlotAngles); the headless --fairness measures it.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seatings))]
    public void Every_player_walks_as_far_to_its_petal_and_each_team_as_far_to_the_enemy_petals(int[] teams)
    {
        var layout = Generate(teams);
        var budget = Theatre.SearchBudget(new GameContent().Theatres[GameContent.OrbitTheatre], layout.Map);
        int n = teams.Length;
        int tolerance = n is 2 or 4 ? 100 : 114;
        var own = new List<Fix>();
        var enemy = new Dictionary<int, List<Fix>>();
        for (int p = 0; p < n; p++)
        {
            own.Add(Walk(layout, budget, p, PetalOf(layout, p)));
            var nearest = Enumerable.Range(0, n).Where(q => teams[q] != teams[p]).Min(q => Walk(layout, budget, p, PetalOf(layout, q)));
            if (!enemy.TryGetValue(teams[p], out var list)) enemy[teams[p]] = list = [];
            list.Add(nearest);
        }
        Assert.True(own.Max() * 100 <= own.Min() * tolerance, "own petal: " + string.Join(", ", own));
        var sorted = enemy.Values.Select(l => l.Order().ToList()).ToList();
        for (int i = 0; i < sorted[0].Count; i++)
        {
            var walks = sorted.Select(l => l[i]).ToList();
            Assert.True(walks.Max() * 100 <= walks.Min() * tolerance, "nearest enemy petal, by team: " + string.Join(" | ", sorted.Select(l => string.Join(", ", l))));
        }
    }

    [Fact]
    public void Allies_sit_side_by_side_on_the_ring()
    {
        var layout = Generate([0, 1, 0, 1]);
        Fix Gap(int a, int b) => FixVec2.Distance(Centre(layout.StartZones[a].AnchorX, layout.StartZones[a].AnchorY, 5), Centre(layout.StartZones[b].AnchorX, layout.StartZones[b].AnchorY, 5));
        // Players 0 and 2 are a team: neighbours, a quarter turn apart; players 0 and 1 face each other across the globe.
        Assert.True(Gap(0, 2) < Gap(0, 1));
    }

    /// <summary>The worst search of a sweep over the map stays under two thirds of the theatre's budget, grown with the map.</summary>
    [Theory]
    [InlineData(2, MapSizes.Huge)]
    [InlineData(3, MapSizes.Small)]
    [InlineData(4, MapSizes.Medium)]
    [InlineData(8, MapSizes.Large)]
    public void Ship_paths_across_the_ring_stay_within_the_budget(int players, int size)
    {
        var layout = Generate(Enumerable.Range(0, players).ToArray(), size: size);
        var map = layout.Map;
        var def = new GameContent().Theatres[GameContent.OrbitTheatre];
        int budget = Theatre.SearchBudget(def, map);
        long worst = 0;
        string at = "";
        for (int sx = 4; sx < map.Width; sx += 47)
            for (int sy = 4; sy < map.Height; sy += 47)
                foreach (var (gx, gy) in new[] { (map.Width - 1 - sx, map.Height - 1 - sy), layout.Hub })
                {
                    if (!map.IsWalkable(sx, sy)) continue;
                    var pf = new Pathfinder(map, budget, def.BlockedGoalRings);
                    pf.FindPath(sx, sy, gx, gy);
                    if (pf.Expanded > worst) { worst = pf.Expanded; at = $"{sx},{sy} to {gx},{gy}"; }
                }
        Assert.True(worst * 3 / 2 < budget, $"worst {worst} nodes of {budget}, {at}");
    }

    private static TheatreSite PetalOf(TheatreLayout layout, int seat) => layout.Sites.Single(s => s.Kind == SiteKind.LagrangePetal && s.Seat == seat);

    private static Fix DockToPetal(TheatreLayout layout, int seat)
    {
        var z = layout.StartZones[seat];
        var s = PetalOf(layout, seat);
        return FixVec2.Distance(Centre(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize), Centre(s.TileX, s.TileY, s.Size));
    }

    /// <summary>
    /// Length of the path between the free tiles of a Dock's edge and of a site's edge that face each other, diagonal
    /// steps counted 1.41: the measure turns with the map, unlike a fixed side of the footprint.
    /// </summary>
    private static Fix Walk(TheatreLayout layout, int budget, int seat, TheatreSite to)
    {
        var z = layout.StartZones[seat];
        var from = EdgeToward(layout.Map, z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize, Centre(to.TileX, to.TileY, to.Size));
        var goal = EdgeToward(layout.Map, to.TileX, to.TileY, to.Size, Centre(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize));
        var path = new Pathfinder(layout.Map, budget).FindPath(from.X, from.Y, goal.X, goal.Y);
        Assert.Equal(goal, path[^1]);
        var length = Fix.Zero;
        var prev = from;
        foreach (var t in path)
        {
            length += t.X != prev.X && t.Y != prev.Y ? Fix.Cents(141) : Fix.One;
            prev = t;
        }
        return length;
    }

    /// <summary>The free tile of the ring around a footprint nearest to a point.</summary>
    private static (int X, int Y) EdgeToward(Map map, int x, int y, int size, FixVec2 toward)
    {
        (int X, int Y) best = (x - 1, y - 1);
        var bestD = Fix.MaxValue;
        for (int ty = y - 1; ty <= y + size; ty++)
            for (int tx = x - 1; tx <= x + size; tx++)
            {
                bool ring = tx == x - 1 || ty == y - 1 || tx == x + size || ty == y + size;
                if (!ring || !map.IsWalkable(tx, ty)) continue;
                var d = FixVec2.DistanceSquared(FixVec2.TileCenter(tx, ty), toward);
                if (d < bestD) { bestD = d; best = (tx, ty); }
            }
        return best;
    }

    // Matches of three, four and 2v2 -------------------------------------------------------------------

    private static Simulation Match(int[] teams, string scenario, ulong seed = 7)
    {
        var players = teams.Select((t, i) => new PlayerSetup(i % 2 == 0 ? "usa" : "china", t)).ToList();
        return Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Players = players, MapSize = MapSizes.MinFor(players.Count), Scenario = scenario });
    }

    private static Entity Dock(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);

    [Theory]
    [InlineData(new[] { 0, 1, 2 })]
    [InlineData(new[] { 0, 1, 2, 3 })]
    [InlineData(new[] { 0, 1, 0, 1 })]
    public void The_project_opens_the_orbit_for_every_player_in_its_own_zone(int[] teams)
    {
        var sim = Match(teams, ScenarioCatalog.EndOfAge1.Key);
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var events = sim.RunCollect(Minutes(4));
        Assert.False(sim.IsOver);
        for (int p = 0; p < teams.Length; p++)
        {
            Assert.True(sim.Players[p].InTheatre(orbit), $"player {p} is in orbit");
            var dock = Dock(sim, p);
            var zone = sim.Theatres[orbit].StartZones[p];
            Assert.Equal((zone.AnchorX, zone.AnchorY), (dock.TileX, dock.TileY));
            Assert.Equal(sim.Content.Theatres[GameContent.OrbitTheatre].ArrivalUnitCount, sim.UnitsOf(p, GameContent.CargoKey).Count(c => c.Theatre == orbit));
            Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == p && e.C == orbit);
            Assert.NotNull(sim.PetalSite(p));
        }
    }

    [Theory]
    [InlineData(new[] { 0, 1, 2 }, 2)]
    [InlineData(new[] { 0, 1, 2, 3 }, 3)]
    [InlineData(new[] { 0, 1, 0, 1 }, 3)]
    public void A_module_and_a_capsule_bring_the_last_seat_back_in_its_own_zone(int[] teams, int player)
    {
        var sim = Match(teams, ScenarioCatalog.Orbit.Key);
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        sim.Give(player, Each(5000));
        var zone = sim.Theatres[orbit].StartZones[player];

        // The Dock falls, a Module from the Pas de tir brings it back in the player's own zone.
        var pad = sim.Place(player, GameContent.LaunchPadKey);
        var module = sim.Content.Units["station_module"];
        sim.RunCollect(2, Command.Delete(player, [Dock(sim, player).Id]));
        Assert.False(sim.Players[player].InTheatre(orbit));
        sim.RunCollect(module.TrainTicks + Seconds(2), Command.Train(player, pad.Id, module.Index));
        var dock = Dock(sim, player);
        Assert.True(zone.Area.Overlaps(dock.TileX, dock.TileY, OrbitMapGenerator.DockSize), $"dock at {dock.TileX},{dock.TileY}");

        // The Earth falls, a Capsule from the Dock brings a Centre de gouvernement site back to the player's Earth start.
        var hq = sim.Hq(player);
        (int X, int Y) start = (hq.TileX, hq.TileY);
        var capsule = sim.Content.Units["return_capsule"];
        foreach (var b in sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Building).ToList())
            sim.RunCollect(1, Command.Delete(player, [b.Id]));
        sim.RunCollect(2);
        Assert.False(sim.Players[player].InTheatre(Simulation.Ground));
        sim.RunCollect(capsule.TrainTicks + Seconds(2), Command.Train(player, dock.Id, capsule.Index));
        var site = sim.Entities.Single(e => e.Alive && e.Owner == player && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Building);
        Assert.True(sim.BuildingDef(site).IsHeadquarters);
        Assert.Equal(start, (site.TileX, site.TileY));
    }

    [Theory]
    [InlineData(new[] { 0, 1, 2 }, 2)]
    [InlineData(new[] { 0, 1, 2, 3 }, 3)]
    [InlineData(new[] { 0, 1, 0, 1 }, 2)]
    public void The_petal_of_any_seat_wins_the_match_for_its_team(int[] teams, int player)
    {
        var sim = Match(teams, ScenarioCatalog.Orbit.Key);
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre), petal = sim.Content.Buildings.IndexOf(GameContent.PetalKey);
        var site = sim.PetalSite(player)!.Value;
        for (int q = 0; q < teams.Length; q++)
            if (q != player) Assert.False(sim.CanBuildAt(q, orbit, petal, site.TileX, site.TileY), $"player {q} may not take the slot of {player}");
        Assert.Null(sim.PetalBlocker(player));

        sim.Give(player, sim.Content.Buildings[GameContent.PetalKey].Cost);
        var cargos = sim.UnitsOf(player, GameContent.CargoKey).Select(e => e.Id).ToArray();
        sim.RunCollect(2, Command.Build(player, cargos, petal, site.TileX, site.TileY));
        for (int t = 0; t < Minutes(6) && !sim.Players[player].PetalActive; t++) sim.Step([]);
        Assert.True(sim.Players[player].PetalActive, "the Cargos raise the Petal from their Dock");

        var events = sim.RunCollect(sim.Content.PetalCountdownTicks + Seconds(2));
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Petal, sim.Victory);
        Assert.Equal(teams[player], sim.WinningTeam);
        Assert.Contains(events, e => e.Type == SimEventType.PetalCompleted && e.B == player);
    }

    [Fact]
    public void A_four_player_orbit_match_plays_the_same_twice()
    {
        static ulong Play()
        {
            var sim = Match([0, 1, 0, 1], ScenarioCatalog.Orbit.Key, seed: 11);
            for (int p = 0; p < 4; p++)
            {
                var site = sim.PetalSite(p)!.Value;
                sim.Give(p, sim.Content.Buildings[GameContent.PetalKey].Cost);
                sim.Step([Command.Build(p, sim.UnitsOf(p, GameContent.CargoKey).Select(e => e.Id).ToArray(), sim.Content.Buildings.IndexOf(GameContent.PetalKey), site.TileX, site.TileY)]);
            }
            sim.Run(Seconds(90));
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
