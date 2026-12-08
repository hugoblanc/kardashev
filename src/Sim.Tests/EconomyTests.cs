using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

public class EconomyTests(ITestOutputHelper output)
{
    [Fact]
    public void Worker_gathers_and_returns_cargo_to_headquarters()
    {
        var sim = TestUtil.NewMatch();
        var worker = sim.UnitsOf(0, "worker")[0];
        var ore = sim.NearestNode(worker, "ore");
        var before = sim.Players[0].Materials;

        sim.Step([Command.Interact(0, [worker.Id], ore.Id)]);
        for (int t = 0; t < 60 * 20; t++)
        {
            sim.Step([]);
            if (t % 40 == 0) output.WriteLine($"t={t} {worker.Order} pos={worker.Position} carry={worker.CarryAmount} target={worker.TargetId} path={worker.Path.Count}/{worker.PathIndex}");
        }

        Assert.True(sim.Players[0].Materials > before, $"materials {before} -> {sim.Players[0].Materials}");
    }
}

public class ConstructionTests(ITestOutputHelper output)
{
    [Fact]
    public void Worker_builds_a_farm_then_farms_it()
    {
        var sim = TestUtil.NewMatch();
        var worker = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        int farm = sim.Content.Buildings.IndexOf("farm");
        int x = hq.TileX + 6, y = hq.TileY;
        Assert.True(sim.CanPlaceBuilding(Simulation.Ground, farm, x, y));

        sim.Step([Command.Build(0, [worker.Id], farm, x, y)]);
        var site = sim.Entities.Last(e => e.Kind == EntityKind.Building);
        for (int t = 0; t < 40 * 20; t++)
        {
            sim.Step([]);
            if (t % 50 == 0) output.WriteLine($"t={t} {worker.Order} pos={worker.Position} target={worker.TargetId} path={worker.Path.Count}/{worker.PathIndex} site={site.BuildProgress}/{site.IsComplete}");
        }
        Assert.True(site.IsComplete);
        Assert.Equal(OrderKind.Gather, worker.Order);
        Assert.True(sim.Players[0].Food > Math.Fix.FromInt(300));
    }
}

public class CombatReactionTests
{
    [Fact]
    public void Idle_soldiers_fight_back_and_call_nearby_allies()
    {
        var sim = TestUtil.NewMatch();
        int infantry = sim.Content.Units.IndexOf("infantry");
        int artillery = sim.Content.Units.IndexOf("artillery");
        var spot = new Math.FixVec2(Math.Fix.FromInt(48), Math.Fix.FromInt(48));
        var victim = sim.SpawnUnit(infantry, 0, spot, Simulation.Ground);
        var buddy = sim.SpawnUnit(infantry, 0, spot + new Math.FixVec2(Math.Fix.FromInt(2), Math.Fix.Zero), Simulation.Ground);
        // Artillery shoots from 10 tiles away, beyond infantry sight (7).
        var shooter = sim.SpawnUnit(artillery, 1, spot + new Math.FixVec2(Math.Fix.FromInt(10), Math.Fix.Zero), Simulation.Ground);
        sim.Step([Command.Interact(1, [shooter.Id], victim.Id)]);
        for (int t = 0; t < 20 * 5 && victim.Order == OrderKind.Idle; t++) sim.Step([]);

        Assert.Equal(OrderKind.Attack, victim.Order);
        Assert.Equal(shooter.Id, victim.TargetId);
        Assert.Equal(shooter.Id, buddy.TargetId);
    }
}
