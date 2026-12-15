using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Workers: trains them up to the level's cap, and splits gatherers between food (farms) and
/// materials (nodes near a drop-off) according to what the bot is about to spend.
/// </summary>
internal sealed class EconomyModule
{
    private readonly Dictionary<int, int> _gatherersPerSource = new();
    private readonly List<Entity> _dropOffs = new();

    /// <summary>Food gatherers wanted this think; read by construction to plan farms.</summary>
    public int DesiredFoodWorkers { get; private set; }
    public int FarmSlots { get; private set; }
    /// <summary>Best materials node and its distance to the nearest drop-off, read by construction to plan mines.</summary>
    public Entity? BestNode { get; private set; }
    public int BestNodeDropOffTiles { get; private set; }
    /// <summary>Materials left in the nodes within <see cref="NearbyTiles"/> of a drop-off: what the base can still mine.</summary>
    public int NearbyMaterials { get; private set; }

    private const int NearbyTiles = 12;
    /// <summary>Under this many Materials left near the base (about two ore deposits), the map is running dry.</summary>
    private const int DryMaterials = 1200;
    /// <summary>With this many Materials in stock, a new Centre de recyclage is not worth its price yet.</summary>
    private const int PlentyMaterials = 1000;

    public void Think(BotContext c, double armyFoodShare)
    {
        CountSources(c);
        TrainWorkers(c);
        Balance(c, armyFoodShare);
    }

    private void TrainWorkers(BotContext c)
    {
        var hq = c.Hq;
        if (hq == null || !hq.IsComplete) return;
        var worker = c.Sim.Content.Units[GameContent.WorkerKey];
        int total = c.Workers.Count + DefenseModule.ShelteredWorkers(c) + c.Queued(GameContent.WorkerKey);
        if (total >= c.Profile.MaxWorkers || hq.ProductionQueue.Count >= c.Profile.WorkerQueue) return;
        if (!c.PopRoom(worker.Pop + hq.ProductionQueue.Count) || !c.CanAfford(c.Price(worker))) return;
        c.Issue(Command.Train(c.Player, hq.Id, worker.Index));
    }

    private void CountSources(BotContext c)
    {
        _gatherersPerSource.Clear();
        foreach (var w in c.Workers)
        {
            int src = SourceOf(w);
            if (src != 0) _gatherersPerSource[src] = _gatherersPerSource.GetValueOrDefault(src) + 1;
        }
        _dropOffs.Clear();
        FarmSlots = 0;
        foreach (var b in c.Buildings)
        {
            var def = c.Sim.BuildingDef(b);
            if (def.IsFarm) FarmSlots += def.FarmWorkerSlots;
            if (b.IsComplete && System.Array.IndexOf(def.DropOff, ResourceKind.Materials) >= 0) _dropOffs.Add(b);
        }
        BestNode = null;
        if (c.Hq != null) BestNode = PickNode(c, c.Hq.Position, out _);
        BestNodeDropOffTiles = BestNode == null ? 0 : DropOffTiles(c, BestNode);
        NearbyMaterials = 0;
        foreach (var n in c.Nodes)
            if (n.Amount > 0 && DropOffTiles(c, n) <= NearbyTiles) NearbyMaterials += n.Amount;
    }

    /// <summary>
    /// Centres de recyclage wanted: none while the base still has Materials to mine nearby or in stock, or while
    /// nothing piles up; then one, plus one for each 800 of Credits and Food (a Food counts for three quarters of a Credit, as the
    /// Centre de recyclage pays them) in stock, up to the level's cap.
    /// </summary>
    public int RecyclersWanted(BotContext c)
    {
        bool dry = NearbyMaterials < DryMaterials || BestNode == null;
        if (!dry || c.Me.Materials > Fix.FromInt(PlentyMaterials)) return 0;
        int surplus = c.Me.Credits.ToIntFloor() + c.Me.Food.ToIntFloor() * 3 / 4;
        if (surplus < 300) return 0;
        return System.Math.Min(c.Profile.MaxRecyclers, 1 + surplus / 800);
    }

    private static int SourceOf(Entity w) =>
        w.Order is OrderKind.Gather or OrderKind.ReturnCargo ? w.GatherTargetId : 0;

    private bool GathersFood(BotContext c, Entity w)
    {
        if (w.Order is not (OrderKind.Gather or OrderKind.ReturnCargo)) return false;
        var src = c.OnEarth(w.GatherTargetId);
        return src != null ? src.Kind == EntityKind.Building : w.CarryKind == ResourceKind.Food;
    }

    private void Balance(BotContext c, double armyFoodShare)
    {
        int food = 0, materials = 0;
        foreach (var w in c.Workers)
        {
            if (w.Order is not (OrderKind.Gather or OrderKind.ReturnCargo)) continue;
            if (GathersFood(c, w)) food++; else materials++;
        }
        int gatherers = food + materials;
        foreach (var w in c.Workers) if (w.Order == OrderKind.Idle && !c.Busy.Contains(w.Id)) gatherers++;

        DesiredFoodWorkers = (int)System.Math.Round(gatherers * FoodShare(c, armyFoodShare));

        int moves = 0;
        foreach (var w in c.Workers)
        {
            if (c.Busy.Contains(w.Id)) continue;
            bool idle = w.Order == OrderKind.Idle;
            bool isFood = GathersFood(c, w);
            bool isMat = !isFood && w.Order is OrderKind.Gather or OrderKind.ReturnCargo;
            bool wantFood;
            if (idle) wantFood = food < DesiredFoodWorkers;
            else if (moves < 2 && isMat && w.CarryAmount == Fix.Zero && food < DesiredFoodWorkers - 1) wantFood = true;
            else if (moves < 2 && isFood && w.Order == OrderKind.Gather && food > DesiredFoodWorkers + 1) wantFood = false;
            else continue;

            var src = wantFood ? FreeFarm(c, w.Position) : PickNode(c, w.Position, out _);
            // A dry map leaves the farms: their Food becomes Materials at the Centre de recyclage.
            src ??= wantFood ? PickNode(c, w.Position, out _) : FreeFarm(c, w.Position);
            if (src == null) continue;
            bool srcFood = src.Kind == EntityKind.Building;
            if (!idle && srcFood == isFood) continue;
            c.Issue(Command.Interact(c.Player, [w.Id], src.Id));
            _gatherersPerSource[src.Id] = _gatherersPerSource.GetValueOrDefault(src.Id) + 1;
            if (!idle) moves++;
            if (srcFood) { food++; if (isMat) materials--; }
            else { materials++; if (isFood) food--; }
        }
    }

    /// <summary>Food kept on top of what the army still to train would eat, for the workers and the decrees.</summary>
    private const int SpareFood = 800;

    /// <summary>Share of gatherers on food, from planned spending, corrected by the stockpiles.</summary>
    private static double FoodShare(BotContext c, double armyFoodShare)
    {
        bool trainingWorkers = c.Workers.Count < c.Profile.MaxWorkers;
        if (!trainingWorkers && c.Me.Food > Fix.FromInt(FoodForArmy(c) + SpareFood)) return MinFoodShare;
        // 0.25 of the army's Food share (0.35 of its infantry share before the crews of decision 123): a little more Food
        // than before for the usual mix. Measured with --series (20 games a pairing): Normal blocked on Materials 9 % of
        // the time from minute 5 instead of 19 %, Hard 23 % instead of 25 %; at 0.35, Hard kept 1 400 Food idle against 980.
        double share = (trainingWorkers ? 0.35 : 0.15) + 0.25 * armyFoodShare;
        double f = c.Me.Food.ToIntFloor(), m = c.Me.Materials.ToIntFloor();
        if (f > 2 * m + 300) share -= 0.15;
        else if (m > 2 * f + 300) share += 0.15;
        return System.Math.Clamp(share, MinFoodShare, 0.7);
    }

    private const double MinFoodShare = 0.1;

    /// <summary>
    /// Food the army still to train would eat at most (all infantry, up to the level's cap): with a small army (Easy), any
    /// Food beyond it lies unused, and the gatherers do better on Materials. Normal and Hard have no army cap (1000):
    /// this never holds for them.
    /// </summary>
    private static int FoodForArmy(BotContext c)
    {
        int pop = 0;
        foreach (var u in c.Army) pop += c.Sim.UnitDef(u).Pop;
        var infantry = c.Sim.Content.Units[CombatModel.Types[0]];
        return System.Math.Max(0, c.Profile.MaxArmyPop - pop) * infantry.Cost.Food / infantry.Pop;
    }

    private Entity? FreeFarm(BotContext c, FixVec2 from)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete) continue;
            var def = c.Sim.BuildingDef(b);
            if (!def.IsFarm || _gatherersPerSource.GetValueOrDefault(b.Id) >= def.FarmWorkerSlots) continue;
            long d = BotContext.Dist2(b.Position, from);
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    /// <summary>
    /// Materials node with the best trip: close to a drop-off, not crowded, away from the enemy.
    /// Score in tiles: 2 x drop-off distance + 0.5 x worker distance + 3 per worker already there.
    /// </summary>
    public Entity? PickNode(BotContext c, FixVec2 from, out int score)
    {
        Entity? best = null;
        score = int.MaxValue;
        foreach (var n in c.Nodes)
        {
            if (n.Amount <= 0 || Dangerous(c, n.Position)) continue;
            int s = 2 * DropOffTiles(c, n) + Tiles(n.Position, from) / 2 + 3 * _gatherersPerSource.GetValueOrDefault(n.Id);
            if (s < score) { score = s; best = n; }
        }
        return best;
    }

    private int DropOffTiles(BotContext c, Entity node)
    {
        int best = 999;
        foreach (var d in _dropOffs) best = System.Math.Min(best, Tiles(node.Position, d.Position));
        return best;
    }

    private static int Tiles(FixVec2 a, FixVec2 b) => FixVec2.Distance(a, b).ToIntFloor();

    private static bool Dangerous(BotContext c, FixVec2 p)
    {
        if (c.EnemyHq != null && BotContext.Within(p, c.EnemyHq.Position, 22)) return true;
        foreach (var e in c.EnemyArmy) if (BotContext.Within(p, e.Position, 8)) return true;
        return false;
    }
}
