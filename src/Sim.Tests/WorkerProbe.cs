using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>Measurement only (before / after numbers for the report), not a check.</summary>
public class WorkerProbe(ITestOutputHelper output)
{
    [Theory]
    [InlineData(5)] [InlineData(10)]
    public void Probe_lumberjacks(int count)
    {
        long maxOnOne = 0, trees = 0, overlapTicks = 0, dropPairs = 0, workTicks = 0, crowdedWorkTicks = 0;
        Fix deepest = Fix.Zero, gathered = Fix.Zero; int logged = 0; long sameWay = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var sim = TestUtil.NewMatch(seed);
            var workers = sim.UnitsOf(0, "worker").Take(count).ToList();
            int worker = sim.Content.Units.IndexOf("worker");
            while (workers.Count < count) workers.Add(sim.SpawnUnit(worker, 0, workers[0].Position));
            var tree = sim.NearestNode(workers[0], "forest");
            sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), tree.Id)]);
            var worked = new HashSet<int>();
            var hq = sim.Hq(0);
            for (int t = 0; t < 180 * 20; t++)
            {
                sim.Step([]);
                var at = workers.Where(w => w.Order == OrderKind.Gather && w.Path.Count == 0 && sim.Get(w.TargetId) is { } s && sim.InRange(w, sim.UnitDef(w).Radius, s, Fix.Cents(35))).ToList();
                foreach (var g in at.GroupBy(w => w.TargetId)) { worked.Add(g.Key); maxOnOne = System.Math.Max(maxOnOne, g.Count()); }
                workTicks += at.Count;
                crowdedWorkTicks += at.GroupBy(w => w.TargetId).Where(g => g.Count() > 2).Sum(g => g.Count());
                foreach (var w in workers)
                    foreach (var n in sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && FixVec2.DistanceSquared(e.Position, w.Position) < Fix.FromInt(4)))
                    {
                        var depth = sim.UnitDef(w).Radius - Fix.Sqrt(sim.DistanceToEdgeSquared(w.Position, n));
                        if (depth <= Fix.Zero) continue;
                        overlapTicks++;
                        if (count == 10 && depth > Fix.Cents(5) && logged++ < 12) output.WriteLine($"s{seed} t={t} #{w.Id} {w.Order} pos={w.Position} node={n.TileX},{n.TileY} path={string.Join(' ', w.Path.Select(q => $"{q.X},{q.Y}"))} idx={w.PathIndex} spot={w.WorkSpot}");
                        if (depth > deepest) deepest = depth;
                        break;
                    }
                var near = workers.Where(w => sim.InRange(w, sim.UnitDef(w).Radius, hq, Fix.FromInt(2))).ToList();
                for (int i = 0; i < near.Count; i++)
                    for (int j = i + 1; j < near.Count; j++)
                        if (FixVec2.Distance(near[i].Position, near[j].Position) < Fix.Cents(40)) { dropPairs++; if (near[i].Order == OrderKind.ReturnCargo && near[j].Order == OrderKind.ReturnCargo) sameWay++; }
            }
            trees += worked.Count;
            gathered += sim.Players[0].TotalGathered;
        }
        output.WriteLine($"{count} lumberjacks, 5 seeds x 180 s: trees worked {trees / 5.0:0.0} per match, max on one tree {maxOnOne}, " +
                         $"worker-ticks on a tree with 3+ workers {crowdedWorkTicks}/{workTicks}, worker-ticks overlapping a node {overlapTicks} (deepest {deepest}), " +
                         $"stacked pair-ticks near the HQ {dropPairs} (both carrying {sameWay}), wood {gathered / 5}");
    }

    [Fact]
    public void Probe_exhaustion()
    {
        long sharedAfter = 0, idle = 0; int dbg = 0;
        Fix gathered = Fix.Zero;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var sim = TestUtil.NewMatch(seed);
            var workers = sim.UnitsOf(0, "worker").Take(5).ToList();
            foreach (var n in sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && sim.NodeDef(e).Key == "forest")) n.Amount = 40;
            var tree = sim.NearestNode(workers[0], "forest");
            sim.Step([Command.Interact(0, workers.Select(w => w.Id).ToArray(), tree.Id)]);
            for (int t = 0; t < 240 * 20; t++)
            {
                sim.Step([]);
                var at = workers.Where(w => w.Order == OrderKind.Gather && w.Path.Count == 0 && sim.Get(w.TargetId) is { } s && sim.InRange(w, sim.UnitDef(w).Radius, s, Fix.Cents(35))).ToList();
                sharedAfter += at.GroupBy(w => w.TargetId).Where(g => g.Count() > 2).Sum(g => g.Count());
                idle += workers.Count(w => w.Order == OrderKind.Idle);
                foreach (var w in workers.Where(w => w.Order == OrderKind.Idle))
                    if (dbg++ < 6)
                        output.WriteLine($"s{seed} t={t} #{w.Id} idle pos={w.Position} carry={w.CarryAmount} src={w.GatherSourcePos} def={w.GatherSourceDef} trees12={sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.DefIndex == w.GatherSourceDef && FixVec2.DistanceSquared(e.Position, w.GatherSourcePos) <= Fix.FromInt(144))}");
            }
            gathered += sim.Players[0].TotalGathered;
        }
        output.WriteLine($"exhaustion (trees of 40 wood), 5 seeds x 240 s: worker-ticks on a tree with 3+ workers {sharedAfter}, idle worker-ticks {idle}, wood {gathered / 5}");
    }
}
