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
/// Lot 6c of plan-technique-age2.md: the L1 slots of the orbit and the First Petal, the wonder of age 2. Raised by
/// Cargos on the player's own slot, it counts down once complete, every player is told at each step, destroying it
/// cancels it, and the end of its countdown wins a match whose last age is 2.
/// </summary>
public class PetalTests
{
    private static Simulation Orbit(ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });

    private static int OrbitIndex(Simulation sim) => sim.TheatreIndex(GameContent.OrbitTheatre);
    private static int PetalDef(Simulation sim) => sim.Content.Buildings.IndexOf(GameContent.PetalKey);

    private static int[] Cargos(Simulation sim, int player) => sim.UnitsOf(player, GameContent.CargoKey).Select(e => e.Id).ToArray();

    // L1 slots -----------------------------------------------------------------------------------------

    [Fact]
    public void Each_player_has_its_petal_slot_at_l1_between_the_globe_and_a_moon()
    {
        var sim = Orbit();
        var theatre = sim.Theatres[OrbitIndex(sim)];
        var a = sim.PetalSite(0)!.Value;
        var b = sim.PetalSite(1)!.Value;
        int side = theatre.Map.Width;
        // The duel's second seat is the first one turned half a turn, tile for tile.
        Assert.Equal((side - a.TileX - a.Size, side - a.TileY - a.Size), (b.TileX, b.TileY));
        var hub = FixVec2.FromInts(theatre.Hub.X, theatre.Hub.Y);
        var centre = new FixVec2(Fix.FromInt(a.TileX) + Fix.Ratio(a.Size, 2), Fix.FromInt(a.TileY) + Fix.Ratio(a.Size, 2));
        Assert.True(FixVec2.Distance(centre, hub) > Fix.FromInt(OrbitMapGenerator.GeostationaryRadius), "beyond the geostationary ring");
        Assert.Null(Simulation.Create(new MatchSetup { Seed = 7 }).PetalSite(0));
    }

    [Fact]
    public void The_petal_stands_only_on_the_own_slot_and_nothing_else_covers_l1()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim), petal = PetalDef(sim);
        var mine = sim.PetalSite(0)!.Value;
        var theirs = sim.PetalSite(1)!.Value;
        Assert.True(sim.CanBuildAt(0, orbit, petal, mine.TileX, mine.TileY));
        Assert.False(sim.CanBuildAt(0, orbit, petal, mine.TileX + 1, mine.TileY));
        Assert.False(sim.CanBuildAt(0, orbit, petal, theirs.TileX, theirs.TileY));
        var (ox, oy) = SpaceTestUtil.OpenSpot(sim, orbit, 4, mine.TileX + 20, mine.TileY);
        Assert.False(sim.CanBuildAt(0, orbit, petal, ox, oy));

        // A Dock may not wall in a slot, neither a Petal slot nor the centre kept for the Sunshade.
        int dock = sim.Content.Buildings.IndexOf(GameContent.OrbitalDockKey);
        var centre = sim.Theatres[orbit].Sites.First(s => s.Kind == SiteKind.LagrangeCentre);
        Assert.False(sim.CanBuildAt(0, orbit, dock, theirs.TileX - 1, theirs.TileY - 1));
        Assert.False(sim.CanBuildAt(0, orbit, dock, centre.TileX, centre.TileY));
        Assert.True(sim.CanBuildAt(0, orbit, dock, ox - 2, oy - 2));
    }

    [Fact]
    public void The_petal_needs_the_planetary_project()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.SandboxAddOrbit();
        var def = sim.Content.Buildings[GameContent.PetalKey];
        Assert.Equal(2, def.Age);
        Assert.False(sim.MeetsRequirements(0, def));
        Assert.Equal("Projet planétaire achevé requis", sim.PetalBlocker(0));
        sim.Players[0].PlanetaryDone = true;
        Assert.True(sim.MeetsRequirements(0, def));
        Assert.Null(sim.PetalBlocker(0));
    }

    // Building, countdown, victory ----------------------------------------------------------------------

    [Fact]
    public void Cargos_raise_the_petal_then_its_countdown_wins_an_age_2_match()
    {
        var sim = Orbit();
        sim.Give(0, sim.Content.Buildings[GameContent.PetalKey].Cost);
        var site = sim.PetalSite(0)!.Value;
        var events = sim.RunCollect(2, Command.Build(0, Cargos(sim, 0), PetalDef(sim), site.TileX, site.TileY));
        var petal = sim.FindPetal(0)!;
        Assert.False(petal.IsComplete);
        Assert.Equal(GameContent.PetalKey, sim.BuildingDef(petal).Key);
        Assert.Contains(events, e => e.Type == SimEventType.PetalStarted && e.A == petal.Id && e.B == 0);
        Assert.Equal("Premier Pétale déjà en chantier", sim.PetalBlocker(0));

        events = Until(sim, () => sim.Players[0].PetalActive, Minutes(5));
        Assert.True(petal.IsComplete, "two Cargos finish the Petal within five minutes");
        Assert.Contains(events, e => e.Type == SimEventType.PetalCountdownStarted && e.B == 0);
        Assert.Equal(sim.Content.PetalCountdownTicks, sim.PetalTicksRemaining(0));

        events = sim.RunCollect(sim.Content.PetalCountdownTicks - Seconds(1));
        Assert.False(sim.IsOver);
        Assert.InRange(sim.PetalProgressPercent(0), 99, 100);
        events = sim.RunCollect(Seconds(2));
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Petal, sim.Victory);
        Assert.Equal(sim.Players[0].Team, sim.WinningTeam);
        Assert.Contains(events, e => e.Type == SimEventType.PetalCompleted && e.B == 0);
        Assert.Contains(events, e => e.Type == SimEventType.MatchOver && e.B == sim.Players[0].Team);
    }

    [Fact]
    public void Destroying_the_petal_cancels_its_countdown()
    {
        var sim = Orbit();
        var site = sim.PetalSite(1)!.Value;
        var petal = sim.SpawnBuilding(PetalDef(sim), 1, site.TileX, site.TileY, complete: true, OrbitIndex(sim));
        var events = sim.RunCollect(Seconds(60));
        Assert.True(sim.Players[1].PetalActive);
        Assert.Contains(events, e => e.Type == SimEventType.PetalCountdownStarted && e.B == 1);
        Assert.InRange(sim.PetalTicksRemaining(1), sim.Content.PetalCountdownTicks - Seconds(61), sim.Content.PetalCountdownTicks - Seconds(59));

        events = sim.RunCollect(2, Command.Delete(1, [petal.Id]));
        Assert.False(sim.Players[1].PetalActive);
        Assert.Equal(0, sim.Players[1].PetalTicksDone);
        Assert.Contains(events, e => e.Type == SimEventType.PetalCancelled && e.B == 1);
        sim.Run(sim.Content.PetalCountdownTicks);
        Assert.False(sim.IsOver);
        // The slot is free again: the player may start over, at full price.
        Assert.Null(sim.PetalBlocker(1));
    }

    [Fact]
    public void A_strike_on_the_petal_pauses_its_countdown()
    {
        var sim = Orbit();
        var site = sim.PetalSite(0)!.Value;
        var petal = sim.SpawnBuilding(PetalDef(sim), 0, site.TileX, site.TileY, complete: true, OrbitIndex(sim));
        sim.Run(Seconds(10));
        int done = sim.Players[0].PetalTicksDone;
        petal.StrikeUntilTick = sim.Tick + Seconds(30);
        sim.Run(Seconds(20));
        Assert.Equal(done, sim.Players[0].PetalTicksDone);
        sim.Run(Seconds(20));
        Assert.True(sim.Players[0].PetalTicksDone > done);
    }

    [Fact]
    public void Losing_the_orbit_loses_the_petal()
    {
        var sim = Orbit();
        var site = sim.PetalSite(0)!.Value;
        sim.SpawnBuilding(PetalDef(sim), 0, site.TileX, site.TileY, complete: true, OrbitIndex(sim));
        sim.Run(Seconds(5));
        Assert.True(sim.Players[0].PetalActive);
        var dock = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);
        var events = sim.RunCollect(2, Command.Delete(0, [dock.Id]));
        Assert.Null(sim.FindPetal(0));
        Assert.False(sim.Players[0].PetalActive);
        // The Petal went with the rest of the orbit the tick before: the alert still names the orbit, for the client to jump there.
        Assert.Contains(events, e => e.Type == SimEventType.PetalCancelled && e.B == 0 && e.Theatre == OrbitIndex(sim));
    }

    [Fact]
    public void A_match_with_a_petal_replays_to_the_same_hash()
    {
        ulong Play()
        {
            var sim = Orbit(11);
            sim.Give(0, sim.Content.Buildings[GameContent.PetalKey].Cost);
            var site = sim.PetalSite(0)!.Value;
            sim.Step([Command.Build(0, Cargos(sim, 0), PetalDef(sim), site.TileX, site.TileY)]);
            sim.Run(Minutes(4));
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }

    private static List<SimEvent> Until(Simulation sim, System.Func<bool> done, int maxTicks)
    {
        var events = new List<SimEvent>();
        for (int t = 0; t < maxTicks && !done(); t++)
        {
            sim.Step([]);
            events.AddRange(sim.Events);
        }
        return events;
    }
}
