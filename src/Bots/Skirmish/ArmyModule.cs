using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Army production: a target mix by value, pulled toward the counters of what the enemy fields
/// (refreshed at the level's pace), and each production building trains the most missing type.
/// </summary>
internal sealed class ArmyModule
{
    // infantry, tank, drone, artillery
    private static readonly double[] BaseMix = [0.35, 0.30, 0.25, 0.10];
    private double[] _target = (double[])BaseMix.Clone();
    private int _lastRefreshSecond = -1000;
    private const int EarthGuardPop = 30;

    public double InfantryShare => _target[0];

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
        // Artillery only once there is an army to escort it.
        if (c.Minute < 8 || c.Army.Count < 8) mix[3] = 0;
        var enemy = CombatModel.Composition(c.Sim, c.EnemyArmy);
        double total = CombatModel.Total(enemy);
        double k = c.Profile.CounterStrength;
        if (total > 200 && k > 0)
        {
            double inf = enemy[0] / total, tank = enemy[1] / total, drone = enemy[2] / total, art = enemy[3] / total;
            mix[0] += k * (drone - 0.5 * tank);
            mix[1] += k * (inf - 0.5 * drone);
            mix[2] += k * (tank + art - 0.5 * inf);
        }
        double sum = 0;
        for (int i = 0; i < mix.Length; i++) { if (i < 3) mix[i] = System.Math.Max(0.05, mix[i]); sum += mix[i]; }
        for (int i = 0; i < mix.Length; i++) mix[i] /= sum;
        return mix;
    }

    private void Produce(BotContext c)
    {
        var have = CombatModel.Composition(c.Sim, c.Army);
        int armyPop = 0;
        foreach (var u in c.Army) armyPop += c.Sim.UnitDef(u).Pop;
        if (armyPop >= c.Profile.MaxArmyPop) return;
        // No enemy left on the Earth while one holds the orbit: a guard against a Return capsule is enough,
        // and the credits go to the fleet that must end the match up there.
        if (c.EnemyHq == null && OrbitModule.InPlay(c.Sim) && armyPop >= EarthGuardPop) return;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || b.ProductionQueue.Count >= c.Profile.UnitQueue) continue;
            var def = c.Sim.BuildingDef(b);
            if (def.IsHeadquarters || def.Trains.Length == 0) continue;
            string? pick = null;
            double bestGap = double.MinValue;
            double total = CombatModel.Total(have) + 1;
            foreach (var key in def.Trains)
            {
                // Ways back to a lost map are the orbit module's call, not army production.
                if (c.Sim.Content.Units[key].Delivers != Kardashev.Sim.Content.Delivery.None) continue;
                int t = CombatModel.TypeIndex(key);
                double share = t < 0 ? 0.1 : _target[t];
                if (share <= 0) continue;
                double gap = share - (t < 0 ? 0 : have[t] / total);
                if (gap > bestGap) { bestGap = gap; pick = key; }
            }
            if (pick == null) continue;
            var unit = c.Sim.Content.Units[pick];
            if (!c.CanAfford(unit.Cost) || !c.PopRoom(unit.Pop + QueuedPop(c))) continue;
            c.Issue(Command.Train(c.Player, b.Id, unit.Index));
            int ti = CombatModel.TypeIndex(pick);
            if (ti >= 0) have[ti] += BotContext.Value(unit.Cost);
        }
    }

    private static int QueuedPop(BotContext c)
    {
        int pop = 0;
        foreach (var b in c.Buildings)
            foreach (int q in b.ProductionQueue) pop += c.Sim.Content.Units[q].Pop;
        return pop;
    }
}
