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
    public static readonly string[] Types = ["infantry", "tank", "drone", "artillery"];

    private static readonly double[,] Matrix =
    {
        //            infantry tank  drone artillery
        /* infantry */ { 1.0, 0.4, 2.2, 1.5 },
        /* tank     */ { 2.0, 1.0, 0.5, 1.8 },
        /* drone    */ { 0.4, 1.9, 1.0, 1.5 },
        /* artillery*/ { 0.65, 0.55, 0.65, 1.0 },
    };

    public static int TypeIndex(string key) => System.Array.IndexOf(Types, key);

    /// <summary>Value of each army type (hp-weighted), indexed like <see cref="Types"/>.</summary>
    public static double[] Composition(Simulation sim, List<Entity> units)
    {
        var v = new double[Types.Length];
        foreach (var u in units)
        {
            var def = sim.UnitDef(u);
            int t = TypeIndex(def.Key);
            if (t < 0) continue;
            v[t] += BotContext.Value(def.Cost) * (double)u.Hp / def.Hp;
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
    public static double Preference(string attacker, string target)
    {
        int i = TypeIndex(attacker), j = TypeIndex(target);
        if (i < 0) return 1;
        if (j < 0) return target == "worker" ? 0.3 : 0.1;
        return Matrix[i, j];
    }
}
