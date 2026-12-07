using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    public const int MaxQueue = 5;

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
                foreach (var u in OwnUnits(cmd))
                {
                    ResetOrder(u);
                    u.Order = cmd.Type == CommandType.Move ? OrderKind.Move : OrderKind.AttackMove;
                    u.TargetPos = ClampToMap(cmd.TargetPos);
                    RequestPath(u, u.TargetPos, 0);
                }
                break;
            case CommandType.Interact:
                var target = Get(cmd.TargetId);
                if (target == null) return;
                foreach (var u in OwnUnits(cmd)) AssignInteraction(u, target);
                break;
            case CommandType.Build:
                ApplyBuild(cmd);
                break;
            case CommandType.Train:
                ApplyTrain(cmd);
                break;
            case CommandType.CancelTrain:
                var b = OwnBuilding(cmd);
                if (b == null || b.ProductionQueue.Count == 0) return;
                int last = b.ProductionQueue[^1];
                b.ProductionQueue.RemoveAt(b.ProductionQueue.Count - 1);
                if (b.ProductionQueue.Count == 0) b.ProductionProgress = Fix.Zero;
                _players[cmd.Player].Refund(Content.Units[last].Cost);
                break;
            case CommandType.Stop:
                foreach (var u in OwnUnits(cmd)) ResetOrder(u);
                break;
            case CommandType.SetRally:
                var rb = OwnBuilding(cmd);
                if (rb != null) rb.RallyPoint = ClampToMap(cmd.TargetPos);
                break;
            case CommandType.Resign:
                Defeat(cmd.Player);
                break;
            default:
                ApplySystemsCommand(cmd);
                break;
        }
    }

    private System.Collections.Generic.IEnumerable<Entity> OwnUnits(Command cmd)
    {
        foreach (int id in cmd.Units)
        {
            var e = Get(id);
            if (e != null && e.Kind == EntityKind.Unit && e.Owner == cmd.Player) yield return e;
        }
    }

    private Entity? OwnBuilding(Command cmd)
    {
        if (cmd.Units.Length == 0) return null;
        var e = Get(cmd.Units[0]);
        return e != null && e.Kind == EntityKind.Building && e.Owner == cmd.Player ? e : null;
    }

    private FixVec2 ClampToMap(FixVec2 p) => new(
        Fix.Clamp(p.X, Fix.One, Fix.FromInt(Map.Width - 1)),
        Fix.Clamp(p.Y, Fix.One, Fix.FromInt(Map.Height - 1)));

    /// <summary>Right-click semantics: enemy = attack, resource or own farm = gather, own unfinished building = build.</summary>
    private void AssignInteraction(Entity u, Entity target)
    {
        var def = UnitDef(u);
        if (AreEnemies(u.Owner, target.Owner))
        {
            if (def.Damage <= 0) return;
            ResetOrder(u);
            u.Order = OrderKind.Attack;
            u.TargetId = target.Id;
            RequestPath(u, target.Position, target.Id);
            return;
        }
        if (target.Kind == EntityKind.ResourceNode && def.CanGather)
        {
            StartGather(u, target);
            return;
        }
        if (target.Kind == EntityKind.Building && target.Owner == u.Owner)
        {
            if (!target.IsComplete && def.CanBuild)
            {
                ResetOrder(u);
                u.Order = OrderKind.Build;
                u.TargetId = target.Id;
                RequestPath(u, target.Position, target.Id);
                return;
            }
            if (BuildingDef(target).IsFarm && def.CanGather)
            {
                StartGather(u, target);
                return;
            }
            if (u.CarryAmount > Fix.Zero && IsDropOffFor(target, u.CarryKind))
            {
                ResetOrder(u);
                u.Order = OrderKind.ReturnCargo;
                u.TargetId = target.Id;
                RequestPath(u, target.Position, target.Id);
                return;
            }
        }
        // Anything else: walk there.
        ResetOrder(u);
        u.Order = OrderKind.Move;
        u.TargetPos = target.Position;
        RequestPath(u, target.Position, target.Id);
    }

    private void StartGather(Entity u, Entity source)
    {
        ResetOrder(u);
        u.Order = OrderKind.Gather;
        u.TargetId = source.Id;
        u.GatherTargetId = source.Id;
        RequestPath(u, source.Position, source.Id);
    }

    private void ApplyBuild(Command cmd)
    {
        if (cmd.DefIndex < 0 || cmd.DefIndex >= Content.Buildings.Count) return;
        var def = Content.Buildings[cmd.DefIndex];
        var player = _players[cmd.Player];
        var cost = BuildingCost(cmd.Player, def);
        if (!MeetsRequirements(cmd.Player, def) || !player.CanAfford(cost))
        {
            Events.Add(new SimEvent(SimEventType.NotEnoughResources, 0, cmd.Player, Tick));
            return;
        }
        if (!Map.CanPlace(cmd.TileX, cmd.TileY, def.Size)) return;
        bool hasBuilder = false;
        foreach (var u in OwnUnits(cmd)) if (UnitDef(u).CanBuild) { hasBuilder = true; break; }
        if (!hasBuilder) return;

        player.Pay(cost);
        var site = SpawnBuilding(def.Index, cmd.Player, cmd.TileX, cmd.TileY, complete: false);
        foreach (var u in OwnUnits(cmd))
        {
            if (!UnitDef(u).CanBuild) continue;
            ResetOrder(u);
            u.Order = OrderKind.Build;
            u.TargetId = site.Id;
            RequestPath(u, site.Position, site.Id);
        }
    }

    private void ApplyTrain(Command cmd)
    {
        var b = OwnBuilding(cmd);
        if (b == null || !b.IsComplete || cmd.DefIndex < 0 || cmd.DefIndex >= Content.Units.Count) return;
        var unit = Content.Units[cmd.DefIndex];
        var bdef = BuildingDef(b);
        if (System.Array.IndexOf(bdef.Trains, unit.Key) < 0) return;
        if (b.ProductionQueue.Count >= MaxQueue) return;
        var player = _players[cmd.Player];
        if (!player.CanAfford(unit.Cost))
        {
            Events.Add(new SimEvent(SimEventType.NotEnoughResources, b.Id, cmd.Player, Tick));
            return;
        }
        player.Pay(unit.Cost);
        b.ProductionQueue.Add(unit.Index);
    }

    private static void ResetOrder(Entity u)
    {
        u.Order = OrderKind.Idle;
        u.TargetId = 0;
        u.Path.Clear();
        u.PathIndex = 0;
        u.RepathCooldown = 0;
    }

    internal bool IsDropOffFor(Entity building, ResourceKind kind) =>
        building.Kind == EntityKind.Building && building.IsComplete && !building.IsOnStrike(Tick) &&
        System.Array.IndexOf(BuildingDef(building).DropOff, kind) >= 0;
}
