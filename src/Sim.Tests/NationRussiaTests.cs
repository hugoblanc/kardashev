using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Russia (docs/design/civilisations/russia.md): what its yards train at each age, the Grenadier's slow grenade that breaks
/// a pack and never reaches a drone, the Lanceur à fragmentation's salvo over a galaxy fleet that stands still, its
/// genius, and the Route maritime du Nord that only Russia researches.
/// </summary>
public class NationRussiaTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    [Fact]
    public void Russia_adds_the_grenadier_and_replaces_one_ship_at_each_later_age()
    {
        var c = GameContent.CreateDefault();
        int russia = c.Nations.IndexOf("russia");
        Assert.Equal(["infantry", "sniper", "medic", GameContent.GrenadierKey], c.TrainsFor(russia, c.Buildings["barracks"], 1));
        Assert.Equal(c.Buildings["factory"].Trains, c.TrainsFor(russia, c.Buildings["factory"], 1));
        Assert.Equal(GameContent.ModularFrigateKey, c.UnitFor(russia, GameContent.FrigateKey, 2));
        Assert.Equal(GameContent.IcebreakerTugKey, c.UnitFor(russia, GameContent.TugKey, 3));
        Assert.Equal(GameContent.FragmentationLauncherKey, c.UnitFor(russia, GameContent.HullBreakerKey, 4));
        Assert.Equal(GameContent.RelativisticLauncherKey, c.UnitFor(russia, GameContent.RelativisticLauncherKey, 4));
        Assert.Equal(GameContent.FrigateKey, c.UnitFor(c.Nations.IndexOf("usa"), GameContent.FrigateKey, 2));
    }

    [Fact]
    public void A_grenade_hurts_every_soldier_of_a_pack_and_a_shell_never_flies_at_a_drone()
    {
        var sim = Simulation.CreateSandbox();
        var grenadier = sim.SandboxSpawnUnit(GameContent.GrenadierKey, 0, At(20, 30));
        var pack = new[] { At(25, 30), At(25, 31), At(26, 30) }.Select(p => sim.SandboxSpawnUnit("infantry", 1, p)).ToArray();
        foreach (var soldier in pack) soldier.Stance = UnitStance.Passive;
        sim.Run(1, Command.Interact(0, [grenadier.Id], pack[0].Id));
        for (int t = 0; t < Seconds(4) && pack.All(s => s.Hp == sim.UnitDef(s).Hp); t++) sim.Step([]);
        Assert.True(pack.Count(s => s.Hp < sim.UnitDef(s).Hp) >= 2, "la grenade doit toucher au moins deux soldats du paquet");

        var air = Simulation.CreateSandbox();
        var gunner = air.SandboxSpawnUnit(GameContent.GrenadierKey, 0, At(20, 30));
        var drone = air.SandboxSpawnUnit("drone", 1, At(24, 30));
        drone.Stance = UnitStance.Passive;
        air.Run(Seconds(6), Command.Interact(0, [gunner.Id], drone.Id));
        Assert.Equal(air.UnitDef(drone).Hp, drone.Hp);
    }

    [Fact]
    public void A_fragmentation_salvo_bursts_over_two_world_ships_that_stand_side_by_side()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int galaxy = sim.SandboxAddGalaxy(replicators: 0);
        var (x, y) = OpenField(sim, galaxy);
        var launcher = sim.SandboxSpawnUnit(GameContent.FragmentationLauncherKey, 0, At(x, y), galaxy);
        var line = new[] { At(x + 6, y), At(x + 6, y + 2) }.Select(p => sim.SandboxSpawnUnit(GameContent.WorldShipKey, 1, p, galaxy)).ToArray();
        foreach (var ship in line) ship.Stance = UnitStance.Passive;
        sim.Run(1, Command.Interact(0, [launcher.Id], line[0].Id));
        for (int t = 0; t < Seconds(6) && line.All(s => s.Hp == sim.UnitDef(s).Hp); t++) sim.Step([]);
        sim.Run(Seconds(1));
        Assert.True(line.All(s => s.Hp < sim.UnitDef(s).Hp), "la salve doit toucher les deux vaisseaux côte à côte");
    }

    [Fact]
    public void The_northern_route_is_researched_by_russia_only_and_turns_the_rent_malus_into_a_bonus()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("russia", 0), new("usa", 1)] });
        var tech = sim.Content.Techs[GameContent.NorthernRouteTechKey];
        Assert.Equal(EthicsTag.Predatory, tech.Tag);
        sim.Give(0, 0, 0, 1000);
        sim.Give(1, 0, 0, 1000);
        Assert.NotNull(sim.ResearchBlocker(1, sim.Hq(1), tech));
        Assert.Null(sim.ResearchBlocker(0, sim.Hq(0), tech));

        sim.Run(1);
        Assert.Equal(-15, sim.Players[0].Modifier(Stat.BusinessIncome));
        Assert.Equal(10, sim.Players[0].Modifier(Stat.FossilOutput));
        sim.SandboxGrantTech(0, GameContent.NorthernRouteTechKey);
        sim.Run(1);
        Assert.Equal(10, sim.Players[0].Modifier(Stat.BusinessIncome));
        Assert.Equal(15, sim.Players[0].Modifier(Stat.Emissions));
        Assert.Equal(-3, sim.Players[0].Modifier(Stat.CohesionTarget));
    }

    [Fact]
    public void Russian_genius_cheapens_the_spaceport_and_its_launches_and_slows_research()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("russia", 0), new("usa", 1)] });
        var genius = sim.GeniusOf(0)!;
        Assert.Equal("russia_genius", genius.Key);
        Assert.Equal(GeniusCondition.HasSpaceport, genius.Accelerator);
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        var spaceport = sim.Content.Buildings["spaceport"];
        Assert.Equal(spaceport.Cost.Percent(80), sim.BuildingCost(0, spaceport));
        Assert.Equal(-5, sim.Players[0].Modifier(Stat.ResearchSpeed));
        Assert.Equal(-15, sim.Players[0].Modifier(Stat.LaunchCost));
        Assert.Equal(0, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
        Assert.True(genius.SignatureLaunches == 3 && genius.SignatureAge == 0);
        Assert.Equal([new Modifier(Stat.CreditsCentiPerSecond, 250), new Modifier(Stat.BuildingOutput, 15, Building: GameContent.DataCenterKey)], genius.SignatureModifiers);
        Assert.Equal([new Modifier(Stat.UnitCost, -15, Unit: GameContent.IcebreakerTugKey), new Modifier(Stat.BuildingCost, -10, Building: GameContent.SwarmSegmentKey)], genius.Age3Modifiers);
    }

    /// <summary>A 12 by 8 tile field of the galaxy, free and out of every nebula, far from the Citadels.</summary>
    private static (int X, int Y) OpenField(Simulation sim, int galaxy)
    {
        var t = sim.Theatres[galaxy];
        int reach = GameContent.CitadelRange + 10;
        for (int y0 = 4; y0 < t.Map.Height - 8; y0 += 2)
            for (int x0 = 4; x0 < t.Map.Width - 12; x0 += 2)
            {
                bool clear = t.StartZones.All(z => System.Math.Abs(z.AnchorX - x0) > reach || System.Math.Abs(z.AnchorY - y0) > reach);
                for (int y = y0; clear && y < y0 + 8; y++)
                    for (int x = x0; clear && x < x0 + 12; x++)
                        clear = t.Map.InBounds(x, y) && !t.Map.IsSlow(x, y) && t.Map.CanPlace(x, y, 1);
                if (clear) return (x0, y0);
            }
        throw new System.InvalidOperationException("No open field in the galaxy.");
    }
}
