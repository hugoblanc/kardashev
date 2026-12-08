using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>A remote player can send any bytes: what it sends must not cost the other machines more than a bounded amount.</summary>
public class HostileCommandTests
{
    [Fact]
    public void A_flood_of_commands_is_cut_at_the_tick_budget()
    {
        var sim = TestUtil.NewMatch();
        var worker = sim.UnitsOf(0, "worker")[0];
        var other = sim.UnitsOf(1, "worker")[0];
        int cost = 1 + 1;
        var flood = Enumerable.Range(0, 3 * Simulation.CommandBudgetPerTick / cost)
            .Select(i => Command.Move(0, [worker.Id], new FixVec2(Fix.FromInt(10 + i % 40), Fix.FromInt(20))))
            .Append(Command.Move(1, [other.Id], new FixVec2(Fix.FromInt(30), Fix.FromInt(30))))
            .ToList();

        sim.Step(flood);

        int lastApplied = Simulation.CommandBudgetPerTick / cost - 1;
        Assert.Equal(Fix.FromInt(10 + lastApplied % 40), worker.TargetPos.X);
        Assert.Equal(Fix.FromInt(30), other.TargetPos.X); // the other player's budget is its own
    }

    /// <summary>What the commands that pass the budget cost: one path search per unit ordered, no more.</summary>
    [Fact]
    public void A_flood_costs_at_most_one_path_search_per_budget_point()
    {
        var sim = TestUtil.NewMatch();
        var worker = sim.UnitsOf(0, "worker")[0];
        var flood = Enumerable.Range(0, 5000)
            .Select(i => Command.Move(0, [worker.Id], new FixVec2(Fix.FromInt(10 + i % 70), Fix.FromInt(20 + i % 50))))
            .ToList();
        long before = sim.PathStats.Searches;

        sim.Step(flood);

        Assert.InRange(sim.PathStats.Searches - before, 1, Simulation.CommandBudgetPerTick / 2 + sim.Entities.Count(e => e.Kind == EntityKind.Unit));
    }

    [Fact]
    public void A_unit_named_many_times_in_one_command_is_ordered_once()
    {
        var sim = TestUtil.NewMatch();
        var worker = sim.UnitsOf(0, "worker")[0];
        var node = sim.NearestNode(worker, "ore");
        var ids = Enumerable.Repeat(worker.Id, Simulation.CommandBudgetPerTick / 2).ToArray();
        sim.Step([Command.Move(0, [worker.Id], new FixVec2(Fix.FromInt(48), Fix.FromInt(48)))]);

        sim.Step([Command.Interact(0, ids, node.Id).AsQueued()]);

        Assert.Equal(OrderKind.Move, worker.Order);
        Assert.Single(worker.OrderQueue);
    }
}
