using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>Decision 80: a population of 500 on each map from the start, and a whole army of that size obeys one order.</summary>
public class PopulationCapTests
{
    [Fact]
    public void Housing_raises_the_population_up_to_500_and_no_further()
    {
        var sim = Simulation.CreateSandbox(mapSize: 128);
        Assert.Equal(500, sim.Content.PopulationHardCap);
        for (int i = 0; i < 60; i++) Assert.NotNull(sim.SandboxSpawnBuilding("housing", 0, 10 + i % 10 * 3, 30 + i / 10 * 3));
        // 120 MW of housing: four thermal plants keep the grid full, so the barracks trains at its pace.
        for (int i = 0; i < 4; i++) Assert.NotNull(sim.SandboxSpawnBuilding("thermal", 0, 45 + i * 4, 30));
        sim.Run(1);
        Assert.Equal(500, sim.Players[0].PopCap); // 10 for the headquarters and 600 of housing, capped

        for (int i = 0; i < 499; i++) sim.SandboxSpawnUnit("infantry", 0, Spot(i));
        var barracks = sim.SandboxSpawnBuilding("barracks", 0, 60, 60)!;
        var infantry = sim.Content.Units["infantry"];
        sim.Give(0, Each(10_000));
        var events = sim.RunCollect(infantry.TrainTicks * 2 + Seconds(2),
            Command.Train(0, barracks.Id, infantry.Index), Command.Train(0, barracks.Id, infantry.Index));

        Assert.Single(events, e => e.Type == SimEventType.UnitTrained && e.B == 0);
        Assert.Contains(events, e => e.Type == SimEventType.PopulationCapped && e.B == 0);
        Assert.Equal(500, sim.Players[0].PopUsed);
    }

    [Fact]
    public void A_whole_army_at_the_cap_obeys_two_orders_in_one_tick()
    {
        var sim = Simulation.CreateSandbox(mapSize: 128);
        var army = Enumerable.Range(0, sim.Content.PopulationHardCap).Select(i => sim.SandboxSpawnUnit("infantry", 0, Spot(i)).Id).ToArray();

        // A move then a change of mind in the same tick (a double click, a script): the second order must not be dropped.
        sim.Run(1, Command.Move(0, army, new FixVec2(Fix.FromInt(100), Fix.FromInt(100))), Command.Stop(0, army));
        Assert.All(army, id => Assert.Equal(OrderKind.Idle, sim.Get(id)!.Order));

        sim.Run(1, Command.Stop(0, army), Command.AttackMove(0, army, new FixVec2(Fix.FromInt(100), Fix.FromInt(100))));
        Assert.All(army, id => Assert.Equal(OrderKind.AttackMove, sim.Get(id)!.Order));
    }

    private static FixVec2 Spot(int i) => new(Fix.FromInt(10 + i % 40) + Fix.Half, Fix.FromInt(70 + i / 40) + Fix.Half);
}
