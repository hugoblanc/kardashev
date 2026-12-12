using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Sim.Tests;

/// <summary>Named starting points: the advanced state each one promises, the same for every player, and reproducible.</summary>
public class ScenarioTests
{
    private static Simulation Start(string scenario, ulong seed = 7, GameContent? content = null) =>
        Simulation.Create(new MatchSetup { Seed = seed, Scenario = scenario, MaxAge = ScenarioCatalog.Get(scenario).MinAge }, content);

    private static int Count(Simulation sim, int player, string key) =>
        sim.Entities.Count(e => e.Alive && e.Owner == player &&
                                (e.Kind == EntityKind.Building ? e.IsComplete && sim.BuildingDef(e).Key == key : e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == key));

    [Fact]
    public void Debut_is_the_normal_start()
    {
        var normal = TestUtil.NewMatch(seed: 7);
        var debut = Start("debut");
        Assert.Equal(normal.ComputeHash(), debut.ComputeHash());
    }

    [Fact]
    public void Unknown_scenario_is_refused()
    {
        var ex = Assert.Throws<System.ArgumentException>(() => Start("nope"));
        Assert.Contains("spatial", ex.Message);
    }

    [Fact]
    public void Eco_puts_sixteen_workers_to_work_in_a_built_up_base()
    {
        var sim = Start("eco");
        for (int p = 0; p < 2; p++)
        {
            Assert.Equal(16, Count(sim, p, "worker"));
            Assert.Equal(2, Count(sim, p, "farm"));
            Assert.Equal(1, Count(sim, p, "mine"));
            Assert.Equal(1, Count(sim, p, "business"));
            Assert.All(sim.UnitsOf(p, "worker"), w => Assert.NotEqual(OrderKind.Idle, w.Order));
            Assert.Equal(400, sim.Players[p].Food.ToIntFloor());
        }
        sim.Run(60 * Simulation.TicksPerSecond);
        for (int p = 0; p < 2; p++)
        {
            Assert.True(sim.Players[p].TotalGathered > Fix.FromInt(500), $"player {p} gathered {sim.Players[p].TotalGathered}");
            Assert.True(sim.Players[p].EnergyProduced >= sim.Players[p].EnergyConsumed);
            Assert.True(sim.Players[p].PopUsed <= sim.Players[p].PopCap, $"pop {sim.Players[p].PopUsed}/{sim.Players[p].PopCap}");
        }
    }

    [Fact]
    public void Military_adds_the_army_and_its_buildings()
    {
        var sim = Start("militaire");
        for (int p = 0; p < 2; p++)
        {
            Assert.Equal(1, Count(sim, p, "barracks"));
            Assert.Equal(1, Count(sim, p, "factory"));
            // The nation's versions: Marines for the United States, and beside the Fantassins 40 % of Exosoldiers for China (its bots' share).
            Assert.Equal(8, Count(sim, p, sim.UnitFor(p, "infantry")) + Count(sim, p, GameContent.ExosoldierKey));
            Assert.Equal(2, Count(sim, p, "tank"));
            Assert.Equal(2, Count(sim, p, "drone"));
            Assert.True(sim.Players[p].PopUsed <= sim.Players[p].PopCap, $"pop {sim.Players[p].PopUsed}/{sim.Players[p].PopCap}");
            Assert.True(sim.Players[p].EnergyProduced >= sim.Players[p].EnergyConsumed, $"{sim.Players[p].EnergyProduced}/{sim.Players[p].EnergyConsumed} MW");
        }
    }

    [Fact]
    public void A_nation_that_adds_a_unit_gets_its_share_of_it_in_the_scenario_army()
    {
        var sim = Start("militaire");
        Assert.Equal("china", sim.Players[1].Nation);
        Assert.Equal(3, Count(sim, 1, GameContent.ExosoldierKey)); // 8 x 40 %, rounded
        Assert.Equal(5, Count(sim, 1, "infantry"));
        Assert.Equal(8, Count(sim, 0, GameContent.MarineKey));
        Assert.Equal(0, Count(sim, 0, "infantry"));
    }

    [Fact]
    public void Space_reaches_the_planetary_project_within_minutes()
    {
        var sim = Start("spatial");
        var rules = sim.Content.Rules;
        var launch = sim.Content.Techs["launch"];
        for (int p = 0; p < 2; p++)
        {
            Assert.True(sim.HasCompletedBuilding(p, "spaceport"));
            Assert.True(sim.HasTech(p, "reusable_launchers"));
            Assert.True(sim.GeniusCanBeHosted(p));
            Assert.True(sim.Players[p].EnergyProduced >= rules.RequiredMegawatts, $"{sim.Players[p].EnergyProduced} MW");
            Assert.Equal("Un génie doit être accueilli", sim.PlanetaryBlocker(p));
        }

        // Player 0 hosts the genius and queues three launches: about 90 seconds later the project starts.
        var port = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == "spaceport");
        sim.Run(1, Command.HostGenius(0), Command.Research(0, port.Id, launch.Index), Command.Research(0, port.Id, launch.Index), Command.Research(0, port.Id, launch.Index));
        sim.Run(100 * Simulation.TicksPerSecond);
        Assert.Equal(3, sim.Players[0].Launches);
        Assert.Null(sim.PlanetaryBlocker(0));
        sim.Run(1, Command.StartPlanetaryProject(0, port.Id));
        Assert.True(sim.Players[0].PlanetaryActive, "the stock pays for the project");
        Assert.Equal(PlanetaryPath.Transition, sim.Players[0].PlanetaryPath);
    }

    [Fact]
    public void End_of_age_1_has_the_project_running_and_it_wins()
    {
        var sim = Start("fin-age1");
        for (int p = 0; p < 2; p++)
        {
            Assert.True(sim.Players[p].PlanetaryActive);
            Assert.True(sim.Players[p].GeniusHosted);
            Assert.Equal(3, sim.Players[p].Launches);
        }
        // The first step announces what happened "before" tick 0, so the HUD raises the opponents' alert.
        sim.Step([]);
        for (int p = 0; p < 2; p++)
        {
            Assert.Contains(sim.Events, e => e.Type == SimEventType.PlanetaryProjectStarted && e.B == p);
            Assert.Contains(sim.Events, e => e.Type == SimEventType.GeniusArrived && e.B == p);
        }
        // Without a bot nobody attacks: the countdown runs out after three minutes.
        sim.Run(sim.Content.Rules.PlanetaryTicks + 1);
        Assert.True(sim.IsOver);
        Assert.Equal(VictoryKind.Planetary, sim.Victory);
    }

    [Theory]
    [InlineData("eco")]
    [InlineData("militaire")]
    [InlineData("spatial")]
    [InlineData("fin-age1")]
    public void Both_bases_are_mirror_images(string scenario)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3, 7, 11 })
        {
            var sim = Start(scenario, seed);
            int w = sim.Theatres[Simulation.Ground].Map.Width, h = sim.Theatres[Simulation.Ground].Map.Height;
            string Layout(int player, bool mirrored) => string.Join(";", sim.Entities
                .Where(e => e.Owner == player && e.Kind == EntityKind.Building)
                .Select(e =>
                {
                    int size = sim.BuildingDef(e).Size;
                    return mirrored ? $"{sim.BuildingDef(e).Key}@{w - e.TileX - size},{h - e.TileY - size}" : $"{sim.BuildingDef(e).Key}@{e.TileX},{e.TileY}";
                })
                .OrderBy(s => s, System.StringComparer.Ordinal));
            Assert.Equal(Layout(0, false), Layout(1, true));
        }
    }

    [Fact]
    public void Scenarios_are_deterministic()
    {
        foreach (var scenario in ScenarioCatalog.All)
        {
            var a = Start(scenario.Key, seed: 5);
            var b = Start(scenario.Key, seed: 5);
            Assert.Equal(a.ComputeHash(), b.ComputeHash());
            a.Run(30 * Simulation.TicksPerSecond);
            b.Run(30 * Simulation.TicksPerSecond);
            Assert.Equal(a.ComputeHash(), b.ComputeHash());
        }
    }

    [Fact]
    public void A_richer_content_keeps_its_bigger_stock()
    {
        var sim = Start("eco", content: GameContent.CreateDefault(new Cost(20000, 20000, 20000)));
        Assert.Equal(20000, sim.Players[0].Materials.ToIntFloor());
    }
}
