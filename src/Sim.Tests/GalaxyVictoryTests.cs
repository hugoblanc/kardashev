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
/// The victories of the galaxy (lot 6c of plan-technique-age4.md; design-age4-galactique.md, section 6), on the real
/// "galaxie" start: the bots do not play the galaxy yet (lot 7b), so each test raises the Collectors and the Cerveau en
/// couches itself. Type III: the team's stars counted once, the countdown after the grace, back to zero under the
/// threshold, suspended while a map is lost. Transcendance: three stars and a held disk to lay the Cerveau, which holds its
/// star, waits while it is disputed, costs less on the Choir path and loses everything when destroyed. The wait for an
/// enemy who never came and its safety valve, and the lowest seat when two countdowns end in the same second (decision 63).
/// </summary>
public class GalaxyVictoryTests
{
    private static Simulation GalaxyStart(params int[] teams) => Simulation.Create(new MatchSetup
    {
        Seed = 7, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, MapSize = MapSizes.MinFor(teams.Length),
        Players = teams.Select((t, i) => new PlayerSetup(i % 2 == 0 ? "usa" : "china", t)).ToList(),
    });

    private static int Galaxy(Simulation sim) => sim.TheatreIndex(GameContent.GalaxyTheatre);

    private static Entity Anchor(Simulation sim, int player, int theatre) =>
        sim.Entities.First(e => e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Building && e.DefIndex == sim.Theatres[theatre].AnchorDef);

    /// <summary>Tiles where this player may raise this building in the disk of this star, nearest to the star first.</summary>
    private static List<(int X, int Y)> DiskSpots(Simulation sim, int player, int star, string key)
    {
        int galaxy = Galaxy(sim);
        var s = sim.Theatres[galaxy].Stars[star];
        var def = sim.Content.Buildings[key];
        int cx = s.Centre.X.ToIntFloor(), cy = s.Centre.Y.ToIntFloor();
        var spots = new List<(int, int, long)>();
        for (int y = cy - s.Outer - 3; y <= cy + s.Outer + 3; y++)
            for (int x = cx - s.Outer - 3; x <= cx + s.Outer + 3; x++)
                if (sim.CanBuildAt(player, galaxy, def.Index, x, y)) spots.Add((x, y, (long)(x - cx) * (x - cx) + (long)(y - cy) * (y - cy)));
        return spots.OrderBy(p => p.Item3).Select(p => (p.Item1, p.Item2)).ToList();
    }

    /// <summary>The stars this player may raise a Collector at: its own first, then by distance to its Citadel.</summary>
    private static List<int> ReachableStars(Simulation sim, int player)
    {
        int galaxy = Galaxy(sim);
        var stars = sim.Theatres[galaxy].Stars;
        var citadel = Anchor(sim, player, galaxy).Position;
        return Enumerable.Range(0, stars.Count).Where(i => DiskSpots(sim, player, i, GameContent.StellarCollectorKey).Count > 0)
            .OrderBy(i => stars[i].Seat != player).ThenBy(i => FixVec2.DistanceSquared(stars[i].Centre, citadel)).ToList();
    }

    /// <summary>A complete Collector of the player in the disk of this star.</summary>
    private static Entity Collect(Simulation sim, int player, int star)
    {
        var (x, y) = DiskSpots(sim, player, star, GameContent.StellarCollectorKey).First();
        return sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey), player, x, y, complete: true, Galaxy(sim));
    }

    /// <summary>The player's team holds <paramref name="count"/> more stars; returns their Collectors.</summary>
    private static List<Entity> HoldStars(Simulation sim, int player, int count) =>
        ReachableStars(sim, player).Where(i => sim.StarHolders(Galaxy(sim))[i] == Simulation.NoHolder).Take(count).Select(i => Collect(sim, player, i)).ToList();

    private static int StarOf(Simulation sim, Entity building)
    {
        var stars = sim.Theatres[building.Theatre].Stars;
        return Enumerable.Range(0, stars.Count).OrderBy(i => FixVec2.DistanceSquared(stars[i].Centre, building.Position)).First();
    }

    /// <summary>Runs until the grace of every enemy in the galaxy is over (both arrived at the start).</summary>
    private static void PastGrace(Simulation sim) => sim.Run(System.Math.Max(0, sim.Content.GreatBeamGraceTicks - sim.Tick) + Seconds(1));

    private static int Countdown(Simulation sim) => sim.Content.TypeIIICountdownTicks;

    /// <summary>Runs these ticks and returns every event they raised.</summary>
    private static List<SimEvent> Collecting(Simulation sim, int ticks, params Command[] first)
    {
        var events = new List<SimEvent>();
        for (int i = 0; i < ticks; i++)
        {
            sim.Step(i == 0 ? first : []);
            events.AddRange(sim.Events);
        }
        return events;
    }

    // Type III ------------------------------------------------------------------------------------------

    [Fact]
    public void Type_III_waits_for_the_grace_then_wins_after_five_minutes_held()
    {
        var sim = GalaxyStart(0, 1);
        int threshold = sim.TypeIIIThreshold;
        HoldStars(sim, 0, threshold - 1);
        sim.Run(Seconds(2));
        Assert.False(sim.Players[0].TypeIIIActive);
        HoldStars(sim, 0, 1);
        var events = Collecting(sim, Seconds(2));
        Assert.Equal(threshold, sim.StarsHeld(0));
        Assert.True(sim.Players[0].TypeIIIActive);
        Assert.Single(events, e => e.Type == SimEventType.TypeIIIStarted && e.B == 0 && e.C == threshold);
        Assert.True(sim.TypeIIIWaiting(0), "the enemy arrived at the start: 8 minutes of grace first");

        PastGrace(sim);
        Assert.False(sim.TypeIIIWaiting(0));
        sim.Run(Countdown(sim) - Seconds(3));
        Assert.False(sim.IsOver);
        Assert.InRange(sim.TypeIIITicksRemaining(0), 1, Seconds(3));
        var end = Collecting(sim, Seconds(4));
        Assert.True(sim.IsOver);
        Assert.Equal((VictoryKind.TypeIII, 0), (sim.Victory, sim.WinningTeam));
        Assert.Contains(end, e => e.Type == SimEventType.TypeIIICompleted && e.B == 0);
        Assert.False(sim.Players[1].TypeIIIActive);
    }

    [Fact]
    public void Type_III_goes_back_to_zero_under_the_threshold()
    {
        var sim = GalaxyStart(0, 1);
        var collectors = HoldStars(sim, 0, sim.TypeIIIThreshold);
        PastGrace(sim);
        sim.Run(Seconds(120));
        Assert.InRange(sim.Players[0].TypeIIITicksDone, Seconds(115), Seconds(121));

        collectors[^1].Hp = 0;
        var events = Collecting(sim, Seconds(2));
        Assert.Contains(events, e => e.Type == SimEventType.TypeIIICancelled && e.B == 0 && e.C == sim.TypeIIIThreshold - 1);
        Assert.False(sim.Players[0].TypeIIIActive);
        Assert.Equal(0, sim.Players[0].TypeIIITicksDone);

        // Back over the threshold: a fresh countdown, the grace long over.
        HoldStars(sim, 0, 1);
        sim.Run(Seconds(10));
        Assert.True(sim.Players[0].TypeIIIActive);
        Assert.InRange(sim.Players[0].TypeIIITicksDone, Seconds(7), Seconds(10));
    }

    [Fact]
    public void Type_III_counts_a_star_of_two_allies_once_and_the_team_wins_together()
    {
        var sim = GalaxyStart(0, 1, 0, 1);
        int galaxy = Galaxy(sim);
        int threshold = sim.TypeIIIThreshold;
        // Player 0 holds stars up to one short of the threshold, its ally joins it in every disk it may build in.
        var held = HoldStars(sim, 0, threshold - 1).Select(c => StarOf(sim, c)).ToList();
        int alone = sim.StarsHeldBy(0, galaxy);
        var shared = held.Where(i => DiskSpots(sim, 2, i, GameContent.StellarCollectorKey).Count > 0).ToList();
        Assert.NotEmpty(shared);
        foreach (int star in shared) Collect(sim, 2, star);
        Assert.Equal(alone, sim.StarsHeldBy(0, galaxy));

        // The ally fills the rest, still under the threshold.
        HoldStars(sim, 2, threshold - 1 - alone);
        sim.Run(Seconds(2));
        Assert.Equal(threshold - 1, sim.StarsHeldBy(0, galaxy));
        Assert.False(sim.Players[0].TypeIIIActive || sim.Players[2].TypeIIIActive);

        // One more, by the ally: the team's countdown, the same for both, announced once.
        HoldStars(sim, 2, 1);
        var events = Collecting(sim, Seconds(2));
        Assert.True(sim.Players[0].TypeIIIActive && sim.Players[2].TypeIIIActive);
        Assert.Single(events, e => e.Type == SimEventType.TypeIIIStarted);
        PastGrace(sim);
        Assert.Equal(sim.Players[0].TypeIIITicksDone, sim.Players[2].TypeIIITicksDone);
        sim.Run(Countdown(sim) + Seconds(2));
        Assert.Equal((VictoryKind.TypeIII, 0), (sim.Victory, sim.WinningTeam));
    }

    [Fact]
    public void Type_III_is_suspended_while_a_map_is_lost()
    {
        var sim = GalaxyStart(0, 1);
        HoldStars(sim, 0, sim.TypeIIIThreshold);
        PastGrace(sim);
        sim.Run(Seconds(60));
        // The Earth falls: its Centre de gouvernement deleted, the player is driven off the Earth.
        sim.Run(Seconds(1), Command.Delete(0, [Anchor(sim, 0, Simulation.Ground).Id]));
        Assert.False(sim.Players[0].InTheatre(Simulation.Ground));
        Assert.True(sim.TypeIIISuspended(0));
        int done = sim.Players[0].TypeIIITicksDone;
        sim.Run(Seconds(30));
        Assert.Equal(done, sim.Players[0].TypeIIITicksDone);
        Assert.True(sim.Players[0].TypeIIIActive);
    }

    // The wait ------------------------------------------------------------------------------------------

    [Fact]
    public void A_countdown_waits_for_an_enemy_who_never_came_until_the_valve_and_the_wait_never_goes_back_to_zero()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int galaxy = sim.SandboxAddGalaxy();
        for (int p = 0; p < 2; p++) sim.SandboxCompleteGreatBeam(p);
        sim.SandboxSetArrival(1, galaxy, -1);
        var collectors = HoldStars(sim, 0, sim.TypeIIIThreshold);
        sim.Run(Seconds(2));
        Assert.True(sim.TypeIIIWaiting(0));
        Assert.Equal(int.MaxValue, sim.RivalsGraceLeft(0, galaxy));
        sim.Run(Minutes(4));
        int waited = sim.Players[0].TypeIIIWaitTicks;
        Assert.InRange(waited, Minutes(4) - Seconds(2), Minutes(4) + Seconds(2));

        // Under the threshold for a while: the wait keeps what it counted, and counts on once the threshold is back.
        collectors[^1].Hp = 0;
        sim.Run(Minutes(2));
        Assert.Equal(waited, sim.Players[0].TypeIIIWaitTicks);
        HoldStars(sim, 0, 1);
        sim.Run(sim.Content.GreatBeamRivalWaitTicks - waited + Seconds(2));
        Assert.False(sim.TypeIIIWaiting(0), "the valve: 10 minutes of wait in all");
        Assert.True(sim.Players[0].TypeIIITicksDone > 0);
        sim.Run(Countdown(sim));
        Assert.Equal((VictoryKind.TypeIII, 0), (sim.Victory, sim.WinningTeam));
    }

    [Fact]
    public void A_late_enemy_gets_its_grace_from_its_arrival()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int galaxy = sim.SandboxAddGalaxy();
        for (int p = 0; p < 2; p++) sim.SandboxCompleteGreatBeam(p);
        sim.SandboxSetArrival(1, galaxy, -1);
        HoldStars(sim, 0, sim.TypeIIIThreshold);
        sim.Run(Minutes(1));
        sim.SandboxSetArrival(1, galaxy, sim.Tick);
        int arrived = sim.Tick;
        Assert.Equal(sim.Content.GreatBeamGraceTicks, sim.RivalsGraceLeft(0, galaxy));
        // The grace comes first here: 8 minutes after the arrival, 9 minutes after the threshold, before the 10 of the valve.
        sim.Run(sim.Content.GreatBeamGraceTicks - Seconds(2));
        Assert.True(sim.TypeIIIWaiting(0));
        sim.Run(Seconds(4));
        Assert.False(sim.TypeIIIWaiting(0));
        Assert.True(sim.Tick - arrived >= sim.Content.GreatBeamGraceTicks);
    }

    // Transcendance -------------------------------------------------------------------------------------

    private static BuildingDef Brain(Simulation sim) => sim.Content.Buildings[GameContent.LayeredBrainKey];

    /// <summary>The player's Replicators in the galaxy, given the price of the Cerveau.</summary>
    private static int[] ReadyToBuild(Simulation sim, int player)
    {
        sim.Give(player, sim.BuildingCost(player, Brain(sim)));
        return sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == Galaxy(sim) && e.Kind == EntityKind.Unit && sim.UnitDef(e).CanBuild).Select(e => e.Id).ToArray();
    }

    /// <summary>A complete Cerveau of the player in the disk of a star its team holds.</summary>
    private static Entity RaiseBrain(Simulation sim, int player, int star)
    {
        var (x, y) = DiskSpots(sim, player, star, GameContent.LayeredBrainKey).First();
        return sim.SpawnBuilding(Brain(sim).Index, player, x, y, complete: true, Galaxy(sim));
    }

    /// <summary>The player holds its home stars and one more, out of every start zone: the star where a Cerveau may stand.</summary>
    private static int WonderStar(Simulation sim, int player)
    {
        var stars = HoldStars(sim, player, 4).Select(c => StarOf(sim, c)).ToList();
        return stars.First(i => sim.Theatres[Galaxy(sim)].Stars[i].Seat < 0);
    }

    [Fact]
    public void The_layered_brain_needs_three_stars_and_stands_only_in_a_held_disk_out_of_the_home_stars()
    {
        var sim = GalaxyStart(0, 1);
        int galaxy = Galaxy(sim);
        var def = Brain(sim);
        Assert.Equal((4, galaxy, 1), (def.Age, sim.TheatreIndex(def.Theatre), def.MaxPerPlayer));
        var held = HoldStars(sim, 0, 2).Select(c => StarOf(sim, c)).ToList();
        var builders = ReadyToBuild(sim, 0);
        Assert.False(sim.MeetsRequirements(0, def));
        Assert.Equal("3 étoiles tenues requises (2/3)", sim.LayeredBrainBlocker(0));

        held.Add(StarOf(sim, HoldStars(sim, 0, 1)[0]));
        Assert.True(sim.MeetsRequirements(0, def));
        Assert.Null(sim.LayeredBrainBlocker(0));
        int free = ReachableStars(sim, 0).First(i => sim.StarHolders(galaxy)[i] == Simulation.NoHolder);
        Assert.Empty(DiskSpots(sim, 0, free, GameContent.LayeredBrainKey));
        Assert.Empty(DiskSpots(sim, 1, held[0], GameContent.LayeredBrainKey));
        // Home stars are never disputed (start zones): no Cerveau there.
        Assert.All(held.Where(i => sim.Theatres[galaxy].Stars[i].Seat == 0), i => Assert.Empty(DiskSpots(sim, 0, i, GameContent.LayeredBrainKey)));

        int wonder = StarOf(sim, HoldStars(sim, 0, 1)[0]);
        Assert.True(sim.Theatres[galaxy].Stars[wonder].Seat < 0);
        var (x, y) = DiskSpots(sim, 0, wonder, GameContent.LayeredBrainKey).First();
        var events = Collecting(sim, 2, Command.Build(0, builders, def.Index, x, y));
        var site = sim.FindLayeredBrain(0);
        Assert.NotNull(site);
        Assert.False(site!.IsComplete);
        Assert.Contains(events, e => e.Type == SimEventType.LayeredBrainStarted && e.B == 0 && e.A == site.Id);
        Assert.Equal("Cerveau en couches déjà en chantier", sim.LayeredBrainBlocker(0));
        Assert.NotNull(sim.BuildLimitBlocker(0, def));
    }

    [Fact]
    public void The_layered_brain_holds_its_star_and_waits_while_it_is_disputed()
    {
        var sim = GalaxyStart(0, 1);
        int galaxy = Galaxy(sim);
        // Our own stars, then one the enemy may build in too.
        var collectors = HoldStars(sim, 0, 4);
        var shared = collectors.First(c => DiskSpots(sim, 1, StarOf(sim, c), GameContent.StellarCollectorKey).Count > 0);
        int star = StarOf(sim, shared);
        var brain = RaiseBrain(sim, 0, star);
        shared.Hp = 0;
        var events = Collecting(sim, Seconds(2));
        Assert.Equal(0, sim.StarHolders(galaxy)[star]);
        Assert.Equal(brain.Id, sim.Players[0].LayeredBrainId);
        Assert.Contains(events, e => e.Type == SimEventType.LayeredBrainCountdownStarted && e.A == brain.Id);

        PastGrace(sim);
        sim.Run(Seconds(30));
        int done = sim.Players[0].LayeredBrainTicksDone;
        Assert.True(done > 0);
        var enemy = Collect(sim, 1, star);
        sim.Run(Seconds(30));
        Assert.Equal(Simulation.Disputed, sim.StarHolders(galaxy)[star]);
        Assert.True(sim.LayeredBrainStarDisputed(0) && sim.LayeredBrainSuspended(0));
        Assert.Equal(done, sim.Players[0].LayeredBrainTicksDone);

        enemy.Hp = 0;
        sim.Run(Seconds(10));
        Assert.False(sim.LayeredBrainSuspended(0));
        Assert.True(sim.Players[0].LayeredBrainTicksDone > done);
        sim.Run(sim.LayeredBrainTicksRemaining(0) + Seconds(1));
        Assert.Equal((VictoryKind.Transcendence, 0), (sim.Victory, sim.WinningTeam));
    }

    [Fact]
    public void The_choir_path_costs_less_than_the_swallower()
    {
        var sim = GalaxyStart(0, 1);
        var def = Brain(sim);
        var p = sim.Players[0];
        p.Cohesion = Fix.FromInt(sim.Content.LayeredBrainChoirCohesion);
        Assert.Equal(LayeredBrainPath.Choir, sim.LayeredBrainPathFor(0));
        var choir = sim.BuildingCost(0, def);
        Assert.Equal(new Cost(0, 0, 0, Compute: 1500, Flux: 3000, ExoticMatter: 1200), choir);

        p.Cohesion = Fix.FromInt(sim.Content.LayeredBrainChoirCohesion - 1);
        Assert.Equal(LayeredBrainPath.Swallower, sim.LayeredBrainPathFor(0));
        Assert.Equal(choir.Percent(150), sim.BuildingCost(0, def));

        // A plundered ruin is the Swallower's path too, whatever the Cohesion.
        p.Cohesion = Fix.FromInt(90);
        var ruin = sim.Ruins[0];
        ruin.Pillaged = true;
        ruin.PillagedBy = 0;
        Assert.Equal(LayeredBrainPath.Swallower, sim.LayeredBrainPathFor(0));
        Assert.Equal(LayeredBrainPath.Choir, sim.LayeredBrainPathFor(1));
    }

    [Fact]
    public void A_destroyed_layered_brain_loses_its_countdown()
    {
        var sim = GalaxyStart(0, 1);
        int star = WonderStar(sim, 0);
        var brain = RaiseBrain(sim, 0, star);
        PastGrace(sim);
        sim.Run(Seconds(60));
        Assert.True(sim.Players[0].LayeredBrainTicksDone > 0);
        brain.Hp = 0;
        var events = Collecting(sim, Seconds(2));
        Assert.Contains(events, e => e.Type == SimEventType.LayeredBrainCancelled && e.B == 0 && e.A == brain.Id);
        Assert.False(sim.Players[0].LayeredBrainActive);
        Assert.Equal(0, sim.Players[0].LayeredBrainTicksDone);
        Assert.Null(sim.LayeredBrainBlocker(0));

        // Raised again: a full countdown.
        RaiseBrain(sim, 0, star);
        sim.Run(Seconds(5));
        Assert.True(sim.Players[0].LayeredBrainActive);
        Assert.True(sim.LayeredBrainTicksRemaining(0) > sim.Content.LayeredBrainCountdownTicks - Seconds(5));
    }

    // Decision 63 ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Two_countdowns_ending_in_the_same_second_go_to_the_lowest_seat(int firstToBuild)
    {
        var sim = GalaxyStart(0, 1);
        var stars = new Dictionary<int, int>();
        foreach (int p in new[] { firstToBuild, 1 - firstToBuild }) stars[p] = WonderStar(sim, p);
        foreach (int p in new[] { firstToBuild, 1 - firstToBuild }) RaiseBrain(sim, p, stars[p]);
        sim.Run(Seconds(2));
        Assert.Equal(sim.Players[0].LayeredBrainTicksDone, sim.Players[1].LayeredBrainTicksDone);
        PastGrace(sim);
        var events = Collecting(sim, sim.LayeredBrainTicksRemaining(0) + Seconds(1));
        Assert.Equal((VictoryKind.Transcendence, 0), (sim.Victory, sim.WinningTeam));
        // Seat 1 would have ended in that same second: it was one second short when seat 0 won.
        Assert.Equal(sim.Content.LayeredBrainCountdownTicks - Simulation.TicksPerSecond, sim.Players[1].LayeredBrainTicksDone);
        Assert.Single(events, e => e.Type == SimEventType.LayeredBrainCompleted);
    }

    /// <summary>Runs to the first tick of a second, past the grace: the next second's step is where the countdowns move.</summary>
    private static void ToSecondStart(Simulation sim)
    {
        PastGrace(sim);
        while (sim.Tick % Simulation.TicksPerSecond != 1) sim.Step([]);
    }

    [Fact]
    public void A_type_III_and_a_layered_brain_ending_in_the_same_second_go_to_the_lowest_seat()
    {
        var sim = GalaxyStart(0, 1);
        RaiseBrain(sim, 0, WonderStar(sim, 0));
        HoldStars(sim, 1, sim.TypeIIIThreshold);
        ToSecondStart(sim);
        Assert.True(sim.Players[0].LayeredBrainActive && sim.Players[1].TypeIIIActive);
        sim.Players[0].LayeredBrainTicksDone = sim.Content.LayeredBrainCountdownTicks - Simulation.TicksPerSecond;
        sim.Players[1].TypeIIITicksDone = sim.Content.TypeIIICountdownTicks - Simulation.TicksPerSecond;
        sim.Run(Simulation.TicksPerSecond);
        Assert.Equal((VictoryKind.Transcendence, 0), (sim.Victory, sim.WinningTeam));
    }

    [Fact]
    public void A_seat_whose_type_III_and_layered_brain_end_together_wins_by_the_type_III()
    {
        var sim = GalaxyStart(0, 1);
        RaiseBrain(sim, 0, WonderStar(sim, 0));
        HoldStars(sim, 0, sim.TypeIIIThreshold - sim.StarsHeld(0));
        ToSecondStart(sim);
        Assert.True(sim.Players[0].LayeredBrainActive && sim.Players[0].TypeIIIActive);
        sim.Players[0].LayeredBrainTicksDone = sim.Content.LayeredBrainCountdownTicks - Simulation.TicksPerSecond;
        sim.Players[0].TypeIIITicksDone = sim.Content.TypeIIICountdownTicks - Simulation.TicksPerSecond;
        sim.Run(Simulation.TicksPerSecond);
        Assert.Equal((VictoryKind.TypeIII, 0), (sim.Victory, sim.WinningTeam));
    }

    [Fact]
    public void A_match_without_the_galaxy_keeps_its_victories_and_its_hash()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key });
        Assert.Equal(0, sim.TypeIIIThreshold);
        sim.Run(Seconds(5));
        Assert.All(sim.Players, p => Assert.False(p.TypeIIIActive || p.LayeredBrainActive));
        Assert.Equal("Pas de bras galactique dans cette partie", sim.LayeredBrainBlocker(0));
        // The new state is left out of the hash of an age 3 match, which keeps the hash it had before lot 6c.
        ulong hash = sim.ComputeHash();
        var p0 = sim.Players[0];
        p0.TypeIIIActive = true; p0.TypeIIITicksDone = 7; p0.TypeIIIWaitTicks = 7;
        p0.LayeredBrainId = 7; p0.LayeredBrainTicksDone = 7; p0.LayeredBrainWaitTicks = 7;
        Assert.Equal(hash, sim.ComputeHash());
    }
}
