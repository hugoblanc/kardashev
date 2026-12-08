using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>Shift-click queues, patrol, repair and production slot cancel.</summary>
public class OrderQueueTests
{
    private static FixVec2 Tile(int x, int y) => FixVec2.TileCenter(x, y);

    private static (int X, int Y) FreeTile(Simulation sim, Entity near, int dx, int dy)
    {
        for (int r = 0; r < 10; r++)
            if (sim.Theatres[Simulation.Ground].Map.IsWalkable(near.TileX + dx + r, near.TileY + dy)) return (near.TileX + dx + r, near.TileY + dy);
        throw new System.InvalidOperationException("no free tile");
    }

    [Fact]
    public void Queued_moves_are_walked_in_order()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        var a = FreeTile(sim, hq, 7, 0);
        var b = FreeTile(sim, hq, 7, 5);

        sim.Step([Command.Move(0, [w.Id], Tile(a.X, a.Y)), Command.Move(0, [w.Id], Tile(b.X, b.Y)).AsQueued()]);
        Assert.Equal(OrderKind.Move, w.Order);
        Assert.Single(w.OrderQueue);

        bool reachedA = false;
        for (int t = 0; t < 30 * 20 && !(w.Order == OrderKind.Idle && w.OrderQueue.Count == 0); t++)
        {
            sim.Step([]);
            if (w.Position.TileX == a.X && w.Position.TileY == a.Y) reachedA = true;
        }
        Assert.True(reachedA, "passes through the first waypoint");
        Assert.Equal((b.X, b.Y), (w.Position.TileX, w.Position.TileY));
    }

    [Fact]
    public void A_direct_order_clears_the_queue_and_stop_too()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        var a = FreeTile(sim, hq, 7, 0);
        sim.Step([Command.Move(0, [w.Id], Tile(a.X, a.Y)), Command.Move(0, [w.Id], Tile(a.X, a.Y + 3)).AsQueued(), Command.Move(0, [w.Id], Tile(a.X, a.Y + 5)).AsQueued()]);
        Assert.Equal(2, w.OrderQueue.Count);
        sim.Step([Command.Move(0, [w.Id], Tile(a.X + 1, a.Y))]);
        Assert.Empty(w.OrderQueue);
        sim.Step([Command.Move(0, [w.Id], Tile(a.X, a.Y + 3)).AsQueued()]);
        sim.Step([Command.Stop(0, [w.Id])]);
        Assert.Empty(w.OrderQueue);
        Assert.Equal(OrderKind.Idle, w.Order);
    }

    [Fact]
    public void Queued_order_on_an_idle_unit_starts_at_once_and_gathering_gives_way()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var ore = sim.NearestNode(w, "ore");
        var a = FreeTile(sim, sim.Hq(0), -4, 6);
        sim.Step([Command.Interact(0, [w.Id], ore.Id).AsQueued()]);
        Assert.Equal(OrderKind.Gather, w.Order);
        sim.Step([Command.Move(0, [w.Id], Tile(a.X, a.Y)).AsQueued()]);
        Assert.Equal(OrderKind.Move, w.Order);
        Assert.Empty(w.OrderQueue);
    }

    [Fact]
    public void Shift_placed_sites_are_built_one_after_the_other()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        int housing = sim.Content.Buildings.IndexOf("housing");
        int x = hq.TileX + 7, y1 = hq.TileY, y2 = hq.TileY + 4;
        Assert.True(sim.CanPlaceBuilding(Simulation.Ground, housing, x, y1) && sim.CanPlaceBuilding(Simulation.Ground, housing, x, y2));

        sim.Step([Command.Build(0, [w.Id], housing, x, y1).AsQueued(), Command.Build(0, [w.Id], housing, x, y2).AsQueued()]);
        var sites = sim.Entities.Where(e => e.Kind == EntityKind.Building && e.Owner == 0 && !e.IsComplete).ToList();
        Assert.Equal(2, sites.Count);
        Assert.Equal(sites[0].Id, w.TargetId);
        Assert.Single(w.OrderQueue);

        for (int t = 0; t < 90 * 20 && !sites.All(s => s.IsComplete); t++) sim.Step([]);
        Assert.All(sites, s => Assert.True(s.IsComplete));
        Assert.Empty(w.OrderQueue);
    }

    [Fact]
    public void Queued_gather_after_building_a_site()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        var ore = sim.NearestNode(w, "ore");
        int housing = sim.Content.Buildings.IndexOf("housing");
        sim.Step([Command.Build(0, [w.Id], housing, hq.TileX + 7, hq.TileY), Command.Interact(0, [w.Id], ore.Id).AsQueued()]);
        for (int t = 0; t < 60 * 20 && w.Order != OrderKind.Gather; t++) sim.Step([]);
        Assert.Equal(OrderKind.Gather, w.Order);
        Assert.Equal(ore.Id, w.GatherTargetId);
    }

    [Fact]
    public void A_queued_gather_closes_the_plan_instead_of_blocking_it()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        var ore = sim.NearestNode(w, "ore");
        var a = FreeTile(sim, hq, 7, 0);
        sim.Step([Command.Move(0, [w.Id], Tile(a.X, a.Y)), Command.Interact(0, [w.Id], ore.Id).AsQueued(), Command.Move(0, [w.Id], Tile(a.X, a.Y + 3)).AsQueued()]);
        Assert.Equal(2, w.OrderQueue.Count);
        for (int t = 0; t < 30 * 20 && w.Order != OrderKind.Gather; t++) sim.Step([]);
        Assert.Equal(OrderKind.Gather, w.Order);
        Assert.Empty(w.OrderQueue);
        // A new shift order is not stuck behind the endless gathering: it starts at once.
        sim.Step([Command.Move(0, [w.Id], Tile(a.X, a.Y + 3)).AsQueued()]);
        Assert.Equal(OrderKind.Move, w.Order);
    }

    [Fact]
    public void A_loaded_worker_drops_cargo_at_a_damaged_headquarters_instead_of_repairing()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        var ore = sim.NearestNode(w, "ore");
        sim.Step([Command.Interact(0, [w.Id], ore.Id)]);
        for (int t = 0; t < 60 * 20 && w.CarryAmount < Fix.FromInt(3); t++) sim.Step([]);
        hq.Hp -= 200;
        sim.Step([Command.Interact(0, [w.Id], hq.Id)]);
        Assert.Equal(OrderKind.ReturnCargo, w.Order);
    }

    [Fact]
    public void Patrol_goes_back_and_forth()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var start = (w.Position.TileX, w.Position.TileY);
        var a = FreeTile(sim, sim.Hq(0), 7, 0);
        sim.Step([Command.Patrol(0, [w.Id], Tile(a.X, a.Y))]);
        bool reachedA = false, back = false;
        for (int t = 0; t < 60 * 20 && !back; t++)
        {
            sim.Step([]);
            var p = (w.Position.TileX, w.Position.TileY);
            if (p == (a.X, a.Y)) reachedA = true;
            else if (reachedA && p == start) back = true;
        }
        Assert.True(reachedA && back, $"patrol {reachedA} {back}");
        Assert.Equal(OrderKind.Patrol, w.Order);
    }

    [Fact]
    public void Worker_repairs_a_damaged_building_for_materials()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var hq = sim.Hq(0);
        int max = sim.BuildingDef(hq).Hp;
        hq.Hp = max - 300;
        var before = sim.Players[0].Materials;
        sim.Step([Command.Interact(0, [w.Id], hq.Id)]);
        Assert.Equal(OrderKind.Repair, w.Order);
        for (int t = 0; t < 40 * 20 && w.Order == OrderKind.Repair; t++) sim.Step([]);
        Assert.Equal(max, hq.Hp);
        Assert.Equal(OrderKind.Idle, w.Order);
        Assert.True(sim.Players[0].Materials < before, "repair costs materials");
    }

    [Fact]
    public void Cancel_a_given_production_slot()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        int worker = sim.Content.Units.IndexOf("worker");
        sim.Step([Command.Train(0, hq.Id, worker), Command.Train(0, hq.Id, worker), Command.Train(0, hq.Id, worker)]);
        Assert.Equal(3, hq.ProductionQueue.Count);
        var food = sim.Players[0].Food;
        sim.Step([Command.CancelTrainAt(0, hq.Id, 0)]);
        Assert.Equal(2, hq.ProductionQueue.Count);
        Assert.True(hq.ProductionProgress <= Fix.One);
        Assert.True(sim.Players[0].Food > food);
        sim.Step([Command.CancelTrainAt(0, hq.Id, 7)]);
        Assert.Equal(2, hq.ProductionQueue.Count);
    }

    [Fact]
    public void Queued_flag_survives_serialization()
    {
        var cmds = new[] { Command.Move(0, [1, 2], Tile(3, 4)).AsQueued(), Command.Patrol(1, [5], Tile(6, 7)), Command.CancelTrainAt(0, 9, 2) };
        var back = Command.Deserialize(Command.Serialize(cmds));
        Assert.True(back[0].Queued);
        Assert.False(back[1].Queued);
        Assert.Equal(CommandType.Patrol, back[1].Type);
        Assert.Equal(3, back[2].TargetId);
    }
}
