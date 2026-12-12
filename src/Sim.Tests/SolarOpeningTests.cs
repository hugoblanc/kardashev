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
/// Lot 4 of plan-technique-age3.md (section 3.2): the First Petal opens the solar system in a match of age 3, each
/// map is held by its anchor (the Forge in the system), a civilisation is beaten only on every map it holds, the ways
/// back between the orbit and the system, and a player left with a lone Forge is never stuck there.
/// </summary>
public class SolarOpeningTests
{
    private static Simulation Orbit(int maxAge, ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = maxAge, Scenario = ScenarioCatalog.Orbit.Key });

    private static Simulation SystemStart(ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key });

    private static int SolarIndex(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre);
    private static int OrbitIndex(Simulation sim) => sim.TheatreIndex(GameContent.OrbitTheatre);

    private static Entity? Anchor(Simulation sim, int player, string key) =>
        sim.Entities.SingleOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == key);

    private static Entity Forge(Simulation sim, int player) => Anchor(sim, player, GameContent.StellarForgeKey)!;
    private static Entity Dock(Simulation sim, int player) => Anchor(sim, player, GameContent.OrbitalDockKey)!;

    private static List<Entity> Owned(Simulation sim, int player, int theatre) =>
        sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == theatre).ToList();

    private static Entity RaisePetal(Simulation sim, int player)
    {
        var site = sim.PetalSite(player)!.Value;
        return sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.PetalKey), player, site.TileX, site.TileY, complete: true, OrbitIndex(sim));
    }

    /// <summary>The countdown starts the tick after the Petal stands, then runs its full length.</summary>
    private static int PetalTicks(Simulation sim) => sim.Content.PetalCountdownTicks + Seconds(2);

    private static void ZeroStocks(PlayerState p)
    {
        p.Food = p.Materials = p.Credits = Fix.Zero;
        p.Compute = p.AdvancedMaterials = p.OrbitalMass = p.Helium3 = p.Flux = Fix.Zero;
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

    // Opening -----------------------------------------------------------------------------------------

    [Fact]
    public void The_petal_wins_an_age_2_match_and_opens_the_system_once_in_an_age_3_match()
    {
        var age2 = Orbit(maxAge: 2);
        RaisePetal(age2, 0);
        age2.RunCollect(PetalTicks(age2));
        Assert.True(age2.IsOver);
        Assert.Equal(VictoryKind.Petal, age2.Victory);

        var sim = Orbit(maxAge: 3);
        int solar = SolarIndex(sim);
        Assert.DoesNotContain(sim.Entities, e => e.Theatre == solar && e.Owner >= 0);
        var petal = RaisePetal(sim, 0);
        var stock = sim.Players[0].Flux;
        var events = sim.RunCollect(PetalTicks(sim));

        Assert.False(sim.IsOver);
        var me = sim.Players[0];
        Assert.True(me.PetalDone);
        Assert.False(me.PetalActive);
        Assert.Equal(3, me.Age);
        Assert.True(me.InTheatre(solar));
        Assert.False(sim.Players[1].InTheatre(solar));
        var forge = Forge(sim, 0);
        var zone = sim.Theatres[solar].StartZones[0];
        Assert.Equal((solar, zone.AnchorX, zone.AnchorY), (forge.Theatre, forge.TileX, forge.TileY));
        Assert.Equal(2, sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Count(s => s.Theatre == solar));
        // The stock of the design (300 Flux), and the Forge's first second or two of Flux.
        var arrival = sim.Content.Theatres[GameContent.SolarTheatre].ArrivalStock;
        Assert.InRange(me.Flux.ToIntFloor(), stock.ToIntFloor() + arrival.Flux, stock.ToIntFloor() + arrival.Flux + 2);
        Assert.Single(events, e => e.Type == SimEventType.PetalCompleted && e.B == 0);
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.C == solar && e.A == forge.Id);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.MatchOver);
        Assert.Equal("Premier Pétale déjà achevé", sim.PetalBlocker(0));

        // Done is done: the Petal stands with no other effect, its countdown never starts again, and destroying it
        // later closes nothing.
        events = sim.RunCollect(PetalTicks(sim));
        Assert.True(petal.Alive);
        Assert.DoesNotContain(events, e => e.Type is SimEventType.PetalCountdownStarted or SimEventType.PetalCompleted or SimEventType.TheatreOpened);
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);
        events = sim.RunCollect(Seconds(5), Command.Delete(0, [petal.Id]));
        Assert.DoesNotContain(events, e => e.Type is SimEventType.PetalCancelled or SimEventType.TheatreLost);
        Assert.True(me.InTheatre(solar) && me.PetalDone);
        Assert.Equal("Premier Pétale déjà achevé", sim.PetalBlocker(0));
    }

    [Fact]
    public void Two_petals_finishing_on_the_same_tick_both_open_the_system()
    {
        var sim = Orbit(maxAge: 3);
        RaisePetal(sim, 0);
        RaisePetal(sim, 1);
        sim.RunCollect(PetalTicks(sim));
        Assert.All(sim.Players, p => Assert.True(p.PetalDone && p.InTheatre(SolarIndex(sim))));
    }

    [Fact]
    public void The_system_start_opens_the_three_maps_to_every_player()
    {
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(new MatchSetup { MaxAge = 2, Scenario = ScenarioCatalog.SolarSystem.Key }));
        var sim = SystemStart();
        int solar = SolarIndex(sim), orbit = OrbitIndex(sim);
        foreach (var p in sim.Players)
        {
            Assert.True(p.PlanetaryDone && p.PetalDone);
            Assert.Equal(3, p.Age);
            Assert.True(p.InTheatre(Simulation.Ground) && p.InTheatre(orbit) && p.InTheatre(solar));
            Assert.Equal(sim.Theatres[solar].StartZones[p.Index].AnchorX, Forge(sim, p.Index).TileX);
            Assert.Equal(2, sim.UnitsOf(p.Index, GameContent.ConstructionSwarmKey).Count);
            var petal = sim.FindPetal(p.Index)!;
            Assert.True(petal.IsComplete);
            Assert.Equal((sim.PetalSite(p.Index)!.Value.TileX, orbit), (petal.TileX, petal.Theatre));
        }
        var events = sim.RunCollect(Minutes(1));
        Assert.Equal(4, events.Count(e => e.Type == SimEventType.TheatreOpened));
        Assert.DoesNotContain(events, e => e.Type == SimEventType.PetalCountdownStarted);
        Assert.False(sim.IsOver);
    }

    // Holding and losing maps ---------------------------------------------------------------------------

    [Fact]
    public void A_player_who_loses_its_forge_keeps_the_earth_and_the_orbit()
    {
        var sim = SystemStart();
        int solar = SolarIndex(sim), orbit = OrbitIndex(sim);
        int earth = Owned(sim, 0, Simulation.Ground).Count, space = Owned(sim, 0, orbit).Count;

        var events = sim.RunCollect(2, Command.Delete(0, [Forge(sim, 0).Id]));
        var me = sim.Players[0];
        Assert.False(me.Defeated);
        Assert.False(me.InTheatre(solar));
        Assert.True(me.InTheatre(Simulation.Ground) && me.InTheatre(orbit));
        Assert.Empty(Owned(sim, 0, solar)); // its Essaims went with the Forge
        Assert.Equal(earth, Owned(sim, 0, Simulation.Ground).Count);
        Assert.Equal(space, Owned(sim, 0, orbit).Count);
        Assert.Single(events, e => e.Type == SimEventType.TheatreLost && e.B == 0 && e.C == solar);
        Assert.False(sim.IsOver);
    }

    [Fact]
    public void A_player_who_loses_its_three_anchors_is_eliminated()
    {
        var sim = SystemStart();
        sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id, Dock(sim, 0).Id, Forge(sim, 0).Id]));
        Assert.True(sim.Players[0].Defeated);
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Conquest, sim.Victory);
        Assert.Equal(1, sim.WinningTeam);

        // One map after the other: still in the match while the system stands.
        var slow = SystemStart();
        slow.RunCollect(2, Command.Delete(0, [slow.Hq(0).Id, Dock(slow, 0).Id]));
        Assert.False(slow.IsOver);
        Assert.Equal(1 << SolarIndex(slow), slow.Players[0].EnteredTheatres);
        slow.RunCollect(2, Command.Delete(0, [Forge(slow, 0).Id]));
        Assert.True(slow.Players[0].Defeated);
        Assert.Equal(1, slow.WinningTeam);
        Assert.DoesNotContain(slow.Entities, e => e.Owner == 0);
    }

    [Fact]
    public void A_player_who_never_entered_the_system_is_eliminated_by_the_loss_of_its_two_other_maps()
    {
        var sim = Orbit(maxAge: 3);
        RaisePetal(sim, 1);
        sim.RunCollect(PetalTicks(sim));
        Assert.True(sim.Players[1].InTheatre(SolarIndex(sim)));
        Assert.False(sim.Players[0].InTheatre(SolarIndex(sim)));

        sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id]));
        Assert.False(sim.IsOver);
        sim.RunCollect(2, Command.Delete(0, [Dock(sim, 0).Id]));
        Assert.True(sim.Players[0].Defeated);
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Conquest, sim.Victory);
        Assert.Equal(1, sim.WinningTeam);
    }

    // Returns between the orbit and the system ------------------------------------------------------------

    [Fact]
    public void A_swarm_seed_brings_back_a_shielded_forge_with_two_swarms_and_its_stock()
    {
        var sim = SystemStart();
        sim.RemoveIndustry(0); // the stock below is counted to the unit
        int solar = SolarIndex(sim);
        var seed = sim.Content.Units[GameContent.SwarmSeedKey];
        var dock = Dock(sim, 0);
        sim.Give(0, Each(5000));
        Assert.Equal("Vous tenez déjà le système solaire", sim.DeliveryBlocker(0, seed));
        sim.RunCollect(1, Command.Train(0, dock.Id, seed.Index));
        Assert.Empty(dock.ProductionQueue);

        sim.RunCollect(2, Command.Delete(0, [Forge(sim, 0).Id]));
        Assert.False(sim.Players[0].InTheatre(solar));
        Assert.Null(sim.DeliveryBlocker(0, seed));
        var me = sim.Players[0];
        var (flux, advanced) = (me.Flux, me.AdvancedMaterials);
        var events = sim.RunCollect(seed.TrainTicks + Seconds(1), Command.Train(0, dock.Id, seed.Index));

        Assert.True(me.InTheatre(solar));
        var forge = Forge(sim, 0);
        Assert.True(forge.IsComplete);
        Assert.True(sim.IsShielded(forge));
        Assert.True(sim.Theatres[solar].StartZones[0].Area.Overlaps(forge.TileX, forge.TileY, sim.BuildingDef(forge).Size));
        var swarms = sim.UnitsOf(0, GameContent.ConstructionSwarmKey);
        Assert.Equal(2, swarms.Count);
        Assert.All(swarms, s => Assert.Equal(solar, s.Theatre));
        var back = sim.Content.Theatres[GameContent.SolarTheatre].ReturnStock;
        Assert.Equal((150, 200), (back.Flux, back.AdvancedMaterials));
        Assert.Equal(advanced - Fix.FromInt(seed.Cost.AdvancedMaterials) + Fix.FromInt(back.AdvancedMaterials), me.AdvancedMaterials);
        Assert.InRange(me.Flux.ToIntFloor(), flux.ToIntFloor() + back.Flux, flux.ToIntFloor() + back.Flux + 1);
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.A == forge.Id);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.UnitTrained && e.B == 0);
    }

    [Fact]
    public void A_return_shuttle_brings_back_a_shielded_dock_paid_in_flux_alone()
    {
        var sim = SystemStart();
        int orbit = OrbitIndex(sim), solar = SolarIndex(sim);
        var shuttle = sim.Content.Units[GameContent.ReturnShuttleKey];
        Assert.Equal(new Cost(0, 0, 0, Flux: 150), shuttle.Cost);
        Assert.Equal("Vous tenez déjà l'orbite", sim.DeliveryBlocker(0, shuttle));

        sim.RunCollect(2, Command.Delete(0, [Dock(sim, 0).Id]));
        Assert.False(sim.Players[0].InTheatre(orbit));
        var forge = Forge(sim, 0);
        var events = sim.RunCollect(shuttle.TrainTicks + Seconds(1), Command.Train(0, forge.Id, shuttle.Index));

        Assert.True(sim.Players[0].InTheatre(orbit));
        var dock = Dock(sim, 0);
        Assert.True(dock.IsComplete && sim.IsShielded(dock));
        Assert.True(sim.Theatres[orbit].StartZones[0].Area.Overlaps(dock.TileX, dock.TileY, sim.BuildingDef(dock).Size));
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.A == dock.Id);
        Assert.True(sim.Players[0].InTheatre(solar));
        // The Dock alone, unlike the Swarm seed's Forge: no Cargo lands with it.
        Assert.DoesNotContain(sim.Entities, e => e.Alive && e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Unit);
    }

    [Fact]
    public void The_returns_of_age_3_need_the_first_petal()
    {
        var sim = Orbit(maxAge: 3);
        var seed = sim.Content.Units[GameContent.SwarmSeedKey];
        var dock = Dock(sim, 0);
        sim.Give(0, Each(5000));
        Assert.Equal("Premier Pétale achevé requis", sim.DeliveryBlocker(0, seed));
        sim.RunCollect(1, Command.Train(0, dock.Id, seed.Index));
        Assert.Empty(dock.ProductionQueue);

        // A match of age 2 never has the system: the Seed says so rather than naming a gate that would not open it.
        Assert.Equal("Carte absente de cette partie", Orbit(maxAge: 2).DeliveryBlocker(0, seed));
    }

    // Never stuck in the system (B2) ---------------------------------------------------------------------

    /// <summary>The player keeps its Forge alone: Earth, orbit and Essaims gone, every stock at 0.</summary>
    private static (Simulation Sim, Entity Forge) LoneForge()
    {
        var sim = SystemStart();
        var swarms = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Select(s => s.Id);
        sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id, Dock(sim, 0).Id, .. swarms]));
        Assert.Equal(1 << SolarIndex(sim), sim.Players[0].EnteredTheatres);
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0);
        ZeroStocks(sim.Players[0]);
        return (sim, Forge(sim, 0));
    }

    [Fact]
    public void A_lone_forge_with_nothing_in_stock_pays_its_shuttle_within_six_minutes()
    {
        var (sim, forge) = LoneForge();
        var shuttle = sim.Content.Units[GameContent.ReturnShuttleKey];
        int start = sim.Tick;
        while (forge.ProductionQueue.Count == 0 && sim.Tick - start < Minutes(6))
            sim.Step(sim.Players[0].CanAfford(shuttle.Cost) ? [Command.Train(0, forge.Id, shuttle.Index)] : []);
        Assert.True(forge.ProductionQueue.Count == 1, "the Shuttle is paid within six minutes");
        Assert.InRange(sim.Tick - start, Minutes(5) - Seconds(2), Minutes(5) + Seconds(2));

        Until(sim, () => sim.Players[0].InTheatre(OrbitIndex(sim)), shuttle.TrainTicks + Seconds(2));
        Assert.True(sim.Players[0].InTheatre(OrbitIndex(sim)));
    }

    [Fact]
    public void A_lone_forge_with_210_advanced_materials_and_no_flux_raises_a_swarm_then_a_segment()
    {
        var (sim, forge) = LoneForge();
        int solar = SolarIndex(sim);
        sim.Players[0].AdvancedMaterials = Fix.FromInt(210);
        var swarm = sim.Content.Units[GameContent.ConstructionSwarmKey];
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        Assert.Equal(210, swarm.Cost.AdvancedMaterials + segment.Cost.AdvancedMaterials);
        Assert.Equal(0, swarm.Cost.Flux + segment.Cost.Flux);

        sim.RunCollect(1, Command.Train(0, forge.Id, swarm.Index));
        Until(sim, () => sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Count == 1, swarm.TrainTicks + Seconds(2));
        var built = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var slot = sim.CaptureSpot(0, GameContent.SwarmSegmentKey);
        sim.RunCollect(1, Command.Build(0, [built.Id], segment.Index, slot.TileX, slot.TileY));
        Assert.Equal(Fix.Zero, sim.Players[0].AdvancedMaterials);
        Until(sim, () => sim.Entities.Any(e => e.Alive && e.DefIndex == segment.Index && e.Kind == EntityKind.Building && e.IsComplete), segment.BuildTicks + Minutes(1));
        Assert.Contains(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.DefIndex == segment.Index && e.IsComplete);
    }

    [Fact]
    public void A_player_reduced_to_the_system_with_a_segment_pays_its_shuttle()
    {
        var (sim, forge) = LoneForge();
        var slot = sim.CaptureSpot(0, GameContent.SwarmSegmentKey);
        var segment = sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey), 0, slot.TileX, slot.TileY, complete: true, SolarIndex(sim));
        var shuttle = sim.Content.Units[GameContent.ReturnShuttleKey];
        int start = sim.Tick;
        while (forge.ProductionQueue.Count == 0 && sim.Tick - start < Minutes(4))
            sim.Step(sim.Players[0].CanAfford(shuttle.Cost) ? [Command.Train(0, forge.Id, shuttle.Index)] : []);
        // The Forge's 30 Flux a minute and the Segment's, whatever its place in the disk gives: 150 Flux, to a second or two.
        int seconds = (Fix.FromInt(shuttle.Cost.Flux) / (sim.FluxPerSecond(forge) + sim.FluxPerSecond(segment))).ToIntFloor();
        Assert.InRange(sim.Tick - start, Seconds(seconds - 2), Seconds(seconds + 2));
        Until(sim, () => sim.Players[0].InTheatre(OrbitIndex(sim)), shuttle.TrainTicks + Seconds(2));
        Assert.True(sim.Players[0].InTheatre(OrbitIndex(sim)));
    }

    // Kardashev index (section 3.4) ---------------------------------------------------------------------

    [Fact]
    public void The_kardashev_index_counts_the_standing_segments_alone_once_there_is_one()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int solar = sim.SandboxAddSolar(swarms: 0);
        sim.SandboxCompletePetal(0);
        sim.Run(1);
        int Hundredths() => (sim.KardashevIndex(0) * 100).ToIntRound();
        Assert.Equal(67, Hundredths()); // the 20 MW of a Centre de gouvernement, as before

        var segment = sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey);
        var first = sim.CaptureSpot(0, GameContent.SwarmSegmentKey);
        var site = sim.SpawnBuilding(segment, 0, first.TileX, first.TileY, complete: false, solar);
        Assert.Equal(67, Hundredths()); // a site captures nothing yet
        site.IsComplete = true;
        Assert.Equal(186, Hundredths());
        sim.RaiseSegments(0, 20);
        Assert.Equal(199, Hundredths());
        Assert.Equal(67, (sim.KardashevIndex(1) * 100).ToIntRound()); // the other player has none
        // Twenty-seven Segments, the type II of Sagan (10^26 W): more than one seat's slots, read from the scale.
        Assert.Equal(200, (KardashevScale.IndexOfSegments(27) * 100).ToIntRound());
        Assert.True(KardashevScale.IndexOfSegments(26) < Fix.FromInt(2));
    }
}
