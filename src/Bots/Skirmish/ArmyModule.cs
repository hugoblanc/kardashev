using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Army production: a target mix by value, pulled toward the counters of what the enemy fields
/// (refreshed at the level's pace), and each production building trains the most missing type.
/// Medics are not in the mix: one is trained for every <see cref="SoldiersPerMedic"/> soldiers.
/// </summary>
internal sealed class ArmyModule
{
    // infantry, tank, drone, artillery, sniper, recon, antiair, swarm, robot (CombatModel.Types). The anti-air battery is
    // only a counter: it is worth nothing against an army without drones. The AI's units (swarm, robot) count only once
    // their level is reached: until then the Train blocker skips them, and the other types share the production.
    private static readonly double[] BaseMix = [0.32, 0.27, 0.22, 0.09, 0.05, 0.05, 0.0, 0.10, 0.14];
    /// <summary>The first three keep a floor: a bot never drops the core of its army, whatever it sees.</summary>
    private const int CoreTypes = 3;
    private const int Artillery = 3, Sniper = 4, Recon = 5, Swarm = 7, Robot = 8;
    private const double AiUnitFloor = 0.08;
    /// <summary>Pull of the counter matrix on the mix: the hand-written pulls it replaces were about this strong.</summary>
    private const double CounterScale = 0.8;
    private const int SoldiersPerMedic = 6;
    private const int FirstMedicMinute = 6;
    private const double HarassReconShare = 0.2;

    private double[] _target = (double[])BaseMix.Clone();
    private int _lastRefreshSecond = -1000;
    private const int EarthGuardPop = 30;
    private const int SeenArmyFactor = 2;

    /// <summary>
    /// Share of Food in what the target mix costs in Food and Materials, the nation's versions counted: it sets the bot's food
    /// gathering. The infantry is all Food, the crewed vehicles about a third (decision 123), the AI's machines none.
    /// </summary>
    public double FoodShare(BotContext c)
    {
        double food = 0;
        for (int t = 0; t < _target.Length; t++)
        {
            if (_target[t] <= 0) continue;
            var cost = c.Sim.Content.Units[c.Sim.UnitFor(c.Player, CombatModel.Types[t])].Cost;
            int stocks = cost.Food + cost.Materials;
            if (stocks > 0) food += _target[t] * cost.Food / stocks;
        }
        return food;
    }

    public void Think(BotContext c)
    {
        if (c.Second - _lastRefreshSecond >= c.Profile.CompositionRefreshSeconds)
        {
            _lastRefreshSecond = c.Second;
            _target = TargetMix(c);
        }
        Produce(c);
    }

    private static double[] TargetMix(BotContext c)
    {
        var mix = (double[])BaseMix.Clone();
        // Artillery only once there is an army to escort it; raiders once there are workers worth raiding.
        if (c.Minute < 8 || c.Army.Count < 8) mix[Artillery] = 0;
        if (c.Minute < 5) mix[Recon] = 0;
        // The harasser wants its raiders early: three scout cars by minute 5 or 6.
        if (c.Strategy.Current == StrategyKind.Harass && c.Minute >= 3) mix[Recon] = HarassReconShare;
        // The enemy as last seen: what the scouts and the fights showed of it.
        var enemy = CombatModel.Composition(c.Sim, c.KnownEnemyArmy);
        double total = CombatModel.Total(enemy);
        double k = c.Profile.CounterStrength;
        if (total > 200 && k > 0)
            for (int i = 0; i < mix.Length; i++)
            {
                double pull = 0;
                for (int j = 0; j < mix.Length; j++) pull += enemy[j] / total * (CombatModel.Ratio(i, j) - 1);
                mix[i] += k * CounterScale * pull;
            }
        // The AI's units only once the programme unlocks them, so that the shares of the others (and the food the infantry
        // asks for) stay those of a bot without them; once unlocked, a floor even when the counters rate them low: a bot
        // that paid for its AI fields what it bought.
        for (int t = Swarm; t <= Robot; t++)
            mix[t] = c.Sim.TrainBlocker(c.Player, c.Sim.Content.Units[CombatModel.Types[t]]) != null ? 0 : System.Math.Max(mix[t], AiUnitFloor);
        double sum = 0;
        for (int i = 0; i < mix.Length; i++) { mix[i] = System.Math.Max(i < CoreTypes ? 0.05 : 0, mix[i]); sum += mix[i]; }
        for (int i = 0; i < mix.Length; i++) mix[i] /= sum;
        // Enemy Tourelles outrange everything but the guns: a floor of artillery, after the counters (which rate it low
        // against an army), as soon as there is an army to escort it.
        double siege = c.Army.Count >= 6 ? DefenseModule.SiegeShare(c) : 0;
        if (siege > mix[Artillery])
        {
            double rest = (1 - siege) / (1 - mix[Artillery]);
            for (int i = 0; i < mix.Length; i++) mix[i] = i == Artillery ? siege : mix[i] * rest;
        }
        return mix;
    }

    private void Produce(BotContext c)
    {
        var have = CombatModel.Composition(c.Sim, c.Army);
        int armyPop = 0, soldiers = 0, medics = 0;
        foreach (var u in c.Army)
        {
            var d = c.Sim.UnitDef(u);
            armyPop += d.Pop;
            if (d.Heal > 0) medics++;
            else if (d.Armor == ArmorClass.Infantry) soldiers++;
        }
        if (armyPop >= c.Profile.MaxArmyPop) return;
        // The ramp (Easy, Normal) only slows a bot left in peace: facing enemies on the Earth that may outnumber it, it trains up to
        // its ceiling. A scout sees about half an army (headless table "Ce que l'IA croyait"), hence the doubling. Units in
        // the queues count, so the ramp is not overshot by a full queue.
        // Only from the start of age 1: a match started further on (a scenario, a later age) comes with its army and
        // its economy, and the ramp would leave the Earth without new troops for ten minutes.
        if (c.Profile.ArmyRampPerMinute > 0 && c.Sim.Setup.Scenario == ScenarioCatalog.Default
            && armyPop >= SeenArmyFactor * KnownPop(c, c.KnownEnemyArmy)
            && armyPop + QueuedPop(c) >= c.Profile.ArmyCeiling(c.Minute)) return;
        if (armyPop >= c.Profile.SteadyArmyPop && armyPop >= KnownPop(c, c.TargetArmy)) return;
        // No enemy left on the Earth while one holds the orbit: a guard against a Return capsule is enough,
        // and the credits go to the fleet that must end the match up there.
        if (!c.EnemyOnEarth && OrbitModule.InPlay(c.Sim) && armyPop >= EarthGuardPop) return;
        int medicsWanted = c.Minute >= FirstMedicMinute ? soldiers / SoldiersPerMedic : 0;
        medics += Queued(c, c.Sim.UnitFor(c.Player, GameContent.MedicKey));
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || b.ProductionQueue.Count >= c.Profile.UnitQueue) continue;
            var def = c.Sim.BuildingDef(b);
            // What this building offers this bot's nation: its versions in place of the common units, its additions (Simulation.Trains).
            var trains = c.Sim.Trains(b);
            if (def.IsHeadquarters || trains.Length == 0) continue;
            UnitDef? pick = null;
            double bestGap = double.MinValue;
            double total = CombatModel.Total(have) + 1;
            foreach (var key in trains)
            {
                var u = c.Sim.Content.Units[key];
                // Ways back to a lost map are the orbit module's call, not army production; a unit of another map is not the Earth's army.
                if (u is { Delivers: not Delivery.None } or { Theatre: not GameContent.GroundTheatre } || c.Sim.TrainBlocker(c.Player, u) != null) continue;
                double gap;
                if ((u.BaseUnit ?? key) == GameContent.MedicKey)
                {
                    if (medics >= medicsWanted) continue;
                    gap = 1; // above any share gap: the soldiers it tends are already there
                }
                else
                {
                    int t = CombatModel.TypeOf(u);
                    double share = t < 0 ? 0.1 : _target[t];
                    if (share <= 0) continue;
                    gap = share - (t < 0 ? 0 : have[t] / total);
                }
                // A unique unit offered beside its common one (same type, same gap) takes its nation's share of that type.
                if (gap > bestGap || gap == bestGap && pick != null && u.Nation != null && CombatModel.TypeOf(u) == CombatModel.TypeOf(pick)
                    && c.CanAfford(c.Price(u)) && UniqueWanted(c, u)) { bestGap = gap; pick = u; }
            }
            if (pick == null) continue;
            if (!c.CanAfford(c.Price(pick)) || !c.PopRoom(pick.Pop + QueuedPop(c))) continue;
            c.Issue(Command.Train(c.Player, b.Id, pick.Index));
            if ((pick.BaseUnit ?? pick.Key) == GameContent.MedicKey) medics++;
            int ti = CombatModel.TypeOf(pick);
            if (ti >= 0) have[ti] += BotContext.Value(pick.Cost);
        }
    }

    /// <summary>
    /// Whether a unique unit offered beside its common one is due: while it makes less than its nation's
    /// <see cref="NationAi.UniqueSharePercent"/> of the units of its type, queued ones included.
    /// </summary>
    private static bool UniqueWanted(BotContext c, UnitDef unique)
    {
        int type = CombatModel.TypeOf(unique), mine = Queued(c, unique.Key), all = 0;
        foreach (var u in c.Army)
        {
            var d = c.Sim.UnitDef(u);
            if (CombatModel.TypeOf(d) != type) continue;
            all++;
            if (d == unique) mine++;
        }
        foreach (var b in c.Buildings)
            foreach (int q in b.ProductionQueue) if (CombatModel.TypeOf(c.Sim.Content.Units[q]) == type && q != unique.Index) all++;
        all += Queued(c, unique.Key);
        return mine * 100 < c.NationAi.UniqueSharePercent * (all + 1);
    }

    private static int Queued(BotContext c, string key)
    {
        int index = c.Sim.Content.Units.IndexOf(key), n = 0;
        foreach (var b in c.Buildings)
            foreach (int q in b.ProductionQueue) if (q == index) n++;
        return n;
    }

    internal static int ArmyPop(BotContext c, System.Collections.Generic.List<Entity> army)
    {
        int pop = 0;
        foreach (var u in army) pop += c.Sim.UnitDef(u).Pop;
        return pop;
    }

    internal static int KnownPop(BotContext c, System.Collections.Generic.List<KnownUnit> army)
    {
        int pop = 0;
        foreach (var u in army) pop += c.Sim.Content.Units[u.DefIndex].Pop;
        return pop;
    }

    private static int QueuedPop(BotContext c)
    {
        int pop = 0;
        foreach (var b in c.Buildings)
            foreach (int q in b.ProductionQueue) pop += c.Sim.Content.Units[q].Pop;
        return pop;
    }
}
