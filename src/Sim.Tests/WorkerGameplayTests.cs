using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>Workers: moving on to the next node, auto-gathering after building a drop-off, gather spots.</summary>
public class WorkerGameplayTests(ITestOutputHelper output)
{
    [Fact]
    public void A_lumberjack_moves_on_to_the_next_tree_when_his_tree_is_exhausted()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var tree = sim.NearestNode(w, "forest");
        tree.Amount = 4;
        sim.Step([Command.Interact(0, [w.Id], tree.Id)]);
        for (int t = 0; t < 60 * 20 && tree.Alive; t++) sim.Step([]);
        Assert.False(tree.Alive, "the tree is cut down");

        var before = sim.Players[0].TotalGathered;
        for (int t = 0; t < 60 * 20; t++) sim.Step([]);
        output.WriteLine($"{w.Order} target={w.TargetId} gathered {before} -> {sim.Players[0].TotalGathered}");
        Assert.True(w.Order is OrderKind.Gather or OrderKind.ReturnCargo, $"still working, not {w.Order}");
        Assert.NotEqual(tree.Id, w.GatherTargetId);
        Assert.Equal("forest", sim.NodeDef(sim.Get(w.GatherTargetId)!).Key);
        Assert.True(sim.Players[0].TotalGathered > before + Fix.FromInt(10), "keeps bringing wood back");
    }

    /// <summary>
    /// Four workers on one ore node: each must work from its own spot around it (no stacking), and
    /// the group must not lose throughput doing so. Measured before the fix: every worker stood on
    /// the same point, overlapping during 100% of the gathering ticks.
    /// </summary>
    [Fact]
    public void Workers_on_one_node_spread_around_it()
    {
        var sim = TestUtil.NewMatch();
        var workers = sim.UnitsOf(0, "worker").Take(4).ToList();
        var ore = sim.NearestNode(workers[0], "ore");
        sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), ore.Id)]);

        int gatheringTicks = 0, stackedTicks = 0;
        for (int t = 0; t < 120 * 20; t++)
        {
            sim.Step([]);
            var working = workers.Where(w => w.Order == OrderKind.Gather && w.Path.Count == 0 && sim.InRange(w, sim.UnitDef(w).Radius, ore, Fix.Cents(35))).ToList();
            if (working.Count < 2) continue;
            gatheringTicks++;
            bool stacked = false;
            for (int i = 0; i < working.Count; i++)
                for (int j = i + 1; j < working.Count; j++)
                    if (FixVec2.Distance(working[i].Position, working[j].Position) < Fix.Cents(50)) stacked = true;
            if (stacked) stackedTicks++;
        }
        var gathered = sim.Players[0].TotalGathered;
        output.WriteLine($"gathered in 120 s: {gathered}, ticks with 2+ workers at work: {gatheringTicks}, of which stacked: {stackedTicks}");
        Assert.True(gatheringTicks > 0);
        Assert.Equal(0, stackedTicks);
        // Same throughput as when they stacked (281 in 120 s): the spots cost no trip time.
        Assert.True(gathered >= Fix.FromInt(270), $"throughput {gathered}");
    }

    private static (int X, int Y) SpotNextTo(Simulation sim, Entity node, int buildingDef)
    {
        int size = sim.Content.Buildings[buildingDef].Size;
        for (int r = 1; r <= 4; r++)
            for (int y = node.TileY - r - size + 1; y <= node.TileY + r; y++)
                for (int x = node.TileX - r - size + 1; x <= node.TileX + r; x++)
                    if (sim.CanPlaceBuilding(Simulation.Ground, buildingDef, x, y)) return (x, y);
        throw new System.InvalidOperationException("no room next to the node");
    }

    [Fact]
    public void The_builder_of_a_mine_starts_mining_the_nearest_ore()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var ore = sim.NearestNode(sim.Hq(0), "ore");
        int mine = sim.Content.Buildings.IndexOf("mine");
        var (x, y) = SpotNextTo(sim, ore, mine);
        sim.Step([Command.Build(0, [w.Id], mine, x, y)]);
        var site = sim.Entities.Last(e => e.Kind == EntityKind.Building);
        for (int t = 0; t < 60 * 20 && !site.IsComplete; t++) sim.Step([]);
        Assert.True(site.IsComplete);
        sim.Step([]);
        Assert.Equal(OrderKind.Gather, w.Order);
        var node = sim.Get(w.GatherTargetId)!;
        Assert.Equal("ore", sim.NodeDef(node).Key);
        Assert.True(sim.DistanceToEdgeSquared(node.Position, site) <= Fix.FromInt(36), "an ore node next to the mine");
    }

    [Fact]
    public void The_builder_of_a_house_stays_idle_and_a_queued_order_wins_over_auto_gathering()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var workers = sim.UnitsOf(0, "worker");
        var (a, b) = (workers[0], workers[1]);
        var ore = sim.NearestNode(hq, "ore");
        int mine = sim.Content.Buildings.IndexOf("mine");
        int housing = sim.Content.Buildings.IndexOf("housing");
        var (mx, my) = SpotNextTo(sim, ore, mine);
        var after = FixVec2.TileCenter(hq.TileX + 2, hq.TileY + 6);
        sim.Step([
            Command.Build(0, [a.Id], housing, hq.TileX + 7, hq.TileY),
            Command.Build(0, [b.Id], mine, mx, my),
            Command.Move(0, [b.Id], after).AsQueued(),
        ]);
        for (int t = 0; t < 60 * 20 && (a.Order == OrderKind.Build || b.Order == OrderKind.Build); t++) sim.Step([]);
        sim.Step([]);
        Assert.Equal(OrderKind.Idle, a.Order);
        Assert.Equal(OrderKind.Move, b.Order);
    }

    [Fact]
    public void Builders_spread_around_a_site()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var workers = sim.UnitsOf(0, "worker").Take(4).ToList();
        int barracks = sim.Content.Buildings.IndexOf("barracks");
        sim.Step([Command.Build(0, workers.Select(w => w.Id).ToArray(), barracks, hq.TileX + 6, hq.TileY)]);
        var site = sim.Entities.Last(e => e.Kind == EntityKind.Building);
        for (int t = 0; t < 5 * 20; t++) sim.Step([]);
        Assert.False(site.IsComplete);
        output.WriteLine($"site {site} complete={site.IsComplete} " + string.Join(" ", workers.Select(w => $"{w.Order}@{w.Position}")));
        Assert.All(workers, w => Assert.Equal(OrderKind.Build, w.Order));
        var spots = workers.Select(w => w.WorkSpot).ToList();
        Assert.Equal(4, spots.Distinct().Count());
        for (int i = 0; i < 4; i++)
            for (int j = i + 1; j < 4; j++)
                Assert.True(FixVec2.Distance(workers[i].Position, workers[j].Position) >= Fix.Cents(50), "builders stand apart");
    }

    [Fact]
    public void Idle_workers_do_not_stay_stacked()
    {
        var sim = TestUtil.NewMatch();
        var workers = sim.UnitsOf(0, "worker").Take(2).ToList();
        var spot = workers[0].Position;
        workers[1].Position = spot;
        for (int t = 0; t < 2 * 20; t++) sim.Step([]);
        Assert.True(FixVec2.Distance(workers[0].Position, workers[1].Position) >= Fix.Cents(50));
    }

    [Fact]
    public void A_damaged_farm_is_repaired_then_farmed()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var w = sim.UnitsOf(0, "worker")[0];
        int farmDef = sim.Content.Buildings.IndexOf("farm");
        var farm = sim.SpawnBuilding(farmDef, 0, hq.TileX + 6, hq.TileY, complete: true, Simulation.Ground);
        int max = sim.BuildingDef(farm).Hp;
        farm.Hp = max / 2;
        var materials = sim.Players[0].Materials;
        sim.Step([Command.Interact(0, [w.Id], farm.Id)]);
        Assert.Equal(OrderKind.Repair, w.Order);
        for (int t = 0; t < 60 * 20 && w.Order == OrderKind.Repair; t++) sim.Step([]);
        Assert.Equal(max, farm.Hp);
        Assert.True(sim.Players[0].Materials < materials, "repair costs materials");
        Assert.Equal(OrderKind.Gather, w.Order);
        Assert.Equal(farm.Id, w.TargetId);
    }

    [Fact]
    public void Repair_stops_when_materials_run_out()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var w = sim.UnitsOf(0, "worker")[0];
        hq.Hp = sim.BuildingDef(hq).Hp / 2;
        sim.Players[0].Materials = Fix.Zero;
        sim.Step([Command.Interact(0, [w.Id], hq.Id)]);
        for (int t = 0; t < 20 * 20 && w.Order == OrderKind.Repair; t++) sim.Step([]);
        Assert.Equal(OrderKind.Idle, w.Order);
        Assert.Equal(sim.BuildingDef(hq).Hp / 2, hq.Hp);
    }

    [Fact]
    public void A_second_lumberjack_is_not_stuck_when_the_next_tree_was_walled_in_by_the_fallen_one()
    {
        var sim = TestUtil.NewMatch();
        var (x, y) = FormationTests.OpenArea(sim, 5);
        int forest = sim.Content.Nodes.IndexOf("forest");
        int ore = sim.Content.Nodes.IndexOf("ore");
        // T is walled in by rocks of ore, except on the side of D: once D falls, its tile is T's only free side.
        var t = sim.SpawnNode(forest, x + 1, y, Simulation.Ground);
        foreach (var (dx, dy) in new[] { (2, -1), (2, 0), (2, 1), (1, -1), (1, 1), (0, -1), (0, 1) }) sim.SpawnNode(ore, x + dx, y + dy, Simulation.Ground);
        var d = sim.SpawnNode(forest, x, y, Simulation.Ground);
        d.Amount = 1;
        int worker = sim.Content.Units.IndexOf("worker");
        var a = sim.SpawnUnit(worker, 0, FixVec2.TileCenter(x - 1, y), Simulation.Ground);
        var b = sim.SpawnUnit(worker, 0, FixVec2.TileCenter(x - 1, y), Simulation.Ground);
        sim.Step([Command.Interact(0, [a.Id, b.Id], d.Id)]);
        for (int i = 0; i < 10 * 20; i++) sim.Step([]);
        Assert.False(d.Alive);
        // From then on, each of the two must keep bringing wood back (a stuck one stays in Gather).
        int tripsA = 0, tripsB = 0;
        for (int i = 0; i < 60 * 20; i++)
        {
            bool wasA = a.Order == OrderKind.ReturnCargo, wasB = b.Order == OrderKind.ReturnCargo;
            sim.Step([]);
            if (!wasA && a.Order == OrderKind.ReturnCargo) tripsA++;
            if (!wasB && b.Order == OrderKind.ReturnCargo) tripsB++;
        }
        output.WriteLine($"trips: {tripsA} and {tripsB}");
        Assert.True(tripsA >= 2 && tripsB >= 2, $"trips: {tripsA} and {tripsB}");
    }

    [Fact]
    public void A_damaged_farm_without_materials_to_repair_it_is_still_farmed()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var w = sim.UnitsOf(0, "worker")[0];
        int farmDef = sim.Content.Buildings.IndexOf("farm");
        var farm = sim.SpawnBuilding(farmDef, 0, hq.TileX + 6, hq.TileY, complete: true, Simulation.Ground);
        farm.Hp = sim.BuildingDef(farm).Hp - 1;
        sim.Players[0].Materials = Fix.Zero;
        sim.Step([Command.Interact(0, [w.Id], farm.Id)]);
        for (int t = 0; t < 30 * 20; t++) sim.Step([]);
        Assert.True(w.Order is OrderKind.Gather or OrderKind.ReturnCargo, $"{w.Order}");
        Assert.Equal(farm.Id, w.GatherTargetId);
    }
}
