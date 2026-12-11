using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>Matches of 2 to 8 players, alone or in teams: starts, map types, alliances, victory.</summary>
public class MultiplayerTests
{
    internal static MatchSetup Setup(int[] teams, MapType type = MapType.Continent, int size = 0, ulong seed = 5) => new()
    {
        Seed = seed,
        MapSize = size > 0 ? size : MapSizes.MinFor(teams.Length),
        MapType = type,
        Players = teams.Select((t, p) => new PlayerSetup(p % 2 == 0 ? "usa" : "china", t)).ToList(),
    };

    private static int[] Ffa(int n) => Enumerable.Range(0, n).ToArray();

    // Starts --------------------------------------------------------------------------------------

    [Fact]
    public void Two_and_four_players_start_in_the_corners()
    {
        int a = World.MapGenerator.StartInset, b = MapSizes.Small - 1 - World.MapGenerator.StartInset;
        Assert.Equal([(a, a), (b, b)], World.MapGenerator.StartPositions(MapSizes.Small, [0, 1]));
        var four = World.MapGenerator.StartPositions(MapSizes.Small, [0, 1, 2, 3]);
        Assert.Equal(new HashSet<(int, int)> { (a, a), (b, a), (b, b), (a, b) }, four.ToHashSet());
    }

    [Theory]
    [InlineData(new[] { 0, 0, 1, 1 })]
    [InlineData(new[] { 0, 1, 0, 1 })]
    [InlineData(new[] { 0, 0, 0, 1, 1, 1 })]
    public void Allies_are_seated_side_by_side(int[] teams) =>
        AssertAlliesSideBySide(teams, World.MapGenerator.StartPositions(MapSizes.MinFor(teams.Length), teams), "");

    /// <summary>
    /// Each team holds one arc of the ring: a player's allies are among its 2 x (allies) nearest
    /// starts. Allies in opposite corners of a 2v2 would fail this.
    /// </summary>
    internal static void AssertAlliesSideBySide(int[] teams, List<(int X, int Y)> starts, string what)
    {
        for (int p = 0; p < teams.Length; p++)
        {
            int allies = teams.Count(t => t == teams[p]) - 1;
            var nearest = Enumerable.Range(0, teams.Length).Where(o => o != p)
                .OrderBy(o => Dist2(starts[p], starts[o])).Take(2 * allies).ToList();
            foreach (int o in Enumerable.Range(0, teams.Length).Where(o => o != p && teams[o] == teams[p]))
                Assert.True(nearest.Contains(o), $"{what}: p{o} is not among the nearest starts of its ally p{p}");
        }
    }

    /// <summary>
    /// Units walk on an eight-direction grid (diagonal step 1.4), so evenly spaced starts were not
    /// evenly spaced on foot: at 3 players, seats 1 and 2 were 60 tiles apart, seat 0 was 65 tiles
    /// from either, and seat 0 won 8 bot matches out of 96.
    /// </summary>
    [Theory]
    [InlineData(MapSizes.Small)]
    [InlineData(MapSizes.Medium)]
    [InlineData(MapSizes.Huge)]
    public void Three_starts_are_the_same_walk_apart(int size)
    {
        var starts = World.MapGenerator.StartPositions(size, Ffa(3));
        var walks = Enumerable.Range(0, 3).Select(k => GridWalk(starts[k], starts[(k + 1) % 3])).ToList();
        Assert.True(walks.Max() - walks.Min() <= 1.5, $"map {size}: walks between the starts {string.Join(", ", walks.Select(w => w.ToString("0.0")))}");
    }

    private static double GridWalk((int X, int Y) a, (int X, int Y) b)
    {
        int dx = System.Math.Abs(a.X - b.X), dy = System.Math.Abs(a.Y - b.Y);
        return System.Math.Max(dx, dy) + 0.4 * System.Math.Min(dx, dy);
    }

    public static IEnumerable<object[]> EveryCountAndType()
    {
        foreach (var type in System.Enum.GetValues<MapType>())
            for (int n = 2; n <= 8; n++) yield return [n, type];
    }

    /// <summary>
    /// Every start is worth the same: same resources around the headquarters, same distance to the
    /// centre of the ring, and every base can walk to every other one.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryCountAndType))]
    public void Starts_are_fair_and_connected_for_every_player_count_and_map_type(int players, MapType type)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var sim = Simulation.Create(Setup(Ffa(players), type, seed: seed));
            var kits = sim.Players.Select(p => KitCount(sim, sim.Hq(p.Index))).ToList();
            Assert.True(kits.Distinct().Count() == 1, $"{players} players, {type}, seed {seed}: start kits {string.Join(", ", kits)}");

            var centre = Fix.Ratio(sim.Theatres[Simulation.Ground].Map.Width, 2);
            var radii = sim.Players.Select(p => FixVec2.Distance(sim.Hq(p.Index).Position, new FixVec2(centre, centre))).ToList();
            Assert.True(radii.Max() - radii.Min() < Fix.FromInt(2), $"{players} players: distances to the centre {string.Join(", ", radii)}");

            var reach = Walkable(sim, sim.UnitsOf(0, "worker")[0]);
            foreach (var p in sim.Players)
            {
                var w = sim.UnitsOf(p.Index, "worker")[0];
                Assert.True(reach[w.Position.TileY * sim.Theatres[Simulation.Ground].Map.Width + w.Position.TileX], $"{players} players, {type}, seed {seed}: p{p.Index} cut off from p0");
            }
        }
    }

    [Fact]
    public void Map_types_give_different_land_from_the_same_seed()
    {
        var water = new Dictionary<MapType, int>();
        var rock = new Dictionary<MapType, int>();
        foreach (var type in new[] { MapType.Continent, MapType.Lakes, MapType.Highlands })
        {
            var sim = Simulation.Create(Setup([0, 1], type, MapSizes.Medium));
            water[type] = Count(sim, World.Terrain.Water);
            rock[type] = Count(sim, World.Terrain.Rock);
        }
        Assert.True(water[MapType.Lakes] > 2 * water[MapType.Continent], $"lakes: {water[MapType.Lakes]} water tiles vs {water[MapType.Continent]}");
        Assert.True(rock[MapType.Highlands] > 2 * rock[MapType.Continent], $"highlands: {rock[MapType.Highlands]} rock tiles vs {rock[MapType.Continent]}");
    }

    [Fact]
    public void Invalid_setups_are_refused()
    {
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup([0])));
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup(Ffa(9), size: MapSizes.Huge)));
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup([1, 1, 1])));
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup(Ffa(8), size: MapSizes.Small)));
        // -1 is the "no team yet" value of the victory check: such a match ended at the first tick.
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup([-1, 0])));
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup([0, 8])));
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(Setup([0, 1], size: 30000)));
    }

    [Fact]
    public void Starting_resources_follow_the_chosen_level()
    {
        int Food(ResourceLevel level) => Simulation.Create(Setup([0, 1]) with { StartingResources = level }).Players[1].Food.ToIntFloor();
        int standard = Food(ResourceLevel.Standard);
        Assert.Equal(standard / 2, Food(ResourceLevel.Low));
        Assert.Equal(standard * 3, Food(ResourceLevel.High));

        int ScenarioFood(ResourceLevel level) => Simulation.Create(Setup([0, 1]) with { StartingResources = level, Scenario = "eco" }).Players[1].Food.ToIntFloor();
        int eco = ScenarioFood(ResourceLevel.Standard);
        Assert.Equal(eco / 2, ScenarioFood(ResourceLevel.Low));
        Assert.Equal(eco * 3, ScenarioFood(ResourceLevel.High));
    }

    [Theory]
    [InlineData(3, MapType.Continent)]
    [InlineData(4, MapType.Lakes)]
    [InlineData(5, MapType.Highlands)]
    [InlineData(8, MapType.Lakes)]
    [InlineData(8, MapType.Highlands)]
    [InlineData(2, MapType.Desert)]
    [InlineData(3, MapType.Tundra)]
    [InlineData(4, MapType.Jungle)]
    [InlineData(5, MapType.Savanna)]
    [InlineData(6, MapType.Archipelago)]
    [InlineData(8, MapType.Pangaea)]
    public void Starting_points_build_every_base_on_any_table(int players, MapType type)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var sim = Simulation.Create(Setup(Ffa(players), type, seed: seed) with { Scenario = "fin-age1" });
            int Buildings(int p) => sim.Entities.Count(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Building && e.IsComplete);
            int Army(int p) => sim.Entities.Count(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Unit);
            for (int p = 1; p < players; p++)
            {
                Assert.Equal(Buildings(0), Buildings(p));
                Assert.Equal(Army(0), Army(p));
                Assert.NotEqual(PlanetaryPath.None, sim.Players[p].PlanetaryPath);
            }
        }
    }

    [Fact]
    public void A_starting_point_does_not_start_a_disabled_planetary_project()
    {
        var sim = Simulation.Create(Setup([0, 1]) with { Scenario = "fin-age1", PlanetaryVictory = false });
        Assert.All(sim.Players, p => Assert.Equal(PlanetaryPath.None, p.PlanetaryPath));
    }

    // Alliances and victory -------------------------------------------------------------------------

    [Fact]
    public void Allies_never_fight_and_enemies_do()
    {
        var sim = Simulation.Create(Setup([0, 0, 1, 1]));
        Assert.False(sim.AreEnemies(0, 1));
        Assert.True(sim.AreEnemies(0, 2));
        int inf = sim.Content.Units.IndexOf("infantry");
        var at = FixVec2.FromInts(48, 48);
        var mine = sim.SpawnUnit(inf, 0, at, Simulation.Ground);
        var ally = sim.SpawnUnit(inf, 1, at + FixVec2.FromInts(1, 0), Simulation.Ground);
        sim.Run(Seconds(10));
        Assert.Equal(sim.UnitDef(mine).Hp, mine.Hp);
        Assert.Equal(sim.UnitDef(ally).Hp, ally.Hp);

        // Even an explicit order on an ally does not hurt it.
        sim.Run(Seconds(5), Command.Interact(0, [mine.Id], ally.Id));
        Assert.Equal(sim.UnitDef(ally).Hp, ally.Hp);

        var foe = sim.SpawnUnit(inf, 2, at + FixVec2.FromInts(0, 2), Simulation.Ground);
        sim.Run(Seconds(5));
        Assert.True(foe.Hp < sim.UnitDef(foe).Hp, "an enemy in range is attacked");
    }

    [Fact]
    public void A_team_wins_only_when_every_opponent_is_out()
    {
        var sim = Simulation.Create(Setup([0, 0, 1, 1]));
        var events = sim.RunCollect(2, Command.Resign(2));
        Assert.Contains(events, e => e.Type == SimEventType.PlayerDefeated && e.B == 2);
        Assert.False(sim.IsOver);

        // Losing an ally does not end the match for the team either.
        sim.RunCollect(2, Command.Resign(0));
        Assert.False(sim.IsOver);

        sim.RunCollect(2, Command.Resign(3));
        Assert.True(sim.IsOver);
        Assert.Equal(0, sim.WinningTeam);
        Assert.Equal(VictoryKind.Conquest, sim.Victory);
    }

    [Fact]
    public void In_a_free_for_all_the_last_player_standing_wins()
    {
        var sim = Simulation.Create(Setup(Ffa(4)));
        sim.Run(2, Command.Resign(1));
        sim.Run(2, Command.Resign(3));
        Assert.False(sim.IsOver);
        // Resigning twice changes nothing.
        var again = sim.RunCollect(2, Command.Resign(3));
        Assert.DoesNotContain(again, e => e.Type == SimEventType.PlayerDefeated);
        sim.Run(2, Command.Resign(0));
        Assert.True(sim.IsOver);
        Assert.Equal(2, sim.WinningTeam);
    }

    [Fact]
    public void A_planetary_project_wins_for_the_whole_team()
    {
        var sim = Simulation.Create(Setup([0, 1, 0, 1]));
        var port = ReadyForPlanetary(sim, 2);
        sim.RunCollect(Minutes(4), Command.StartPlanetaryProject(2, port.Id));
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Planetary, sim.Victory);
        Assert.Equal(0, sim.WinningTeam);
    }

    [Fact]
    public void Planetary_victory_can_be_switched_off()
    {
        var sim = Simulation.Create(Setup([0, 1]) with { PlanetaryVictory = false });
        var port = ReadyForPlanetary(sim, 0);
        Assert.NotNull(sim.PlanetaryBlocker(0));
        sim.Run(Seconds(5), Command.StartPlanetaryProject(0, port.Id));
        Assert.False(sim.Players[0].PlanetaryActive);
    }

    // Bots and determinism ---------------------------------------------------------------------------

    /// <summary>
    /// Four Skirmish bots, two against two, for twelve minutes: a replay of the command log reaches
    /// the same state, and nobody ever shoots an ally. A second bot run would only check the bots'
    /// own determinism (SkirmishBotTests does) and made this the slowest test.
    /// </summary>
    [Fact]
    public void Four_bots_in_teams_are_deterministic_and_spare_their_allies()
    {
        var setup = Setup([0, 1, 0, 1], seed: 21);
        var (hash, log, friendlyFire, attacks) = RunBots(setup, Minutes(12));
        Assert.Equal(0, friendlyFire);
        Assert.True(attacks > 0, "the bots fought");

        var replay = Simulation.Create(setup);
        foreach (var frame in log) replay.Step(Command.Deserialize(Command.Serialize(frame)));
        Assert.Equal(hash, replay.ComputeHash());
    }

    private static (ulong Hash, List<List<Command>> Log, int FriendlyFire, int Attacks) RunBots(MatchSetup setup, int ticks)
    {
        var sim = Simulation.Create(setup);
        var bots = Enumerable.Range(0, setup.Players.Count).Select(p => BotFactory.CreateBot(BotLevel.Hard, p, BotProfile.Balanced, setup.Seed)).ToList();
        var log = new List<List<Command>>();
        int friendly = 0, attacks = 0;
        for (int t = 0; t < ticks && !sim.IsOver; t++)
        {
            var cmds = bots.SelectMany(b => b.Think(sim)).ToList();
            log.Add(cmds);
            sim.Step(cmds);
            foreach (var ev in sim.Events)
            {
                if (ev.Type != SimEventType.Attack || sim.Get(ev.A) is not { } a || sim.Get(ev.B) is not { } b) continue;
                attacks++;
                if (a.Owner != b.Owner && !sim.AreEnemies(a.Owner, b.Owner)) friendly++;
            }
        }
        return (sim.ComputeHash(), log, friendly, attacks);
    }

    // Helpers ---------------------------------------------------------------------------------------

    private static Entity ReadyForPlanetary(Simulation sim, int player)
    {
        var port = sim.Place(player, "spaceport");
        for (int i = 0; i < 4; i++) sim.Place(player, "fusion");
        sim.GrantTech(player, "reusable_launchers");
        sim.Players[player].GeniusHosted = true;
        sim.Players[player].Launches = 3;
        sim.Give(player, 0, 3000, 3000);
        sim.Run(1);
        return port;
    }

    private static long Dist2((int X, int Y) a, (int X, int Y) b) => (long)(a.X - b.X) * (a.X - b.X) + (long)(a.Y - b.Y) * (a.Y - b.Y);

    /// <summary>Ore and forest within 20 tiles of the headquarters: the start kit (at 22, a contested field sometimes counts).</summary>
    private static (int Ore, int Forest) KitCount(Simulation sim, Entity hq)
    {
        int ore = 0, forest = 0;
        foreach (var e in sim.Entities)
        {
            if (e.Kind != EntityKind.ResourceNode || FixVec2.Distance(e.Position, hq.Position) > Fix.FromInt(20)) continue;
            if (sim.NodeDef(e).Key == "ore") ore++; else forest++;
        }
        return (ore, forest);
    }

    /// <summary>Tiles of this terrain inside the rocky border.</summary>
    private static int Count(Simulation sim, World.Terrain t)
    {
        int n = 0;
        for (int y = 1; y < sim.Theatres[Simulation.Ground].Map.Height - 1; y++)
            for (int x = 1; x < sim.Theatres[Simulation.Ground].Map.Width - 1; x++)
                if (sim.Theatres[Simulation.Ground].Map.GetTerrain(x, y) == t) n++;
        return n;
    }

    private static bool[] Walkable(Simulation sim, Entity from)
    {
        int w = sim.Theatres[Simulation.Ground].Map.Width;
        var seen = new bool[w * sim.Theatres[Simulation.Ground].Map.Height];
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue((from.Position.TileX, from.Position.TileY));
        seen[from.Position.TileY * w + from.Position.TileX] = true;
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (!sim.Theatres[Simulation.Ground].Map.IsWalkable(nx, ny) || seen[ny * w + nx]) continue;
                seen[ny * w + nx] = true;
                queue.Enqueue((nx, ny));
            }
        }
        return seen;
    }
}
