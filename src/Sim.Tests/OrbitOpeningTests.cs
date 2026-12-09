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
/// Lot 4 of plan-technique-age2.md (sections 3.6 to 3.8 and 4.1): the Planetary project opens the orbit, each map is
/// held by its anchor, a civilisation is beaten only on every map it holds, and the ways back to a lost map.
/// </summary>
public class OrbitOpeningTests
{
    private static Simulation Orbit(ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });

    private static int OrbitIndex(Simulation sim) => sim.TheatreIndex(GameContent.OrbitTheatre);

    private static List<Entity> Owned(Simulation sim, int player, int theatre) =>
        sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == theatre).ToList();

    private static Entity Dock(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);

    private static Entity Building(Simulation sim, int player, string key) =>
        sim.Entities.First(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == key);

    private static int Unit(Simulation sim, string key) => sim.Content.Units.IndexOf(key);

    // Opening ---------------------------------------------------------------------------------------

    [Fact]
    public void The_project_wins_an_age_1_match_and_opens_the_orbit_once_beyond()
    {
        var age1 = Simulation.Create(new MatchSetup { Seed = 7, Scenario = ScenarioCatalog.EndOfAge1.Key });
        Assert.Single(age1.Theatres);
        age1.RunCollect(Minutes(4));
        Assert.True(age1.IsOver);
        Assert.Equal(VictoryKind.Planetary, age1.Victory);

        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.EndOfAge1.Key });
        int orbit = OrbitIndex(sim);
        Assert.Equal(2, sim.Theatres.Count);
        Assert.DoesNotContain(sim.Entities, e => e.Theatre == orbit && e.Owner >= 0);
        Assert.All(sim.Players, p => Assert.Equal(Fix.Zero, p.OrbitalMass));

        var events = sim.RunCollect(Minutes(4));
        Assert.False(sim.IsOver);
        for (int p = 0; p < 2; p++)
        {
            var player = sim.Players[p];
            Assert.True(player.PlanetaryDone);
            Assert.False(player.PlanetaryActive);
            Assert.True(player.InTheatre(orbit));
            Assert.Equal("Projet déjà achevé", sim.PlanetaryBlocker(p));
            Assert.Equal(sim.Theatres[orbit].StartZones[p].AnchorX, Dock(sim, p).TileX);
            Assert.Equal(2, sim.UnitsOf(p, GameContent.CargoKey).Count(c => c.Theatre == orbit));
            Assert.Single(events, e => e.Type == SimEventType.PlanetaryProjectCompleted && e.B == p);
            Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == p && e.C == orbit && e.Theatre == orbit);
        }
        Assert.DoesNotContain(events, e => e.Type == SimEventType.MatchOver);
        // The opening gives a stock to start with: the 200 Orbital mass of the design.
        var arrival = sim.Content.Theatres[GameContent.OrbitTheatre].ArrivalStock;
        Assert.Equal(200, arrival.OrbitalMass);
        Assert.All(sim.Players, p => Assert.Equal(Fix.FromInt(arrival.OrbitalMass), p.OrbitalMass));
        Assert.All(sim.Players, p => Assert.Equal(Fix.FromInt(arrival.AdvancedMaterials), p.AdvancedMaterials));

        // Done is done: no second Dock, and the project cannot be launched again.
        var spaceport = Building(sim, 0, sim.Content.Rules.SpaceportKey);
        sim.Give(0, 5000, 5000, 5000);
        events = sim.RunCollect(Minutes(4), Command.StartPlanetaryProject(0, spaceport.Id));
        Assert.DoesNotContain(events, e => e.Type is SimEventType.PlanetaryProjectStarted or SimEventType.TheatreOpened);
        Assert.Single(sim.Entities, e => e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);
    }

    [Fact]
    public void The_orbit_start_needs_a_match_beyond_age_1_and_takes_any_number_of_players()
    {
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(new MatchSetup { Scenario = ScenarioCatalog.Orbit.Key }));
        var three = new List<PlayerSetup> { new("usa", 0), new("china", 1), new("usa", 1) };
        var ring = Simulation.Create(new MatchSetup { MaxAge = 2, Players = three });
        Assert.Equal(3, ring.Theatres[OrbitIndex(ring)].StartZones.Count);

        var sim = Orbit();
        Assert.All(sim.Players, p => Assert.True(p.PlanetaryDone && p.InTheatre(OrbitIndex(sim)) && p.InTheatre(Simulation.Ground)));
        // The starting point contains the end of age 1: the Earth base is there too.
        Assert.NotNull(Building(sim, 0, sim.Content.Rules.SpaceportKey));
        var events = sim.RunCollect(1);
        Assert.Equal(2, events.Count(e => e.Type == SimEventType.TheatreOpened));
    }

    // Holding and losing maps -----------------------------------------------------------------------------

    [Fact]
    public void A_player_who_loses_its_dock_keeps_the_earth()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim);
        int earthBefore = Owned(sim, 0, Simulation.Ground).Count;

        var events = sim.RunCollect(2, Command.Delete(0, [Dock(sim, 0).Id]));
        Assert.False(sim.Players[0].Defeated);
        Assert.False(sim.Players[0].InTheatre(orbit));
        Assert.True(sim.Players[0].InTheatre(Simulation.Ground));
        Assert.Empty(Owned(sim, 0, orbit)); // its Cargos went with the Dock
        Assert.Equal(earthBefore, Owned(sim, 0, Simulation.Ground).Count);
        Assert.Single(events, e => e.Type == SimEventType.TheatreLost && e.B == 0 && e.C == orbit);
        Assert.NotEmpty(Owned(sim, 1, orbit));
        Assert.False(sim.IsOver);
    }

    [Fact]
    public void A_player_who_loses_the_earth_keeps_the_orbit()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim);
        int orbitBefore = Owned(sim, 0, orbit).Count;

        var events = sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id]));
        Assert.False(sim.Players[0].Defeated);
        Assert.False(sim.Players[0].InTheatre(Simulation.Ground));
        Assert.Empty(Owned(sim, 0, Simulation.Ground)); // spaceport, workers, army: all gone
        Assert.Equal(orbitBefore, Owned(sim, 0, orbit).Count);
        Assert.Single(events, e => e.Type == SimEventType.TheatreLost && e.B == 0 && e.C == Simulation.Ground);
        Assert.False(sim.IsOver);

        // The rest of the match goes on: its Dock still trains.
        var events2 = sim.RunCollect(Seconds(20), Command.Train(0, Dock(sim, 0).Id, Unit(sim, GameContent.CargoKey)));
        Assert.Contains(events2, e => e.Type == SimEventType.UnitTrained && e.B == 0 && e.Theatre == orbit);
    }

    [Fact]
    public void A_player_who_loses_both_anchors_is_eliminated()
    {
        var sim = Orbit();
        var events = sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id, Dock(sim, 0).Id]));
        Assert.True(sim.Players[0].Defeated);
        Assert.True(sim.IsOver);
        Assert.Equal(1, sim.WinningTeam);
        Assert.Contains(events, e => e.Type == SimEventType.PlayerDefeated && e.B == 0);

        // One map after the other works the same way.
        var slow = Orbit();
        slow.RunCollect(2, Command.Delete(0, [slow.Hq(0).Id]));
        Assert.False(slow.IsOver);
        slow.RunCollect(2, Command.Delete(0, [Dock(slow, 0).Id]));
        Assert.True(slow.Players[0].Defeated);
        Assert.Equal(1, slow.WinningTeam);
        Assert.DoesNotContain(slow.Entities, e => e.Owner == 0);
    }

    [Fact]
    public void A_player_who_never_reached_the_orbit_is_eliminated_by_the_loss_of_the_earth()
    {
        // Both projects run; player 0 loses its spaceport, so only player 1 opens the orbit.
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.EndOfAge1.Key });
        sim.RunCollect(2, Command.Delete(0, [Building(sim, 0, sim.Content.Rules.SpaceportKey).Id]));
        Assert.False(sim.Players[0].PlanetaryActive);
        sim.RunCollect(Minutes(4));
        int orbit = OrbitIndex(sim);
        Assert.False(sim.Players[0].InTheatre(orbit));
        Assert.True(sim.Players[1].InTheatre(orbit));
        Assert.False(sim.IsOver);

        sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id]));
        Assert.True(sim.Players[0].Defeated);
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Conquest, sim.Victory);
        Assert.Equal(1, sim.WinningTeam);
    }

    [Fact]
    public void An_age_1_match_loses_by_the_headquarters_as_before()
    {
        var sim = TestUtil.NewMatch();
        Assert.Equal(1 << Simulation.Ground, sim.Players[0].EnteredTheatres);
        var events = sim.RunCollect(2, Command.Delete(1, [sim.Hq(1).Id]));
        Assert.True(sim.Players[1].Defeated);
        Assert.Equal(0, sim.WinningTeam);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.TheatreLost);
    }

    // Orders --------------------------------------------------------------------------------------------

    [Fact]
    public void An_order_mixing_units_of_two_maps_acts_only_on_the_map_of_its_first_unit()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim);
        var worker = sim.UnitsOf(0, "worker").First();
        var cargo = sim.UnitsOf(0, GameContent.CargoKey).First();
        Assert.True(worker.Id < cargo.Id);
        var cargoAt = cargo.Position;
        var goal = new FixVec2(Fix.FromInt(40), Fix.FromInt(40));

        sim.RunCollect(Seconds(2), Command.Move(0, [cargo.Id, worker.Id], goal));
        Assert.Equal(cargoAt, cargo.Position);
        Assert.Equal(OrderKind.Move, worker.Order);

        // The other way round: a worker trained after the cargo has a bigger id, so the order goes to the orbit.
        var workerDef = sim.Content.Units["worker"];
        sim.RunCollect(workerDef.TrainTicks + Seconds(1), Command.Train(0, sim.Hq(0).Id, workerDef.Index));
        var fresh = sim.UnitsOf(0, "worker").OrderBy(w => w.Id).Last();
        var other = sim.UnitsOf(0, GameContent.CargoKey).Last();
        Assert.True(other.Id < fresh.Id);
        var freshAt = fresh.Position;
        sim.Step([Command.Stop(0, [fresh.Id])]);
        sim.RunCollect(Seconds(2), Command.Move(0, [fresh.Id, other.Id], new FixVec2(Fix.FromInt(150), Fix.FromInt(60))));
        Assert.Equal(OrderKind.Move, other.Order);
        Assert.Equal(orbit, other.Theatre);
        Assert.NotEqual(OrderKind.Move, fresh.Order);
    }

    // Per-map population and power ------------------------------------------------------------------------

    [Fact]
    public void Population_and_power_are_counted_map_by_map()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxSpawnBuilding("housing", 0, 20, 20);
        // Two factories (15 MW each) and no plant beside the Centre de gouvernement (20 MW): the Earth is in deficit.
        sim.SandboxSpawnBuilding("factory", 0, 30, 30);
        sim.SandboxSpawnBuilding("factory", 0, 36, 30);
        sim.Run(1);
        int earthCap = sim.Players[0].PopCap;
        int orbit = sim.SandboxAddOrbit(cargos: 2);
        sim.Run(1);

        var earth = sim.Players[0].EconomyIn(Simulation.Ground);
        var space = sim.Players[0].EconomyIn(orbit);
        Assert.Equal(10, space.PopCap); // the Dock's places stay in orbit
        Assert.Equal(2, space.PopUsed);
        Assert.Equal(earthCap, earth.PopCap);
        Assert.Equal(earth.PopCap, sim.Players[0].PopCap); // the flat figures read the Earth
        Assert.True(earth.EnergyRatio < Fix.One);
        Assert.Equal(Fix.One, space.EnergyRatio);

        // The Earth's deficit does not slow the Dock: a Cargo comes out on time.
        var cargo = sim.Content.Units[GameContent.CargoKey];
        var dock = Dock(sim, 0);
        sim.Give(0, Each(1000));
        var events = sim.RunCollect(cargo.TrainTicks + 1, Command.Train(0, dock.Id, cargo.Index));
        Assert.Contains(events, e => e.Type == SimEventType.UnitTrained && e.Theatre == orbit);

        // A full Earth does not block the orbit, and the other way round.
        var fullEarth = Simulation.CreateSandbox();
        int o = fullEarth.SandboxAddOrbit(cargos: 0);
        for (int i = 0; i < 20; i++) fullEarth.SandboxSpawnUnit("worker", 0, new FixVec2(Fix.FromInt(10), Fix.FromInt(10)));
        fullEarth.Run(1);
        fullEarth.Give(0, Each(1000));
        Assert.True(fullEarth.Players[0].PopUsed >= fullEarth.Players[0].PopCap);
        var ev = fullEarth.RunCollect(cargo.TrainTicks + 2, Command.Train(0, Dock(fullEarth, 0).Id, cargo.Index));
        Assert.Contains(ev, e => e.Type == SimEventType.UnitTrained && e.Theatre == o);
        var barracks = fullEarth.SandboxSpawnBuilding("barracks", 0, 30, 30)!;
        var infantry = fullEarth.Content.Units["infantry"];
        ev = fullEarth.RunCollect(infantry.TrainTicks + Seconds(2), Command.Train(0, barracks.Id, infantry.Index));
        Assert.DoesNotContain(ev, e => e.Type == SimEventType.UnitTrained);
        Assert.Contains(ev, e => e.Type == SimEventType.PopulationCapped && e.Theatre == Simulation.Ground);
    }

    // Productions that arrive on another map ----------------------------------------------------------------

    [Fact]
    public void A_station_module_brings_back_a_dock()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim);
        var pad = sim.Place(0, GameContent.LaunchPadKey);
        var module = sim.Content.Units["station_module"];
        sim.Give(0, Each(5000));

        // While the Dock stands, the Module is refused and nothing is paid.
        Assert.Equal("Vous tenez déjà l'orbite", sim.DeliveryBlocker(0, module));
        // The Pas de tir turns two Advanced materials into one Orbital mass every tick: this sum only moves when paying
        // (give or take the rounding of a tick's share).
        Fix Launchable() => sim.Players[0].OrbitalMass * 2 + sim.Players[0].AdvancedMaterials;
        void Same(Fix expected) => Assert.InRange((expected - Launchable()).Raw, -Fix.One.Raw, Fix.One.Raw);
        var mass = Launchable();
        sim.RunCollect(1, Command.Train(0, pad.Id, module.Index));
        Assert.Empty(pad.ProductionQueue);
        Same(mass);

        sim.RunCollect(2, Command.Delete(0, [Dock(sim, 0).Id]));
        Assert.False(sim.Players[0].InTheatre(orbit));
        Assert.Null(sim.DeliveryBlocker(0, module));
        mass = Launchable();
        sim.RunCollect(1, Command.Train(0, pad.Id, module.Index), Command.Train(0, pad.Id, module.Index));
        Assert.Single(pad.ProductionQueue); // one return at a time
        Same(mass - Fix.FromInt(2 * module.Cost.OrbitalMass + module.Cost.AdvancedMaterials));

        var events = sim.RunCollect(module.TrainTicks + Seconds(2));
        Assert.True(sim.Players[0].InTheatre(orbit));
        var dock = Dock(sim, 0);
        Assert.Equal(orbit, dock.Theatre);
        Assert.True(dock.IsComplete);
        Assert.True(sim.Theatres[orbit].StartZones[0].Area.Overlaps(dock.TileX, dock.TileY, sim.BuildingDef(dock).Size));
        Assert.Single(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.A == dock.Id);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.UnitTrained && e.B == 0);

        // Back in orbit: the Dock trains again.
        events = sim.RunCollect(Seconds(16), Command.Train(0, dock.Id, Unit(sim, GameContent.CargoKey)));
        Assert.Contains(events, e => e.Type == SimEventType.UnitTrained && e.Theatre == orbit);
    }

    [Fact]
    public void A_return_capsule_brings_back_a_government_site_and_workers()
    {
        var sim = Orbit();
        var capsule = sim.Content.Units["return_capsule"];
        var hq = sim.Hq(0);
        (int X, int Y) start = (hq.TileX, hq.TileY);
        sim.Give(0, Each(5000));
        Assert.Equal("Vous tenez déjà la Terre", sim.DeliveryBlocker(0, capsule));

        sim.RunCollect(2, Command.Delete(0, [hq.Id]));
        Assert.False(sim.Players[0].InTheatre(Simulation.Ground));
        var events = sim.RunCollect(capsule.TrainTicks + Seconds(2), Command.Train(0, Dock(sim, 0).Id, capsule.Index));

        Assert.True(sim.Players[0].InTheatre(Simulation.Ground));
        var site = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Building);
        Assert.True(sim.BuildingDef(site).IsHeadquarters);
        Assert.Equal(start, (site.TileX, site.TileY)); // its old start was free
        var workers = sim.UnitsOf(0, "worker");
        Assert.Equal(sim.Content.CapsuleWorkers, workers.Count);
        Assert.All(workers, w => Assert.Equal(Simulation.Ground, w.Theatre));
        Assert.Contains(events, e => e.Type == SimEventType.TheatreOpened && e.B == 0 && e.C == Simulation.Ground && e.A == site.Id);

        // The workers raise it: the site becomes a Centre de gouvernement again.
        sim.RunCollect(Minutes(2));
        Assert.True(site.Alive && site.IsComplete);
        Assert.Equal(site.Position, sim.Players[0].Home);
    }

    [Fact]
    public void A_capsule_lands_beside_a_start_built_over()
    {
        var sim = Orbit();
        var hq = sim.Hq(0);
        (int X, int Y) start = (hq.TileX, hq.TileY);
        sim.Give(0, Each(5000));
        sim.RunCollect(2, Command.Delete(0, [hq.Id]));
        // The enemy has built where the capsule would land.
        var squatter = sim.SpawnBuilding(sim.Content.Buildings.IndexOf("housing"), 1, start.X, start.Y, complete: true, Simulation.Ground);
        var capsule = sim.Content.Units["return_capsule"];
        sim.RunCollect(capsule.TrainTicks + Seconds(2), Command.Train(0, Dock(sim, 0).Id, capsule.Index));

        var site = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Building);
        var size = sim.BuildingDef(site).Size;
        Assert.False(new World.TileRect(squatter.TileX, squatter.TileY, 2, 2).Overlaps(site.TileX, site.TileY, size));
        Assert.True(System.Math.Abs(site.TileX - start.X) <= 8 && System.Math.Abs(site.TileY - start.Y) <= 8);
    }

    [Fact]
    public void Returns_need_the_project_done()
    {
        // Age 1 match: the Pas de tir exists, but no Module, since the match has no orbit to land on.
        var sim = Simulation.Create(new MatchSetup { Seed = 7, Scenario = ScenarioCatalog.Space.Key });
        var pad = sim.Place(0, GameContent.LaunchPadKey);
        var module = sim.Content.Units["station_module"];
        Assert.Equal("Carte absente de cette partie", sim.DeliveryBlocker(0, module));
        // In a match that has the orbit, the gate comes first.
        var age2 = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Space.Key });
        Assert.Equal("Projet planétaire achevé requis", age2.DeliveryBlocker(0, module));
        sim.RunCollect(1, Command.Train(0, pad.Id, module.Index));
        Assert.Empty(pad.ProductionQueue);
    }

    [Fact]
    public void A_satellite_launch_puts_a_constellation_in_orbit()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim);
        var launch = sim.Content.Techs.All.First(t => t.IsLaunch);
        var spaceport = Building(sim, 0, sim.Content.Rules.SpaceportKey);
        int launches = sim.Players[0].Launches;
        sim.Give(0, 0, 2000, 2000);

        var events = sim.RunCollect(launch.ResearchTicks * 2, Command.Research(0, spaceport.Id, launch.Index));
        Assert.Equal(launches + 1, sim.Players[0].Launches);
        var constellation = Assert.Single(sim.UnitsOf(0, GameContent.ConstellationKey));
        Assert.Equal(orbit, constellation.Theatre);
        Assert.True(FixVec2.Distance(constellation.Position, Dock(sim, 0).Position) < Fix.FromInt(8));
        Assert.Contains(events, e => e.Type == SimEventType.UnitTrained && e.A == constellation.Id && e.Theatre == orbit);

        // It stays where it is: orders ignore it.
        var at = constellation.Position;
        sim.RunCollect(Seconds(5), Command.Move(0, [constellation.Id], new FixVec2(Fix.FromInt(150), Fix.FromInt(100))));
        Assert.Equal(at, constellation.Position);

        // Without the orbit, a launch is a launch, as in age 1.
        var age1 = Simulation.Create(new MatchSetup { Seed = 7, Scenario = ScenarioCatalog.Space.Key });
        var port = Building(age1, 0, age1.Content.Rules.SpaceportKey);
        age1.RunCollect(launch.ResearchTicks * 2, Command.Research(0, port.Id, launch.Index));
        Assert.Equal(1, age1.Players[0].Launches);
        Assert.Empty(age1.UnitsOf(0, GameContent.ConstellationKey));
    }

    [Fact]
    public void A_return_with_no_room_to_land_is_refunded()
    {
        var sim = Orbit();
        var hq = sim.Hq(0);
        int sx = hq.TileX, sy = hq.TileY;
        sim.RunCollect(2, Command.Delete(0, [hq.Id]));
        // The foe builds over the whole area where the capsule would land.
        var map = sim.Theatres[Simulation.Ground].Map;
        int house = sim.Content.Buildings.IndexOf("housing");
        for (int y = sy - 30; y <= sy + 30; y += 2)
            for (int x = sx - 30; x <= sx + 30; x += 2)
                if (map.CanPlace(x, y, 2)) sim.SpawnBuilding(house, 1, x, y, complete: true, Simulation.Ground);
        sim.Give(0, Each(5000));
        var capsule = sim.Content.Units["return_capsule"];
        var before = sim.Players[0];
        var (advanced, helium) = (before.AdvancedMaterials, before.Helium3);

        var events = sim.RunCollect(capsule.TrainTicks + Seconds(2), Command.Train(0, Dock(sim, 0).Id, capsule.Index));
        Assert.Single(events, e => e.Type == SimEventType.DeliveryFailed && e.B == 0 && e.C == capsule.Index);
        Assert.False(sim.Players[0].InTheatre(Simulation.Ground));
        Assert.Equal(advanced, sim.Players[0].AdvancedMaterials);
        Assert.Equal(helium, sim.Players[0].Helium3);
    }

    [Fact]
    public void Losing_a_map_counts_what_died_there()
    {
        var sim = Orbit();
        int units = sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && e.Theatre == Simulation.Ground);
        int lostBefore = sim.Players[0].UnitsLost;
        var events = sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id]));
        Assert.True(units > 0);
        Assert.Equal(lostBefore + units, sim.Players[0].UnitsLost);
        Assert.Contains(events, e => e.Type == SimEventType.EntityDied && e.B == 0 && e.Theatre == Simulation.Ground && e.A != 0);
    }

    [Fact]
    public void Events_about_an_entity_carry_its_map()
    {
        var sim = Orbit();
        int orbit = OrbitIndex(sim);
        var fighter = sim.Content.Units["fighter"];
        var events = sim.RunCollect(fighter.TrainTicks + 1, Command.Train(0, Dock(sim, 0).Id, fighter.Index));
        var trained = Assert.Single(events, e => e.Type == SimEventType.UnitTrained && e.B == 0);
        Assert.Equal(orbit, trained.Theatre);
        Assert.Equal(-1, new SimEvent(SimEventType.DecreeChanged, 0, 0, 0).Theatre);
    }

    // Determinism ---------------------------------------------------------------------------------------

    [Fact]
    public void A_match_with_the_orbit_opened_lost_and_regained_plays_the_same_twice()
    {
        ulong Play()
        {
            var sim = Orbit(seed: 11);
            var pad = sim.Place(0, GameContent.LaunchPadKey);
            sim.Give(0, Each(5000));
            sim.Give(1, Each(5000));
            sim.RunCollect(2, Command.Delete(0, [Dock(sim, 0).Id]), Command.Delete(1, [sim.Hq(1).Id]));
            sim.RunCollect(Minutes(2) + Seconds(5),
                Command.Train(0, pad.Id, sim.Content.Units.IndexOf("station_module")),
                Command.Train(1, Dock(sim, 1).Id, sim.Content.Units.IndexOf("return_capsule")));
            Assert.True(sim.Players[0].InTheatre(OrbitIndex(sim)) && sim.Players[1].InTheatre(Simulation.Ground));
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
