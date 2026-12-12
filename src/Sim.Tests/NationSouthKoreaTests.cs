using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// South Korea (GameContent.Nation.SouthKorea.cs, docs/design/civilisations/south_korea.md): what its buildings train at each
/// age, its nation bonuses, its genius (two Complexes industriels accelerate it, everything the Complexe trains is cheaper,
/// its versions included), the Vaisseau-chantier that repairs a ship while it fires, and the Assouplissement réglementaire that only
/// South Korea researches. The place of its ships in each triangle is in OrbitFleetTests, SolarFleetTests and GalaxyFleetTests.
/// </summary>
public class NationSouthKoreaTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    private static Simulation Bench() =>
        Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("south_korea", 0), new("usa", 1)] });

    [Fact]
    public void South_korea_replaces_one_unit_in_each_yard_from_its_age()
    {
        var c = GameContent.CreateDefault();
        int korea = c.Nations.IndexOf("south_korea");
        Assert.Equal([GameContent.ConnectedInfantryKey, GameContent.SniperKey, GameContent.MedicKey], c.TrainsFor(korea, c.Buildings["barracks"], 1));
        Assert.Contains(GameContent.SpHowitzerKey, c.TrainsFor(korea, c.Buildings["factory"], 1));
        Assert.DoesNotContain("artillery", c.TrainsFor(korea, c.Buildings["factory"], 1));
        Assert.Equal(GameContent.FrigateKey, c.UnitFor(korea, GameContent.FrigateKey, 1));
        Assert.Equal(GameContent.SeriesFrigateKey, c.UnitFor(korea, GameContent.FrigateKey, 2));
        Assert.Equal(GameContent.SyncedSwarmKey, c.UnitFor(korea, GameContent.DroneSwarmKey, 3));
        Assert.Equal(GameContent.YardShipKey, c.UnitFor(korea, GameContent.WorldShipKey, 4));
        Assert.Equal("artillery", c.UnitFor(c.Nations.IndexOf("usa"), "artillery", 1));
    }

    [Fact]
    public void The_nation_trains_its_army_faster_its_datacities_make_more_and_its_farms_less()
    {
        var sim = Bench();
        sim.Run(1);
        var p = sim.Players[0];
        Assert.Equal(110, p.Percent(Stat.MilitaryProductionSpeed));
        Assert.Equal(-10, p.Modifier(Stat.FarmYield));
        Assert.Equal(15, p.BuildingModifier(sim.Content.Buildings.IndexOf(GameContent.DataCenterKey), Stat.BuildingOutput));
        Assert.Equal(100, sim.Players[1].Percent(Stat.MilitaryProductionSpeed));
    }

    [Fact]
    public void Two_industrial_complexes_accelerate_the_genius_who_cheapens_them_and_all_they_train()
    {
        var sim = Bench();
        var genius = sim.GeniusOf(0)!;
        Assert.Equal("south_korea_genius", genius.Key);
        Assert.Equal(GeniusCondition.Buildings, genius.Accelerator);
        Assert.Equal(("factory", 2), (genius.AcceleratorBuilding, genius.AcceleratorCount));
        Assert.Equal(2, genius.SignatureAge);
        Assert.Equal([new Modifier(Stat.CreditsCentiPerSecond, 250)], genius.SignatureModifiers);

        sim.Place(0, "factory");
        sim.Run(1);
        Assert.False(sim.GeniusAccelerated(0));
        sim.Place(0, "factory");
        sim.Run(1);
        Assert.True(sim.GeniusAccelerated(0));

        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        var factory = sim.Content.Buildings["factory"];
        Assert.Equal(factory.Cost.Percent(75), sim.BuildingCost(0, factory));
        Assert.Equal(-5, sim.Players[0].Modifier(Stat.CohesionTarget));
        // Every unit of the Complexe industriel, and the nation's own version of the Artillerie with them.
        foreach (var key in factory.Trains.Append(GameContent.SpHowitzerKey))
            Assert.Equal(sim.Content.Units[key].Cost.Percent(85), sim.UnitCost(0, sim.Content.Units[key]));
        Assert.Equal(sim.Content.Units["infantry"].Cost, sim.UnitCost(0, sim.Content.Units["infantry"]));
        // Signature from age 2 only.
        Assert.Equal(0, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
    }

    [Fact]
    public void The_yard_ship_repairs_a_wounded_ship_of_its_fleet_while_it_fires()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int galaxy = sim.SandboxAddGalaxy(replicators: 0);
        var (x, y) = OpenField(sim, galaxy);
        var yard = sim.SandboxSpawnUnit(GameContent.YardShipKey, 0, At(x, y), galaxy);
        var mate = sim.SandboxSpawnUnit(GameContent.WorldShipKey, 0, At(x, y + 3), galaxy);
        mate.Hp = 400;
        var enemy = sim.SandboxSpawnUnit(GameContent.SentinelKey, 1, At(x + 5, y), galaxy);
        enemy.Stance = UnitStance.Passive;
        sim.Run(Seconds(3) + 1);
        Assert.True(enemy.Hp < sim.MaxHp(enemy), "le Vaisseau-chantier tire");
        Assert.True(mate.Hp >= 400 + 2 * 6, $"il répare en tirant ({mate.Hp})");
        Assert.Equal(sim.MaxHp(yard), yard.Hp);
    }

    [Fact]
    public void The_regulatory_easing_is_researched_by_south_korea_only_and_trades_cohesion_for_business()
    {
        var sim = Bench();
        var tech = sim.Content.Techs[GameContent.RegulatoryEasingTechKey];
        Assert.Equal(EthicsTag.Predatory, tech.Tag);
        sim.Give(0, 0, 0, 1000);
        sim.Give(1, 0, 0, 1000);
        Assert.Equal("Réservée à une autre nation", sim.ResearchBlocker(1, sim.Hq(1), tech));
        Assert.Null(sim.ResearchBlocker(0, sim.Hq(0), tech));
        sim.SandboxGrantTech(0, GameContent.RegulatoryEasingTechKey);
        sim.Run(1);
        Assert.Equal(20, sim.Players[0].Modifier(Stat.BusinessIncome));
        Assert.Equal(-6, sim.Players[0].Modifier(Stat.CohesionTarget));
    }

    /// <summary>A free field of the galaxy, far from the Citadels (the same search as NationRussiaTests).</summary>
    private static (int X, int Y) OpenField(Simulation sim, int galaxy)
    {
        var t = sim.Theatres[galaxy];
        int reach = GameContent.CitadelRange + 10;
        for (int y0 = 4; y0 < t.Map.Height - 8; y0 += 2)
            for (int x0 = 4; x0 < t.Map.Width - 12; x0 += 2)
            {
                bool clear = t.StartZones.All(z => System.Math.Abs(z.AnchorX - x0) > reach || System.Math.Abs(z.AnchorY - y0) > reach);
                for (int yy = y0; clear && yy < y0 + 8; yy++)
                    for (int xx = x0; clear && xx < x0 + 12; xx++)
                        clear = t.Map.InBounds(xx, yy) && !t.Map.IsSlow(xx, yy) && t.Map.CanPlace(xx, yy, 1);
                if (clear) return (x0, y0);
            }
        throw new System.InvalidOperationException("No open field in the galaxy.");
    }
}
