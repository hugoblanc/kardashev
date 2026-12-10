using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot E2: the supply launches from one map to the next, each map's own deposits, space housing, the Fonderie solaire
/// and the late arrival's catch-up.
/// </summary>
public class BridgesTests
{
    private static Simulation OrbitSandbox(out int orbit)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) p.PlanetaryDone = true;
        orbit = sim.SandboxAddOrbit(cargos: 0);
        return sim;
    }

    private static Entity Anchor(Simulation sim, int player, int theatre) =>
        sim.Entities.First(e => e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Building
            && sim.BuildingDef(e).Key == sim.Theatres[theatre].Def.AnchorBuilding);

    private static int Count(Simulation sim, int player, string unit, int theatre) =>
        sim.Entities.Count(e => e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == unit);

    private static Entity PlaceIn(Simulation sim, int player, string key, int theatre)
    {
        var anchor = Anchor(sim, player, theatre);
        var (x, y) = SpaceTestUtil.OpenSpot(sim, theatre, 3, anchor.TileX + 8, anchor.TileY);
        return sim.SandboxSpawnBuilding(key, player, x, y, theatre)!;
    }

    // Supply launches -------------------------------------------------------------------------------

    [Fact]
    public void An_orbit_supply_pays_earth_stocks_and_lands_a_cargo_and_orbital_mass_at_the_dock()
    {
        var sim = OrbitSandbox(out int orbit);
        var p = sim.Players[0];
        var port = sim.Place(0, sim.Content.Rules.SpaceportKey);
        var supply = sim.Content.Units[GameContent.OrbitSupplyKey];
        sim.Give(0, supply.Cost);
        var food = p.Food;
        var mass = p.OrbitalMass;

        var events = sim.RunCollect(supply.TrainTicks + Seconds(1), Command.Train(0, port.Id, supply.Index));

        Assert.True(food - p.Food >= Fix.FromInt(supply.Cost.Food), "the Earth's Food pays for it");
        Assert.Equal(mass + Fix.FromInt(supply.SupplyStock.OrbitalMass), p.OrbitalMass);
        Assert.Equal(1, Count(sim, 0, GameContent.CargoKey, orbit));
        var landed = Assert.Single(events, e => e.Type == SimEventType.SupplyLanded);
        Assert.Equal(orbit, landed.Theatre);
        Assert.Equal(sim.Content.Units[GameContent.CargoKey].Pop, p.EconomyIn(orbit).PopUsed);
    }

    [Fact]
    public void A_supply_is_refused_to_a_map_the_player_does_not_hold_and_before_its_age()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var supply = sim.Content.Units[GameContent.OrbitSupplyKey];
        sim.SandboxAddOrbit(cargos: 0);
        Assert.Equal(Simulation.AgeRequirement(2), sim.DeliveryBlocker(0, supply));
        sim.Players[0].PlanetaryDone = true;
        Assert.Null(sim.DeliveryBlocker(0, supply));
        sim.Players[0].EnteredTheatres &= ~(1 << sim.TheatreIndex(GameContent.OrbitTheatre));
        Assert.Equal("Aucun Dock orbital à ravitailler", sim.DeliveryBlocker(0, supply));
    }

    [Fact]
    public void A_supply_to_an_orbit_lost_meanwhile_is_paid_back()
    {
        var sim = OrbitSandbox(out int orbit);
        var p = sim.Players[0];
        var port = sim.Place(0, sim.Content.Rules.SpaceportKey);
        var supply = sim.Content.Units[GameContent.OrbitSupplyKey];
        sim.Give(0, supply.Cost);
        sim.Run(Seconds(1), Command.Train(0, port.Id, supply.Index));
        var food = p.Food;
        Anchor(sim, 0, orbit).Hp = 0;
        var events = sim.RunCollect(supply.TrainTicks);
        Assert.Contains(events, e => e.Type == SimEventType.DeliveryFailed && e.B == 0);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.SupplyLanded);
        Assert.True(p.Food - food >= Fix.FromInt(supply.Cost.Food), "the launch is paid back");
        Assert.Equal(0, Count(sim, 0, GameContent.CargoKey, orbit));
    }

    [Fact]
    public void A_supply_waits_while_the_orbit_has_no_room_for_its_cargo()
    {
        var sim = OrbitSandbox(out int orbit);
        var p = sim.Players[0];
        var port = sim.Place(0, sim.Content.Rules.SpaceportKey);
        var supply = sim.Content.Units[GameContent.OrbitSupplyKey];
        sim.Give(0, supply.Cost);
        var grid = p.EconomyIn(orbit);
        int room = grid.PopCap - grid.PopUsed;
        var dock = Anchor(sim, 0, orbit);
        for (int i = 0; i < room; i++) sim.SandboxSpawnUnit(GameContent.CargoKey, 0, dock.Position, orbit);
        sim.Run(Seconds(1));
        Assert.Equal(grid.PopCap, grid.PopUsed);

        var events = sim.RunCollect(supply.TrainTicks + Seconds(5), Command.Train(0, port.Id, supply.Index));
        Assert.DoesNotContain(events, e => e.Type == SimEventType.SupplyLanded);
        Assert.Contains(events, e => e.Type == SimEventType.PopulationCapped && e.Theatre == orbit);
        Assert.Single(port.ProductionQueue);

        PlaceIn(sim, 0, GameContent.OrbitalHabitatKey, orbit);
        events = sim.RunCollect(Seconds(2));
        Assert.Single(events, e => e.Type == SimEventType.SupplyLanded);
    }

    [Fact]
    public void A_solar_supply_leaves_the_dock_and_lands_a_swarm_and_advanced_materials_at_the_forge()
    {
        var sim = OrbitSandbox(out int orbit);
        foreach (var pl in sim.Players) pl.PetalDone = true;
        int solar = sim.SandboxAddSolar(swarms: 0);
        var p = sim.Players[0];
        var supply = sim.Content.Units[GameContent.SolarSupplyKey];
        sim.Give(0, supply.Cost);
        var materials = p.AdvancedMaterials;
        var events = sim.RunCollect(supply.TrainTicks + Seconds(1), Command.Train(0, Anchor(sim, 0, orbit).Id, supply.Index));
        Assert.Single(events, e => e.Type == SimEventType.SupplyLanded && e.Theatre == solar);
        Assert.Equal(1, Count(sim, 0, GameContent.ConstructionSwarmKey, solar));
        Assert.True(p.AdvancedMaterials - materials >= Fix.FromInt(supply.SupplyStock.AdvancedMaterials));
    }

    // Each map's own deposits -----------------------------------------------------------------------

    [Fact]
    public void Plain_asteroids_give_orbital_mass_and_metal_ones_toward_the_globe_advanced_materials()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 2, Scenario = Scenarios.ScenarioCatalog.Orbit.Key });
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var nodes = sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == orbit).ToList();
        Assert.All(nodes.Where(n => sim.NodeDef(n).Key == "asteroid"), n => Assert.Equal(ResourceKind.OrbitalMass, sim.NodeDef(n).Gives));
        var metal = nodes.Where(n => sim.NodeDef(n).Key == OrbitMapGenerator.MetalNode).ToList();
        Assert.NotEmpty(metal);
        Assert.All(metal, n => Assert.Equal(ResourceKind.AdvancedMaterials, sim.NodeDef(n).Gives));
        // Toward the globe, nearer to it than any start zone's Dock.
        var hub = sim.Hub(orbit);
        long nearestZone = sim.Theatres[orbit].StartZones.Min(z => (FixVec2.TileCenter(z.AnchorX, z.AnchorY) - hub).LengthSquared().Raw);
        Assert.All(metal, n => Assert.True((n.Position - hub).LengthSquared().Raw < nearestZone));
    }

    [Fact]
    public void The_system_has_three_metal_cores_of_advanced_materials_per_gap()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 3, Scenario = Scenarios.ScenarioCatalog.SolarSystem.Key });
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        var cores = sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == solar && sim.NodeDef(e).Key == SolarMapGenerator.CoreNode).ToList();
        Assert.True(cores.Count >= 3 * sim.Players.Count, $"{cores.Count} cores");
        Assert.All(cores, n => Assert.Equal(ResourceKind.AdvancedMaterials, sim.NodeDef(n).Gives));
    }

    // Space housing and the Fonderie solaire ---------------------------------------------------------

    [Fact]
    public void An_orbital_habitat_gives_twenty_population_in_orbit_only()
    {
        var sim = OrbitSandbox(out int orbit);
        var p = sim.Players[0];
        int cap = p.EconomyIn(orbit).PopCap, earth = p.EconomyIn(Simulation.Ground).PopCap;
        PlaceIn(sim, 0, GameContent.OrbitalHabitatKey, orbit);
        sim.Run(1);
        Assert.Equal(cap + 20, p.EconomyIn(orbit).PopCap);
        Assert.Equal(earth, p.EconomyIn(Simulation.Ground).PopCap);
    }

    [Fact]
    public void A_ring_habitat_and_a_foundry_serve_the_system_the_foundry_turns_flux_into_materials()
    {
        static Simulation System(bool foundry, out int solar)
        {
            var sim = Simulation.CreateSandbox(2, 64);
            foreach (var pl in sim.Players) { pl.PlanetaryDone = true; pl.PetalDone = true; }
            solar = sim.SandboxAddSolar(swarms: 0);
            PlaceIn(sim, 0, GameContent.SolarHabitatKey, solar);
            if (foundry) PlaceIn(sim, 0, GameContent.SolarFoundryKey, solar);
            sim.Give(0, new Cost(0, 0, 0, Flux: 1000));
            return sim;
        }
        var with = System(true, out int solar);
        var without = System(false, out _);
        var bare = Simulation.CreateSandbox(2, 64);
        int cap = bare.Players[0].EconomyIn(bare.SandboxAddSolar(swarms: 0)).PopCap;
        with.Run(Minutes(1));
        without.Run(Minutes(1));
        Assert.Equal(cap + 20, with.Players[0].EconomyIn(solar).PopCap);
        // Against the same system without it: 120 Flux burnt for 40 Advanced materials each minute.
        Assert.InRange((with.Players[0].AdvancedMaterials - without.Players[0].AdvancedMaterials).ToIntRound(), 38, 42);
        Assert.InRange((without.Players[0].Flux - with.Players[0].Flux).ToIntRound(), 115, 125);
    }

    // The late arrival's catch-up --------------------------------------------------------------------

    [Fact]
    public void A_late_arrival_gets_stock_and_units_for_each_minute_late_up_to_a_cap()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var def = sim.Content.Theatres[GameContent.OrbitTheatre];
        sim.SandboxOpenTheatre(0, GameContent.OrbitTheatre);
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var first = sim.Players[0];
        Assert.Equal(Fix.FromInt(def.ArrivalStock.OrbitalMass), first.OrbitalMass);
        Assert.Equal(def.ArrivalUnitCount, Count(sim, 0, def.ArrivalUnit!, orbit));

        sim.Run(Minutes(7) + Seconds(10));
        Assert.Equal(7, sim.LateMinutes(1, orbit));
        Assert.Equal(0, sim.LateMinutes(0, orbit));
        var second = sim.Players[1];
        var mass = second.OrbitalMass;
        sim.SandboxOpenTheatre(1, GameContent.OrbitTheatre);
        Assert.Equal(mass + Fix.FromInt(def.ArrivalStock.OrbitalMass + 7 * def.CatchUpPerMinute.OrbitalMass), second.OrbitalMass);
        Assert.Equal(def.ArrivalUnitCount + 7 / def.CatchUpUnitEveryMinutes, Count(sim, 1, def.ArrivalUnit!, orbit));
        Assert.Equal(0, sim.LateMinutes(1, orbit));

        var late = Simulation.CreateSandbox(2, 64);
        late.SandboxOpenTheatre(0, GameContent.OrbitTheatre);
        late.Run(Minutes(def.CatchUpMaxMinutes + 15));
        Assert.Equal(def.CatchUpMaxMinutes, late.LateMinutes(1, orbit));
    }

    [Fact]
    public void Players_who_arrive_together_get_no_catch_up()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.SandboxOpenTheatre(0, GameContent.OrbitTheatre);
        sim.SandboxOpenTheatre(1, GameContent.OrbitTheatre);
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        Assert.Equal(sim.Players[0].OrbitalMass, sim.Players[1].OrbitalMass);
        Assert.Equal(Count(sim, 0, GameContent.CargoKey, orbit), Count(sim, 1, GameContent.CargoKey, orbit));
    }

    /// <summary>
    /// Decision 83: a late arrival in the system also gets warships for each whole minute late, taken in turn from the
    /// map's list, up to the cap, with the housing they need; the first one gets none. What lands is what <see cref="Simulation.CatchUpGift"/> tells the HUD.
    /// </summary>
    [Fact]
    public void A_late_arrival_in_the_system_gets_a_warship_for_each_minute_late_up_to_a_cap()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var def = sim.Content.Theatres[GameContent.SolarTheatre];
        var ships = def.CatchUpWarships;
        Assert.NotEmpty(ships);
        Assert.Empty(sim.Content.Theatres[GameContent.OrbitTheatre].CatchUpWarships);
        sim.SandboxOpenTheatre(0, GameContent.SolarTheatre);
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        Assert.All(ships, key => Assert.Equal(0, Count(sim, 0, key, solar)));

        sim.Run(Minutes(5) + Seconds(10));
        sim.SandboxOpenTheatre(1, GameContent.SolarTheatre);
        foreach (var key in ships.Distinct())
            Assert.Equal(Enumerable.Range(0, 5 * def.CatchUpWarshipsPerMinute).Count(m => ships[m % ships.Length] == key), Count(sim, 1, key, solar));
        var gift = sim.CatchUpGift(def, 5);
        Assert.All(gift.Units, u => Assert.Equal(u.Count, Count(sim, 1, u.Unit.Key, solar) - (u.Unit.Key == def.ArrivalUnit ? def.ArrivalUnitCount : 0)));

        var late = Simulation.CreateSandbox(2, 64);
        late.SandboxOpenTheatre(0, GameContent.SolarTheatre);
        late.Run(Minutes(def.CatchUpMaxMinutes + 5));
        late.SandboxOpenTheatre(1, GameContent.SolarTheatre);
        Assert.Equal(def.CatchUpMaxMinutes * def.CatchUpWarshipsPerMinute, ships.Distinct().Sum(key => Count(late, 1, key, solar)));
        // Housed: even at the cap, the late arrival still has room to train an Essaim.
        late.Step([]);
        var economy = late.Players[1].EconomyIn(solar);
        Assert.True(economy.PopUsed + late.Content.Units[def.ArrivalUnit!].Pop <= economy.PopCap, $"population {economy.PopUsed}/{economy.PopCap}");
    }
}
