using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The bot's picture of who beats whom, measured with the combat bench (--bench, budget 1500):
/// how much enemy value one unit of value beats in an even fight. Unknown units count as 1.
/// </summary>
internal static class CombatModel
{
    public static readonly string[] Types = ["infantry", "tank", "drone", "artillery", "sniper", "recon", "antiair",
                                             Kardashev.Sim.Content.GameContent.AutonomousSwarmKey, Kardashev.Sim.Content.GameContent.CombatRobotKey];

    // Measured on 8 December 2026 with the four ground units of docs/design/unites-sol-age1.md (--bench prints it); the
    // artillery row and column again on 11 December with its shells (blast, minimum range, flight). Its shells cannot hit
    // drones: the bench reads 14.6 there (drones never lose a unit), capped by hand at 4 so one counter does not swamp the mix.
    // The AI's units (swarm, robot: GameContent.ArtificialIntelligence.cs) on 12 December 2026, a Compute counted double
    // (CombatBench.Value); the jamming makes the anti-air battery's 9.8 against the swarm, capped like the drones' 14.6.
    private static readonly double[,] Matrix =
    {
        //            infantry tank  drone artillery sniper recon antiair swarm robot
        /* infantry */ { 1.0,  0.4,  2.2,  0.95, 0.6,  1.2,  1.35, 1.15, 0.55 },
        /* tank     */ { 2.0,  1.0,  0.5,  1.3,  2.8,  1.4,  1.65, 1.0,  0.95 },
        /* drone    */ { 0.4,  1.9,  1.0,  4.0,  1.05, 1.5,  0.3,  0.7,  2.3 },
        /* artillery*/ { 1.05, 0.8,  0.25, 1.0,  1.1,  0.25, 1.1,  0.25, 0.75 },
        /* sniper   */ { 1.5,  0.3,  0.85, 0.8,  1.0,  0.65, 0.8,  0.45, 0.4 },
        /* recon    */ { 0.8,  0.7,  0.6,  4.0,  1.35, 1.0,  1.15, 1.2,  0.65 },
        /* antiair  */ { 0.7,  0.55, 2.6,  0.85, 1.1,  0.85, 1.0,  4.0,  1.0 },
        /* swarm    */ { 0.85, 0.9,  1.4,  4.0,  2.2,  0.75, 0.25, 1.0,  1.0 },
        /* robot    */ { 1.3,  0.95, 0.4,  1.05, 2.0,  1.3,  0.8,  0.75, 1.0 },
    };

    /// <summary>Row <paramref name="i"/> against column <paramref name="j"/>: how much enemy value one unit of value beats.</summary>
    public static double Ratio(int i, int j) => Matrix[i, j];

    public static int TypeIndex(string key) => System.Array.IndexOf(Types, key);

    /// <summary>A nation's unit counts as the common unit it is a version of (UnitDef.BaseUnit): a Marine is infantry.</summary>
    public static int TypeOf(Kardashev.Sim.Content.UnitDef def) => TypeIndex(def.BaseUnit ?? def.Key);

    /// <summary>Value of each army type (hp-weighted), indexed like <see cref="Types"/>.</summary>
    public static double[] Composition(Simulation sim, List<Entity> units)
    {
        var v = new double[Types.Length];
        foreach (var u in units)
        {
            var def = sim.UnitDef(u);
            int t = TypeOf(def);
            if (t < 0) continue;
            v[t] += BotContext.Value(def.Cost) * (double)u.Hp / sim.MaxHp(u);
        }
        return v;
    }

    /// <summary>The same for enemy units as last seen (<see cref="Intel"/>): their health is the one seen then.</summary>
    public static double[] Composition(Simulation sim, List<KnownUnit> units)
    {
        var v = new double[Types.Length];
        foreach (var u in units)
        {
            var def = sim.Content.Units[u.DefIndex];
            int t = TypeOf(def);
            if (t >= 0) v[t] += BotContext.Value(def.Cost) * u.HpShare;
        }
        return v;
    }

    public static double Total(double[] comp)
    {
        double s = 0;
        foreach (var x in comp) s += x;
        return s;
    }

    /// <summary>
    /// Fighting strength of an army against another composition: its value, each type weighted by
    /// how well it fares against the enemy mix. Compare two results of this call to see who wins.
    /// </summary>
    public static double Strength(double[] mine, double[] theirs)
    {
        double total = Total(theirs);
        double s = 0;
        for (int i = 0; i < Types.Length; i++)
        {
            if (mine[i] <= 0) continue;
            double eff = 1;
            if (total > 0)
            {
                eff = 0;
                for (int j = 0; j < Types.Length; j++) eff += theirs[j] / total * Matrix[i, j];
            }
            s += mine[i] * eff;
        }
        return s;
    }

    /// <summary>Preference of an attacker type for a target type, for focus fire (higher first).</summary>
    public static double Preference(Kardashev.Sim.Content.UnitDef attacker, Kardashev.Sim.Content.UnitDef target)
    {
        int i = TypeOf(attacker), j = TypeOf(target);
        if (i < 0) return 1;
        if (j < 0) return target.CanGather ? 0.3 : 0.1;
        return Matrix[i, j];
    }
}
