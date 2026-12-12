using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Saudi Arabia (GameContent.Nation.SaudiArabia.cs, docs/design/civilisations/saudi_arabia.md): what its yards train at
/// each age, a frigate paid in Credits in orbit, its genius (three thermal plants, a cheaper Market, a cheaper
/// Nanofabrique from the orbit on) and the Plan de diversification that gives the rent up for good.
/// The place of its ships in each triangle is in OrbitFleetTests, SolarFleetTests and GalaxyFleetTests.
/// </summary>
public class NationSaudiArabiaTests
{
    private static Simulation Bench() =>
        Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("saudi_arabia", 0), new("usa", 1)] });

    private static void Host(Simulation sim)
    {
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
    }

    [Fact]
    public void Saudi_arabia_replaces_the_fantassin_and_the_orbit_and_galaxy_ships_and_adds_an_escort_in_the_system()
    {
        var c = GameContent.CreateDefault();
        int saudi = c.Nations.IndexOf("saudi_arabia");
        Assert.Equal([GameContent.FacilityGuardKey, "sniper", "medic"], c.TrainsFor(saudi, c.Buildings["barracks"], 1));
        Assert.Equal(GameContent.TurnkeyFrigateKey, c.UnitFor(saudi, GameContent.FrigateKey, 2));
        Assert.DoesNotContain(GameContent.FrigateKey, c.TrainsFor(saudi, c.Buildings[GameContent.OrbitalDockKey], 2));
        Assert.Contains(GameContent.StellarFrigateKey, c.TrainsFor(saudi, c.Buildings[GameContent.StellarYardKey], 3));
        Assert.Contains(GameContent.HeliumEscortKey, c.TrainsFor(saudi, c.Buildings[GameContent.StellarYardKey], 3));
        Assert.Equal(GameContent.LineShipKey, c.UnitFor(saudi, GameContent.WorldShipKey, 4));
        Assert.Equal(GameContent.FrigateKey, c.UnitFor(c.Nations.IndexOf("usa"), GameContent.FrigateKey, 2));
    }

    [Fact]
    public void The_rent_makes_thermal_plants_stronger_and_cheaper_to_run_and_farms_weaker()
    {
        var sim = Bench();
        sim.Run(1);
        Assert.Equal(15, sim.Players[0].Modifier(Stat.FossilOutput));
        Assert.Equal(-20, sim.Players[0].Modifier(Stat.FossilFuel));
        Assert.Equal(-10, sim.Players[0].Modifier(Stat.FarmYield));
        Assert.Equal(0, sim.Players[1].Modifier(Stat.FossilOutput));
    }

    [Fact]
    public void The_turnkey_frigate_is_paid_in_credits_at_the_dock_in_orbit()
    {
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key, Players = [new("saudi_arabia", 0), new("usa", 1)],
        });
        var dock = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);
        var frigate = sim.Content.Units[GameContent.TurnkeyFrigateKey];
        sim.Give(0, Each(5000));
        var p = sim.Players[0];
        var before = (p.Credits, p.AdvancedMaterials, p.OrbitalMass);
        sim.Run(1, Command.Train(0, dock.Id, frigate.Index));
        var paid = before.Credits - p.Credits;
        Assert.True(paid >= Fix.FromInt(238) && paid <= Fix.FromInt(240), $"Crédits payés : {paid}");
        Assert.Equal(before.AdvancedMaterials - Fix.FromInt(40), p.AdvancedMaterials);
        Assert.Equal(before.OrbitalMass - Fix.FromInt(120), p.OrbitalMass);
        sim.Run(frigate.TrainTicks + Seconds(2));
        Assert.Contains(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.TurnkeyFrigateKey);
        Assert.NotNull(sim.TrainBlocker(1, frigate));
    }

    [Fact]
    public void Three_thermal_plants_speed_the_fund_manager_up_and_he_trades_at_twenty_percent()
    {
        var sim = Bench();
        var genius = sim.GeniusOf(0)!;
        Assert.Equal("saudi_genius", genius.Key);
        Assert.Equal(GeniusCondition.Buildings, genius.Accelerator);
        Assert.Equal(EnergySource.Fossil, genius.AcceleratorSource);
        string plant = sim.Content.Buildings.All.First(d => d.Source == EnergySource.Fossil && d.Age == 1 && d.Nation == null).Key;
        for (int i = 0; i < 2; i++) sim.Place(0, plant);
        sim.Run(1);
        Assert.False(sim.GeniusAccelerated(0));
        sim.Place(0, plant);
        sim.Run(1);
        Assert.True(sim.GeniusAccelerated(0));

        Assert.Equal(30, sim.MarketCommission(0));
        Host(sim);
        Assert.Equal(20, sim.MarketCommission(0));
        Assert.Equal(30, sim.MarketCommission(1));
        Assert.Equal(150, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal(-5, sim.Players[0].Modifier(Stat.CohesionTarget) - sim.Players[1].Modifier(Stat.CohesionTarget));
    }

    [Fact]
    public void From_the_orbit_on_the_fund_buys_the_factories_and_from_the_system_on_the_scoops()
    {
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key, Players = [new("saudi_arabia", 0), new("usa", 1)],
        });
        var nanofactory = sim.Content.Buildings[GameContent.NanofactoryKey];
        Assert.Equal(100, Simulation.BuildingInputPercent(sim.Players[0], nanofactory));
        Host(sim);
        Assert.Equal(2, sim.Players[0].Age);
        sim.Run(1);
        Assert.Equal(80, Simulation.BuildingInputPercent(sim.Players[0], nanofactory));
        Assert.Equal(250, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond)); // the dividends and the fund's age 2 credit
        Assert.Equal(100, Simulation.BuildingInputPercent(sim.Players[1], nanofactory));
        var scoop = sim.Content.Buildings[GameContent.ScoopStationKey];
        Assert.Equal(scoop.Cost, sim.BuildingCost(0, scoop));

        var system = Simulation.Create(new MatchSetup
        {
            Seed = 5, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key, Players = [new("saudi_arabia", 0), new("usa", 1)],
        });
        Host(system);
        Assert.Equal(3, system.Players[0].Age);
        system.Run(1);
        Assert.Equal(scoop.Cost.Percent(80), system.BuildingCost(0, scoop));
        Assert.Equal(scoop.Cost, system.BuildingCost(1, scoop));
    }

    [Fact]
    public void The_diversification_plan_is_saudi_only_waits_for_the_heatwaves_and_trades_the_thermal_rent_for_the_sun_for_good()
    {
        var sim = Bench();
        var tech = sim.Content.Techs[GameContent.DiversificationTechKey];
        Assert.Equal(EthicsTag.Virtuous, tech.Tag);
        Assert.False(tech.Repeatable);
        sim.Give(0, 0, 1000, 1000);
        sim.Give(1, 0, 1000, 1000);
        sim.Run(1);
        Assert.Contains(sim.Content.ClimateTiers[0].Name, sim.ResearchBlocker(0, sim.Hq(0), tech));
        sim.ClimateNanoDeg = sim.Content.ClimateTiers[0].ThresholdNanoDeg;
        sim.Run(1);
        Assert.Equal(1, sim.ClimateTier);
        Assert.NotNull(sim.ResearchBlocker(1, sim.Hq(1), tech));
        Assert.Null(sim.ResearchBlocker(0, sim.Hq(0), tech));

        sim.SandboxGrantTech(0, GameContent.DiversificationTechKey);
        sim.Run(1);
        var p = sim.Players[0];
        Assert.Equal(0, p.Modifier(Stat.FossilOutput));
        Assert.Equal(0, p.Modifier(Stat.FossilFuel));
        Assert.Equal(-20, p.Modifier(Stat.RenewableCost));
        Assert.Equal(15, p.Modifier(Stat.RenewableOutput));
        Assert.Equal(10, p.Modifier(Stat.BusinessIncome));
        Assert.Equal(-10, p.Modifier(Stat.FarmYield));
        Assert.Equal(5, p.Modifier(Stat.CohesionTarget) - sim.Players[1].Modifier(Stat.CohesionTarget));
        Assert.NotNull(sim.ResearchBlocker(0, sim.Hq(0), tech));
        // No technology of the content gives the rent back.
        Assert.DoesNotContain(sim.Content.Techs.All, t => t.Nation == "saudi_arabia" && t.Modifiers.Any(m => m.Stat == Stat.FossilOutput && m.Value > 0));
    }
}
