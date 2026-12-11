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
    /// <summary>
    /// The common combat units of a map: trained, not a return to another map, and able to fire. A nation's unit is named
    /// by its family (UnitDef.BaseUnit) in the others' lines, and its own lines say how it differs.
    /// </summary>
    public static List<UnitDef> CombatUnits(GameContent content, string theatre) =>
        content.Units.All.Where(u => u.Theatre == theatre && u.Nation == null && Fights(u)).ToList();

    private static bool Fights(UnitDef u) => u.Damage > 0 && u.Delivers == Delivery.None && !u.CanGather;

    /// <summary>What wears this armour on that map, in words: unit names, or "bâtiments", "ouvriers"; empty if nothing else does.</summary>
    public static string Targets(GameContent content, ArmorClass armor, string theatre, UnitDef? except = null)
    {
        if (armor == ArmorClass.Building) return "bâtiments";
        if (armor == ArmorClass.Civilian) return theatre switch
        {
            GameContent.GroundTheatre => "ouvriers",
            GameContent.SolarTheatre => "Essaims de construction",
            GameContent.OrbitTheatre => "Cargos et Constellations",
            GameContent.GalaxyTheatre => "Réplicateurs et Sondes galactiques",
            // A map without its own words yet: its civilian units, from the content.
            _ => string.Join(", ", content.Units.All.Where(u => u.Theatre == theatre && u.Armor == ArmorClass.Civilian && u.Delivers == Delivery.None).Select(u => u.Name)),
        };
        var names = content.Units.All.Where(u => u.Theatre == theatre && u.Nation == null && u.Armor == armor && u.Delivers == Delivery.None && u != except && u.Key != except?.BaseUnit)
            .Select(u => u.Name).ToList();
        return string.Join(", ", names);
    }

    /// <summary>"Fort contre", "Faible contre" and "Peu efficace contre" lines for a combat unit; empty for the others.</summary>
    public static IEnumerable<string> Lines(GameContent content, UnitDef u)
    {
        if (!Fights(u)) yield break;
        var strong = u.Bonuses.Where(b => b.Percent > 0).Select(b => (Who: Targets(content, b.Against, u.Theatre, u), b.Percent))
            .Where(t => t.Who.Length > 0).Select(t => $"{t.Who} (+{t.Percent} %)").ToList();
        if (strong.Count > 0) yield return "Fort contre : " + string.Join(", ", strong);
        var threats = CombatUnits(content, u.Theatre)
            // A unit already named under "Fort contre" is not also a threat: the pair would read as a contradiction.
            .Where(o => o != u && o.Key != u.BaseUnit && o.Bonuses.Any(b => b.Against == u.Armor && b.Percent > 0)
                && !u.Bonuses.Any(b => b.Against == o.Armor && b.Percent > 0))
            .Select(o => $"{o.Name} (+{o.Bonuses.First(b => b.Against == u.Armor).Percent} %)").ToList();
        if (threats.Count > 0) yield return "Faible contre : " + string.Join(", ", threats);
        var weak = u.Bonuses.Where(b => b.Percent < 0).Select(b => (Who: Targets(content, b.Against, u.Theatre, u), b.Percent))
            .Where(t => t.Who.Length > 0).Select(t => $"{t.Who} ({t.Percent} %)").ToList();
        if (weak.Count > 0) yield return "Peu efficace contre : " + string.Join(", ", weak);
    }
}
