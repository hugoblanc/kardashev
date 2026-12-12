using System;
using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Governor;

public enum GovernorAction : byte { Gather, Housing, Repair, Rebuild }

/// <summary>One thing the governor did: <see cref="Count"/> workers sent, or one building (<see cref="DefIndex"/>) started or repaired.</summary>
public readonly record struct GovernorNote(int Tick, GovernorAction Action, int Count, int DefIndex);

/// <summary>
/// Keeps one map of one player alive while the player is elsewhere (design-age4-galactique.md, section 7.2), with four
/// actions only: idle workers to the nearest seen resource of their drop-off, a house when the population is full and a
/// queue waits for it, repair of a damaged building, and the rebuilding of a destroyed economy building.
/// It orders only workers idle for two thinks in a row, never trains nor attacks, spends at most its
/// <see cref="Budget"/>, and reads only what the player sees: resources on explored tiles, its own buildings, and enemies
/// within their sight. Deliberately not built on the skirmish bot's modules, which raise barracks and age projects.
/// It runs on the player's machine and returns commands, like clicks: lockstep and replays see nothing new.
/// </summary>
public sealed class MapGovernor
{
    /// <summary>A think every two seconds of play.</summary>
    public const int ThinkTicks = 2 * Simulation.TicksPerSecond;
    /// <summary>A damaged building is repaired below this share of its hit points, in percent.</summary>
    public const int RepairBelowPercent = 90;
    /// <summary>A destroyed building whose spot stays blocked is given up after this long.</summary>
    public const int RebuildGiveUpTicks = 3 * 60 * Simulation.TicksPerSecond;
    private const int MaxNotes = 6;

    private sealed record Remembered(int DefIndex, int TileX, int TileY, int LostAt);

    public int Player { get; }
    public int Theatre { get; }
    public GovernorBudget Budget { get; } = new();
    /// <summary>The latest actions, oldest first, for the client's panel.</summary>
    public IReadOnlyList<GovernorNote> Notes => _notes;
    /// <summary>Workers sent, buildings started or repaired since the governor was made, by action.</summary>
    public int[] Totals { get; } = new int[4];
    /// <summary>Idle gatherers left idle at the last think: no seen resource that a drop-off of the map takes.</summary>
    public int Unemployed { get; private set; }

    private readonly List<GovernorNote> _notes = new();
    private HashSet<int> _idleBefore = new();
    private readonly SortedDictionary<int, Remembered> _economy = new();
    private readonly HashSet<int> _deleted = new();

    public MapGovernor(int player, int theatre)
    {
        Player = player;
        Theatre = theatre;
    }

    /// <summary>The player deleted these on purpose: never rebuilt.</summary>
    public void NoteDeleted(IEnumerable<int> ids)
    {
        foreach (int id in ids)
            if (_economy.ContainsKey(id)) _deleted.Add(id);
    }

    /// <summary>
    /// The commands of one think. <paramref name="explored"/> says whether the player's fog uncovered a tile of this map;
    /// <paramref name="busy"/> marks units the player has just ordered (their order may still be on its way).
    /// </summary>
    public List<Command> Think(Simulation sim, Func<int, int, bool> explored, Func<int, bool>? busy = null)
    {
        var commands = new List<Command>();
        var me = sim.Players[Player];
        if (sim.IsOver || me.Defeated || Theatre >= sim.Theatres.Count || !me.InTheatre(Theatre))
        {
            _idleBefore.Clear();
            _economy.Clear();
            return commands;
        }
        _reserved = Cost.None;
        var ready = ReadyWorkers(sim, busy);
        RememberEconomy(sim);
        Housing(sim, explored, ready, commands);
        Repairs(sim, ready, commands);
        Rebuilds(sim, explored, ready, commands);
        Gather(sim, explored, ready, commands);
        return commands;
    }

    // Workers -----------------------------------------------------------------------------------

    /// <summary>Own movable workers of this map with no order and nothing queued, now and at the previous think.</summary>
    private List<Entity> ReadyWorkers(Simulation sim, Func<int, bool>? busy)
    {
        var idle = new HashSet<int>();
        var ready = new List<Entity>();
        foreach (var e in sim.Entities)
        {
            if (!IsOwnUnit(sim, e)) continue;
            var def = sim.UnitDef(e);
            if (!(def.CanGather || def.CanBuild) || def.Speed <= Fix.Zero) continue;
            if (e.Order != OrderKind.Idle || e.OrderQueue.Count > 0 || (busy?.Invoke(e.Id) ?? false)) continue;
            idle.Add(e.Id);
            if (_idleBefore.Contains(e.Id)) ready.Add(e);
        }
        _idleBefore = idle;
        return ready;
    }

    private bool IsOwnUnit(Simulation sim, Entity e) => e.Alive && e.Kind == EntityKind.Unit && e.Owner == Player && e.Theatre == Theatre;
    private bool IsOwnBuilding(Simulation sim, Entity e) => e.Alive && e.Kind == EntityKind.Building && e.Owner == Player && e.Theatre == Theatre;

    /// <summary>The ready builder nearest to a point, taken out of the list; null when none.</summary>
    private static Entity? TakeBuilder(Simulation sim, List<Entity> ready, FixVec2 near)
    {
        int best = -1;
        Fix bestD = Fix.Zero;
        for (int i = 0; i < ready.Count; i++)
        {
            if (!sim.UnitDef(ready[i]).CanBuild) continue;
            var d = FixVec2.DistanceSquared(ready[i].Position, near);
            if (best < 0 || d < bestD) { best = i; bestD = d; }
        }
        if (best < 0) return null;
        var builder = ready[best];
        ready.RemoveAt(best);
        return builder;
    }

    // Housing -----------------------------------------------------------------------------------

    private void Housing(Simulation sim, Func<int, int, bool> explored, List<Entity> ready, List<Command> commands)
    {
        if (!QueueWaitsForRoom(sim) || HousingUnderWay(sim)) return;
        if (HousingDef(sim) is not { } def) return;
        var cost = sim.BuildingCost(Player, def);
        if (!CanSpend(sim, cost)) return;
        var anchor = Anchor(sim);
        if (anchor == null) return;
        var anchorDef = sim.BuildingDef(anchor);
        if (Site(sim, def, anchor.TileX + anchorDef.Size / 2, anchor.TileY + anchorDef.Size / 2, anchorDef.Size / 2 + 2, explored) is not { } site) return;
        if (TakeBuilder(sim, ready, anchor.Position) is not { } builder) return;
        commands.Add(Command.Build(Player, [builder.Id], def.Index, site.X, site.Y));
        Spend(sim, cost, GovernorAction.Housing, def.Index);
    }

    /// <summary>A production queue of this map whose next unit has no room left on it.</summary>
    private bool QueueWaitsForRoom(Simulation sim)
    {
        var eco = sim.Players[Player].EconomyIn(Theatre);
        if (eco.PopCap >= sim.Content.PopulationHardCap) return false;
        foreach (var e in sim.Entities)
        {
            if (!IsOwnBuilding(sim, e) || e.ProductionQueue.Count == 0) continue;
            var unit = sim.Content.Units[e.ProductionQueue[0]];
            if (unit.Delivers == Delivery.None && unit.Pop > 0 && eco.PopUsed + unit.Pop > eco.PopCap) return true;
        }
        return false;
    }

    private bool HousingUnderWay(Simulation sim)
    {
        foreach (var e in sim.Entities)
            if (IsOwnBuilding(sim, e) && !e.IsComplete && IsHousing(sim.BuildingDef(e))) return true;
        return false;
    }

    private static bool IsHousing(BuildingDef d) => d.PopProvided > 0 && d.Trains.Length == 0 && !d.IsHeadquarters;

    /// <summary>The cheapest house this map allows the player now (Quartier résidentiel, Habitat orbital, Anneau d'habitat).</summary>
    private BuildingDef? HousingDef(Simulation sim)
    {
        BuildingDef? best = null;
        string key = sim.Theatres[Theatre].Def.Key;
        foreach (var d in sim.Content.Buildings.All)
        {
            if (d.Theatre != key || !IsHousing(d) || !sim.MeetsRequirements(Player, d)) continue;
            if (best == null || Total(sim.BuildingCost(Player, d)) < Total(sim.BuildingCost(Player, best))) best = d;
        }
        return best;
    }

    private static int Total(Cost c)
    {
        int sum = 0;
        foreach (var kind in Cost.Kinds) sum += c[kind];
        return sum;
    }

    /// <summary>The player's anchor of this map (Centre de gouvernement, Dock orbital, Forge stellaire), else any of its buildings.</summary>
    private Entity? Anchor(Simulation sim)
    {
        int anchorDef = sim.Content.Buildings.IndexOf(sim.Theatres[Theatre].Def.AnchorBuilding);
        Entity? any = null;
        foreach (var e in sim.Entities)
        {
            if (!IsOwnBuilding(sim, e) || !e.IsComplete) continue;
            if (e.DefIndex == anchorDef) return e;
            any ??= e;
        }
        return any;
    }

    /// <summary>The nearest free spot around a tile, ring by ring, on tiles the player has explored.</summary>
    private (int X, int Y)? Site(Simulation sim, BuildingDef def, int x, int y, int fromRing, Func<int, int, bool> explored)
    {
        for (int ring = fromRing; ring <= fromRing + 12; ring++)
        {
            if (sim.FindSite(Player, Theatre, def.Index, x, y, ring) is not { } s) return null;
            if (explored(s.X, s.Y) && explored(s.X + def.Size - 1, s.Y + def.Size - 1)) return s;
            ring = Math.Max(ring, Math.Max(Math.Abs(s.X - x), Math.Abs(s.Y - y)));
        }
        return null;
    }

    // Repair ------------------------------------------------------------------------------------

    private void Repairs(Simulation sim, List<Entity> ready, List<Command> commands)
    {
        var repairing = new HashSet<int>();
        foreach (var e in sim.Entities)
            if (IsOwnUnit(sim, e) && e.Order == OrderKind.Repair) repairing.Add(e.TargetId);
        foreach (var b in sim.Entities)
        {
            if (ready.Count == 0) return;
            if (!IsOwnBuilding(sim, b) || !b.IsComplete || repairing.Contains(b.Id)) continue;
            var def = sim.BuildingDef(b);
            int full = sim.MaxHp(b);
            if (b.Hp * 100 >= full * RepairBelowPercent || EnemyNear(sim, b)) continue;
            var cost = RepairCost(def, b.Hp, full);
            if (!CanSpend(sim, cost)) continue;
            if (TakeBuilder(sim, ready, b.Position) is not { } builder) return;
            commands.Add(Command.Interact(Player, [builder.Id], b.Id));
            Spend(sim, cost, GovernorAction.Repair, def.Index);
        }
    }

    /// <summary>
    /// What a repair up to <paramref name="full"/> hit points costs (Simulation.UpdateRepair: half the building's materials
    /// for its base hit points, whatever an upgrade made of its maximum).
    /// </summary>
    public static Cost RepairCost(BuildingDef def, int hp, int full)
    {
        int missing = Math.Max(0, full - hp);
        int Part(int amount) => (amount * missing + 2 * def.Hp - 1) / (2 * def.Hp);
        return new Cost(0, Part(def.Cost.Materials), 0, AdvancedMaterials: Part(def.Cost.AdvancedMaterials));
    }

    /// <summary>A unit that fights for a living: anything armed that is not a worker.</summary>
    public static bool IsWarUnit(UnitDef d) => d.Damage > 0 && !d.CanGather && !d.CanBuild;

    /// <summary>An armed enemy within the building's own sight: the player sees it, and a worker sent there would die.</summary>
    private bool EnemyNear(Simulation sim, Entity b)
    {
        var def = sim.BuildingDef(b);
        var reach = Fix.FromInt(def.SightTiles + def.Size);
        var reach2 = reach * reach;
        foreach (var e in sim.Entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.Theatre == Theatre && sim.AreEnemies(Player, e.Owner) && !sim.HiddenFrom(Player, e)
                && IsWarUnit(sim.UnitDef(e)) && FixVec2.DistanceSquared(e.Position, b.Position) <= reach2) return true;
        return false;
    }

    // Rebuild -----------------------------------------------------------------------------------

    /// <summary>Farms, drop-offs and stock producers without a queue or a weapon (Ferme, Mine, Segment d'essaim...).</summary>
    public static bool IsEconomy(BuildingDef d) =>
        d.Trains.Length == 0 && !d.IsHeadquarters && d.Damage == 0 && d.Key is not (GameContent.PetalKey or GameContent.GreatBeamKey)
        && (d.IsFarm || d.DropOff.Length > 0 || d.FluxPerMinute > 0);

    /// <summary>Notes the complete economy buildings of this map; one gone (not deleted by the player) waits to be rebuilt.</summary>
    private void RememberEconomy(Simulation sim)
    {
        foreach (var e in sim.Entities)
            if (IsOwnBuilding(sim, e) && e.IsComplete && IsEconomy(sim.BuildingDef(e)) && !_economy.ContainsKey(e.Id))
                _economy[e.Id] = new Remembered(e.DefIndex, e.TileX, e.TileY, -1);
        foreach (int id in new List<int>(_economy.Keys))
        {
            var r = _economy[id];
            if (r.LostAt >= 0)
            {
                if (sim.Tick - r.LostAt > RebuildGiveUpTicks) _economy.Remove(id);
                continue;
            }
            var e = sim.Get(id);
            if (e != null && e.Owner == Player) continue;
            // Captured, deleted or turned into anything else: only a building destroyed in place is rebuilt.
            if (e != null || _deleted.Remove(id)) _economy.Remove(id);
            else _economy[id] = r with { LostAt = sim.Tick };
        }
    }

    private void Rebuilds(Simulation sim, Func<int, int, bool> explored, List<Entity> ready, List<Command> commands)
    {
        foreach (var (id, r) in new List<KeyValuePair<int, Remembered>>(_economy))
        {
            if (ready.Count == 0) return;
            if (r.LostAt < 0) continue;
            var def = sim.Content.Buildings[r.DefIndex];
            var cost = sim.BuildingCost(Player, def);
            if (!sim.MeetsRequirements(Player, def) || !sim.CanBuildAt(Player, Theatre, def.Index, r.TileX, r.TileY)
                || !explored(r.TileX, r.TileY) || !CanSpend(sim, cost)) continue;
            var at = new FixVec2(Fix.FromInt(r.TileX), Fix.FromInt(r.TileY));
            if (TakeBuilder(sim, ready, at) is not { } builder) return;
            commands.Add(Command.Build(Player, [builder.Id], def.Index, r.TileX, r.TileY));
            Spend(sim, cost, GovernorAction.Rebuild, def.Index);
            _economy.Remove(id);
        }
    }

    // Gathering ---------------------------------------------------------------------------------

    /// <summary>Each idle gatherer to the seen resource nearest to its own drop-off (the one nearest to it) that has room.</summary>
    private void Gather(Simulation sim, Func<int, int, bool> explored, List<Entity> ready, List<Command> commands)
    {
        Unemployed = 0;
        if (ready.Count == 0) return;
        var depots = new List<Entity>();
        var sources = new List<Entity>();
        var workers = new Dictionary<int, int>();
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Theatre != Theatre) continue;
            if (e.Kind == EntityKind.ResourceNode && e.Amount > 0 && explored(e.Position.TileX, e.Position.TileY)) sources.Add(e);
            else if (IsOwnBuilding(sim, e) && e.IsComplete)
            {
                var def = sim.BuildingDef(e);
                if (def.DropOff.Length > 0) depots.Add(e);
                if (def.IsFarm) sources.Add(e);
            }
            else if (IsOwnUnit(sim, e) && e.Order is OrderKind.Gather or OrderKind.ReturnCargo && e.GatherTargetId != 0)
                workers[e.GatherTargetId] = workers.GetValueOrDefault(e.GatherTargetId) + 1;
        }
        if (depots.Count == 0) { Unemployed = ready.Count; return; }
        var sent = new SortedDictionary<int, List<int>>();
        foreach (var w in ready)
        {
            if (!sim.UnitDef(w).CanGather) continue;
            var home = Nearest(depots, w.Position, _ => true)!;
            var source = BestSource(sim, sources, workers, depots, home, true) ?? BestSource(sim, sources, workers, depots, null, true)
                ?? BestSource(sim, sources, workers, depots, home, false) ?? BestSource(sim, sources, workers, depots, null, false);
            if (source == null) { Unemployed++; continue; }
            workers[source.Id] = workers.GetValueOrDefault(source.Id) + 1;
            if (!sent.TryGetValue(source.Id, out var list)) sent[source.Id] = list = new List<int>();
            list.Add(w.Id);
        }
        int count = 0;
        foreach (var (target, ids) in sent)
        {
            commands.Add(Command.Interact(Player, ids.ToArray(), target));
            count += ids.Count;
        }
        if (count > 0) Note(sim, GovernorAction.Gather, count, -1);
    }

    /// <summary>
    /// The source nearest to <paramref name="home"/> among those it takes, or, with no home, nearest to whichever drop-off
    /// takes it. With <paramref name="withRoom"/>, only one with a free place; without, any resource node: the simulation
    /// spreads a crowd over the nodes around the one clicked, as it does for the player's clicks.
    /// </summary>
    private static Entity? BestSource(Simulation sim, List<Entity> sources, Dictionary<int, int> workers, List<Entity> depots, Entity? home, bool withRoom)
    {
        Entity? best = null;
        Fix bestD = Fix.Zero;
        foreach (var s in sources)
        {
            if (withRoom ? workers.GetValueOrDefault(s.Id) >= Room(sim, s) : s.Kind != EntityKind.ResourceNode) continue;
            var gives = Gives(sim, s);
            var depot = home != null ? (Takes(sim, home, gives) ? home : null) : Nearest(depots, s.Position, d => Takes(sim, d, gives));
            if (depot == null) continue;
            var d = FixVec2.DistanceSquared(s.Position, depot.Position);
            if (best == null || d < bestD) { best = s; bestD = d; }
        }
        return best;
    }

    private static int Room(Simulation sim, Entity s) =>
        s.Kind == EntityKind.Building ? sim.BuildingDef(s).FarmWorkerSlots : Math.Max(1, sim.NodeDef(s).MaxGatherers);

    private static ResourceKind Gives(Simulation sim, Entity s) => s.Kind == EntityKind.Building ? ResourceKind.Food : sim.NodeDef(s).Gives;

    private static bool Takes(Simulation sim, Entity depot, ResourceKind kind) => Array.IndexOf(sim.BuildingDef(depot).DropOff, kind) >= 0;

    private static Entity? Nearest(List<Entity> list, FixVec2 from, Func<Entity, bool> ok)
    {
        Entity? best = null;
        Fix bestD = Fix.Zero;
        foreach (var e in list)
        {
            if (!ok(e)) continue;
            var d = FixVec2.DistanceSquared(e.Position, from);
            if (best == null || d < bestD) { best = e; bestD = d; }
        }
        return best;
    }

    // Budget and notes --------------------------------------------------------------------------

    /// <summary>Spent by the orders of this think: the stocks only fall when the next step runs them.</summary>
    private Cost _reserved = Cost.None;

    private bool CanSpend(Simulation sim, Cost cost) => Budget.Allows(sim.Tick, cost) && sim.Players[Player].CanAfford(GovernorBudget.Add(_reserved, cost));

    private void Spend(Simulation sim, Cost cost, GovernorAction action, int defIndex)
    {
        Budget.Charge(sim.Tick, cost);
        _reserved = GovernorBudget.Add(_reserved, cost);
        Note(sim, action, 1, defIndex);
    }

    private void Note(Simulation sim, GovernorAction action, int count, int defIndex)
    {
        Totals[(int)action] += count;
        _notes.Add(new GovernorNote(sim.Tick, action, count, defIndex));
        if (_notes.Count > MaxNotes) _notes.RemoveAt(0);
    }
}
