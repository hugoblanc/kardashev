using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// M14 of manques-genre.md: a construction site cancelled with its price given back, a queued unit taken out, production in a loop.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// What cancelling this site gives back: its price in proportion of the work left, so all of it before any work and
    /// nothing at the last stroke (rounded down, stock by stock).
    /// </summary>
    public Cost SiteRefund(Entity site)
    {
        var (left, total) = WorkLeft(site);
        return site.SitePaid.Fraction(left, total);
    }

    /// <summary>Share of the work still to do on a site, as raw fixed-point ticks over the whole: (1, 1) when none is needed.</summary>
    private (long Left, long Total) WorkLeft(Entity site)
    {
        long total = Fix.FromInt(BuildingDef(site).BuildTicks).Raw;
        return total <= 0 ? (1, 1) : (System.Math.Min(total, System.Math.Max(0, total - site.BuildProgress.Raw)), total);
    }

    /// <summary>
    /// Whether the player may cancel this entity: an own construction site, unless it is the player's last anchor of its map
    /// (a Centre de gouvernement, a Dock): losing it loses the map, which only the confirmed Delete may do.
    /// </summary>
    public bool CanCancelSite(int player, Entity e) =>
        e.Alive && e.Kind == EntityKind.Building && e.Owner == player && !e.IsComplete
        && (e.DefIndex != _theatres[e.Theatre].AnchorDef || HasOtherAnchor(e));

    private bool HasOtherAnchor(Entity site)
    {
        foreach (var e in _entities)
            if (e.Alive && e.Id != site.Id && e.Owner == site.Owner && e.Kind == EntityKind.Building && e.Theatre == site.Theatre && e.DefIndex == site.DefIndex)
                return true;
        return false;
    }

    /// <summary>
    /// Each site of the command the player may cancel (<see cref="CanCancelSite"/>) is removed at once and refunded
    /// (<see cref="SiteRefund"/>). The event carries the share of the price given back, in percent.
    /// </summary>
    private void ApplyCancelBuild(Command cmd)
    {
        foreach (int id in cmd.Units)
        {
            // Get skips a site already cancelled by this command: an id sent twice is refunded once.
            var site = Get(id);
            if (site == null || !CanCancelSite(cmd.Player, site)) continue;
            var (left, total) = WorkLeft(site);
            _players[cmd.Player].Refund(SiteRefund(site));
            site.SitePaid = Cost.None;
            site.Hp = 0; // removed with the dead at the end of the step; its builders find it gone
            Emit(SimEventType.SiteCancelled, site, cmd.Player, (int)(100 * left / total));
        }
    }

    /// <summary>DefIndex 1 starts the loop on each own building of the command that trains units, 0 stops it.</summary>
    private void ApplySetProductionLoop(Command cmd)
    {
        if (cmd.DefIndex is not (0 or 1)) return;
        foreach (int id in cmd.Units)
        {
            var b = Get(id);
            if (b == null || b.Kind != EntityKind.Building || b.Owner != cmd.Player || Trains(b).Length == 0) continue;
            b.LoopsProduction = cmd.DefIndex == 1;
            if (!b.LoopsProduction) b.LoopWaitingItems.Clear();
        }
    }

    /// <summary>
    /// Takes out queued unit TargetId - 1 (the last one with 0), counting the queue then the loop's waiting units. A queued
    /// unit is refunded what was paid for it; a waiting one was not paid yet. With DefIndex = unit + 1, only if that slot
    /// still holds that unit: a loop shifts its queue each time a unit comes out, and a click must not take out its neighbour.
    /// </summary>
    private void ApplyCancelTrain(Command cmd)
    {
        var b = OwnBuilding(cmd);
        if (b == null) return;
        int queued = b.ProductionItems.Count, total = queued + b.LoopWaitingItems.Count;
        if (total == 0) return;
        int slot = cmd.TargetId > 0 ? cmd.TargetId - 1 : total - 1;
        if (slot >= total) return;
        if (cmd.DefIndex > 0 && (slot < queued ? b.ProductionItems[slot] : b.LoopWaitingItems[slot - queued]) != cmd.DefIndex - 1) return;
        if (slot >= queued)
        {
            b.LoopWaitingItems.RemoveAt(slot - queued);
            return;
        }
        var paid = b.ProductionPaid[slot];
        b.ProductionItems.RemoveAt(slot);
        b.ProductionPaidItems.RemoveAt(slot);
        if (slot == 0) b.ProductionProgress = Fix.Zero;
        _players[cmd.Player].Refund(paid);
    }

    /// <summary>Units in the queue and waiting in the loop: <see cref="MaxQueue"/> at most, so that a loop never grows.</summary>
    public static int QueueLength(Entity b) => b.ProductionItems.Count + b.LoopWaitingItems.Count;

    /// <summary>A unit out of a looping building goes back to the waiting list, to be paid again.</summary>
    private static void LoopBack(Entity b, int unitDef)
    {
        if (b.LoopsProduction) b.LoopWaitingItems.Add(unitDef);
    }

    /// <summary>
    /// The waiting units of a loop join the queue in order, each as soon as the stocks pay for it: the first one that cannot be
    /// paid holds the others, so the loop keeps its order.
    /// </summary>
    private void RefillLoop(Entity b, PlayerState player)
    {
        while (b.LoopWaitingItems.Count > 0)
        {
            var unit = Content.Units[b.LoopWaitingItems[0]];
            var cost = UnitCost(b.Owner, unit);
            if (TrainBlocker(b.Owner, unit) != null || !player.CanAfford(cost)) return;
            player.Pay(cost);
            b.LoopWaitingItems.RemoveAt(0);
            b.ProductionItems.Add(unit.Index);
            b.ProductionPaidItems.Add(cost);
        }
    }
}
