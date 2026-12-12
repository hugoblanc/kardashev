using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 4 of plan-technique-age4.md: open the galaxy, hold it, lose it, come back (design-age4-galactique.md, sections 2 and
/// 3.4). The Grand Faisceau opens it once at age 4 and still wins at age 3; losing the Citadel keeps the other maps and
/// losing every anchor eliminates; the Galactic seed and the Vaisseau de retour bring an anchor back under its shield; the
/// Galactic supply lands two Replicators and Exotic matter; a lone Citadel pays its way back; the late arrival gets its
/// catch-up; the first arrival builds nothing in the other's start zone; the index of a team that holds stars; the
/// "galaxie" start.
/// </summary>
public class GalaxyPassageTests
{
    private static Simulation GalaxyStart(ulong seed = 7, IReadOnlyList<PlayerSetup>? players = null) =>
        Simulation.Create(new MatchSetup
        {
            Seed = seed, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, Players = players ?? [new("usa", 0), new("china", 1)],
        });

    private static Simulation SystemStart(int maxAge, ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = maxAge, Scenario = ScenarioCatalog.SolarSystem.Key });

    private static int Galaxy(Simulation sim) => sim.TheatreIndex(GameContent.GalaxyTheatre);
    private static int Solar(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre);

    private static Entity? Anchor(Simulation sim, int player, int theatre) =>
        sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Building
            && e.DefIndex == sim.Theatres[theatre].AnchorDef);

    private static int Count(Simulation sim, int player, string unit, int theatre) =>
        sim.Entities.Count(e => e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == unit);

    private static UnitDef Unit(Simulation sim, string key) => sim.Content.Units[key];

    /// <summary>Every stock of the player down to nothing.</summary>
    private static void Empty(PlayerState p) =>
        p.Pay(new Cost(p.Food.ToIntFloor(), p.Materials.ToIntFloor(), p.Credits.ToIntFloor(), p.Compute.ToIntFloor(), p.AdvancedMaterials.ToIntFloor(),
            p.OrbitalMass.ToIntFloor(), p.Helium3.ToIntFloor(), p.Flux.ToIntFloor(), p.ExoticMatter.ToIntFloor()));

    /// <summary>The player's Grand Faisceau, complete, in its side of the capture disk: its countdown starts within a second.</summary>
    private static void RaiseBeam(Simulation sim, int player)
    {
        var site = sim.CaptureSpot(player, GameContent.GreatBeamKey);
        sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), player, site.TileX, site.TileY, complete: true, Solar(sim));
    }

    // Open ---------------------------------------------------------------------------------------------

    [Fact]
    public void The_great_beam_wins_at_max_age_3_and_opens_the_galaxy_only_once_at_max_age_4()
    {
        var age3 = SystemStart(3);
        age3.Run(age3.Content.GreatBeamGraceTicks);
        Assert.False(age3.GreatBeamOpensGalaxy);
        RaiseBeam(age3, 0);
        age3.Run(Minutes(5) + Seconds(3));
        Assert.Equal((true, VictoryKind.GreatBeam), (age3.IsOver, age3.Victory));

        var sim = SystemStart(4);
        sim.Run(sim.Content.GreatBeamGraceTicks);
        Assert.True(sim.GreatBeamOpensGalaxy);
        RaiseBeam(sim, 0);
        var events = sim.RunCollect(Minutes(5) + Seconds(3));
        Assert.False(sim.IsOver);
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.Theatre == Galaxy(sim));
        Assert.Equal(4, sim.Players[0].Age);

        // Felled and raised anew, it opens nothing more: the rules refuse its site, and a complete one never counts down.
        var beam = sim.FindGreatBeam(0)!;
        beam.Hp = 0;
        sim.Run(Seconds(1));
        Assert.Equal("Le Grand Faisceau a déjà ouvert la galaxie", sim.GreatBeamBlocker(0));
        Assert.False(sim.MeetsRequirements(0, sim.Content.Buildings[GameContent.GreatBeamKey]));
        RaiseBeam(sim, 0);
        events = sim.RunCollect(Minutes(6));
        Assert.DoesNotContain(events, e => e.Type is SimEventType.GreatBeamCountdownStarted or SimEventType.TheatreOpened);
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0 && e.Theatre == Galaxy(sim) && e.DefIndex == sim.Theatres[Galaxy(sim)].AnchorDef);
    }

    [Fact]
    public void The_galaxie_start_opens_four_maps_to_everyone_at_tick_0()
    {
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(new MatchSetup { MaxAge = 3, Scenario = ScenarioCatalog.Galaxy.Key }));
        var sim = GalaxyStart();
        var events = sim.RunCollect(1);
        Assert.Equal(4, sim.Theatres.Count);
        foreach (var p in sim.Players)
        {
            Assert.Equal(0b1111, p.EnteredTheatres);
            Assert.True(p.GreatBeamDone);
            Assert.Equal(4, p.Age);
            Assert.Equal(GameContent.GreatBeamKey, sim.BuildingDef(sim.FindGreatBeam(p.Index)!).Key);
            Assert.True(sim.FindGreatBeam(p.Index)!.IsComplete);
            Assert.Equal(2, Count(sim, p.Index, GameContent.ReplicatorKey, Galaxy(sim)));
            Assert.Equal(sim.Theatres[Galaxy(sim)].Def.ArrivalStock.ExoticMatter, p.ExoticMatter.ToIntFloor());
        }
        Assert.DoesNotContain(events, e => e.Type == SimEventType.CatchUpGranted);
        Assert.False(sim.Players[0].GreatBeamActive);
    }

    // Hold and lose ------------------------------------------------------------------------------------

    [Fact]
    public void Losing_the_citadel_keeps_the_three_other_maps()
    {
        var sim = GalaxyStart();
        var p = sim.Players[1];
        sim.Run(Seconds(1), Command.Delete(1, [Anchor(sim, 1, Galaxy(sim))!.Id]));
        Assert.False(p.Defeated);
        Assert.Equal(0b0111, p.EnteredTheatres);
        Assert.Equal(0, Count(sim, 1, GameContent.ReplicatorKey, Galaxy(sim)));
        Assert.All(new[] { Simulation.Ground, 1, Solar(sim) }, t => Assert.NotNull(Anchor(sim, 1, t)));
        // The age reached stays: it is what lets the Galactic seed bring the galaxy back.
        Assert.Equal(4, p.Age);
        Assert.False(sim.IsOver);
    }

    [Fact]
    public void Losing_the_four_anchors_eliminates()
    {
        var sim = GalaxyStart();
        var anchors = Enumerable.Range(0, 4).Select(t => Anchor(sim, 1, t)!.Id).ToArray();
        // Three of four: still in the match.
        sim.Run(Seconds(1), Command.Delete(1, anchors[..3]));
        Assert.False(sim.Players[1].Defeated);
        Assert.Equal(1 << Galaxy(sim), sim.Players[1].EnteredTheatres);
        var events = sim.RunCollect(Seconds(1), Command.Delete(1, [anchors[3]]));
        Assert.True(sim.Players[1].Defeated);
        Assert.Contains(events, e => e.Type == SimEventType.PlayerDefeated && e.B == 1);
        Assert.Equal((true, VictoryKind.Conquest, 0), (sim.IsOver, sim.Victory, sim.WinningTeam));
    }

    [Fact]
    public void A_player_never_in_the_galaxy_is_eliminated_by_losing_its_three_maps()
    {
        var sim = SystemStart(4);
        Assert.False(sim.Players[1].InTheatre(Galaxy(sim)));
        var anchors = Enumerable.Range(0, 3).Select(t => Anchor(sim, 1, t)!.Id).ToArray();
        sim.Run(Seconds(1), Command.Delete(1, anchors));
        Assert.True(sim.Players[1].Defeated);
        Assert.Equal((true, VictoryKind.Conquest), (sim.IsOver, sim.Victory));
    }

    // Come back ----------------------------------------------------------------------------------------

    [Fact]
    public void The_galactic_seed_brings_back_a_shielded_citadel_with_two_replicators_and_a_stock()
    {
        var sim = GalaxyStart();
        var p = sim.Players[0];
        var seed = Unit(sim, GameContent.GalacticSeedKey);
        var galaxy = sim.Theatres[Galaxy(sim)];
        Assert.Equal("Vous tenez déjà la galaxie", sim.DeliveryBlocker(0, seed));
        var forge = Anchor(sim, 0, Solar(sim))!;
        sim.Run(Seconds(1), Command.Delete(0, [Anchor(sim, 0, galaxy.Index)!.Id]));
        Assert.False(p.InTheatre(galaxy.Index));
        Assert.Null(sim.DeliveryBlocker(0, seed));

        sim.Give(0, seed.Cost);
        sim.Run(Seconds(1), Command.Train(0, forge.Id, seed.Index));
        Assert.Equal("Déjà en production", sim.DeliveryBlocker(0, seed));
        var exotic = p.ExoticMatter;
        var events = sim.RunCollect(seed.TrainTicks);

        Assert.True(p.InTheatre(galaxy.Index));
        var citadel = Anchor(sim, 0, galaxy.Index)!;
        var zone = galaxy.StartZones[0];
        Assert.Equal((zone.AnchorX, zone.AnchorY), (citadel.TileX, citadel.TileY));
        Assert.True(sim.IsShielded(citadel));
        Assert.Equal(galaxy.Def.ArrivalUnitCount, Count(sim, 0, GameContent.ReplicatorKey, galaxy.Index));
        Assert.Equal(exotic + Fix.FromInt(galaxy.Def.ReturnStock.ExoticMatter), p.ExoticMatter);
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.Theatre == galaxy.Index);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.CatchUpGranted);
    }

    [Fact]
    public void The_return_ship_brings_back_a_shielded_forge_with_one_swarm_and_150_advanced_materials()
    {
        var sim = GalaxyStart();
        sim.RemoveIndustry(0);
        var p = sim.Players[0];
        var ship = Unit(sim, GameContent.GalacticReturnKey);
        int solar = Solar(sim);
        Assert.Equal("Vous tenez déjà le système solaire", sim.DeliveryBlocker(0, ship));
        Assert.Equal(new Cost(0, 0, 0, Flux: 200), ship.Cost);
        sim.Run(Seconds(1), Command.Delete(0, [Anchor(sim, 0, solar)!.Id]));
        Assert.False(p.InTheatre(solar));

        sim.Give(0, ship.Cost);
        var advanced = p.AdvancedMaterials;
        var events = sim.RunCollect(ship.TrainTicks + Seconds(1), Command.Train(0, Anchor(sim, 0, Galaxy(sim))!.Id, ship.Index));

        Assert.True(p.InTheatre(solar));
        var forge = Anchor(sim, 0, solar)!;
        var zone = sim.Theatres[solar].StartZones[0];
        Assert.Equal((zone.AnchorX, zone.AnchorY), (forge.TileX, forge.TileY));
        Assert.True(sim.IsShielded(forge));
        Assert.Equal(1, Count(sim, 0, GameContent.ConstructionSwarmKey, solar));
        // Decision 85 (lot 6a): its stock, a second Essaim at once and most of a Segment.
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: 150), ship.SupplyStock);
        Assert.Equal(advanced + Fix.FromInt(150), p.AdvancedMaterials);
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.Theatre == solar);
        // Less than its price, at one for one: losing the Forge on purpose and coming back never pays.
        Assert.True(ship.SupplyStock.AdvancedMaterials < ship.Cost.Flux);
    }

    [Fact]
    public void A_return_ship_that_finds_the_system_held_again_is_paid_back_without_its_stock()
    {
        var sim = GalaxyStart();
        sim.RemoveIndustry(0);
        var p = sim.Players[0];
        var ship = Unit(sim, GameContent.GalacticReturnKey);
        var seed = Unit(sim, GameContent.SwarmSeedKey);
        int solar = Solar(sim), orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        sim.Run(Seconds(1), Command.Delete(0, [Anchor(sim, 0, solar)!.Id]));
        sim.Give(0, seed.Cost);
        sim.Give(0, ship.Cost);
        // The Graine d'essaim from the Dock lands first (2 minutes); the Vaisseau, queued later, finds the system held.
        sim.Run(Seconds(70), Command.Train(0, Anchor(sim, 0, orbit)!.Id, seed.Index));
        var beforeShip = p.Flux;
        sim.Run(1, Command.Train(0, Anchor(sim, 0, Galaxy(sim))!.Id, ship.Index));
        Assert.True(p.Flux <= beforeShip - Fix.FromInt(ship.Cost.Flux) + Fix.One, "its price is paid");
        var flux = p.Flux;
        var events = sim.RunCollect(Seconds(60));
        Assert.True(p.InTheatre(solar));
        var advanced = p.AdvancedMaterials;
        events.AddRange(sim.RunCollect(Seconds(15)));
        Assert.Contains(events, e => e.Type == SimEventType.DeliveryFailed && e.B == 0 && e.C == ship.Index);
        Assert.Equal(advanced, p.AdvancedMaterials);
        Assert.True(p.Flux >= flux + Fix.FromInt(ship.Cost.Flux), "paid back");
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0 && e.Theatre == solar && e.DefIndex == sim.Theatres[solar].AnchorDef);
    }

    [Fact]
    public void The_ways_to_the_galaxy_are_hidden_in_a_match_without_it_and_wait_for_the_great_beam()
    {
        var age3 = SystemStart(3);
        foreach (var key in new[] { GameContent.GalacticSeedKey, GameContent.GalacticSupplyKey })
        {
            Assert.False(age3.HasDeliveryMap(Unit(age3, key)));
            Assert.Equal("Carte absente de cette partie", age3.DeliveryBlocker(0, Unit(age3, key)));
        }
        // The Vaisseau de retour lands in the system, which an age 3 match has; no Citadel trains it there.
        Assert.Equal("Grand Faisceau achevé requis", age3.DeliveryBlocker(0, Unit(age3, GameContent.GalacticReturnKey)));
        var sim = SystemStart(4);
        sim.RemoveIndustry(0);
        Assert.Equal("Grand Faisceau achevé requis", sim.DeliveryBlocker(0, Unit(sim, GameContent.GalacticSeedKey)));
        Assert.Equal("Grand Faisceau achevé requis", sim.DeliveryBlocker(0, Unit(sim, GameContent.GalacticSupplyKey)));
        // A Forge trains neither before age 4: the order is ignored and nothing is paid.
        var forge = Anchor(sim, 0, Solar(sim))!;
        var supply = Unit(sim, GameContent.GalacticSupplyKey);
        sim.Give(0, supply.Cost);
        var advanced = sim.Players[0].AdvancedMaterials;
        sim.Run(Seconds(1), Command.Train(0, forge.Id, supply.Index));
        Assert.Empty(forge.ProductionQueue);
        Assert.Equal(advanced, sim.Players[0].AdvancedMaterials);
    }

    // The bridge from the system ---------------------------------------------------------------------------

    [Fact]
    public void The_galactic_supply_lands_two_replicators_and_exotic_matter_at_the_citadel()
    {
        var sim = GalaxyStart();
        var p = sim.Players[0];
        var supply = Unit(sim, GameContent.GalacticSupplyKey);
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: 300, Helium3: 150), supply.Cost);
        Assert.Null(sim.DeliveryBlocker(0, supply));
        sim.Give(0, supply.Cost);
        var exotic = p.ExoticMatter;
        var helium = p.Helium3;
        int replicators = Count(sim, 0, GameContent.ReplicatorKey, Galaxy(sim));
        var events = sim.RunCollect(supply.TrainTicks + Seconds(1), Command.Train(0, Anchor(sim, 0, Solar(sim))!.Id, supply.Index));

        Assert.Equal(helium - Fix.FromInt(150), p.Helium3);
        Assert.Equal(exotic + Fix.FromInt(80), p.ExoticMatter);
        Assert.Equal(replicators + 2, Count(sim, 0, GameContent.ReplicatorKey, Galaxy(sim)));
        var landed = Assert.Single(events, e => e.Type == SimEventType.SupplyLanded);
        Assert.Equal(Galaxy(sim), landed.Theatre);
        Assert.Equal(2 * Unit(sim, GameContent.ReplicatorKey).Pop, sim.SupplyPop(supply));
    }

    [Fact]
    public void The_galactic_supply_is_refused_without_a_citadel_and_paid_back_if_the_galaxy_falls_on_the_way()
    {
        var sim = GalaxyStart();
        var p = sim.Players[0];
        var supply = Unit(sim, GameContent.GalacticSupplyKey);
        var forge = Anchor(sim, 0, Solar(sim))!;
        sim.Give(0, supply.Cost);
        sim.Run(Seconds(1), Command.Train(0, forge.Id, supply.Index));
        Assert.Single(forge.ProductionQueue);
        var helium = p.Helium3;
        var exotic = p.ExoticMatter;
        sim.Run(Seconds(1), Command.Delete(0, [Anchor(sim, 0, Galaxy(sim))!.Id]));

        var events = sim.RunCollect(supply.TrainTicks);
        Assert.Contains(events, e => e.Type == SimEventType.DeliveryFailed && e.B == 0 && e.C == supply.Index);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.SupplyLanded);
        Assert.Equal(helium + Fix.FromInt(150), p.Helium3);
        Assert.Equal(exotic, p.ExoticMatter);
        Assert.Equal("Aucune Citadelle à ravitailler", sim.DeliveryBlocker(0, supply));
        sim.Run(Seconds(1), Command.Train(0, forge.Id, supply.Index));
        Assert.Empty(forge.ProductionQueue);
    }

    // A lone Citadel ------------------------------------------------------------------------------------

    /// <summary>
    /// Design, section 2.3 (decision 51): a player left with its Citadel alone and nothing in stock is slow, never stuck. Its
    /// 30 Flux a minute pay a Vaisseau de retour (200 Flux) within 7 minutes, and a Replicator then a Stellar collector.
    /// </summary>
    [Fact]
    public void A_lone_citadel_with_no_stock_pays_a_return_ship_within_seven_minutes_then_a_replicator_and_a_collector()
    {
        var sim = GalaxyStart();
        var p = sim.Players[0];
        int galaxy = Galaxy(sim);
        var anchors = Enumerable.Range(0, 3).Select(t => Anchor(sim, 0, t)!.Id).ToArray();
        sim.Run(Seconds(1), Command.Delete(0, anchors));
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit)) e.Hp = 0;
        sim.Run(1);
        Empty(p);
        Assert.Equal(1 << galaxy, p.EnteredTheatres);
        var citadel = Anchor(sim, 0, galaxy)!;
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0);

        var ship = Unit(sim, GameContent.GalacticReturnKey);
        int paid = WaitToAfford(sim, p, ship.Cost, Minutes(8));
        Assert.True(paid <= Minutes(7), $"the Vaisseau de retour is paid after {paid / Simulation.TicksPerSecond} s");
        Assert.Null(sim.DeliveryBlocker(0, ship));
        sim.Run(1, Command.Train(0, citadel.Id, ship.Index));
        Assert.Equal([ship.Index], citadel.ProductionQueue);
        Assert.True(p.Flux < Fix.FromInt(1), "its price is paid");
        // Taken back, paid back: the same Flux now goes the other way out.
        sim.Run(1, Command.CancelTrain(0, citadel.Id));
        Assert.Empty(citadel.ProductionQueue);
        Assert.True(p.CanAfford(ship.Cost));

        // The other way out: a Replicator, then a Collector in the home star's disk.
        var replicator = Unit(sim, GameContent.ReplicatorKey);
        sim.Run(1, Command.Train(0, citadel.Id, replicator.Index));
        Assert.Single(citadel.ProductionQueue);
        sim.Run(replicator.TrainTicks + Seconds(1));
        var builder = sim.UnitsOf(0, GameContent.ReplicatorKey).Single();
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var home = sim.Theatres[galaxy].Stars.First(s => s.Seat == 0);
        WaitToAfford(sim, p, collector.Cost, Minutes(10));
        var spot = NearestSpot(sim, galaxy, collector, home, citadel);
        sim.Run(Seconds(1), Command.Build(0, [builder.Id], collector.Index, spot.X, spot.Y));
        sim.Run(Seconds(60));
        Assert.Contains(sim.Entities, e => e.Alive && e.Owner == 0 && e.IsComplete && e.DefIndex == collector.Index);
        Assert.Equal(1, sim.StarsHeld(0));
    }

    /// <summary>Runs until the player can pay this price, at most <paramref name="limit"/> ticks; the ticks it took.</summary>
    private static int WaitToAfford(Simulation sim, PlayerState p, Cost price, int limit)
    {
        int ticks = 0;
        while (!p.CanAfford(price) && ticks < limit) { sim.Step([]); ticks++; }
        Assert.True(p.CanAfford(price), $"{price} not paid after {limit / Simulation.TicksPerSecond} s");
        return ticks;
    }

    private static (int X, int Y) NearestSpot(Simulation sim, int galaxy, BuildingDef def, World.StarDisk star, Entity from)
    {
        int cx = star.Centre.X.ToIntFloor(), cy = star.Centre.Y.ToIntFloor(), r = star.Outer + 2;
        (int, int)? best = null;
        long bestD = long.MaxValue;
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                long dx = x - from.TileX, dy = y - from.TileY, d = dx * dx + dy * dy;
                if (d < bestD && sim.CanBuildAt(0, galaxy, def.Index, x, y)) { bestD = d; best = (x, y); }
            }
        return best ?? throw new System.InvalidOperationException("No room in the home disk.");
    }

    // Arrivals ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    public void The_late_arrival_in_the_galaxy_gets_its_catch_up_and_two_arrivals_together_get_none(int lateMinutes, int expectedLate)
    {
        var sim = SystemStart(4);
        sim.Run(sim.Content.GreatBeamGraceTicks);
        RaiseBeam(sim, 0);
        sim.Run(Minutes(lateMinutes));
        RaiseBeam(sim, 1);
        var p = sim.Players[1];
        var events = sim.RunCollect(Minutes(5) + Seconds(3) - Minutes(lateMinutes));
        Assert.True(sim.Players[0].InTheatre(Galaxy(sim)));
        var exotic = p.ExoticMatter;
        events.AddRange(sim.RunCollect(Minutes(lateMinutes)));
        Assert.True(p.InTheatre(Galaxy(sim)));
        var def = sim.Theatres[Galaxy(sim)].Def;
        var granted = events.Where(e => e.Type == SimEventType.CatchUpGranted && e.B == 1).ToList();
        if (expectedLate == 0)
        {
            Assert.Empty(granted);
            Assert.Equal(def.ArrivalUnitCount, Count(sim, 1, GameContent.ReplicatorKey, Galaxy(sim)));
            Assert.DoesNotContain(events, e => e.Type == SimEventType.CatchUpGranted);
            return;
        }
        Assert.Equal(expectedLate, Assert.Single(granted).C);
        Assert.Equal(def.ArrivalUnitCount + expectedLate / def.CatchUpUnitEveryMinutes, Count(sim, 1, GameContent.ReplicatorKey, Galaxy(sim)));
        Assert.Equal(exotic + Fix.FromInt(def.ArrivalStock.ExoticMatter + expectedLate * def.CatchUpPerMinute.ExoticMatter), p.ExoticMatter);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.CatchUpGranted && e.B == 0);
    }

    /// <summary>
    /// Design, section 2.2, with the wormhole (decision 84): the first arrival, alone in the galaxy for ten minutes, may raise
    /// Collectors at the home stars of the exits nobody came out of, open to all; the second player comes out at an exit where
    /// the first built nothing, and from then on that start zone is closed to the first, ten minutes of orders included.
    /// </summary>
    [Fact]
    public void The_first_arrival_builds_on_free_exits_and_the_second_comes_out_at_a_clean_one_closed_to_the_first()
    {
        var sim = SystemStart(4);
        sim.Run(sim.Content.GreatBeamGraceTicks);
        RaiseBeam(sim, 0);
        sim.Run(Minutes(5) + Seconds(3));
        int galaxy = Galaxy(sim);
        var t = sim.Theatres[galaxy];
        Assert.True(sim.Players[0].InTheatre(galaxy));
        Assert.False(sim.Players[1].InTheatre(galaxy));
        Assert.Equal(-1, t.ExitOf(1));
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var citadel = sim.Content.Buildings[GameContent.CitadelKey];
        int mine = t.ExitOf(0), m = t.Exits.Count;
        int clean = Enumerable.Range(0, m).First(e => e != mine && Simulation.ExitAngle(e, mine, m) >= Simulation.ExitMinAngle(2)
            && Simulation.ExitAngle(e, mine, m) <= Simulation.ExitMaxAngle);
        foreach (int e in Enumerable.Range(0, m).Where(e => e != mine && e != clean))
        {
            var home = t.Exits[e].Disks![0];
            int cx = home.Centre.X.ToIntFloor(), cy = home.Centre.Y.ToIntFloor();
            var spot = Enumerable.Range(-home.Radius, 2 * home.Radius + 1).Select(d => (X: cx + d, Y: cy))
                .First(p => sim.CanBuildAt(0, galaxy, collector.Index, p.X, p.Y));
            sim.SpawnBuilding(collector.Index, 0, spot.X, spot.Y, complete: true, galaxy);
        }

        sim.Run(Minutes(10));
        RaiseBeam(sim, 1);
        sim.Run(Minutes(5) + Seconds(3));
        Assert.True(sim.Players[1].InTheatre(galaxy));
        Assert.Equal(clean, t.ExitOf(1));
        var zone = t.StartZones[1];
        Assert.Equal(t.Exits[clean], zone);
        var otherStars = t.Stars.Where(s => s.Seat == 1).ToList();
        Assert.Equal(3, otherStars.Count);
        sim.Give(0, new Cost(0, 0, 0, Flux: 100_000, ExoticMatter: 100_000));
        // Every tile of the other player's disks and around its anchor, for a Collector and a Citadel.
        var tiles = new List<(int X, int Y)>();
        foreach (var s in otherStars)
            for (int y = s.Centre.Y.ToIntFloor() - s.Outer - 2; y <= s.Centre.Y.ToIntFloor() + s.Outer + 2; y++)
                for (int x = s.Centre.X.ToIntFloor() - s.Outer - 2; x <= s.Centre.X.ToIntFloor() + s.Outer + 2; x++) tiles.Add((x, y));
        for (int y = zone.AnchorY - 6; y <= zone.AnchorY + 6; y++)
            for (int x = zone.AnchorX - 6; x <= zone.AnchorX + 6; x++) tiles.Add((x, y));
        foreach (var def in new[] { collector, citadel })
        {
            var inside = tiles.Where(p => zone.Overlaps(p.X, p.Y, def.Size)).ToList();
            Assert.True(inside.Count > 100, $"{def.Key}: {inside.Count} tiles of the other zone");
            Assert.DoesNotContain(inside, p => sim.CanBuildAt(0, galaxy, def.Index, p.X, p.Y));
        }

        // Ten minutes of orders to build there anyway, every 10 seconds, on the other player's stars and anchor in turn.
        var builders = sim.UnitsOf(0, GameContent.ReplicatorKey).Select(u => u.Id).ToArray();
        for (int k = 0; k < 60; k++)
        {
            var s = otherStars[k % otherStars.Count];
            var order = k % 4 == 3
                ? Command.Build(0, builders, citadel.Index, zone.AnchorX, zone.AnchorY)
                : Command.Build(0, builders, collector.Index, s.Centre.X.ToIntFloor() + s.Inner + k % 3, s.Centre.Y.ToIntFloor());
            sim.Run(Seconds(10), order);
        }
        Assert.DoesNotContain(sim.Entities, e => e.Alive && e.Owner == 0 && e.Theatre == galaxy && e.Kind == EntityKind.Building
            && zone.Overlaps(e.TileX, e.TileY, sim.BuildingDef(e).Size));
    }

    // Stars held and the index ------------------------------------------------------------------------------

    [Fact]
    public void The_index_of_stars_reads_2_93_for_one_of_five_and_3_00_at_the_threshold()
    {
        Assert.Equal(Fix.FromInt(3), Kardashev.Sim.Math.KardashevScale.IndexOfStars(5, 5));
        Assert.InRange(Kardashev.Sim.Math.KardashevScale.IndexOfStars(1, 5).Raw, Fix.Ratio(2928, 1000).Raw, Fix.Ratio(2932, 1000).Raw);
        Assert.True(Kardashev.Sim.Math.KardashevScale.IndexOfStars(6, 5) > Fix.FromInt(3));
    }

    [Theory]
    [InlineData(2, 2, 8)]   // duel (decision of Hugo, 11/12: 4 stars per player)
    [InlineData(3, 3, 12)]  // three players
    [InlineData(4, 2, 16)]  // 2v2
    [InlineData(4, 4, 16)]  // four alone
    public void The_type_iii_threshold_is_four_stars_per_player_of_the_start(int players, int teams, int threshold)
    {
        var setups = Enumerable.Range(0, players).Select(i => new PlayerSetup(i % 2 == 0 ? "usa" : "china", i % teams)).ToList();
        var sim = GalaxyStart(players: setups);
        Assert.True(sim.GalaxyStars >= threshold, $"{sim.GalaxyStars} stars");
        Assert.Equal(threshold, sim.TypeIIIThreshold);
        // A team beaten later does not move it.
        var anchors = Enumerable.Range(0, 4).Select(t => Anchor(sim, players - 1, t)!.Id).ToArray();
        sim.Run(Seconds(1), Command.Delete(players - 1, anchors));
        Assert.True(sim.Players[players - 1].Defeated);
        Assert.Equal(threshold, sim.TypeIIIThreshold);
    }

    [Fact]
    public void The_index_comes_from_the_stars_held_once_the_team_holds_one()
    {
        var sim = GalaxyStart();
        int galaxy = Galaxy(sim);
        var before = sim.KardashevIndex(0);
        Assert.True(before < Fix.FromInt(2), $"no Segment, no star: the MW index ({before})");
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var home = sim.Theatres[galaxy].Stars.First(s => s.Seat == 0);
        var (x, y) = NearestSpot(sim, galaxy, collector, home, Anchor(sim, 0, galaxy)!);
        sim.SpawnBuilding(collector.Index, 0, x, y, complete: true, galaxy);
        Assert.Equal(1, sim.StarsHeld(0));
        Assert.Equal(Kardashev.Sim.Math.KardashevScale.IndexOfStars(1, sim.TypeIIIThreshold), sim.KardashevIndex(0));
        Assert.Equal(0, sim.StarsHeld(1));
        Assert.Equal(0, SystemStart(3).StarsHeld(0));
    }

    /// <summary>Design, section 3.4: an ally reads the stars of its team, and a star where two allies collect counts once.</summary>
    [Fact]
    public void Stars_are_held_by_the_team_and_counted_once()
    {
        var sim = GalaxyStart(players: [new("usa", 0), new("china", 1), new("india", 0), new("brazil", 1)]);
        int galaxy = Galaxy(sim);
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var home = sim.Theatres[galaxy].Stars.First(s => s.Seat == 0);
        var (x, y) = NearestSpot(sim, galaxy, collector, home, Anchor(sim, 0, galaxy)!);
        sim.SpawnBuilding(collector.Index, 0, x, y, complete: true, galaxy);
        Assert.Equal((1, 1, 0), (sim.StarsHeld(0), sim.StarsHeld(2), sim.StarsHeld(1)));
        Assert.Equal(sim.KardashevIndex(0), sim.KardashevIndex(2));
        // The ally collects in the same disk: still one star.
        var spot = Enumerable.Range(-home.Outer, 2 * home.Outer + 1).SelectMany(dy => Enumerable.Range(-home.Outer, 2 * home.Outer + 1).Select(dx => (X: home.Centre.X.ToIntFloor() + dx, Y: home.Centre.Y.ToIntFloor() + dy)))
            .First(p => sim.CanPlaceBuilding(galaxy, collector.Index, p.X, p.Y) && sim.CanBuildAt(0, galaxy, collector.Index, p.X, p.Y));
        sim.SpawnBuilding(collector.Index, 2, spot.X, spot.Y, complete: true, galaxy);
        Assert.Equal(2, sim.Entities.Count(e => e.Alive && e.DefIndex == collector.Index));
        Assert.Equal((1, 1), (sim.StarsHeld(0), sim.StarsHeld(2)));
    }

    [Fact]
    public void A_galaxie_start_with_bots_runs_twice_to_the_same_hash()
    {
        ulong Play()
        {
            var sim = GalaxyStart(seed: 5);
            var bots = sim.Players.Select(p => Kardashev.Bots.BotFactory.CreateBot(Kardashev.Bots.BotLevel.Hard, p.Index)).ToList();
            for (int t = 0; t < Minutes(3); t++)
            {
                var commands = new List<Command>();
                foreach (var b in bots) commands.AddRange(b.Think(sim));
                sim.Step(commands);
            }
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
