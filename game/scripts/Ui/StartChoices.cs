using System.Collections.Generic;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Ui;

/// <summary>
/// The menu's « Âge de départ », in the solo and multiplayer setups: the start of each age first, as in Age of Empires
/// (ScenarioCatalog.ForAge: a good match the moment that age opens, every map before it developed), then the finer age 1
/// starting points testers use. An age the menu does not offer yet (MatchSetupPanel.ClientMaxAge) is listed greyed.
/// </summary>
public static class StartChoices
{
    public static readonly IReadOnlyList<ScenarioDef> All =
    [
        ScenarioCatalog.ForAge(1), ScenarioCatalog.ForAge(2), ScenarioCatalog.ForAge(3), ScenarioCatalog.ForAge(4),
        ScenarioCatalog.Eco, ScenarioCatalog.Military, ScenarioCatalog.Space, ScenarioCatalog.EndOfAge1,
    ];

    /// <summary>« 2 - Planétaire » for an age start, « 1 - Militaire » for a finer point of age 1.</summary>
    public static string Label(ScenarioDef s)
    {
        if (s.Key != ScenarioCatalog.ForAge(s.StartAge).Key) return $"{s.StartAge} - {s.Name}";
        string age = MatchSetupPanel.Ages[s.StartAge - 1];
        return s.StartAge > MatchSetupPanel.ClientMaxAge ? $"{age} (bientôt)" : age;
    }

    public static string Tooltip(ScenarioDef s) => s.StartAge > MatchSetupPanel.ClientMaxAge
        ? "Bientôt : cet âge n'est pas encore jouable.\n" + s.Description
        : s.Description;

    /// <summary>Greys the ages the menu does not offer and gives each item its description.</summary>
    public static void Decorate(Godot.OptionButton choice)
    {
        for (int i = 0; i < All.Count; i++)
        {
            choice.SetItemTooltip(i, Tooltip(All[i]));
            if (All[i].StartAge > MatchSetupPanel.ClientMaxAge) choice.SetItemDisabled(i, true);
        }
    }

    /// <summary>Index of a starting point by key, or 0 (the normal start) for an unknown one or one the menu does not offer.</summary>
    public static int IndexOf(string key)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Key == key && All[i].StartAge <= MatchSetupPanel.ClientMaxAge) return i;
        return 0;
    }
}
