using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The Portals of the galaxy (lot 6d of plan-technique-age4.md; design-age4-galactique.md, section 5.3; decision 111). All
/// the complete Portals of a player on one map are linked, and an order that sends far (move, attack-move, patrol, attack,
/// a walk to an entity, a rally point) goes through them by itself when that is shorter, as a gate opens for its owner.
/// The pair (entry, exit) is chosen once per order, from the centre of the group and by straight distances: the walk to the
/// entry, the transit counted as the slowest unit's walk in that time, the walk from the exit; on a tie, the lowest Ids.
/// Each unit keeps one path search, to the entry. At the entry a unit leaves the world for the transit: out of the entity
/// list like a sheltered unit, so that nothing sees, hits, pushes or orders it, with its order kept; it comes out beside
/// the exit, or the entry if the exit fell meanwhile, or where it went in if both fell. A Portal that falls before a unit
/// reaches it sends it on another way. Only its owner's Portals serve (open Portals for allies are V2), never across maps.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Units inside a Portal, in the order they went in: out of <see cref="Entities"/> until they come out.</summary>
    public IReadOnlyList<Entity> InTransit => _inTransit;
    private readonly List<Entity> _inTransit = new();

    /// <summary>Whether this player's unit is inside a Portal: the client keeps it selected.</summary>
    public bool IsInTransit(int id, int player) => _inTransit.Exists(u => u.Id == id && u.Owner == player);

    /// <summary>How far beyond the edge of its entry a unit goes in.</summary>
    private static readonly Fix PortalReach = Fix.Cents(60);

    /// <summary>The entry and the exit an order goes through.</summary>
    public readonly record struct PortalRoute(Entity Entry, Entity Exit);

    /// <summary>The choice made once for a whole order: a route, or straight (<see cref="Route"/> null).</summary>
    private readonly record struct RouteChoice(PortalRoute? Route);

    public int TransitTicks => Content.PortalTransitSeconds * TicksPerSecond;

    /// <summary>The transit of this player's units, its upgrades counted (Transit rapide, lot 6e); at least one tick.</summary>
    public int TransitTicksOf(int player) => System.Math.Max(1, TransitTicks * _players[player].Percent(Stat.PortalTransit) / 100);

    /// <summary>A complete, standing Portal of this player: a node of its network.</summary>
    public bool IsOpenPortal(Entity? e, int player) =>
        e is { Alive: true, Kind: EntityKind.Building, IsComplete: true } && e.Owner == player && BuildingDef(e).Key == GameContent.PortalKey;

    /// <summary>The player's network on this map, in Id order; empty on a map where no Portal stands.</summary>
    public List<Entity> OpenPortals(int player, int theatre)
    {
        var portals = new List<Entity>();
        var def = Content.Buildings[GameContent.PortalKey];
        if (_theatres[theatre].Def.Key != def.Theatre) return portals;
        foreach (var e in _entities)
            if (e.DefIndex == def.Index && e.Kind == EntityKind.Building && e.Owner == player && e.Theatre == theatre && IsOpenPortal(e, player))
                portals.Add(e);
        return portals;
    }

    /// <summary>The route the unit is on, while it walks to its entry; null when it goes straight.</summary>
    public PortalRoute? RouteOf(Entity u) =>
        u.PortalEntry != 0 && Get(u.PortalEntry) is { } entry && Get(u.PortalExit) is { } exit ? new PortalRoute(entry, exit) : null;

    /// <summary>
    /// The best pair of the player's Portals from <paramref name="from"/> to <paramref name="goal"/>, or null when going
    /// straight is no longer. The transit counts as the distance <paramref name="speed"/> covers in that time.
    /// </summary>
    public PortalRoute? ChooseRoute(int player, int theatre, FixVec2 from, FixVec2 goal, Fix speed)
    {
        var portals = OpenPortals(player, theatre);
        if (portals.Count < 2) return null;
        int n = portals.Count;
        var toEntry = new Fix[n];
        var fromExit = new Fix[n];
        for (int i = 0; i < n; i++)
        {
            toEntry[i] = FixVec2.Distance(from, portals[i].Position);
            fromExit[i] = FixVec2.Distance(portals[i].Position, goal);
        }
        var transit = speed * TransitTicksOf(player);
        var best = FixVec2.Distance(from, goal);
        PortalRoute? route = null;
        // Strictly shorter only, in Id order: a tie goes straight, then to the lowest entry, then to the lowest exit.
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (i == j) continue;
                var cost = toEntry[i] + transit + fromExit[j];
                if (cost < best) { best = cost; route = new PortalRoute(portals[i], portals[j]); }
            }
        return route;
    }

    /// <summary>One choice for a whole order, from the centre of the group, at the pace of its slowest unit.</summary>
    private RouteChoice GroupRoute(List<Entity> units, FixVec2 goal)
    {
        if (units.Count == 0) return new RouteChoice(null);
        var centre = FixVec2.Zero;
        var slowest = Fix.MaxValue;
        foreach (var u in units)
        {
            centre += u.Position;
            slowest = Fix.Min(slowest, UnitDef(u).Speed);
        }
        return new RouteChoice(ChooseRoute(units[0].Owner, units[0].Theatre, centre / units.Count, goal, slowest));
    }

    private PortalRoute? UnitRoute(Entity u, FixVec2 goal) => ChooseRoute(u.Owner, u.Theatre, u.Position, goal, UnitDef(u).Speed);

    /// <summary>Sets the unit off toward its goal: through the route's entry, or by a path straight to the goal.</summary>
    private void GoTo(Entity u, FixVec2 goal, int ignoreOccupant, PortalRoute? route)
    {
        if (route is { } r)
        {
            u.PortalEntry = r.Entry.Id;
            u.PortalExit = r.Exit.Id;
            RequestPath(u, r.Entry.Position, r.Entry.Id);
            return;
        }
        u.PortalEntry = 0;
        u.PortalExit = 0;
        RequestPath(u, goal, ignoreOccupant);
    }

    /// <summary>
    /// After a fight on the way, the walk takes up again: to the entry while on a route, else to the goal. A chase leaves
    /// a path to the enemy; a fresh one to a far goal would be a long search for nothing.
    /// </summary>
    private void ResumeWalk(Entity u)
    {
        if (u.PortalEntry != 0 && Get(u.PortalEntry) is { } entry) RequestPath(u, entry.Position, entry.Id);
        else RequestPath(u, u.TargetPos, 0);
    }

    /// <summary>The order's goal and the entity it may walk into: the target of an attack, else the point.</summary>
    private (FixVec2 Goal, int Ignore)? OrderGoal(Entity u)
    {
        if (u.Order != OrderKind.Attack) return (u.TargetPos, 0);
        return Get(u.TargetId) is { } t ? (t.Position, t.Id) : null;
    }

    /// <summary>The route was cut or the unit came out elsewhere: the trip is chosen again from where it stands.</summary>
    private void Reroute(Entity u)
    {
        u.PortalEntry = 0;
        u.PortalExit = 0;
        if (u.Order == OrderKind.Idle || OrderGoal(u) is not { } g) { ResetOrderKeepCargo(u); return; }
        GoTo(u, g.Goal, g.Ignore, UnitRoute(u, g.Goal));
    }

    /// <summary>
    /// The unit's tick while it is on a route: it walks to its entry and goes in. False when the order runs its own logic
    /// this tick instead: a fight on the way (an attack-move or a patrol meets an enemy, an attack has its target in reach),
    /// or the route is gone.
    /// </summary>
    private bool WalkToPortal(Entity u, UnitDef def)
    {
        if (u.Order is not (OrderKind.Move or OrderKind.AttackMove or OrderKind.Patrol or OrderKind.Attack)) { u.PortalEntry = 0; u.PortalExit = 0; return false; }
        var entry = Get(u.PortalEntry);
        if (!IsOpenPortal(entry, u.Owner) || !IsOpenPortal(Get(u.PortalExit), u.Owner))
        {
            // Cut before the unit got there (design, section 5.3): through what is left, or straight.
            Reroute(u);
            entry = Get(u.PortalEntry);
            if (entry == null) return false;
        }
        if (u.Order is OrderKind.AttackMove or OrderKind.Patrol && def.Damage > 0)
        {
            if (u.TargetId != 0)
            {
                if (Get(u.TargetId) != null) return false;
                u.TargetId = 0;
                u.Path.Clear();
                u.PathIndex = 0;
            }
            if ((Tick + u.Id) % AcquireIntervalTicks == 0 && FindNearestEnemy(u, Fix.FromInt(def.SightTiles), shooter: def) is { } enemy)
            {
                u.TargetId = enemy.Id;
                return false;
            }
        }
        if (u.Order == OrderKind.Attack && (Get(u.TargetId) is not { } target || InRange(u, def.Radius, target, ReachOf(u, def.Range, target))))
            return false;
        if (InRange(u, def.Radius, entry!, PortalReach))
        {
            EnterPortal(u, entry!);
            return true;
        }
        if (u.PathIndex >= u.Path.Count && u.RepathCooldown == 0)
        {
            RequestPath(u, entry!.Position, entry.Id);
            u.RepathCooldown = ChaseRepathTicks;
        }
        FollowPath(u, def, entry!.Position);
        return true;
    }

    /// <summary>The unit goes in: it leaves the world at the end of the tick (<see cref="MoveIntoPortals"/>), not dead.</summary>
    private void EnterPortal(Entity u, Entity entry)
    {
        u.TransitTicks = TransitTicksOf(u.Owner);
        u.Path.Clear();
        u.PathIndex = 0;
        Emit(SimEventType.PortalEntered, u, entry.Id, u.PortalExit);
    }

    /// <summary>The units that went in this tick leave the entity list, still alive; the dead stay for <see cref="CleanupDead"/>.</summary>
    private void MoveIntoPortals()
    {
        // Units only: a TransitTicks on anything else can only come from a crafted save, and is ignored.
        static bool GoesIn(Entity e) => e.TransitTicks > 0 && e.Alive && e.Kind == EntityKind.Unit;
        bool any = false;
        foreach (var e in _entities)
        {
            if (!GoesIn(e)) continue;
            any = true;
            _inTransit.Add(e);
            _byId.Remove(e.Id);
        }
        if (any) _entities.RemoveAll(GoesIn);
    }

    /// <summary>Before the units move: those whose transit is over come back into the world, beside the exit.</summary>
    private void UpdateTransits()
    {
        if (_inTransit.Count == 0) return;
        bool any = false;
        foreach (var u in _inTransit)
            if (--u.TransitTicks == 0) { ComeOut(u); any = true; }
        if (any) _inTransit.RemoveAll(u => u.TransitTicks == 0);
    }

    private void ComeOut(Entity u)
    {
        var exit = Get(u.PortalExit);
        var entry = Get(u.PortalEntry);
        var at = IsOpenPortal(exit, u.Owner) ? exit : IsOpenPortal(entry, u.Owner) ? entry : null;
        var toward = OrderGoal(u)?.Goal;
        // Both fell during the transit: it comes out where it went in, beside the ruin of the entry.
        if (at != null)
        {
            var (x, y) = FindFreeTileAround(at, toward);
            u.Position = FixVec2.TileCenter(x, y);
        }
        u.Post = u.Position;
        int index = _entities.BinarySearch(u, IdOrder.Instance);
        _entities.Insert(~index, u);
        _byId.Add(u.Id, u);
        Emit(SimEventType.PortalExited, u, at?.Id ?? 0);
        if (at != null && at == exit)
        {
            u.PortalEntry = 0;
            u.PortalExit = 0;
            if (u.Order != OrderKind.Idle && OrderGoal(u) is { } g) RequestPath(u, g.Goal, g.Ignore);
            else ResetOrderKeepCargo(u);
        }
        else Reroute(u);
    }

    /// <summary>
    /// An order given to units inside a Portal (off the entity list, so <see cref="OwnUnits"/> misses them): each comes out
    /// at its planned exit, then obeys. A new order replaces what it was doing and its queue; a queued one waits behind them;
    /// a stop leaves it idle at the exit.
    /// </summary>
    private void OrderInTransit(Command cmd, Entity? target = null)
    {
        if (_inTransit.Count == 0 || cmd.Units.Length == 0) return;
        var ids = (int[])cmd.Units.Clone();
        System.Array.Sort(ids);
        foreach (var u in _inTransit)
        {
            if (u.Owner != cmd.Player || System.Array.BinarySearch(ids, u.Id) < 0) continue;
            if (target != null && target.Theatre != u.Theatre) continue;
            if (cmd.Type == CommandType.Stop || !cmd.Queued)
            {
                u.PendingOrders.Clear();
                u.Order = OrderKind.Idle;
                u.TargetId = 0;
            }
            if (cmd.Type == CommandType.Stop || u.PendingOrders.Count >= MaxOrderQueue) continue;
            u.PendingOrders.Add(target != null ? new QueuedOrder(cmd.Type, target.Id, target.Position) : new QueuedOrder(cmd.Type, 0, cmd.TargetPos));
        }
    }

    private sealed class IdOrder : IComparer<Entity>
    {
        public static readonly IdOrder Instance = new();
        public int Compare(Entity? a, Entity? b) => a!.Id.CompareTo(b!.Id);
    }

    /// <summary>A player defeated or driven off a map loses what is in transit there too.</summary>
    /// <param name="theatre">The map lost, or -1 for all of them (a defeat).</param>
    /// <param name="countLost">Counted as units lost, as those standing on a map that is lost.</param>
    private void DropTransits(PlayerState p, int theatre, bool countLost)
    {
        if (_inTransit.Count == 0) return;
        bool Gone(Entity u) => u.Owner == p.Index && (theatre < 0 || u.Theatre == theatre);
        if (countLost) foreach (var u in _inTransit) if (Gone(u)) p.UnitsLost++;
        _inTransit.RemoveAll(Gone);
    }

    /// <summary>Population and upkeep of the units in transit, still counted on their map.</summary>
    private void CountTransits(int[] upkeepCenti, int maps)
    {
        foreach (var u in _inTransit)
        {
            var p = _players[u.Owner];
            var d = UnitDef(u);
            p.Economies[u.Theatre].PopUsed += d.Pop;
            upkeepCenti[u.Owner * maps + u.Theatre] += UnitUpkeep(p, d);
        }
    }

    private void HashTransits(ref Core.StateHasher h)
    {
        if (_inTransit.Count == 0) return;
        h.Add(_inTransit.Count);
        foreach (var u in _inTransit)
        {
            HashEntity(ref h, u);
            h.Add(u.Theatre); h.Add(u.ShieldUntilTick);
        }
    }

    private static void HashPortalState(ref Core.StateHasher h, Entity e)
    {
        // Only a unit on a route or in transit: every other entity keeps its hash.
        if (e.PortalEntry == 0 && e.PortalExit == 0 && e.TransitTicks == 0) return;
        h.Add(e.PortalEntry); h.Add(e.PortalExit); h.Add(e.TransitTicks);
    }
}
