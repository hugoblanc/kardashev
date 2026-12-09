using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// How the bots weigh a fleet, on any map beyond the Earth (the orbit, the solar system): its value, its strength
/// against another fleet through the triangle's bonuses, and the ship of a list that best answers an armour. One copy
/// for OrbitModule, PetalModule and SolarModule. Hit points are read against the real maximum (<see cref="Kardashev.Sim.Simulation.MaxHp"/>),
/// not the catalogue's: a +15 % upgrade does not make a fresh ship count for 1.15, nor a -30 % one look wounded.
/// </summary>
internal static class FleetMath
{
    /// <summary>A unit that fights and moves, and does not gather: a warship of the orbit or the system.</summary>
    public static bool IsWarship(UnitDef def) => def.Damage > 0 && !def.CanGather && def.Speed > Fix.Zero;

    /// <summary>Sum of what the ships cost (one point per unit of any stock).</summary>
    public static int Value(BotContext c, List<Entity> ships)
    {
        int v = 0;
        foreach (var u in ships) v += c.Value(u);
        return v;
    }

    /// <summary>Share of its full hit points this entity still has, 0 to 1.</summary>
    public static double Health(BotContext c, Entity e) => (double)e.Hp / c.Sim.MaxHp(e);

    /// <summary>
    /// Value weighted by remaining hit points and by the triangle: each ship counts for its bonus against the ships it
    /// faces, on average by their value (a Chasseur facing only Torpilleurs counts double).
    /// </summary>
    public static double Strength(BotContext c, List<Entity> ships, List<Entity> against)
    {
        double s = 0, faced = 0;
        foreach (var e in against) faced += BotContext.Value(c.Sim.UnitDef(e).Cost);
        foreach (var u in ships)
        {
            var def = c.Sim.UnitDef(u);
            double edge = 1;
            if (faced > 0)
            {
                edge = 0;
                foreach (var e in against)
                {
                    var foe = c.Sim.UnitDef(e);
                    edge += (1 + BonusPercent(def, foe.Armor) / 100.0) * BotContext.Value(foe.Cost) / faced;
                }
            }
            s += BotContext.Value(def.Cost) * (double)u.Hp / c.Sim.MaxHp(u) * edge;
        }
        return s;
    }

    /// <summary>The ship of the list with the biggest bonus against this armour (the first on a tie).</summary>
    public static int BestAgainst(UnitDef[] ships, ArmorClass armor)
    {
        int best = 0;
        double bestEdge = double.MinValue;
        for (int k = 0; k < ships.Length; k++)
        {
            double edge = 1 + BonusPercent(ships[k], armor) / 100.0;
            if (edge > bestEdge) { bestEdge = edge; best = k; }
        }
        return best;
    }

    public static int BonusPercent(UnitDef def, ArmorClass armor)
    {
        foreach (var b in def.Bonuses) if (b.Against == armor) return b.Percent;
        return 0;
    }

    public static int[] Ids(List<Entity> units)
    {
        var ids = new int[units.Count];
        for (int i = 0; i < units.Count; i++) ids[i] = units[i].Id;
        return ids;
    }
}
