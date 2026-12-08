using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 6a of plan-technique-age2.md: the age 2 stocks (Compute, Advanced materials, Orbital mass, Helium-3), the
/// buildings that make them (Nanofabrique, Pas de tir, Datacité), the Étoile captive that burns Helium-3, and the
/// Thermal load of the ground grid. The sandbox has no nation, so the figures below are the content's, unscaled.
/// </summary>
public class Age2EconomyTests
{
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;

    private static Simulation Sandbox()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) p.PlanetaryDone = true;
        return sim;
    }

    private static Simulation Orbit(ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });

    private static void Near(int expected, Fix actual) =>
        Assert.True(Fix.Abs(actual - Fix.FromInt(expected)) <= Fix.One, $"expected about {expected}, got {actual}");

    // Unlocking ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(GameContent.NanofactoryKey)]
    [InlineData(GameContent.DatacityKey)]
    [InlineData(GameContent.CaptiveStarKey)]
    [InlineData(GameContent.LaunchPadKey)]
    public void An_age_2_building_needs_the_project_done(string key)
    {
        var age1 = Simulation.Create(new MatchSetup { Seed = 7, Scenario = ScenarioCatalog.Space.Key });
        var def = age1.Content.Buildings[key];
        Assert.Equal(2, def.Age);
        Assert.False(age1.MeetsRequirements(0, def));
        age1.Give(0, Each(5000));
        int buildings = age1.Entities.Count(e => e.Kind == EntityKind.Building);
        var spot = FreeSpot(age1, def);
        var events = age1.RunCollect(2, Command.Build(0, Workers(age1, 0), def.Index, spot.X, spot.Y));
        Assert.Contains(events, e => e.Type == SimEventType.NotEnoughResources && e.B == 0);
        Assert.Equal(buildings, age1.Entities.Count(e => e.Kind == EntityKind.Building));

        var sim = Orbit();
        Assert.True(sim.MeetsRequirements(0, def));
        sim.Give(0, Each(5000));
        spot = FreeSpot(sim, def);
        sim.RunCollect(2, Command.Build(0, Workers(sim, 0), def.Index, spot.X, spot.Y));
        Assert.Single(sim.Entities, e => e.Kind == EntityKind.Building && e.Owner == 0 && e.DefIndex == def.Index && !e.IsComplete);
    }

    [Fact]
    public void An_age_1_match_never_sees_the_age_2_economy()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, Scenario = ScenarioCatalog.EndOfAge1.Key });
        Assert.All(sim.Content.Buildings.All.Where(b => b.Age > 1), b => Assert.False(sim.MeetsRequirements(0, b)));
        sim.Run(Minutes(1));
        Assert.All(sim.Players, p => Assert.Equal(0, sim.ThermalLoad(p.Index)));
        Assert.All(sim.Players, p => Assert.Equal(Fix.Zero, p.Compute + p.AdvancedMaterials + p.OrbitalMass + p.Helium3));
    }

    // Converters ----------------------------------------------------------------------------------------

    /// <summary>Credits, not Materials: the map's Materials run dry in age 2, the Credits of the economy never do.</summary>
    [Fact]
    public void A_nanofactory_turns_credits_into_advanced_materials()
    {
        var sim = Sandbox();
        var twin = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.NanofactoryKey);
        sim.Give(0, 0, 1000, 1000);
        twin.Give(0, 0, 1000, 1000);
        var materials = p.Materials;
        sim.Run(TicksPerMinute);
        twin.Run(TicksPerMinute);
        Assert.Equal(Fix.One, p.EconomyIn(Simulation.Ground).EnergyRatio); // the HQ's 20 MW feed its 20 MW
        Near(120, p.AdvancedMaterials);
        // Against a twin without it, on the same income: the 240 Credits it took, and not one Material.
        Near(240, twin.Players[0].Credits - p.Credits);
        Assert.Equal(materials, p.Materials);

        // Out of Credits, it runs only as far as the trickle of the Centre de gouvernement pays.
        p.Credits = Fix.Zero;
        var advanced = p.AdvancedMaterials;
        sim.Run(Seconds(10));
        Assert.True(p.AdvancedMaterials - advanced < Fix.FromInt(10), $"{p.AdvancedMaterials - advanced}");
    }

    [Fact]
    public void A_launch_pad_turns_advanced_materials_into_orbital_mass()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.LaunchPadKey);
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: 1000));
        sim.Run(TicksPerMinute);
        Near(GameContent.LaunchPadMassPerMinute, p.OrbitalMass);
        Near(1000 - GameContent.LaunchPadMassPerMinute, p.AdvancedMaterials);

        p.AdvancedMaterials = Fix.Zero;
        var mass = p.OrbitalMass;
        sim.Run(Seconds(10));
        Assert.Equal(mass, p.OrbitalMass);
    }

    [Fact]
    public void One_nanofactory_feeds_one_launch_pad_and_still_saves_advanced_materials()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.CaptiveStarKey); // unfuelled, its 200 MW power both
        sim.Place(0, GameContent.NanofactoryKey);
        sim.Place(0, GameContent.LaunchPadKey);
        sim.Give(0, 0, 0, 5000);
        sim.Run(5 * TicksPerMinute);
        Assert.Equal(Fix.One, p.EconomyIn(Simulation.Ground).EnergyRatio);
        // 120 made, 60 launched each minute: the player can save for a Datacité or an Étoile captive.
        Near(5 * GameContent.LaunchPadMassPerMinute, p.OrbitalMass);
        Near(5 * (120 - GameContent.LaunchPadMassPerMinute), p.AdvancedMaterials);
    }

    [Fact]
    public void A_datacity_computes_at_the_pace_of_its_grid_and_warms_the_climate()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.DatacityKey);
        sim.Run(TicksPerMinute);
        // 20 MW for 60 MW demanded: a third of its 60 Compute per minute.
        Near(20, p.Compute);

        var star = sim.Place(0, GameContent.CaptiveStarKey);
        sim.Give(0, new Cost(0, 0, 0, Helium3: 100));
        sim.Run(1);
        Assert.Equal(Fix.One, p.EconomyIn(Simulation.Ground).EnergyRatio);
        var compute = p.Compute;
        sim.Run(TicksPerMinute);
        Near(60, p.Compute - compute);

        // Its water cooling warms the Climate, on top of the grid's Thermal load.
        long before = sim.ClimateNanoDeg;
        sim.Run(1);
        long cooling = 3L * 1_000_000 / TicksPerMinute;
        long thermal = (long)sim.ThermalLoad(0) * 1_000_000 / TicksPerMinute;
        Assert.Equal(cooling + thermal, sim.ClimateNanoDeg - before);
        Assert.True(star.Alive);
    }

    // The Étoile captive and its helium-3 -----------------------------------------------------------------------

    [Fact]
    public void A_captive_star_burns_helium_3_and_gives_half_its_power_without_it()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        int hq = p.EnergyProduced;
        sim.Place(0, GameContent.CaptiveStarKey);
        sim.Give(0, new Cost(0, 0, 0, Helium3: 2));
        sim.Run(1);
        Assert.Equal(hq + 400, p.EnergyProduced);
        Assert.Equal(400, p.EnergyFusion);

        // One Helium-3 every ten seconds: two last twenty seconds, then the star runs at half power.
        sim.Run(Seconds(19));
        Assert.True(p.Helium3 > Fix.Zero);
        Assert.Equal(hq + 400, p.EnergyProduced);
        sim.Run(Seconds(2));
        Assert.True(p.Helium3 < Fix.Ratio(1, 10));
        Assert.Equal(hq + 200, p.EnergyProduced);

        sim.Give(0, new Cost(0, 0, 0, Helium3: 10));
        sim.Run(1);
        Assert.Equal(hq + 400, p.EnergyProduced);
    }

    [Fact]
    public void Cargos_bring_helium_3_from_the_moon_to_their_dock()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int orbit = sim.SandboxAddOrbit(cargos: 1);
        var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == orbit);
        var cargo = sim.UnitsOf(0, GameContent.CargoKey).Single();
        var regolith = sim.NearestNode(dock, "regolith");
        int load = sim.UnitDef(cargo).CarryCapacity;
        sim.Step([Command.Interact(0, [cargo.Id], regolith.Id)]);
        for (int t = 0; t < Minutes(3) && sim.Players[0].Helium3 < Fix.FromInt(load); t++) sim.Step([]);
        Assert.True(sim.Players[0].Helium3 >= Fix.FromInt(load), "a full load of Helium-3 reached the stock");
        Assert.Equal(Fix.Zero, sim.Players[0].AdvancedMaterials); // regolith gives Helium-3 only
        Assert.Equal(ResourceKind.Helium3, cargo.CarryKind);
    }

    // Thermal load -------------------------------------------------------------------------------------------

    [Fact]
    public void The_ground_grid_warms_the_climate_from_age_2_and_the_orbit_does_not()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.CaptiveStarKey);
        sim.Give(0, new Cost(0, 0, 0, Helium3: 100));
        sim.Run(1);
        // 420 MW on the Earth: four full tranches of 100 MW.
        Assert.Equal(420, p.EnergyProduced);
        Assert.Equal(4 * sim.Content.ThermalLoadMilliDegPer100Mw, sim.ThermalLoad(0));
        long nano = (long)sim.ThermalLoad(0) * 1_000_000 / TicksPerMinute;
        long climate = sim.ClimateNanoDeg, emitted = p.EmittedNanoDeg;
        sim.Run(1);
        Assert.Equal(nano, sim.ClimateNanoDeg - climate);
        Assert.Equal(nano, p.EmittedNanoDeg - emitted);

        // The same star in orbit adds MW to the orbit's grid, and no heat to the Earth.
        int orbit = sim.SandboxAddOrbit(cargos: 0);
        Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.CaptiveStarKey, 0, 120, 20, orbit));
        sim.Run(1);
        Assert.True(p.EconomyIn(orbit).EnergyProduced >= 400);
        Assert.Equal(4 * sim.Content.ThermalLoadMilliDegPer100Mw, sim.ThermalLoad(0));

        // Before age 2, the same grid heats nothing.
        p.PlanetaryDone = false;
        Assert.Equal(0, sim.ThermalLoad(0));
    }

    // Repairs and the whole loop -----------------------------------------------------------------------------

    [Fact]
    public void An_orbital_building_is_repaired_with_advanced_materials()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int orbit = sim.SandboxAddOrbit(cargos: 1);
        var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == orbit);
        dock.Hp -= 1000;
        sim.Give(0, new Cost(0, 500, 0, AdvancedMaterials: 500));
        var p = sim.Players[0];
        var materials = p.Materials;
        var cargo = sim.UnitsOf(0, GameContent.CargoKey).Single();
        sim.Run(Minutes(1), Command.Interact(0, [cargo.Id], dock.Id));
        Assert.True(dock.Hp > sim.BuildingDef(dock).Hp - 1000);
        Assert.True(p.AdvancedMaterials < Fix.FromInt(500));
        Assert.True(materials <= p.Materials); // the Dock takes no Materials (HQ income aside)
    }

    [Fact]
    public void The_age_2_economy_runs_and_plays_the_same_twice()
    {
        ulong Play()
        {
            var sim = Orbit(seed: 5);
            var p = sim.Players[0];
            sim.Place(0, GameContent.NanofactoryKey);
            sim.Place(0, GameContent.LaunchPadKey);
            sim.Place(0, GameContent.DatacityKey);
            sim.Place(0, GameContent.CaptiveStarKey);
            var mass = p.OrbitalMass;
            sim.Run(Minutes(3));
            Assert.True(p.OrbitalMass > mass, "the pad launched mass");
            Assert.True(p.Compute > Fix.Zero, "the datacity computed");
            Assert.True(sim.ThermalLoad(0) > sim.ThermalLoad(1), "the star heats its owner's account");
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }

    // Helpers -----------------------------------------------------------------------------------------------

    private static int[] Workers(Simulation sim, int player) =>
        sim.UnitsOf(player, "worker").Where(w => w.Theatre == Simulation.Ground).Take(3).Select(w => w.Id).ToArray();

    private static (int X, int Y) FreeSpot(Simulation sim, BuildingDef def)
    {
        var hq = sim.Hq(0);
        var map = sim.Theatres[Simulation.Ground].Map;
        for (int r = 5; r < 30; r++)
            for (int y = hq.TileY - r; y <= hq.TileY + r; y++)
                for (int x = hq.TileX - r; x <= hq.TileX + r; x++)
                    if (sim.CanBuildAt(0, Simulation.Ground, def.Index, x, y) && map.CanPlace(x - 1, y - 1, def.Size + 2)) return (x, y);
        throw new System.InvalidOperationException("no room for " + def.Key);
    }
}
