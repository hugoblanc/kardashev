using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 6c of plan-technique-age2.md: the age 2 upgrades, Age of Empires style like those of age 1 (a neutral one and
/// an exclusive virtuous or predatory one per building), on the Dock and on the age 2 buildings of the Earth, and the
/// stats they bring (production and consumption of one building type, Cargo gathering, emissions of one type).
/// </summary>
public class Age2TechsTests
{
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;

    private static Simulation Sandbox()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) p.PlanetaryDone = true;
        return sim;
    }

    private static void Near(int expected, Fix actual) =>
        Assert.True(Fix.Abs(actual - Fix.FromInt(expected)) <= Fix.One, $"expected about {expected}, got {actual}");

    [Theory]
    [InlineData(GameContent.OrbitalDockKey)]
    [InlineData(GameContent.NanofactoryKey)]
    [InlineData(GameContent.DataCenterKey)]
    [InlineData(GameContent.CaptiveStarKey)]
    [InlineData(GameContent.LaunchPadKey)]
    public void Each_age_2_building_offers_a_neutral_upgrade_and_an_exclusive_ethical_choice(string building)
    {
        var c = GameContent.CreateDefault();
        var ups = c.Techs.All.Where(t => t.IsUpgrade && t.Building == building).ToList();
        Assert.Equal(3, ups.Count);
        Assert.All(ups, t => Assert.Equal(2, t.Age));
        Assert.Single(ups, t => t.Tag == EthicsTag.Neutral);
        var virtuous = Assert.Single(ups, t => t.Tag == EthicsTag.Virtuous);
        var predatory = Assert.Single(ups, t => t.Tag == EthicsTag.Predatory);
        Assert.Equal(predatory.Key, virtuous.Excludes);
        Assert.Contains(virtuous.Modifiers, m => m.Stat == Stat.CohesionTarget && m.Value > 0);
        Assert.Contains(predatory.Modifiers, m => m.Stat == Stat.CohesionTarget && m.Value < 0);
        // Paid in the stocks of age 2: an age 1 economy alone cannot buy them.
        Assert.All(ups, t => Assert.Equal(0, t.Cost.Food + t.Cost.Materials + t.Cost.Credits));
    }

    [Fact]
    public void Age_2_technologies_come_after_every_age_1_one()
    {
        // The climate countermeasures (biomes v2) and the army tiers (M8) are age 1 technologies added after all the others,
        // so that no index moves; so are the civilisations' own technologies (GameContent.Nations.cs), whatever their age,
        // and the AI's choice (GameContent.ArtificialIntelligence.cs).
        var techs = GameContent.CreateDefault().Techs.All
            .Where(t => t.Key is not (GameContent.FirebreakTechKey or GameContent.FoundationsTechKey) && t.Tier == 0 && t.Nation == null
                        && t.RequiresAiLevel == 0).ToList();
        int first = techs.ToList().FindIndex(t => t.Age == 2);
        Assert.True(first > 0);
        // Each age's technologies after the previous ones: no index of an older age moves (age 3 since lot 6c, age 4 since lot 6e).
        Assert.All(techs.Skip(first), t => Assert.InRange(t.Age, 2, 4));
        Assert.Equal(techs.Select(t => t.Age).Order(), techs.Select(t => t.Age));
    }

    [Fact]
    public void An_age_2_upgrade_is_refused_before_the_planetary_project()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int orbit = sim.SandboxAddOrbit(cargos: 0);
        var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == orbit);
        var tech = sim.Content.Techs["dock_arms"];
        sim.Give(0, Each(5000));
        Assert.Equal("Projet planétaire achevé requis", sim.ResearchBlocker(0, dock, tech));
        sim.Players[0].PlanetaryDone = true;
        Assert.Null(sim.ResearchBlocker(0, dock, tech));
        sim.Run(Seconds(41), Command.Research(0, dock.Id, tech.Index));
        Assert.True(sim.Players[0].HasTech(tech.Index));
    }

    [Fact]
    public void The_virtuous_and_predatory_upgrades_exclude_each_other()
    {
        var sim = Sandbox();
        var nano = sim.Place(0, GameContent.NanofactoryKey);
        sim.Give(0, Each(5000));
        sim.Run(2, Command.Research(0, nano.Id, sim.TechIndex("nano_conflict")));
        Assert.Equal("Incompatible avec Minerais de conflit", sim.ResearchBlocker(0, nano, sim.Content.Techs["nano_circular"]));
    }

    [Fact]
    public void Nanofactory_upgrades_change_what_it_makes_and_what_it_takes()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.NanofactoryKey);
        sim.GrantTech(0, "nano_assembly");
        sim.GrantTech(0, "nano_circular");
        sim.Give(0, 0, 0, 1000);
        var credits = p.Credits;
        sim.Run(TicksPerMinute);
        Near(144, p.AdvancedMaterials);           // 120 + 20 %
        Near(168 - 60, credits - p.Credits);      // 240 Credits - 30 % (lot 7c), less the 60 of the Centre de gouvernement
    }

    [Fact]
    public void Captive_star_upgrades_change_its_megawatts_and_its_helium_3()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.CaptiveStarKey);
        sim.Give(0, new Cost(0, 0, 0, Helium3: 100));
        sim.Run(2);
        int before = p.EconomyIn(Simulation.Ground).EnergyProduced;
        sim.GrantTech(0, "star_magnets");
        sim.GrantTech(0, "star_frugal");
        var helium = p.Helium3;
        sim.Run(TicksPerMinute);
        Assert.Equal(before + 80, p.EconomyIn(Simulation.Ground).EnergyProduced); // 400 MW + 20 %
        Near(4, helium - p.Helium3);                                             // 6 a minute - 40 %
        // What the tooltip and the selection panel read: the upgraded MW, not the base figure.
        Assert.Equal(480, sim.BuildingEnergy(0, sim.Content.Buildings[GameContent.CaptiveStarKey]));
    }

    [Fact]
    public void Reversible_computing_stops_the_data_center_emissions_and_cuts_its_power()
    {
        var sim = Sandbox();
        var p = sim.Players[0];
        sim.Place(0, GameContent.CaptiveStarKey);
        sim.Place(0, GameContent.DataCenterKey);
        sim.Run(2);
        int consumed = p.EconomyIn(Simulation.Ground).EnergyConsumed;
        long emitted = p.EmittedNanoDeg;
        sim.Run(TicksPerMinute);
        long perMinute = p.EmittedNanoDeg - emitted;
        Assert.True(perMinute > 0);

        sim.GrantTech(0, "data_reversible");
        sim.Run(2);
        Assert.Equal(consumed - 20, p.EconomyIn(Simulation.Ground).EnergyConsumed);
        emitted = p.EmittedNanoDeg;
        sim.Run(TicksPerMinute);
        // What remains is the thermal load of the 200 MW of the unfuelled star, not the Centre de données.
        Assert.InRange(p.EmittedNanoDeg - emitted, perMinute - 3_020_000, perMinute - 2_980_000);
    }

    [Fact]
    public void Dock_upgrades_speed_up_the_cargos()
    {
        long Gathered(string? tech)
        {
            var sim = Simulation.CreateSandbox(2, 64);
            int orbit = sim.SandboxAddOrbit(cargos: 1);
            if (tech != null) sim.GrantTech(0, tech);
            var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == orbit);
            var cargo = sim.UnitsOf(0, GameContent.CargoKey).Single();
            // An asteroid beside the Dock, so that the trips do not hide the gathering pace.
            var rock = sim.SandboxSpawnNode("asteroid", dock.TileX + World.OrbitMapGenerator.DockSize + 2, dock.TileY + 2, orbit)!;
            sim.Run(Minutes(2), Command.Interact(0, [cargo.Id], rock.Id));
            return sim.Players[0].AdvancedMaterials.Raw + cargo.CarryAmount.Raw;
        }
        long plain = Gathered(null), rush = Gathered("dock_rush");
        Assert.True(rush > plain * 115 / 100, $"plain {plain}, rush {rush}");
    }

    [Fact]
    public void An_age_1_match_keeps_its_hash_whatever_the_age_2_techs()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, Scenario = ScenarioCatalog.EndOfAge1.Key });
        ulong before = sim.ComputeHash();
        sim.GrantTech(0, "dock_arms");
        Assert.Equal(before, sim.ComputeHash());
        sim.GrantTech(0, "farm_drip");
        Assert.NotEqual(before, sim.ComputeHash());
    }
}
