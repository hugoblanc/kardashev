using System;
using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Governor;

/// <summary>
/// Checks a governor's promises from the outside, on the commands it gave and the state they met (lot G of
/// plan-technique-age4.md): only idle workers ordered, nothing on another map nor toward a resource never seen, no unit
/// trained, the budget kept, and how long a worker of the map stayed idle. Shared by the tests and --governor.
/// </summary>
public sealed class GovernorAudit
{
    private readonly int _player;
    private readonly int _theatre;
    private readonly int _budget;
    private readonly Dictionary<int, int> _idleSince = new();
    private readonly List<(int Tick, Cost Cost)> _spent = new();

    public int Orders { get; private set; }
    public int OrdersToBusyUnits { get; private set; }
    public int OrdersElsewhere { get; private set; }
    public int OrdersToUnseen { get; private set; }
    public int Trains { get; private set; }
    public int WarUnitsTrained { get; private set; }
    public int HousesBuilt { get; private set; }
    /// <summary>Most spent of one stock over any minute.</summary>
    public int PeakMinuteSpend { get; private set; }
    public int LongestIdleTicks { get; private set; }

    public GovernorAudit(int player, int theatre, int budget)
    {
        _player = player;
        _theatre = theatre;
        _budget = budget;
    }

    public bool OverBudget => PeakMinuteSpend > _budget;

    /// <summary>The governor's commands, against the state they were given in (before the step that runs them).</summary>
    public void Check(Simulation sim, IReadOnlyList<Command> commands, Func<int, int, bool> explored)
    {
        foreach (var c in commands)
        {
            Orders++;
            if (c.Type is CommandType.Train or CommandType.Research) Trains++;
            foreach (int id in c.Units)
            {
                var u = sim.Get(id);
                if (u == null || u.Theatre != _theatre) { OrdersElsewhere++; continue; }
                if (u.Order != OrderKind.Idle || u.OrderQueue.Count > 0) OrdersToBusyUnits++;
            }
            if (c.Type == CommandType.Interact && sim.Get(c.TargetId) is { } target)
            {
                if (target.Theatre != _theatre) OrdersElsewhere++;
                if (target.Kind == EntityKind.ResourceNode && !explored(target.Position.TileX, target.Position.TileY)) OrdersToUnseen++;
                if (target.Kind == EntityKind.Building && target.Owner == _player && target.Hp < sim.MaxHp(target))
                    Charge(sim.Tick, MapGovernor.RepairCost(sim.BuildingDef(target), target.Hp, sim.MaxHp(target)));
            }
            if (c.Type == CommandType.Build)
            {
                if (!explored(c.TileX, c.TileY)) OrdersToUnseen++;
                Charge(sim.Tick, sim.BuildingCost(_player, sim.Content.Buildings[c.DefIndex]));
            }
        }
    }

    /// <summary>After each step: idle stretches of the map's workers, units trained, houses finished.</summary>
    public void Observe(Simulation sim)
    {
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || e.Owner != _player || e.Theatre != _theatre) continue;
            var def = sim.UnitDef(e);
            if (!(def.CanGather || def.CanBuild)) continue;
            if (e.Order == OrderKind.Idle && e.OrderQueue.Count == 0)
            {
                int since = _idleSince.TryGetValue(e.Id, out var s) ? s : _idleSince[e.Id] = sim.Tick;
                LongestIdleTicks = Math.Max(LongestIdleTicks, sim.Tick - since);
            }
            else _idleSince.Remove(e.Id);
        }
        foreach (var ev in sim.Events)
        {
            if (ev.B != _player || sim.Get(ev.A) is not { } e || e.Theatre != _theatre) continue;
            if (ev.Type == SimEventType.UnitTrained && MapGovernor.IsWarUnit(sim.UnitDef(e))) WarUnitsTrained++;
            if (ev.Type == SimEventType.BuildingCompleted && sim.BuildingDef(e).PopProvided > 0 && sim.BuildingDef(e).Trains.Length == 0) HousesBuilt++;
        }
    }

    private void Charge(int tick, Cost cost)
    {
        _spent.Add((tick, cost));
        _spent.RemoveAll(s => s.Tick <= tick - GovernorBudget.WindowTicks);
        foreach (var kind in Cost.Kinds)
        {
            int sum = 0;
            foreach (var (_, c) in _spent) sum += c[kind];
            PeakMinuteSpend = Math.Max(PeakMinuteSpend, sum);
        }
    }
}
