using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Hugo, after a real match: "send them to chop wood and they walk into the trees, all on the same tree,
/// they don't spread out enough". A group spreads over nearby nodes (two per tree, three per ore node),
/// workers stand at the edge of what they gather, and carriers do not pile up at the drop-off.
/// </summary>
public class WorkerSpreadTests(ITestOutputHelper output)
{
    /// <summary>Workers gathering right now, by node: at work, on their spot, in reach.</summary>
    private static List<IGrouping<int, Entity>> AtWork(Simulation sim, IEnumerable<Entity> workers) =>
        workers.Where(w => w.Order == OrderKind.Gather && w.Path.Count == 0 && sim.Get(w.TargetId) is { } s
                           && sim.InRange(w, sim.UnitDef(w).Radius, s, Fix.Cents(35)))
               .GroupBy(w => w.TargetId).ToList();

    private static List<Entity> Spawn(Simulation sim, int count, FixVec2 at)
    {
        int worker = sim.Content.Units.IndexOf("worker");
        return Enumerable.Range(0, count).Select(_ => sim.SpawnUnit(worker, 0, at)).ToList();
    }

    /// <summary>How deep a worker's body goes into the nearest resource node (0 when clear).</summary>
    private static Fix DepthInNode(Simulation sim, Entity w)
    {
        var deepest = Fix.Zero;
        foreach (var n in sim.Entities)
        {
            if (!n.Alive || n.Kind != EntityKind.ResourceNode || FixVec2.DistanceSquared(n.Position, w.Position) > Fix.FromInt(4)) continue;
            var depth = sim.UnitDef(w).Radius - Fix.Sqrt(sim.DistanceToEdgeSquared(w.Position, n));
            if (depth > deepest) deepest = depth;
        }
        return deepest;
    }

    /// <summary>Measured before the fix (5 seeds): all five on one tree, 3 trees worked per match on average.</summary>
    [Fact]
    public void Five_lumberjacks_sent_to_one_tree_spread_two_per_tree_around_it()
    {
        var sim = TestUtil.NewMatch();
        var workers = sim.UnitsOf(0, "worker").Take(5).ToList();
        var tree = sim.NearestNode(workers[0], "forest");
        sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), tree.Id)]);
        var worked = new HashSet<int>();
        int most = 0;
        for (int t = 0; t < 40 * 20; t++)
        {
            sim.Step([]);
            foreach (var g in AtWork(sim, workers)) { worked.Add(g.Key); most = System.Math.Max(most, g.Count()); }
        }
        var farthest = worked.Max(id => FixVec2.Distance(sim.Get(id)?.Position ?? tree.Position, tree.Position));
        output.WriteLine($"trees worked {worked.Count}, most on one tree {most}, farthest from the clicked tree {farthest}");
        Assert.True(most <= 2, $"{most} workers on one tree");
        Assert.True(worked.Count >= 3, $"only {worked.Count} trees for five workers");
        Assert.Contains(tree.Id, worked);
        Assert.True(farthest <= Fix.FromInt(4), $"a worker went {farthest} tiles away from the clicked tree");
    }

    [Fact]
    public void A_worker_sent_to_a_full_tree_takes_the_nearest_tree_with_room()
    {
        var sim = TestUtil.NewMatch();
        var (x, y) = FormationTests.OpenArea(sim, 6);
        int forest = sim.Content.Nodes.IndexOf("forest");
        var clicked = sim.SpawnNode(forest, x, y);
        var near = sim.SpawnNode(forest, x + 3, y);
        var far = sim.SpawnNode(forest, x - 5, y);
        var workers = Spawn(sim, 5, FixVec2.TileCenter(x, y + 4));
        sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), clicked.Id)]);
        var targets = workers.Select(w => w.TargetId).ToList();
        output.WriteLine(string.Join(" ", targets));
        Assert.Equal(2, targets.Count(id => id == clicked.Id));
        Assert.Equal(2, targets.Count(id => id == near.Id));
        Assert.Equal(1, targets.Count(id => id == far.Id));
    }

    [Fact]
    public void Miners_spread_three_per_ore_node()
    {
        var sim = TestUtil.NewMatch();
        var workers = sim.UnitsOf(0, "worker").Take(5).Concat(Spawn(sim, 2, sim.UnitsOf(0, "worker")[0].Position)).ToList();
        var ore = sim.NearestNode(workers[0], "ore");
        sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), ore.Id)]);
        var worked = new HashSet<int>();
        int most = 0;
        for (int t = 0; t < 40 * 20; t++)
        {
            sim.Step([]);
            foreach (var g in AtWork(sim, workers)) { worked.Add(g.Key); most = System.Math.Max(most, g.Count()); }
        }
        output.WriteLine($"ore nodes worked {worked.Count}, most on one node {most}");
        Assert.True(most <= 3, $"{most} miners on one node");
        Assert.True(worked.Count >= 3, $"only {worked.Count} nodes for seven miners");
    }

    /// <summary>Measured before the fix (10 lumberjacks, 5 seeds, 180 s): bodies 0.27 tile deep into trees, 11 159 worker-ticks.</summary>
    [Fact]
    public void Workers_never_walk_or_stand_inside_a_tree_or_an_ore_node()
    {
        var sim = TestUtil.NewMatch(3);
        var start = sim.UnitsOf(0, "worker");
        var lumberjacks = start.Take(3).Concat(Spawn(sim, 7, start[0].Position)).ToList();
        var miners = start.Skip(3).Concat(Spawn(sim, 4, start[0].Position)).ToList();
        sim.Step([
            Command.Interact(0, lumberjacks.Select(w => w.Id).ToArray(), sim.NearestNode(start[0], "forest").Id),
            Command.Interact(0, miners.Select(w => w.Id).ToArray(), sim.NearestNode(start[0], "ore").Id),
        ]);
        var deepest = Fix.Zero;
        for (int t = 0; t < 150 * 20; t++)
        {
            sim.Step([]);
            foreach (var w in lumberjacks.Concat(miners)) deepest = Fix.Max(deepest, DepthInNode(sim, w));
        }
        output.WriteLine($"deepest into a node: {deepest} (body radius {sim.UnitDef(start[0]).Radius}), gathered {sim.Players[0].TotalGathered}");
        // A corner may be grazed by a hair, never entered.
        Assert.True(deepest <= Fix.Cents(3), $"a worker went {deepest} into a node");
    }

    /// <summary>Measured before the fix (5 seeds, 240 s): 55 168 worker-ticks on a tree with three or more workers.</summary>
    [Fact]
    public void When_trees_fall_their_lumberjacks_move_on_without_crowding_one_tree()
    {
        var sim = TestUtil.NewMatch();
        var workers = sim.UnitsOf(0, "worker").Take(5).Concat(Spawn(sim, 1, sim.UnitsOf(0, "worker")[0].Position)).ToList();
        foreach (var n in sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && sim.NodeDef(e).Key == "forest")) n.Amount = 30;
        var tree = sim.NearestNode(workers[0], "forest");
        int treesBefore = sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.ResourceNode);
        sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), tree.Id)]);
        int most = 0, idle = 0;
        for (int t = 0; t < 150 * 20; t++)
        {
            sim.Step([]);
            foreach (var g in AtWork(sim, workers)) most = System.Math.Max(most, g.Count());
            idle += workers.Count(w => w.Order == OrderKind.Idle);
        }
        int felled = treesBefore - sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.ResourceNode);
        output.WriteLine($"trees felled {felled}, most on one tree {most}, idle worker-ticks {idle}, gathered {sim.Players[0].TotalGathered}");
        Assert.True(felled >= 8, $"only {felled} trees felled");
        Assert.True(most <= 2, $"{most} workers on one tree");
        Assert.Equal(0, idle);
    }

    /// <summary>
    /// Ten lumberjacks bring wood to the headquarters: carriers head for different spots along its wall
    /// instead of piling on one point. Measured before the fix: 704 pair-ticks of two carriers less than
    /// 0.4 tile apart near the headquarters (5 seeds, 180 s), against 42 after.
    /// </summary>
    [Fact]
    public void Carriers_fan_out_along_the_drop_off_wall()
    {
        var sim = TestUtil.NewMatch();
        var start = sim.UnitsOf(0, "worker");
        var workers = start.Concat(Spawn(sim, 10 - start.Count, start[0].Position)).ToList();
        var hq = sim.Hq(0);
        sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), sim.NearestNode(workers[0], "forest").Id)]);
        var dropSpots = new HashSet<FixVec2>();
        int stacked = 0;
        for (int t = 0; t < 180 * 20; t++)
        {
            sim.Step([]);
            var carriers = workers.Where(w => w.Order == OrderKind.ReturnCargo && sim.InRange(w, sim.UnitDef(w).Radius, hq, Fix.FromInt(2))).ToList();
            foreach (var c in carriers) dropSpots.Add(c.DropSpot);
            for (int i = 0; i < carriers.Count; i++)
                for (int j = i + 1; j < carriers.Count; j++)
                    if (FixVec2.Distance(carriers[i].Position, carriers[j].Position) < Fix.Cents(40)) stacked++;
        }
        output.WriteLine($"drop spots used {dropSpots.Count}, stacked carrier pair-ticks {stacked}, gathered {sim.Players[0].TotalGathered}");
        Assert.True(dropSpots.Count >= 3, $"only {dropSpots.Count} drop spots");
        Assert.True(stacked <= 40, $"{stacked} stacked pair-ticks");
    }

    /// <summary>
    /// The same orders given in both corners must bring in the same wood and metal: spreading, spots and
    /// drop spots must favour neither corner (the starts are point mirrors of each other).
    /// </summary>
    [Theory]
    [InlineData(7UL)]
    [InlineData(11UL)]
    public void Both_corners_gather_the_same_with_the_same_orders(ulong seed)
    {
        var sim = TestUtil.NewMatch(seed);
        var orders = new System.Collections.Generic.List<Command>();
        foreach (int p in new[] { 0, 1 })
        {
            var start = sim.UnitsOf(p, "worker");
            var hq = sim.Hq(p);
            int worker = sim.Content.Units.IndexOf("worker");
            var extra = Enumerable.Range(0, 5).Select(_ => sim.SpawnUnitNear(worker, p, hq)).ToList();
            orders.Add(Command.Interact(p, start.Select(w => w.Id).ToArray(), sim.NearestNode(hq, "forest").Id));
            orders.Add(Command.Interact(p, extra.Select(w => w.Id).ToArray(), sim.NearestNode(hq, "ore").Id));
        }
        sim.Run(240 * 20, orders.ToArray());
        var g0 = sim.Players[0].TotalGathered;
        var g1 = sim.Players[1].TotalGathered;
        output.WriteLine($"seed {seed}: corner 0 {g0}, corner 1 {g1}");
        Assert.True(Fix.Abs(g0 - g1) * 100 <= Fix.Max(g0, g1), $"corner 0 {g0} vs corner 1 {g1}");
    }

    /// <summary>
    /// A worker pushed against a tree (by passing units) must walk out to its spot. Found in bot matches:
    /// such a worker took itself for walled in and stood there for the rest of the game.
    /// </summary>
    [Fact]
    public void A_worker_pushed_against_a_tree_walks_out_to_its_spot()
    {
        var sim = TestUtil.NewMatch();
        var (x, y) = FormationTests.OpenArea(sim, 4);
        int forest = sim.Content.Nodes.IndexOf("forest");
        sim.SpawnNode(forest, x, y + 1);
        var tree = sim.SpawnNode(forest, x + 1, y);
        var w = Spawn(sim, 1, new FixVec2(Fix.FromInt(x) + Fix.Cents(70), Fix.FromInt(y + 1) - Fix.Cents(5)))[0];
        sim.Step([Command.Interact(0, [w.Id], tree.Id)]);
        for (int t = 0; t < 5 * 20; t++) sim.Step([]);
        Assert.True(w.CarryAmount > Fix.One, $"{w.Order} at {w.Position}, spot {w.WorkSpot}, carrying {w.CarryAmount}");
        Assert.True(DepthInNode(sim, w) <= Fix.Cents(1), $"still {DepthInNode(sim, w)} into a tree");
    }

    /// <summary>Skipping a waypoint early (crowd fluidity) must not cut through the corner of a tree.</summary>
    [Fact]
    public void A_unit_turning_around_a_tree_does_not_cut_through_its_corner()
    {
        var sim = TestUtil.NewMatch();
        var (x, y) = FormationTests.OpenArea(sim, 4);
        int forest = sim.Content.Nodes.IndexOf("forest");
        sim.SpawnNode(forest, x, y);
        sim.SpawnNode(forest, x, y - 1);
        var w = Spawn(sim, 1, FixVec2.TileCenter(x - 1, y - 1))[0];
        sim.Step([Command.Move(0, [w.Id], FixVec2.TileCenter(x + 1, y + 1))]);
        var deepest = Fix.Zero;
        for (int t = 0; t < 10 * 20 && w.Order == OrderKind.Move; t++)
        {
            sim.Step([]);
            deepest = Fix.Max(deepest, DepthInNode(sim, w));
        }
        Assert.Equal(OrderKind.Idle, w.Order);
        Assert.True(deepest <= Fix.Cents(1), $"cut {deepest} into the tree");
    }
}
