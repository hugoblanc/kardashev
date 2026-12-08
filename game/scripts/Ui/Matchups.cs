using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// Who beats whom, read from the damage bonuses of the content (<see cref="UnitDef.Bonuses"/>): the production
/// tooltips and the guide's "Qui bat qui" page say the same thing as the simulation, whatever the balance becomes.
/// </summary>
public static class Matchups
{
    /// <summary>The combat units of a map: trained, not a return to another map, and able to fire.</summary>
    public static List<UnitDef> CombatUnits(GameContent content, string theatre) =>
        content.Units.All.Where(u => u.Theatre == theatre && u.Damage > 0 && u.Delivers == Delivery.None && !u.CanGather).ToList();

    /// <summary>What wears this armour on that map, in words: unit names, or "bâtiments", "ouvriers".</summary>
    public static string Targets(GameContent content, ArmorClass armor, string theatre)
    {
        if (armor == ArmorClass.Building) return "bâtiments";
        if (armor == ArmorClass.Civilian) return theatre == GameContent.GroundTheatre ? "ouvriers" : "Cargos et Constellations";
        var names = content.Units.All.Where(u => u.Theatre == theatre && u.Armor == armor && u.Delivers == Delivery.None).Select(u => u.Name).ToList();
        return names.Count > 0 ? string.Join(", ", names) : armor.ToString();
    }

    /// <summary>"Fort contre", "Faible contre" and "Peu efficace contre" lines for a combat unit; empty for the others.</summary>
    public static IEnumerable<string> Lines(GameContent content, UnitDef u)
    {
        if (u.Damage <= 0) yield break;
        var strong = u.Bonuses.Where(b => b.Percent > 0).Select(b => $"{Targets(content, b.Against, u.Theatre)} (+{b.Percent} %)").ToList();
        if (strong.Count > 0) yield return "Fort contre : " + string.Join(", ", strong);
        var threats = CombatUnits(content, u.Theatre)
            .Where(o => o != u && o.Bonuses.Any(b => b.Against == u.Armor && b.Percent > 0))
            .Select(o => $"{o.Name} (+{o.Bonuses.First(b => b.Against == u.Armor).Percent} %)").ToList();
        if (threats.Count > 0) yield return "Faible contre : " + string.Join(", ", threats);
        var weak = u.Bonuses.Where(b => b.Percent < 0).Select(b => $"{Targets(content, b.Against, u.Theatre)} ({b.Percent} %)").ToList();
        if (weak.Count > 0) yield return "Peu efficace contre : " + string.Join(", ", weak);
    }
}
