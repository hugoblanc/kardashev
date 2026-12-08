using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>Group orders spread the units in a formation around the clicked point.</summary>
public class FormationTests(ITestOutputHelper output)
{
    /// <summary>Centre of a fully walkable square of the given half size, scanning from the map centre.</summary>
    internal static (int X, int Y) OpenArea(Simulation sim, int half)
    {
        int c = sim.Theatres[Simulation.Ground].Map.Width / 2;
        for (int r = 0; r < c - half; r++)
            for (int y = c - r; y <= c + r; y++)
                for (int x = c - r; x <= c + r; x++)
                {
                    bool ok = true;
                    for (int dy = -half; dy <= half && ok; dy++)
                        for (int dx = -half; dx <= half && ok; dx++)
                            ok = sim.Theatres[Simulation.Ground].Map.IsWalkable(x + dx, y + dy);
                    if (ok) return (x, y);
                }
        throw new System.InvalidOperationException("no open area");
    }

    private static List<Entity> SpawnSquad(Simulation sim, string key, int count, FixVec2 at)
    {
        int def = sim.Content.Units.IndexOf(key);
        var list = new List<Entity>();
        for (int i = 0; i < count; i++)
            list.Add(sim.SpawnUnit(def, 0, at + new FixVec2(Fix.Cents(10 * (i % 3)), Fix.Cents(10 * (i / 3))), Simulation.Ground));
        return list;
    }

    private static Fix MinPairDistance(IReadOnlyList<FixVec2> points)
    {
        var min = Fix.MaxValue;
        for (int i = 0; i < points.Count; i++)
            for (int j = i + 1; j < points.Count; j++)
                min = Fix.Min(min, FixVec2.Distance(points[i], points[j]));
        return min;
    }

    [Fact]
    public void A_group_move_ends_in_a_formation_centred_on_the_point()
    {
        var sim = TestUtil.NewMatch();
        var (ox, oy) = OpenArea(sim, 6);
        var squad = SpawnSquad(sim, "infantry", 9, FixVec2.TileCenter(ox - 12, oy));
        var goal = FixVec2.TileCenter(ox, oy);
        sim.Step([Command.Move(0, squad.Select(u => u.Id).ToArray(), goal)]);

        var targets = squad.Select(u => u.TargetPos).ToList();
        Assert.Equal(9, targets.Distinct().Count());
        for (int t = 0; t < 40 * 20 && squad.Any(u => u.Order != OrderKind.Idle); t++) sim.Step([]);
        Assert.All(squad, u => Assert.Equal(OrderKind.Idle, u.Order));

        var positions = squad.Select(u => u.Position).ToList();
        var centroid = positions.Aggregate(FixVec2.Zero, (a, p) => a + p) / positions.Count;
        var spread = MinPairDistance(positions);
        var farthest = positions.Max(p => FixVec2.Distance(p, goal).Raw);
        output.WriteLine($"min distance between two units {spread}, centroid {centroid} for goal {goal}, farthest {Fix.FromRaw(farthest)}");
        Assert.True(spread >= Fix.Cents(60), $"units overlap: {spread}");
        Assert.True(FixVec2.Distance(centroid, goal) <= Fix.Cents(60), "centred on the point");
        Assert.True(Fix.FromRaw(farthest) <= Fix.FromInt(4), "a compact block, not a scatter");
        // Moving along +X: the block is wider (across, Y) than deep (along, X).
        var width = positions.Max(p => p.Y.Raw) - positions.Min(p => p.Y.Raw);
        var depth = positions.Max(p => p.X.Raw) - positions.Min(p => p.X.Raw);
        Assert.True(width > depth, $"rows face the movement: width {Fix.FromRaw(width)} depth {Fix.FromRaw(depth)}");
    }

    [Fact]
    public void Slots_on_blocked_ground_move_to_free_tiles()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var workers = sim.UnitsOf(0, "worker");
        // Clicking the middle of the headquarters: no slot may land inside it.
        sim.Step([Command.Move(0, workers.Select(u => u.Id).ToArray(), hq.Position)]);
        Assert.All(workers, u => Assert.True(sim.Theatres[Simulation.Ground].Map.IsWalkable(u.TargetPos.TileX, u.TargetPos.TileY), $"slot {u.TargetPos} is blocked"));
        Assert.Equal(workers.Count, workers.Select(u => u.TargetPos).Distinct().Count());
    }

    [Fact]
    public void Shift_and_patrol_orders_keep_the_formation()
    {
        var sim = TestUtil.NewMatch();
        var (ox, oy) = OpenArea(sim, 6);
        var squad = SpawnSquad(sim, "infantry", 6, FixVec2.TileCenter(ox - 10, oy));
        var ids = squad.Select(u => u.Id).ToArray();
        sim.Step([Command.Move(0, ids, FixVec2.TileCenter(ox, oy)), Command.AttackMove(0, ids, FixVec2.TileCenter(ox, oy + 8)).AsQueued()]);
        Assert.All(squad, u => Assert.Single(u.OrderQueue));
        Assert.Equal(6, squad.Select(u => u.OrderQueue[0].TargetPos).Distinct().Count());

        sim.Step([Command.Patrol(0, ids, FixVec2.TileCenter(ox + 6, oy))]);
        Assert.All(squad, u => Assert.Equal(OrderKind.Patrol, u.Order));
        Assert.Equal(6, squad.Select(u => u.TargetPos).Distinct().Count());
    }

    [Fact]
    public void A_single_unit_goes_exactly_where_clicked()
    {
        var sim = TestUtil.NewMatch();
        var (ox, oy) = OpenArea(sim, 2);
        var w = sim.UnitsOf(0, "worker")[0];
        var goal = FixVec2.TileCenter(ox, oy);
        sim.Step([Command.Move(0, [w.Id], goal)]);
        Assert.Equal(goal, w.TargetPos);
    }

    [Fact]
    public void No_slot_on_the_far_side_of_a_wall()
    {
        var sim = TestUtil.NewMatch();
        var (ox, oy) = OpenArea(sim, 6);
        // A wall of rock one tile past the goal, across the whole formation.
        for (int y = oy - 6; y <= oy + 6; y++) sim.Theatres[Simulation.Ground].Map.SetTerrain(ox + 1, y, World.Terrain.Rock);
        var squad = SpawnSquad(sim, "infantry", 12, FixVec2.TileCenter(ox - 6, oy));
        sim.Step([Command.Move(0, squad.Select(u => u.Id).ToArray(), FixVec2.TileCenter(ox, oy))]);
        Assert.All(squad, u => Assert.True(u.TargetPos.TileX <= ox, $"slot {u.TargetPos} behind the wall"));
        Assert.Equal(12, squad.Select(u => u.TargetPos).Distinct().Count());
    }

    [Fact]
    public void Repeated_ids_count_once()
    {
        var sim = TestUtil.NewMatch();
        var (ox, oy) = OpenArea(sim, 6);
        var squad = SpawnSquad(sim, "infantry", 2, FixVec2.TileCenter(ox - 6, oy));
        // Within the tick budget (a bigger command is dropped whole, see HostileCommandTests).
        var ids = Enumerable.Repeat(squad[0].Id, Simulation.CommandBudgetPerTick - 10).Append(squad[1].Id).ToArray();
        sim.Step([Command.Move(0, ids, FixVec2.TileCenter(ox, oy))]);
        // Two units, two slots on either side of the goal, as for a clean order.
        Assert.NotEqual(squad[0].TargetPos, squad[1].TargetPos);
        Assert.True(FixVec2.Distance(squad[0].TargetPos + squad[1].TargetPos, FixVec2.TileCenter(ox, oy) * Fix.FromInt(2)) < Fix.Cents(5));
    }
}
