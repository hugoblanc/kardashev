using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Opposite corners must be worth the same: any fixed scan order or off-by-one in the start
/// layout showed up as one corner winning almost every bot mirror match.
/// </summary>
public class FairnessTests
{
    [Fact]
    public void Headquarters_sit_at_the_same_distance_from_their_resources()
    {
        var sim = TestUtil.NewMatch(seed: 11);
        Fix NearestOre(int player)
        {
            var hq = sim.Hq(player);
            return sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && sim.NodeDef(e).Key == "ore")
                      .Min(e => sim.DistanceToEdgeSquared(e.Position, hq));
        }
        Assert.Equal(NearestOre(0), NearestOre(1));
        // The two HQ footprints are point mirrors of each other through the map centre.
        var a = sim.Hq(0); var b = sim.Hq(1);
        Assert.Equal(sim.Theatres[Simulation.Ground].Map.Width, (a.Position + b.Position).X.ToIntFloor());
    }

    [Fact]
    public void Work_spots_are_mirrored_between_the_two_corners()
    {
        var sim = TestUtil.NewMatch(seed: 11);
        int worker = sim.Content.Units.IndexOf("worker");
        var mirror = FixVec2.FromInts(sim.Theatres[Simulation.Ground].Map.Width, sim.Theatres[Simulation.Ground].Map.Height);
        var ore0 = sim.NearestNode(sim.Hq(0), "ore");
        var ore1 = sim.NearestNode(sim.Hq(1), "ore");
        Assert.Equal(mirror, ore0.Position + ore1.Position);
        // Two workers on the node's diagonal: the first takes the corner spot, and the second then
        // ties between the two spots beside it. The tie must not be settled by a scan direction.
        var units = new System.Collections.Generic.List<(Entity A, Entity B)>();
        foreach (var d in new[] { 3, 4 })
        {
            var offset = new FixVec2(Fix.FromInt(-d), Fix.FromInt(d));
            var a = sim.SpawnUnit(worker, 0, ore0.Position + offset, Simulation.Ground);
            var b = sim.SpawnUnit(worker, 1, mirror - a.Position, Simulation.Ground);
            sim.Step([Command.Interact(0, [a.Id], ore0.Id), Command.Interact(1, [b.Id], ore1.Id)]);
            units.Add((a, b));
        }
        Assert.NotEqual(units[0].A.WorkSpot, units[1].A.WorkSpot);
        foreach (var (a, b) in units)
            Assert.True(FixVec2.Distance(mirror, a.WorkSpot + b.WorkSpot) < Fix.Cents(1), $"{a.WorkSpot} vs {b.WorkSpot}");
    }

    [Fact]
    public void Starting_workers_stand_on_distinct_tiles()
    {
        var sim = TestUtil.NewMatch();
        foreach (int p in new[] { 0, 1 })
        {
            var workers = sim.UnitsOf(p, "worker");
            Assert.Equal(workers.Count, workers.Select(w => (w.Position.TileX, w.Position.TileY)).Distinct().Count());
        }
    }

    [Fact]
    public void Units_appear_on_the_side_facing_the_map_centre()
    {
        var sim = TestUtil.NewMatch();
        foreach (int p in new[] { 0, 1 })
        {
            var hq = sim.Hq(p);
            var centre = FixVec2.FromInts(sim.Theatres[Simulation.Ground].Map.Width / 2, sim.Theatres[Simulation.Ground].Map.Height / 2);
            var worker = sim.UnitsOf(p, "worker")[0];
            Assert.True(FixVec2.DistanceSquared(worker.Position, centre) < FixVec2.DistanceSquared(hq.Position, centre));
        }
    }

    [Fact]
    public void Stuck_unit_is_moved_to_the_nearest_free_tile()
    {
        var sim = Simulation.CreateSandbox();
        Assert.NotNull(sim.SandboxSpawnBuilding("barracks", 0, 30, 30)); // tiles 30..32
        // Inside the footprint, next to its right edge: the nearest free tile is (33, 31), while a
        // top-left-first scan would have picked a tile above the building.
        var u = sim.SandboxSpawnUnit("infantry", 0, new FixVec2(Fix.Cents(3295), Fix.Cents(3150)));
        sim.Step([]);
        Assert.Equal(33, u.Position.TileX);
        Assert.Equal(31, u.Position.TileY);
    }

    [Fact]
    public void A_crowd_ordered_to_one_point_does_not_jam_in_single_file()
    {
        var sim = Simulation.CreateSandbox();
        var ids = new int[30];
        for (int i = 0; i < ids.Length; i++)
            ids[i] = sim.SandboxSpawnUnit("tank", 0, new FixVec2(Fix.FromInt(12 + i % 6), Fix.FromInt(24 + i / 6))).Id;
        var goal = new FixVec2(Fix.FromInt(48), Fix.FromInt(30));
        sim.Run(40 * Simulation.TicksPerSecond, Command.Move(0, ids, goal));
        // Each tank has its own slot of the formation around the goal: it must have reached it.
        foreach (int id in ids)
        {
            var u = sim.Get(id)!;
            Assert.True(FixVec2.Distance(u.TargetPos, goal) < Fix.FromInt(7), $"slot of unit {id} far from the goal: {u.TargetPos}");
            Assert.True(FixVec2.Distance(u.Position, u.TargetPos) < Fix.Cents(150), $"unit {id} stuck at {u.Position}, slot {u.TargetPos}");
        }
    }
}
