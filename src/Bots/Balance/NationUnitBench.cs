using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;

namespace Kardashev.Bots.Balance;

/// <summary>One line of a unique unit's bench: how much of the opponent's value one unit of value beats, both ways.</summary>
public sealed record UnitBenchLine(string Opponent, string Role, double Ratio, double Reverse, bool Pass, string Rule);

/// <summary>
/// The bench of a civilisation's unique unit (docs/design/civilisations/GABARIT.md, section 4), at equal cost on the combat
/// bench of the Earth: against its family (the common unit it replaces or joins), against each common unit with a damage
/// bonus on its armour (its counters, which must still beat it), and, for reading, against the other combat units.
/// </summary>
public static class NationUnitBench
{
    public const int Budget = 1500;
    /// <summary>Against its family, at equal cost: neither crushing nor useless (between 2/3 and 1.5 times its value).</summary>
    public const double FamilyLow = 0.67, FamilyHigh = 1.5;
    /// <summary>A counter beats the unit by at least this much of its own value.</summary>
    public const double CounterMin = 1.2;
    /// <summary>The unit beats what it has a damage bonus against, at equal cost.</summary>
    public const double TargetMin = 1.0;

    /// <summary>Null when the bench cannot play this unit yet: it plays the Earth's units only.</summary>
    public static List<UnitBenchLine>? Lines(GameContent content, UnitDef unit)
    {
        if (unit.BaseUnit == null || unit.Theatre != GameContent.GroundTheatre) return null;
        var lines = new List<UnitBenchLine>();
        var family = content.Units[unit.BaseUnit];
        double toFamily = CombatBench.BreakEvenRatio(unit.Key, family.Key, Budget, content);
        lines.Add(new UnitBenchLine(family.Key, "famille", toFamily, CombatBench.BreakEvenRatio(family.Key, unit.Key, Budget, content),
            toFamily >= FamilyLow && toFamily <= FamilyHigh, $"entre {FamilyLow:0.00} et {FamilyHigh:0.00}"));
        // The AI's units (GameContent.ArtificialIntelligence.cs) are left out: they come late, only with an AI programme, and
        // their counters are the jamming and the common machines, which the bots' CombatModel holds.
        var others = content.Units.All.Where(u => u.Nation == null && u.Theatre == unit.Theatre && u.Key != family.Key
            && u.Damage > 0 && u.Delivers == Delivery.None && !u.CanGather && u.AiLevel == 0).ToList();
        foreach (var o in others)
        {
            // Its target: it has a damage bonus on the opponent's armour, and must win at equal cost. Its counter: the
            // opponent has one on its armour (and it has none back), and must still win. Mutual bonuses: its target.
            bool target = unit.Bonuses.Any(b => b.Against == o.Armor && b.Percent > 0);
            bool counter = !target && o.Bonuses.Any(b => b.Against == unit.Armor && b.Percent > 0);
            double ratio = CombatBench.BreakEvenRatio(unit.Key, o.Key, Budget, content);
            double reverse = CombatBench.BreakEvenRatio(o.Key, unit.Key, Budget, content);
            string role = target ? "cible" : counter ? "contre" : "autre";
            bool pass = target ? ratio >= TargetMin : !counter || reverse >= CounterMin;
            string rule = target ? $"elle gagne, au moins {TargetMin:0.0}" : counter ? $"le contre gagne, au moins {CounterMin:0.0}" : "";
            lines.Add(new UnitBenchLine(o.Key, role, ratio, reverse, pass, rule));
        }
        if (!lines.Any(l => l.Role == "contre"))
            lines.Add(new UnitBenchLine("-", "contre", 0, 0, false, "aucune unité commune ne la contre"));
        return lines;
    }
}
