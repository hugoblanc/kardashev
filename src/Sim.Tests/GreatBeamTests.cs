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
/// The Grand Faisceau (plan-technique-age3.md, lot 6c; design-age3-stellaire.md, section 6.2): laid on the player's own
/// slot once 20 Segments stand, it warns everyone from its site, counts down 5 minutes once complete and wins; destroyed,
/// it loses everything; while its player has lost a map its age opened, the countdown waits and then resumes.
/// </summary>
public class GreatBeamTests
{
    private static Simulation SystemStart(ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key });

    /// <summary>The system start once every player's grace is over (lot 0): a complete Grand Faisceau counts down at once.</summary>
    private static Simulation SettledStart()
    {
        var sim = SystemStart();
        sim.Run(sim.Content.GreatBeamGraceTicks);
        return sim;
    }

    private static int Solar(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre);
    private static int BeamDef(Simulation sim) => sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey);

    private static Entity Building(Simulation sim, int player, string key) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == key);

    /// <summary>Complete Segments on the player's free slots until <paramref name="count"/> stand.</summary>
    private static void RaiseSegments(Simulation sim, int player, int count) => sim.RaiseSegments(player, count);

    private static Entity RaiseBeam(Simulation sim, int player)
    {
        var site = sim.CaptureSpot(player, GameContent.GreatBeamKey);
        return sim.SpawnBuilding(BeamDef(sim), player, site.TileX, site.TileY, complete: true, Solar(sim));
    }

    private static int[] Swarms(Simulation sim, int player) =>
        sim.UnitsOf(player, GameContent.ConstructionSwarmKey).Select(e => e.Id).ToArray();

    [Fact]
    public void The_great_beam_needs_twenty_segments_and_goes_only_in_the_capture_disk()
    {
        var sim = SystemStart();
        var def = sim.Content.Buildings[GameContent.GreatBeamKey];
        sim.Give(0, sim.BuildingCost(0, def));
        RaiseSegments(sim, 0, 19);
        var site = sim.CaptureSpot(0, GameContent.GreatBeamKey);
        Assert.Equal("20 Segments d'essaim debout requis (19/20)", sim.GreatBeamBlocker(0));
        Assert.False(sim.MeetsRequirements(0, def));
        sim.Run(2, Command.Build(0, Swarms(sim, 0), def.Index, site.TileX, site.TileY));
        Assert.Null(sim.FindGreatBeam(0));

        RaiseSegments(sim, 0, 20);
        site = sim.CaptureSpot(0, GameContent.GreatBeamKey);
        Assert.Null(sim.GreatBeamBlocker(0));
        // Out of the capture disk, beside the player's own Forge, never, even with every Segment standing.
        var forge = Building(sim, 0, GameContent.StellarForgeKey);
        var (ox, oy) = SpaceTestUtil.OpenSpot(sim, Solar(sim), 3, forge.TileX - 10, forge.TileY);
        Assert.True(sim.CanPlaceBuilding(Solar(sim), def.Index, ox - 2, oy - 2));
        Assert.False(sim.CanBuildAt(0, Solar(sim), def.Index, ox - 2, oy - 2));
        sim.Run(2, Command.Build(0, Swarms(sim, 0), def.Index, ox - 2, oy - 2));
        Assert.Null(sim.FindGreatBeam(0));

        var events = sim.RunCollect(2, Command.Build(0, Swarms(sim, 0), def.Index, site.TileX, site.TileY));
        var beam = sim.FindGreatBeam(0);
        Assert.NotNull(beam);
        Assert.Equal((site.TileX, site.TileY, Solar(sim)), (beam!.TileX, beam.TileY, beam.Theatre));
        Assert.False(beam.IsComplete);
        // The site warns every player, as the First Petal's does.
        Assert.Single(events, e => e.Type == SimEventType.GreatBeamStarted && e.A == beam.Id && e.B == 0);
        Assert.Equal("Grand Faisceau déjà en chantier", sim.GreatBeamBlocker(0));
        // A site does not count down: only the complete Grand Faisceau does.
        sim.Run(Seconds(5));
        Assert.False(beam.IsComplete);
        Assert.False(sim.Players[0].GreatBeamActive);
    }

    [Fact]
    public void A_complete_great_beam_counts_down_five_minutes_and_wins()
    {
        var sim = SettledStart();
        RaiseBeam(sim, 1);
        var events = sim.RunCollect(Seconds(60));
        Assert.True(sim.Players[1].GreatBeamActive);
        Assert.Single(events, e => e.Type == SimEventType.GreatBeamCountdownStarted && e.B == 1);
        Assert.InRange(sim.GreatBeamTicksRemaining(1), Minutes(4) - Seconds(1), Minutes(4) + Seconds(1));
        Assert.False(sim.IsOver);

        events = sim.RunCollect(Minutes(4) + Seconds(2));
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.GreatBeam, sim.Victory);
        Assert.Equal(sim.Players[1].Team, sim.WinningTeam);
        Assert.Contains(events, e => e.Type == SimEventType.GreatBeamCompleted && e.B == 1);
        Assert.Contains(events, e => e.Type == SimEventType.MatchOver && e.B == sim.Players[1].Team);
    }

    [Fact]
    public void Destroying_the_great_beam_cancels_its_countdown()
    {
        var sim = SettledStart();
        var beam = RaiseBeam(sim, 0);
        sim.Run(Minutes(3));
        Assert.True(sim.Players[0].GreatBeamTicksDone > Minutes(2));

        var events = sim.RunCollect(2, Command.Delete(0, [beam.Id]));
        Assert.False(sim.Players[0].GreatBeamActive);
        Assert.Equal(0, sim.Players[0].GreatBeamTicksDone);
        Assert.Single(events, e => e.Type == SimEventType.GreatBeamCancelled && e.B == 0 && e.Theatre == Solar(sim));
        sim.Run(Minutes(5));
        Assert.False(sim.IsOver);
    }

    /// <summary>
    /// The rule proposed to Hugo: the countdown runs only while its player holds the Earth, the orbit and the system.
    /// Losing the orbit stops it where it was, without losing it; the Return shuttle brings the orbit back and it resumes.
    /// </summary>
    [Fact]
    public void Losing_a_map_suspends_the_countdown_and_retaking_it_resumes_it()
    {
        var sim = SettledStart();
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        RaiseBeam(sim, 0);
        sim.Run(Minutes(1));
        Assert.False(sim.GreatBeamSuspended(0));

        sim.Run(2, Command.Delete(0, [Building(sim, 0, GameContent.OrbitalDockKey).Id]));
        Assert.False(sim.Players[0].InTheatre(orbit));
        int done = sim.Players[0].GreatBeamTicksDone;
        Assert.True(sim.GreatBeamSuspended(0));
        sim.Run(Minutes(6));
        Assert.Equal(done, sim.Players[0].GreatBeamTicksDone);
        Assert.True(sim.Players[0].GreatBeamActive);
        Assert.False(sim.IsOver);

        var shuttle = sim.Content.Units[GameContent.ReturnShuttleKey];
        sim.Give(0, shuttle.Cost);
        sim.Run(1, Command.Train(0, Building(sim, 0, GameContent.StellarForgeKey).Id, shuttle.Index));
        sim.Run(shuttle.TrainTicks + Seconds(1));
        Assert.True(sim.Players[0].InTheatre(orbit));
        Assert.False(sim.GreatBeamSuspended(0));
        Assert.True(sim.Players[0].GreatBeamTicksDone > done);
        sim.Run(sim.GreatBeamTicksRemaining(0) + 2);
        Assert.Equal(VictoryKind.GreatBeam, sim.Victory);
    }

    /// <summary>The Earth counts as the orbit does: an opponent stops the countdown from there without entering the system.</summary>
    [Fact]
    public void Losing_the_earth_suspends_the_countdown_too()
    {
        var sim = SettledStart();
        RaiseBeam(sim, 0);
        sim.Run(Minutes(1));
        sim.Run(2, Command.Delete(0, [Building(sim, 0, sim.Theatres[Simulation.Ground].Def.AnchorBuilding).Id]));
        Assert.False(sim.Players[0].InTheatre(Simulation.Ground));
        Assert.False(sim.Players[0].Defeated);
        int done = sim.Players[0].GreatBeamTicksDone;
        Assert.True(sim.GreatBeamSuspended(0));
        sim.Run(Minutes(5));
        Assert.Equal(done, sim.Players[0].GreatBeamTicksDone);
        Assert.False(sim.IsOver);
    }

    [Fact]
    public void A_strike_on_the_great_beam_pauses_its_countdown()
    {
        var sim = SettledStart();
        var beam = RaiseBeam(sim, 0);
        sim.Run(Seconds(10));
        int done = sim.Players[0].GreatBeamTicksDone;
        beam.StrikeUntilTick = sim.Tick + Seconds(30);
        sim.Run(Seconds(20));
        Assert.Equal(done, sim.Players[0].GreatBeamTicksDone);
        Assert.True(sim.GreatBeamSuspended(0));
        sim.Run(Seconds(20));
        Assert.True(sim.Players[0].GreatBeamTicksDone > done);
    }

    [Fact]
    public void The_arche_path_is_cheaper_than_the_conquest_path()
    {
        var sim = SystemStart();
        var def = sim.Content.Buildings[GameContent.GreatBeamKey];
        var me = sim.Players[0];
        me.Cohesion = Fix.FromInt(60);
        Assert.Equal(GreatBeamPath.Arche, sim.GreatBeamPathFor(0));
        Assert.Equal(def.Cost, sim.BuildingCost(0, def));

        me.Cohesion = Fix.FromInt(sim.Content.GreatBeamArcheCohesion);
        Assert.Equal(GreatBeamPath.Arche, sim.GreatBeamPathFor(0));
        me.Cohesion = Fix.FromInt(sim.Content.GreatBeamArcheCohesion) - Fix.FromRaw(1);
        Assert.Equal(GreatBeamPath.Conquest, sim.GreatBeamPathFor(0));
        me.Cohesion = Fix.FromInt(49);
        Assert.Equal(GreatBeamPath.Conquest, sim.GreatBeamPathFor(0));
        Assert.Equal(new Cost(0, 0, 0, Compute: 900, AdvancedMaterials: 2250, Flux: 3000), sim.BuildingCost(0, def));

        // The Light curtain closes the Arche path, whatever the Cohesion.
        me.Cohesion = Fix.FromInt(90);
        sim.GrantTech(0, GameContent.LightCurtainKey);
        Assert.Equal(GreatBeamPath.Conquest, sim.GreatBeamPathFor(0));
    }

    [Fact]
    public void Nothing_of_the_great_beam_runs_before_age_3()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        Assert.Equal("Pas de système solaire dans cette partie", sim.GreatBeamBlocker(0));
        Assert.False(sim.MeetsRequirements(0, sim.Content.Buildings[GameContent.GreatBeamKey]));
    }

    [Fact]
    public void A_match_won_by_the_great_beam_replays_to_the_same_hash()
    {
        (ulong, int, VictoryKind) Play()
        {
            var sim = SystemStart(11);
            RaiseSegments(sim, 0, 20);
            var site = sim.CaptureSpot(0, GameContent.GreatBeamKey);
            sim.Give(0, sim.BuildingCost(0, sim.Content.Buildings[GameContent.GreatBeamKey]));
            sim.Step([Command.Build(0, Swarms(sim, 0), BeamDef(sim), site.TileX, site.TileY)]);
            for (int t = 0; t < Minutes(16) && !sim.IsOver; t++) sim.Step([]);
            return (sim.ComputeHash(), sim.Tick, sim.Victory);
        }
        var first = Play();
        Assert.Equal(VictoryKind.GreatBeam, first.Item3);
        Assert.Equal(first, Play());
    }
    /// <summary>
    /// Lot 3 of plan-technique-age4.md: in a match set to age 4, the Grand Faisceau opens the real galaxy instead of winning:
    /// the Citadel in the player's start zone, two Replicators beside it, the arrival stock of the map.
    /// </summary>
    [Fact]
    public void At_max_age_4_the_great_beam_opens_the_real_galaxy()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 4, Scenario = ScenarioCatalog.SolarSystem.Key });
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        var def = sim.Theatres[galaxy].Def;
        sim.Run(sim.Content.GreatBeamGraceTicks);
        RaiseBeam(sim, 1);
        var p = sim.Players[1];
        var flux = p.Flux;
        sim.Run(Minutes(5) + Seconds(3));
        Assert.False(sim.IsOver);
        Assert.True(p.GreatBeamDone);
        Assert.Equal(4, p.Age);
        Assert.True(p.InTheatre(galaxy));
        Assert.False(sim.Players[0].InTheatre(galaxy));
        var zone = sim.Theatres[galaxy].StartZones[1];
        var citadel = Building(sim, 1, GameContent.CitadelKey);
        Assert.Equal((galaxy, zone.AnchorX, zone.AnchorY), (citadel.Theatre, citadel.TileX, citadel.TileY));
        Assert.Equal(def.ArrivalUnitCount, sim.Entities.Count(e => e.Alive && e.Owner == 1 && e.Theatre == galaxy && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.ReplicatorKey));
        Assert.Equal(def.ArrivalStock.ExoticMatter, p.ExoticMatter.ToIntFloor());
        Assert.True(p.Flux >= flux + Fix.FromInt(def.ArrivalStock.Flux), "the arrival's Flux on top of the system's");
    }

    /// <summary>
    /// Lot 1 of plan-technique-age4.md: in a match with the galaxy, the complete Grand Faisceau opens it instead of winning,
    /// gives age 4 and never counts down again. A stand-in map plays the galaxy until lot 3; its anchor already stands, since
    /// opening it for real needs the start zones of its generator (lot 4).
    /// </summary>
    [Fact]
    public void With_a_galaxy_the_great_beam_opens_it_once_instead_of_winning()
    {
        var sim = SettledStart();
        var galaxy = sim.AddTheatre(new TheatreDef { Key = GameContent.GalaxyTheatre, Age = 4, AnchorBuilding = GameContent.StellarForgeKey }, new Map(32, 32));
        var p = sim.Players[1];
        sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.StellarForgeKey), 1, 10, 10, complete: true, galaxy.Index);
        p.EnteredTheatres |= 1 << galaxy.Index;
        RaiseBeam(sim, 1);
        var events = sim.RunCollect(Minutes(5) + Seconds(3));
        Assert.False(sim.IsOver);
        Assert.Single(events, e => e.Type == SimEventType.GreatBeamCompleted && e.B == 1);
        Assert.True(p.GreatBeamDone);
        Assert.False(p.GreatBeamActive);
        Assert.Equal(4, p.Age);

        events = sim.RunCollect(Minutes(6));
        Assert.DoesNotContain(events, e => e.Type is SimEventType.GreatBeamCountdownStarted or SimEventType.GreatBeamCompleted);
        Assert.False(sim.IsOver);
        Assert.Equal(GameContent.GreatBeamKey, sim.BuildingDef(sim.FindGreatBeam(1)!).Key);
    }
}
