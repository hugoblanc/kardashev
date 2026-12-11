using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The pace the screens read (Simulation.Pace.cs) is the one the step applies: in an energy deficit, a research gains
/// exactly <see cref="Simulation.ResearchPace"/> per tick, and a unit <see cref="Simulation.ProductionPace"/>.
/// </summary>
public class PaceTests
{
    [Fact]
    public void Research_and_production_advance_at_the_pace_the_screens_read()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.Place(0, "factory");
        sim.Place(0, "factory");
        sim.Give(0, 5000, 5000, 5000);
        var hq = sim.Hq(0);
        var worker = sim.Content.Units[sim.BuildingDef(hq).Trains[0]];
        sim.Run(2, Command.Research(0, hq.Id, sim.TechIndex("solar_learning")), Command.Train(0, hq.Id, worker.Index));
        var ratio = sim.Players[0].EconomyIn(Simulation.Ground).EnergyRatio;
        Assert.True(ratio < Fix.One, $"two factories put the HQ's grid in deficit ({ratio})");
        Assert.Equal(ratio, sim.ResearchPace(hq)); // the sandbox has no nation: no other modifier
        Assert.Equal(ratio, sim.ProductionPace(hq, worker));

        var research = hq.ResearchProgress;
        var production = hq.ProductionProgress;
        sim.Run(1);
        Assert.Equal(research + sim.ResearchPace(hq), hq.ResearchProgress);
        Assert.Equal(production + sim.ProductionPace(hq, worker), hq.ProductionProgress);
    }
}
