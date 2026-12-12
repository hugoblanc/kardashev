using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    public const int MaxQueue = 5;
    /// <summary>Shift-click waypoints per unit; more are ignored.</summary>
    public const int MaxOrderQueue = 24;

    /// <summary>
    /// What one player's commands may cost in one tick: one per command plus one per unit named.
    /// Hard bots peak near 200 (430 on three maps) and a human ordering a whole army at the ceiling of 500 at 501:
    /// two such orders fit in one tick. Beyond, a hostile peer flooding orders (each one a path search on every
    /// machine) is cut here, the same way everywhere.
    /// </summary>
    public const int CommandBudgetPerTick = 2 * (GameContent.DefaultPopulationHardCap + 1);
    private int[] _commandBudget = [];

    private void ApplyCommands(System.Collections.Generic.IReadOnlyList<Command> commands)
    {
        if (_commandBudget.Length != _players.Count) _commandBudget = new int[_players.Count];
        System.Array.Fill(_commandBudget, CommandBudgetPerTick);
        foreach (var cmd in commands)
        {
            if (cmd.Type != CommandType.Resign && cmd.Player >= 0 && cmd.Player < _players.Count)
            {
                _commandBudget[cmd.Player] -= 1 + cmd.Units.Length;
                if (_commandBudget[cmd.Player] < 0) continue;
            }
            ApplyCommand(cmd);
        }
    }

    /// <summary>
    /// Applies one command. Invalid commands (foreign units, unaffordable, blocked tile) are ignored:
    /// a remote player can send anything, the simulation is the referee.
    /// </summary>
    private void ApplyCommand(Command cmd)
    {
        if (cmd.Player < 0 || cmd.Player >= _players.Count || _players[cmd.Player].Defeated) return;
        switch (cmd.Type)
        {
            case CommandType.Move:
            case CommandType.AttackMove:
            case CommandType.Patrol:
                ApplyPositional(cmd);
                OrderInTransit(cmd);
                break;
            case CommandType.Interact:
                var target = Get(cmd.TargetId);
                if (target == null) return;
                var units = OwnUnits(cmd);
                // One choice of Portals for the whole order, used if it is an attack or a walk (Simulation.Portals.cs).
                var choice = GroupRoute(units, target.Position);
                foreach (var u in units)
                    if (!TryQueue(u, cmd.Queued, new QueuedOrder(cmd.Type, target.Id, target.Position)))
                        AssignInteraction(u, target, choice);
                OrderInTransit(cmd, target);
                break;
            case CommandType.Build:
                ApplyBuild(cmd);
                break;
            case CommandType.BuildLine:
                ApplyBuildLine(cmd);
                break;
            case CommandType.Train:
                ApplyTrain(cmd);
                break;
            case CommandType.CancelTrain:
                ApplyCancelTrain(cmd);
                break;
            case CommandType.CancelBuild:
                ApplyCancelBuild(cmd);
                break;
            case CommandType.SetProductionLoop:
                ApplySetProductionLoop(cmd);
                break;
            case CommandType.Stop:
                foreach (var u in OwnUnits(cmd)) { u.PendingOrders.Clear(); ResetOrder(u); }
                OrderInTransit(cmd);
                break;
            case CommandType.SetRally:
                var rb = OwnBuilding(cmd);
                if (rb != null) rb.RallyPoint = TheatreOf(rb).Clamp(cmd.TargetPos);
                break;
            case CommandType.Resign:
                if (!_players[cmd.Player].Defeated) Defeat(cmd.Player);
                break;
            case CommandType.Delete:
                ApplyDelete(cmd);
                break;
            case CommandType.RuinWork:
                ApplyRuinWork(cmd);
                break;
            case CommandType.SiphonStar:
                ApplySiphon(cmd);
                break;
            case CommandType.SetStance:
                ApplySetStance(cmd);
                break;
            case CommandType.Garrison:
                ApplyGarrison(cmd);
                break;
            case CommandType.Ungarrison:
                ApplyUngarrison(cmd);
                break;
            default:
                ApplySystemsCommand(cmd);
                break;
        }
    }

    /// <summary>
    /// Own units of the command, each once and in Id order. A remote player can send the same id
    /// thousands of times: each copy would cost a path search on every machine.
    /// An order acts on one theatre, the one of its first own unit: units on another map are ignored, and so are
    /// immobile ones (a Constellation takes no order).
    /// </summary>
    private System.Collections.Generic.List<Entity> OwnUnits(Command cmd)
    {
        var ids = (int[])cmd.Units.Clone();
        System.Array.Sort(ids);
        var units = new System.Collections.Generic.List<Entity>();
        for (int i = 0; i < ids.Length; i++)
        {
            if (i > 0 && ids[i] == ids[i - 1]) continue;
            var e = Get(ids[i]);
            if (e != null && e.Kind == EntityKind.Unit && e.Owner == cmd.Player && UnitDef(e).Speed > Fix.Zero
                && (units.Count == 0 || e.Theatre == units[0].Theatre)) units.Add(e);
        }
        return units;
    }

    private Entity? OwnBuilding(Command cmd)
    {
        if (cmd.Units.Length == 0) return null;
        var e = Get(cmd.Units[0]);
        return e != null && e.Kind == EntityKind.Building && e.Owner == cmd.Player ? e : null;
    }

    /// <summary>
    /// Shift-click: appends the order and returns true, unless the unit has nothing to wait for.
    /// Endless orders (gathering, patrolling) give way at once. A direct order empties the queue.
    /// </summary>
    private bool TryQueue(Entity u, bool queued, QueuedOrder order)
    {
        if (!queued) { u.PendingOrders.Clear(); return false; }
        bool endless = u.Order is OrderKind.Idle or OrderKind.Gather or OrderKind.ReturnCargo or OrderKind.Patrol;
        if (endless && u.OrderQueue.Count == 0) return false;
        if (u.OrderQueue.Count < MaxOrderQueue) u.PendingOrders.Add(order);
        return true;
    }

    /// <param name="choice">The Portals chosen for the whole group; null to choose for this unit alone (a queued order).</param>
    private void StartPositional(Entity u, CommandType type, FixVec2 pos, RouteChoice? choice = null)
    {
        ResetOrder(u);
        u.Order = type switch { CommandType.Move => OrderKind.Move, CommandType.Patrol => OrderKind.Patrol, _ => OrderKind.AttackMove };
        u.TargetPos = TheatreOf(u).Clamp(pos);
        u.PatrolFrom = u.Position;
        GoTo(u, u.TargetPos, 0, choice is { } c ? c.Route : UnitRoute(u, u.TargetPos));
    }

    /// <summary>
    /// Runs queued orders until one sticks (a dead target is skipped). Gathering and patrolling never
    /// end, so they close the plan: whatever was queued behind them is dropped rather than left stuck.
    /// </summary>
    private void StartNextQueued(Entity u)
    {
        while (u.Order == OrderKind.Idle && u.OrderQueue.Count > 0)
        {
            var next = u.OrderQueue[0];
            u.PendingOrders.RemoveAt(0);
            if (next.Type == CommandType.Interact)
            {
                if (Get(next.TargetId) is { } target) AssignInteraction(u, target);
            }
            else StartPositional(u, next.Type, next.TargetPos);
        }
        if (u.Order is OrderKind.Gather or OrderKind.Patrol) u.PendingOrders.Clear();
    }

    /// <summary>
    /// Right-click semantics: enemy = attack, resource or own farm = gather, own unfinished building = build, own damaged
    /// building or machine (worker) = repair.
    /// A target on another theatre is ignored: nothing crosses maps unless a rule says so.
    /// An attack or a walk goes through the Portals when that is shorter: <paramref name="choice"/>, the group's, or the
    /// unit's own when null (Simulation.Portals.cs).
    /// </summary>
    private void AssignInteraction(Entity u, Entity target, RouteChoice? choice = null)
    {
        if (target.Theatre != u.Theatre) return;
        var def = UnitDef(u);
        if (AreEnemies(u.Owner, target.Owner))
        {
            if (def.Damage <= 0) return;
            ResetOrder(u);
            u.Order = OrderKind.Attack;
            u.TargetId = target.Id;
            GoTo(u, target.Position, target.Id, choice is { } c ? c.Route : UnitRoute(u, target.Position));
            return;
        }
        if (target.Kind == EntityKind.ResourceNode && def.CanGather)
        {
            StartGather(u, PickNode(u, target.DefIndex, target.Position, ClickSpreadTiles, target) ?? target);
            return;
        }
        if (target.Kind == EntityKind.Building && target.Owner == u.Owner)
        {
            if (!target.IsComplete && def.CanBuild)
            {
                StartWork(u, OrderKind.Build, target);
                return;
            }
            bool damaged = def.CanBuild && target.Hp < MaxHp(target);
            if (BuildingDef(target).IsFarm && def.CanGather)
            {
                // A damaged farm is repaired first, then farmed (see UpdateRepair).
                if (damaged) StartWork(u, OrderKind.Repair, target); else StartGather(u, target);
                return;
            }
            if (u.CarryAmount > Fix.Zero && IsDropOffFor(target, u.CarryKind))
            {
                ResetOrder(u);
                u.Order = OrderKind.ReturnCargo;
                u.TargetId = target.Id;
                PathToDropOff(u, target);
                return;
            }
            if (damaged)
            {
                StartWork(u, OrderKind.Repair, target);
                return;
            }
            // Nothing to drop off or repair: in, as the genre does on a right click on a shelter.
            if (CanShelter(def) && IsShelter(target) && HasRoomFor(target, u))
            {
                StartGarrison(u, target);
                return;
            }
        }
        if (def.CanBuild && target.Id != u.Id && NeedsMachineRepair(u.Owner, target))
        {
            StartMachineRepair(u, target);
            return;
        }
        // Anything else: walk there.
        ResetOrder(u);
        u.Order = OrderKind.Move;
        u.TargetPos = target.Position;
        GoTo(u, target.Position, target.Id, choice is { } walk ? walk.Route : UnitRoute(u, target.Position));
    }

    private void StartGather(Entity u, Entity source)
    {
        StartWork(u, OrderKind.Gather, source);
        RememberSource(u, source);
    }

    private void RememberSource(Entity u, Entity source)
    {
        u.GatherTargetId = source.Id;
        u.GatherSourceDef = source.DefIndex;
        u.GatherSourceIsFarm = source.Kind == EntityKind.Building;
        u.GatherSourcePos = source.Position;
    }

    /// <summary>Gather, build or repair: the worker walks to its own spot around the target.</summary>
    private void StartWork(Entity u, OrderKind order, Entity target)
    {
        ResetOrder(u);
        u.Order = order;
        SetWorkTarget(u, target);
    }

    private void SetWorkTarget(Entity u, Entity target)
    {
        u.TargetId = target.Id;
        u.WorkSpot = PickWorkSpot(u, target);
        PathToWorkSpot(u, target);
    }

    private void ApplyBuild(Command cmd)
    {
        if (cmd.DefIndex < 0 || cmd.DefIndex >= Content.Buildings.Count) return;
        var def = Content.Buildings[cmd.DefIndex];
        var player = _players[cmd.Player];
        var cost = BuildingCost(cmd.Player, def);
        if (!MeetsRequirements(cmd.Player, def) || !player.CanAfford(cost))
        {
            _events.Add(new SimEvent(SimEventType.NotEnoughResources, 0, cmd.Player, Tick));
            return;
        }
        if (BuildLimitBlocker(cmd.Player, def) != null) return;
        var builders = OwnUnits(cmd);
        // The site goes up on the builders' map.
        int theatre = builders.Count > 0 ? builders[0].Theatre : Ground;
        if (!CanBuildAt(cmd.Player, theatre, def.Index, cmd.TileX, cmd.TileY)) return;
        bool hasBuilder = false;
        // A queued site needs a builder with room in its queue, or it would be paid for nothing.
        foreach (var u in builders)
            if (UnitDef(u).CanBuild && (!cmd.Queued || u.OrderQueue.Count < MaxOrderQueue)) { hasBuilder = true; break; }
        if (!hasBuilder) return;

        if (WallUnderGate(cmd.Player, theatre, def, cmd.TileX, cmd.TileY) is { } wall) PullDownForGate(wall);
        player.Pay(cost);
        var site = SpawnBuilding(def.Index, cmd.Player, cmd.TileX, cmd.TileY, complete: false, theatre);
        site.SitePaid = cost;
        AnnouncePetalSite(site);
        AnnounceGreatBeamSite(site);
        AnnounceLayeredBrainSite(site);
        foreach (var u in builders)
        {
            if (!UnitDef(u).CanBuild) continue;
            if (TryQueue(u, cmd.Queued, new QueuedOrder(CommandType.Interact, site.Id, site.Position))) continue;
            StartWork(u, OrderKind.Build, site);
        }
    }

    /// <summary>
    /// Why the player may not raise one more of this building (the Condenseur, two at most, sites included), or null.
    /// Read by the screens; a Build command it refuses is ignored before anything is paid.
    /// </summary>
    public string? BuildLimitBlocker(int player, BuildingDef def)
    {
        if (def.MaxPerPlayer <= 0) return null;
        int n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def.Index) n++;
        return n < def.MaxPerPlayer ? null : $"{def.MaxPerPlayer} au plus, chantiers compris : vous les avez déjà";
    }

    private void ApplyTrain(Command cmd)
    {
        var b = OwnBuilding(cmd);
        if (b == null || !b.IsComplete || cmd.DefIndex < 0 || cmd.DefIndex >= Content.Units.Count) return;
        var unit = Content.Units[cmd.DefIndex];
        if (System.Array.IndexOf(Trains(b), unit.Key) < 0 || unit.Theatre != TheatreOf(b).Def.Key) return;
        if (QueueLength(b) >= MaxQueue || TrainBlocker(cmd.Player, unit) != null) return;
        var player = _players[cmd.Player];
        var cost = UnitCost(cmd.Player, unit);
        if (!player.CanAfford(cost))
        {
            Emit(SimEventType.NotEnoughResources, b, cmd.Player);
            return;
        }
        player.Pay(cost);
        b.ProductionItems.Add(unit.Index);
        b.ProductionPaidItems.Add(cost);
    }

    /// <summary>
    /// Like Age of Empires: the player destroys its own units or buildings at once, nothing refunded
    /// (a production queue is lost with its building). Anything not its own is ignored.
    /// </summary>
    private void ApplyDelete(Command cmd)
    {
        foreach (int id in cmd.Units)
        {
            var e = Get(id);
            if (e == null || e.Owner != cmd.Player || e.Kind == EntityKind.ResourceNode) continue;
            e.Hp = 0;
            Emit(SimEventType.EntityDied, e, e.Owner);
            if (e.Kind == EntityKind.Unit) _players[e.Owner].UnitsLost++;
        }
    }

    private static void ResetOrder(Entity u)
    {
        u.Order = OrderKind.Idle;
        u.TargetId = 0;
        u.Path.Clear();
        u.PathIndex = 0;
        u.RepathCooldown = 0;
        u.AutoEngaged = false;
        u.MarchSpeed = Fix.Zero;
        u.PortalEntry = 0;
        u.PortalExit = 0;
    }

    /// <summary>
    /// The stance changes; the unit's post becomes where it stands. A fight it started by itself and that the new stance
    /// forbids ends at once (a unit made Passive stops shooting); an order keeps running.
    /// </summary>
    private void ApplySetStance(Command cmd)
    {
        if (cmd.DefIndex < 0 || cmd.DefIndex > (int)UnitStance.Passive) return;
        var stance = (UnitStance)cmd.DefIndex;
        foreach (var u in OwnUnits(cmd))
        {
            // Workers and medics never pick a fight: a stance would only make them anchors in the crowd.
            if (UnitDef(u).Damage <= 0 || UnitDef(u).CanGather) continue;
            u.Stance = stance;
            u.Post = u.Position;
            if (!u.AutoEngaged) continue;
            // On its way back to the old post: the new one is here.
            if (u.Order == OrderKind.Move) ResetOrder(u);
            else if (u.Order == OrderKind.Attack && (Get(u.TargetId) is not { } target || !MayFight(u, UnitDef(u), target))) ResetOrder(u);
        }
    }

    internal bool IsDropOffFor(Entity building, ResourceKind kind) =>
        building.Kind == EntityKind.Building && building.IsComplete && !building.IsOnStrike(Tick) &&
        System.Array.IndexOf(BuildingDef(building).DropOff, kind) >= 0;
}
