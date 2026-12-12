using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Repairs the machines back from a fight (M13, Simulation.MachineRepair.cs): a vehicle, artillery piece or drone below
/// <see cref="BelowPercent"/> of its hit points, standing still near the base with no enemy in sight, gets the nearest
/// gatherer, one worker per machine and at most <see cref="MaxRepairers"/> at once, while the Materials allow it beyond the
/// reserve. A worker whose machine leaves the base (a new wave) goes back to the economy, which re-tasks idle workers.
/// </summary>
internal sealed class RepairModule
{
    public const int BelowPercent = 70;
    public const int MaxRepairers = 2;
    /// <summary>The army waits 10 tiles in front of the headquarters (TacticsModule.StagingPoint): this covers it.</summary>
    private const int BaseTiles = 16;
    private const int EnemyClearTiles = 10;
    private const int WorkerReachTiles = 20;

    /// <summary>Workers sent to repair a machine so far, for match summaries.</summary>
    public int Sent { get; private set; }

    public void Think(BotContext c)
    {
        if (c.Hq == null) return;
        int repairing = 0;
        foreach (var w in c.Workers)
        {
            if (w.Order != OrderKind.Repair || c.OnEarth(w.TargetId) is not { Kind: EntityKind.Unit } machine) continue;
            if (!BotContext.Within(machine.Position, c.Hq.Position, BaseTiles + 4)) c.Issue(Command.Stop(c.Player, [w.Id]));
            else repairing++;
        }
        foreach (var m in c.Army)
        {
            if (repairing >= MaxRepairers) return;
            if (!Wants(c, m) || BeingRepaired(c, m)) continue;
            var cost = c.Sim.MachineRepairCost(m);
            if (!c.CanAfford(cost)) return;
            var worker = NearestGatherer(c, m.Position);
            if (worker == null) return;
            c.Issue(Command.Interact(c.Player, [worker.Id], m.Id));
            c.Reserve(cost);
            repairing++;
            Sent++;
        }
    }

    private static bool Wants(BotContext c, Entity m) =>
        m.Order == OrderKind.Idle && c.Sim.NeedsMachineRepair(c.Player, m) && m.Hp * 100 < c.Sim.MaxHp(m) * BelowPercent
        && BotContext.Within(m.Position, c.Hq!.Position, BaseTiles) && !EnemyNear(c, m.Position);

    private static bool EnemyNear(BotContext c, FixVec2 p)
    {
        foreach (var e in c.EnemyArmy) if (BotContext.Within(e.Position, p, EnemyClearTiles)) return true;
        return false;
    }

    private static bool BeingRepaired(BotContext c, Entity m)
    {
        foreach (var w in c.Workers) if (w.Order == OrderKind.Repair && w.TargetId == m.Id) return true;
        return false;
    }

    /// <summary>The nearest gathering worker not ordered yet this think (its cargo waits in its hands).</summary>
    private static Entity? NearestGatherer(BotContext c, FixVec2 p)
    {
        Entity? best = null;
        long bestD = BotContext.Tiles2(WorkerReachTiles);
        foreach (var w in c.Workers)
        {
            if (w.Order != OrderKind.Gather || c.Busy.Contains(w.Id)) continue;
            long d = BotContext.Dist2(w.Position, p);
            if (d < bestD) { bestD = d; best = w; }
        }
        return best;
    }
}
