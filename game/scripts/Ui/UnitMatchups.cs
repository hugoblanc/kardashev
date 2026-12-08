using System.Collections.Generic;
using System.Linq;
using System.Text;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// "Fort contre / Faible contre" lines of a unit's tooltip, read from the damage bonuses of the content, so that they
/// never drift from the numbers: strong against the armour it has a bonus on, weak against the units that have a bonus
/// on its own armour, and of little use against the armour it has a heavy malus on. Only the units of the same map count.
/// </summary>
public static class UnitMatchups
{
    /// <summary>A malus at least this heavy reads as "peu efficace contre".</summary>
    private const int HeavyMalus = -50;

    public static string Describe(GameContent content, UnitDef u)
    {
        if (u.Damage <= 0) return "";
        var units = content.Units.All.Where(d => d.Theatre == u.Theatre && d.Delivers == Delivery.None && d.Speed.Raw > 0).ToList();
        var strong = Names(units, u.Bonuses.Where(b => b.Percent > 0).Select(b => b.Against));
        // A unit it hunts is not also listed as a threat: the anti-air battery beats the drones that have a bonus on vehicles.
        var weak = units.Where(d => d.Key != u.Key && d.Damage > 0 && !d.CanGather && d.Bonuses.Any(b => b.Against == u.Armor && b.Percent > 0))
                        .Select(d => d.Name).Where(n => !strong.Contains(n)).ToList();
        var poor = Names(units, u.Bonuses.Where(b => b.Percent <= HeavyMalus && b.Against != ArmorClass.Civilian).Select(b => b.Against))
                        .Where(n => n != u.Name).ToList();
        var sb = new StringBuilder();
        if (strong.Count > 0) sb.Append("Fort contre : ").Append(string.Join(", ", strong)).Append('\n');
        if (weak.Count > 0) sb.Append("Faible contre : ").Append(string.Join(", ", weak)).Append('\n');
        if (poor.Count > 0) sb.Append("Peu efficace contre : ").Append(string.Join(", ", poor)).Append('\n');
        return sb.ToString();
    }

    private static List<string> Names(List<UnitDef> units, IEnumerable<ArmorClass> armours)
    {
        var names = new List<string>();
        foreach (var armour in armours)
        {
            if (armour == ArmorClass.Building) { names.Add("bâtiments"); continue; }
            if (armour == ArmorClass.Civilian) { names.Add("ouvriers"); continue; }
            names.AddRange(units.Where(d => d.Armor == armour && d.Damage > 0 && !d.CanGather || d.Armor == armour && d.Heal > 0).Select(d => d.Name));
        }
        return names.Distinct().ToList();
    }
}
