using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 0 of plan-technique-age4.md: a complete Grand Faisceau only counts down once every living enemy has been in the
/// system for the grace (8 minutes), or once it has waited 10 minutes in all, whichever comes first. The matches start in
/// orbit and each player opens the system with a real First Petal, so arrivals happen when they would in play.
/// </summary>
public class GreatBeamWaitTests
{
    private static Simulation Race(params int[] teams) => Simulation.Create(new MatchSetup
    {
        Seed = 7, MaxAge = 3, Scenario = ScenarioCatalog.Orbit.Key, MapSize = MapSizes.MinFor(teams.Length),
        Players = teams.Select((t, i) => new PlayerSetup(i % 2 == 0 ? "usa" : "china", t)).ToList(),
    });

    private static int Solar(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre);

    /// <summary>A complete Petal on the player's slot: the system opens to it at the end of its countdown.</summary>
    private static void LayPetal(Simulation sim, int player)
    {
        var site = sim.PetalSite(player)!.Value;
        sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.PetalKey), player, site.TileX, site.TileY, complete: true,
            sim.TheatreIndex(GameContent.OrbitTheatre));
    }

    private static void RunUntilArrived(Simulation sim, int player)
    {
        for (int i = 0; i < Minutes(6) && sim.Players[player].ArrivedAt(Solar(sim)) < 0; i++) sim.Step([]);
        Assert.True(sim.Players[player].ArrivedAt(Solar(sim)) >= 0, $"player {player} opened the system");
    }

    /// <summary>The player's complete Grand Faisceau in the capture disk, seen by the countdown within the second.</summary>
    private static Entity RaiseBeam(Simulation sim, int player)
    {
        var site = sim.CaptureSpot(player, GameContent.GreatBeamKey);
        var beam = sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), player, site.TileX, site.TileY, complete: true, Solar(sim));
        sim.Run(Seconds(1));
        Assert.True(sim.Players[player].GreatBeamActive);
        return beam;
    }

    /// <summary>Runs until the tick <paramref name="tick"/> is reached.</summary>
    private static void RunTo(Simulation sim, int tick) => sim.Run(System.Math.Max(0, tick - sim.Tick));

    [Fact]
    public void The_countdown_waits_for_an_enemy_who_never_comes_then_the_valve_starts_it()
    {
        var sim = Race(0, 1);
        LayPetal(sim, 0);
        RunUntilArrived(sim, 0);
        RaiseBeam(sim, 0);
        int complete = sim.Tick;
        Assert.True(sim.GreatBeamWaiting(0));
        Assert.Equal([1], sim.GreatBeamAwaitedRivals(0).Select(p => p.Index));

        RunTo(sim, complete + sim.Content.GreatBeamRivalWaitTicks - Seconds(3));
        Assert.True(sim.GreatBeamWaiting(0));
        Assert.Equal(0, sim.Players[0].GreatBeamTicksDone);
        Assert.InRange(sim.GreatBeamWaitLeft(0), 1, Seconds(4));
        // The banner's clock and the victory clock: a waiting countdown has not lost a tick.
        Assert.Equal(sim.Content.GreatBeamCountdownTicks, sim.GreatBeamTicksRemaining(0));

        RunTo(sim, complete + sim.Content.GreatBeamRivalWaitTicks + Seconds(3));
        Assert.False(sim.GreatBeamWaiting(0));
        Assert.True(sim.Players[0].GreatBeamTicksDone > 0);
        sim.Run(sim.GreatBeamTicksRemaining(0) + 2);
        Assert.Equal(VictoryKind.GreatBeam, sim.Victory);
        Assert.Equal(sim.Players[0].Team, sim.WinningTeam);
    }

    [Fact]
    public void The_countdown_starts_eight_minutes_after_the_last_enemy_arrived()
    {
        var sim = Race(0, 1);
        LayPetal(sim, 0);
        sim.Run(Minutes(1));
        LayPetal(sim, 1);
        RunUntilArrived(sim, 0);
        RaiseBeam(sim, 0);
        RunUntilArrived(sim, 1);
        int arrived = sim.Players[1].ArrivedAt(Solar(sim));

        RunTo(sim, arrived + sim.Content.GreatBeamGraceTicks - Seconds(2));
        Assert.True(sim.GreatBeamWaiting(0));
        Assert.InRange(sim.GreatBeamWaitLeft(0), 1, Seconds(2));
        Assert.Equal(0, sim.Players[0].GreatBeamTicksDone);
        RunTo(sim, arrived + sim.Content.GreatBeamGraceTicks + Seconds(2));
        Assert.False(sim.GreatBeamWaiting(0));
        Assert.Empty(sim.GreatBeamAwaitedRivals(0));
        Assert.InRange(sim.Players[0].GreatBeamTicksDone, 1, Seconds(3));
    }

    /// <summary>An enemy who comes late does not get its whole grace: the valve still caps the wait at 10 minutes.</summary>
    [Fact]
    public void The_valve_caps_the_grace_of_an_enemy_who_comes_late()
    {
        var sim = Race(0, 1);
        LayPetal(sim, 0);
        RunUntilArrived(sim, 0);
        RaiseBeam(sim, 0);
        int complete = sim.Tick;
        sim.Run(Minutes(1));
        LayPetal(sim, 1);
        RunUntilArrived(sim, 1);
        Assert.True(sim.Players[1].ArrivedAt(Solar(sim)) + sim.Content.GreatBeamGraceTicks > complete + sim.Content.GreatBeamRivalWaitTicks);

        RunTo(sim, complete + sim.Content.GreatBeamRivalWaitTicks - Seconds(3));
        Assert.True(sim.GreatBeamWaiting(0));
        RunTo(sim, complete + sim.Content.GreatBeamRivalWaitTicks + Seconds(3));
        Assert.False(sim.GreatBeamWaiting(0));
        Assert.True(sim.Players[0].GreatBeamTicksDone > 0);
    }

    /// <summary>Only living enemies hold the countdown back: an ally who stays on the orbit and a beaten enemy do not.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_ally_or_a_beaten_enemy_does_not_hold_the_countdown(bool ally)
    {
        var sim = ally ? Race(0, 1, 0) : Race(0, 1, 2);
        LayPetal(sim, 0);
        LayPetal(sim, 1);
        RunUntilArrived(sim, 0);
        RunUntilArrived(sim, 1);
        if (!ally) sim.Players[2].Defeated = true;
        RaiseBeam(sim, 0);
        int last = sim.Players[1].ArrivedAt(Solar(sim));

        RunTo(sim, last + sim.Content.GreatBeamGraceTicks + Seconds(2));
        Assert.False(sim.GreatBeamWaiting(0));
        Assert.True(sim.Players[0].GreatBeamTicksDone > 0);
        Assert.True(sim.Players[0].GreatBeamWaitTicks < sim.Content.GreatBeamRivalWaitTicks);
    }

    /// <summary>The arrival counts, not the presence: an enemy driven out of the system has had its chance.</summary>
    [Fact]
    public void An_enemy_driven_out_of_the_system_still_counts_as_arrived()
    {
        var sim = Race(0, 1);
        LayPetal(sim, 0);
        LayPetal(sim, 1);
        RunUntilArrived(sim, 0);
        RunUntilArrived(sim, 1);
        int arrived = sim.Players[1].ArrivedAt(Solar(sim));
        var forge = sim.Entities.Single(e => e.Alive && e.Owner == 1 && e.Theatre == Solar(sim) && e.Kind == EntityKind.Building);
        sim.Run(2, Command.Delete(1, [forge.Id]));
        Assert.False(sim.Players[1].InTheatre(Solar(sim)));
        RaiseBeam(sim, 0);

        RunTo(sim, arrived + sim.Content.GreatBeamGraceTicks + Seconds(2));
        Assert.False(sim.GreatBeamWaiting(0));
        Assert.True(sim.Players[0].GreatBeamTicksDone > 0);
    }

    /// <summary>The wait is a total over the match: destroying the Grand Faisceau does not give the valve back its 10 minutes.</summary>
    [Fact]
    public void The_wait_is_never_set_back_to_zero()
    {
        var sim = Race(0, 1);
        LayPetal(sim, 0);
        RunUntilArrived(sim, 0);
        var beam = RaiseBeam(sim, 0);
        sim.Run(Minutes(4));
        int waited = sim.Players[0].GreatBeamWaitTicks;
        Assert.InRange(waited, Minutes(4) - Seconds(1), Minutes(4) + Seconds(1));

        sim.Run(2, Command.Delete(0, [beam.Id]));
        Assert.False(sim.Players[0].GreatBeamActive);
        sim.Run(Minutes(1));
        Assert.Equal(waited, sim.Players[0].GreatBeamWaitTicks);

        RaiseBeam(sim, 0);
        int rebuilt = sim.Tick;
        Assert.InRange(sim.GreatBeamWaitLeft(0), sim.Content.GreatBeamRivalWaitTicks - waited - Seconds(2), sim.Content.GreatBeamRivalWaitTicks - waited);
        RunTo(sim, rebuilt + sim.Content.GreatBeamRivalWaitTicks - waited + Seconds(2));
        Assert.False(sim.GreatBeamWaiting(0));
        Assert.True(sim.Players[0].GreatBeamTicksDone > 0);
    }
}
