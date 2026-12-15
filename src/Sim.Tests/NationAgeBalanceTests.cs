using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The levers of the balancing of ages 2 to 4 (14/12/2026, docs/design/civilisations/): genius effects that start with its
/// signature (launches, 30 workers or age 2), so at the very end of age 1 at the earliest, or at age 3.
/// </summary>
public class NationAgeBalanceTests
{
    [Theory]
    [InlineData("nigeria", 3, 15)]
    [InlineData("russia", 3, 15)]
    [InlineData("france", 3, 15)]
    [InlineData("japan", 2, 10)]
    public void Its_data_centres_compute_more_once_its_genius_launches_are_done(string nation, int launches, int percent)
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new(nation, 0), new("usa", 1)] });
        int dataCenter = sim.Content.Buildings.IndexOf(GameContent.DataCenterKey);
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        sim.Players[0].Launches = launches - 1;
        sim.Run(1);
        Assert.Equal(0, sim.Players[0].BuildingModifier(dataCenter, Stat.BuildingOutput));
        sim.Players[0].Launches = launches;
        sim.Run(1);
        Assert.Equal(percent, sim.Players[0].BuildingModifier(dataCenter, Stat.BuildingOutput));
        Assert.Equal(0, sim.Players[1].BuildingModifier(dataCenter, Stat.BuildingOutput));
    }

    [Fact]
    public void The_indian_monopoly_costs_cohesion_from_thirty_workers()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("india", 0), new("usa", 1)] });
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.Equal(5, sim.Players[0].Modifier(Stat.CohesionTarget));
        sim.Players[0].PeakWorkers = 30;
        sim.Run(1);
        Assert.Equal(0, sim.Players[0].Modifier(Stat.CohesionTarget));
        Assert.Equal(250, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
    }

    [Fact]
    public void The_brazilian_summit_costs_cohesion_from_age_2()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        Host(sim, 0, "brazil");
        sim.Run(1);
        Assert.Equal(5, sim.Players[0].Modifier(Stat.CohesionTarget));
        sim.SandboxCompletePlanetary(0);
        sim.Run(1);
        Assert.Equal(3, sim.Players[0].Modifier(Stat.CohesionTarget));
    }

    [Fact]
    public void The_nigerian_cement_stops_at_the_swarm_segments_at_age_3()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.SandboxAddSolar(swarms: 0);
        Host(sim, 0, "nigeria");
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        var forge = sim.Content.Buildings[GameContent.StellarForgeKey];
        sim.SandboxCompletePlanetary(0);
        sim.Run(1);
        Assert.Equal(segment.Cost.Percent(90), sim.BuildingCost(0, segment));
        sim.SandboxCompletePetal(0);
        sim.Run(1);
        Assert.Equal(segment.Cost, sim.BuildingCost(0, segment));
        Assert.Equal(forge.Cost.Percent(90), sim.BuildingCost(0, forge));
    }

    private static void Host(Simulation sim, int player, string nation)
    {
        var p = sim.Players[player];
        p.NationIndex = sim.Content.Nations[nation].Index;
        p.GeniusHosted = true;
        p.GeniusHostedTick = sim.Tick;
    }
}
