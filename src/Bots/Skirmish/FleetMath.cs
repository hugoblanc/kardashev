using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// How the bots weigh a fleet, on any map beyond the Earth (the orbit, the solar system): its value, its strength
/// against another fleet through the triangle's bonuses, and the ship of a list that best answers an armour. One copy
/// for OrbitModule, PetalModule and SolarModule, with the steering both fleets share (falling back, waiting, attack-moving). Hit points are read against the real maximum (<see cref="Kardashev.Sim.Simulation.MaxHp"/>),
/// not the catalogue's: a +15 % upgrade does not make a fresh ship count for 1.15, nor a -30 % one look wounded.
/// </summary>
internal static class FleetMath
{
    /// <summary>A unit that fights and moves, and does not gather: a warship of the orbit or the system.</summary>
    public static bool IsWarship(UnitDef def) => def.Damage > 0 && !def.CanGather && def.Speed > Fix.Zero;

    /// <summary>A weaponless ship that repairs the others (india.md, Vaisseau-atelier): it follows the line, it never fights.</summary>
    public static bool IsTender(UnitDef def) => def.Damage <= 0 && def.RepairPerSecond > 0 && !def.CanGather && def.Speed > Fix.Zero;

    /// <summary>Sum of what the ships cost (<see cref="ShipValue"/>).</summary>
    public static int Value(BotContext c, List<Entity> ships)
    {
        int v = 0;
        foreach (var u in ships) v += ShipValue(c.Sim.UnitDef(u).Cost);
        return v;
    }

    /// <summary>
    /// What a ship costs: one point per unit of any space stock, a third of a point per Credit. A Frégate laser's 240 is
    /// 800 Credits through the Nanofabrique and the Pas de tir, so a ship paid partly in Credits (the Frégate clé en main)
    /// is not counted half as strong again as the one it replaces.
    /// </summary>
    public static int ShipValue(Cost cost) => BotContext.Value(cost) - cost.Credits * 2 / 3;

    /// <summary>Share of its full hit points this entity still has, 0 to 1.</summary>
    public static double Health(BotContext c, Entity e) => (double)e.Hp / c.Sim.MaxHp(e);

    /// <summary>
    /// Value weighted by remaining hit points and by the triangle: each ship counts for its bonus against the ships it
    /// faces, on average by their value (a Chasseur facing only Torpilleurs counts double).
    /// </summary>
    public static double Strength(BotContext c, List<Entity> ships, List<Entity> against)
    {
        double s = 0, faced = 0;
        foreach (var e in against) faced += FleetMath.ShipValue(c.Sim.UnitDef(e).Cost);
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
                    edge += (1 + BonusPercent(def, foe.Armor) / 100.0) * FleetMath.ShipValue(foe.Cost) / faced;
                }
            }
            s += FleetMath.ShipValue(def.Cost) * (double)u.Hp / c.Sim.MaxHp(u) * edge;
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

    // Steering shared by the orbit's and the system's fleets ------------------------------------------------

    /// <summary>
    /// The strike is losing where it fights: the enemy ships within 14 tiles of the fleet's centre (gathered in
    /// <paramref name="local"/>) outweigh it by <paramref name="retreatRatio"/>. Never with a ratio of 0.
    /// </summary>
    public static bool Losing(BotContext c, List<Entity> fleet, List<Entity> enemies, List<Entity> local, double retreatRatio)
    {
        if (retreatRatio <= 0) return false;
        var center = BotContext.Centroid(fleet);
        local.Clear();
        foreach (var e in enemies) if (BotContext.Within(e.Position, center, 14)) local.Add(e);
        if (local.Count == 0) return false;
        return Strength(c, fleet, local) < retreatRatio * Strength(c, local, fleet);
    }

    /// <summary>Each ship waits at its own spot of a 5 x 5 grid around <paramref name="staging"/>, chosen by its id.</summary>
    public static void Hold(BotContext c, List<Entity> fleet, FixVec2 staging)
    {
        foreach (var u in fleet)
        {
            int k = u.Id * 17 % 25;
            var spot = new FixVec2(staging.X + Fix.Cents(150) * (k % 5 - 2), staging.Y + Fix.Cents(150) * (k / 5 - 2));
            if (BotContext.Within(u.Position, spot, 2)) continue;
            AttackMove(c, u, spot);
        }
    }

    /// <summary>Re-issued only when the goal moved, so ships keep shooting what they engaged on the way.</summary>
    public static void AttackMove(BotContext c, Entity u, FixVec2 goal)
    {
        if (c.Busy.Contains(u.Id)) return;
        if (u.Order is OrderKind.AttackMove or OrderKind.Attack && BotContext.Within(u.TargetPos, goal, 3)) return;
        if (u.Order == OrderKind.Attack && u.TargetId != 0) return;
        c.Issue(Command.AttackMove(c.Player, [u.Id], goal));
    }
}
