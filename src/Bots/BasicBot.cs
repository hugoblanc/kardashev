using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots;

/// <summary>
/// Minimal economy-then-attack bot: trains workers, balances gathering, builds houses, farms,
/// a barracks and a factory, then sends waves at the nearest enemy headquarters.
/// Thinks every <see cref="ThinkInterval"/> ticks.
/// </summary>
public sealed partial class BasicBot : IBot
{
    public int Player { get; }
    public int ThinkInterval { get; init; } = 10;
    public int TargetWorkers { get; init; } = 22;
    public int AttackWaveSize { get; init; } = 12;

    private readonly List<Command> _out = new();
    // Units already given an order during this think, so later steps do not override it.
    private readonly HashSet<int> _busy = new();
    private readonly OrbitModule _orbit = new();
    private readonly BotContext _orbitCtx = new();

    public BasicBot(int player) => Player = player;

    public IReadOnlyList<Command> Think(Simulation sim)
    {
        _out.Clear();
        _busy.Clear();
        if ((sim.Tick + Player * 3) % ThinkInterval != 0 || sim.Players[Player].Defeated) return _out;

        var me = sim.Players[Player];
        // Plays the Earth only.
        var mine = sim.Entities.Where(e => e.Alive && e.Owner == Player && e.Theatre == Simulation.Ground).ToList();
        var workers = mine.Where(e => e.Kind == EntityKind.Unit && sim.UnitDef(e).CanGather).ToList();
        var army = mine.Where(e => e.Kind == EntityKind.Unit && !sim.UnitDef(e).CanGather).ToList();
        var buildings = mine.Where(e => e.Kind == EntityKind.Building).ToList();
        var hq = buildings.FirstOrDefault(b => sim.BuildingDef(b).IsHeadquarters);
        if (hq == null) return ThinkOrbit(sim);
        // No alert at this level: a worker that walked into a building (a finished site on a right click) comes back out.
        if (buildings.Any(b => b.Occupants.Count > 0)) _out.Add(Command.AllClearAlert(Player));

        int Count(string key) => buildings.Count(b => sim.BuildingDef(b).Key == key);
        bool popRoom(int extra) => me.PopUsed + extra <= me.PopCap;

        ThinkSystems(sim, me, buildings, workers);

        // Workers.
        if (workers.Count < TargetWorkers && hq.IsComplete && hq.ProductionQueue.Count < 2 && popRoom(1))
            _out.Add(Command.Train(Player, hq.Id, sim.Content.Units.IndexOf(GameContent.WorkerKey)));

        // Construction plan, in priority order. One building at a time per bot.
        bool building = buildings.Any(b => !b.IsComplete);
        if (!building)
        {
            string? next = null;
            if (me.PopCap - me.PopUsed <= 3 && me.PopCap < sim.Content.PopulationHardCap) next = "housing";
            else if (Count("farm") < workers.Count / 4) next = "farm";
            else if (me.EnergyConsumed + 15 > me.EnergyProduced && Count("thermal") + Count("solar") < 6) next = EnergyBuildingKey(sim);
            else if (OrbitModule.EarthWish(sim, Player, OrbitProfile.Basic) is { } age2) next = age2;
            else if (Count("barracks") == 0) next = "barracks";
            else if (Count("business") == 0) next = "business";
            else if (Count("factory") == 0) next = "factory";
            else if (Count("barracks") < 2 && workers.Count > 16) next = "barracks";
            next ??= NextSystemsBuilding(sim, me, buildings);
            if (next != null) TryBuild(sim, next, hq, workers);
        }

        AssignIdleWorkers(sim, workers, hq);
        if (!SavingForGoals(sim, me, buildings, army.Count)) TrainArmy(sim, buildings, me);
        if (!StrikeEnemyPlanetaryProject(sim, army) && !me.PlanetaryActive) ManageArmy(sim, army);
        return ThinkOrbit(sim);
    }

    /// <summary>The orbit and the ways back, with the skirmish bot's module and the reference bot's own pace (see OrbitProfile.Basic).</summary>
    private IReadOnlyList<Command> ThinkOrbit(Simulation sim)
    {
        if (!OrbitModule.InPlay(sim)) return _out;
        _orbitCtx.Refresh(sim, Player, _out);
        foreach (int id in _busy) _orbitCtx.Busy.Add(id);
        _orbit.Think(_orbitCtx, OrbitProfile.Basic);
        return _out;
    }

    private void TryBuild(Simulation sim, string key, Entity hq, List<Entity> workers)
    {
        var def = sim.Content.Buildings[key];
        if (!sim.Players[Player].CanAfford(sim.BuildingCost(Player, def)) || !sim.MeetsRequirements(Player, def)) return;
        var builder = workers.FirstOrDefault(w => w.Order == OrderKind.Idle)
                      ?? workers.FirstOrDefault(w => w.Order == OrderKind.Gather && w.CarryAmount == Fix.Zero);
        if (builder == null) return;
        // Spiral search around the HQ, keeping a one-tile gap between buildings.
        for (int r = 4; r < 20; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (System.Math.Abs(dx) != r && System.Math.Abs(dy) != r) continue;
                    int x = hq.TileX + dx, y = hq.TileY + dy;
                    if (!sim.Theatres[Simulation.Ground].Map.CanPlace(x - 1, y - 1, def.Size + 2)) continue;
                    _out.Add(Command.Build(Player, [builder.Id], def.Index, x, y));
                    _busy.Add(builder.Id);
                    return;
                }
    }

    private void AssignIdleWorkers(Simulation sim, List<Entity> workers, Entity hq)
    {
        var me = sim.Players[Player];
        foreach (var w in workers.Where(w => w.Order == OrderKind.Idle && !_busy.Contains(w.Id)))
        {
            // Food when poor in food, else materials.
            bool wantFood = me.Food < me.Materials;
            Entity? source = null;
            if (wantFood)
                source = sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == Player && e.Kind == EntityKind.Building && e.Theatre == Simulation.Ground && e.IsComplete && sim.BuildingDef(e).IsFarm
                        && sim.Entities.Count(u => u.Alive && u.Theatre == Simulation.Ground && u.Order == OrderKind.Gather && u.TargetId == e.Id) < sim.BuildingDef(e).FarmWorkerSlots);
            source ??= NearestNode(sim, w.Position);
            if (source != null) _out.Add(Command.Interact(Player, [w.Id], source.Id));
        }
    }

    private static Entity? NearestNode(Simulation sim, FixVec2 from)
    {
        Entity? best = null;
        Fix bestD = Fix.MaxValue;
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.ResourceNode || e.Theatre != Simulation.Ground) continue;
            var d = FixVec2.DistanceSquared(from, e.Position);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    private void TrainArmy(Simulation sim, List<Entity> buildings, PlayerState me)
    {
        foreach (var b in buildings.Where(b => b.IsComplete && b.ProductionQueue.Count < 2))
        {
            var def = sim.BuildingDef(b);
            var trains = sim.Trains(b);
            if (def.IsHeadquarters || trains.Length == 0) continue;
            string unit = trains[(sim.Tick / ThinkInterval + b.Id) % trains.Length];
            var udef = sim.Content.Units[unit];
            if (udef.Delivers != Delivery.None) continue;
            if (me.CanAfford(sim.UnitCost(Player, udef)) && me.PopUsed + udef.Pop <= me.PopCap)
                _out.Add(Command.Train(Player, b.Id, udef.Index));
        }
    }

    private void ManageArmy(Simulation sim, List<Entity> army)
    {
        var idle = army.Where(u => u.Order == OrderKind.Idle).Select(u => u.Id).ToArray();
        if (idle.Length < AttackWaveSize) return;
        var target = sim.Entities
            .Where(e => e.Alive && e.Kind == EntityKind.Building && e.Theatre == Simulation.Ground && sim.AreEnemies(Player, e.Owner) && sim.BuildingDef(e).IsHeadquarters)
            .OrderBy(e => FixVec2.DistanceSquared(e.Position, army[0].Position).Raw)
            .FirstOrDefault();
        if (target != null) _out.Add(Command.AttackMove(Player, idle, target.Position));
    }
}
