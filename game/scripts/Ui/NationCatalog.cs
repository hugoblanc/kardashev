using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The civilisations as the menus show them, read from the content (GameContent.Nations.cs): a new nation appears in every
/// menu, with its description, without touching the client.
/// </summary>
public static class NationCatalog
{
    private static GameContent Content => Guide.GuideBook.Content;

    public static IReadOnlyList<NationDef> All => Content.Nations.All;

    /// <summary>The first nation of the content: the player's default.</summary>
    public static string Default => All[0].Key;

    public static bool Contains(string key) => Content.Nations.Contains(key);

    public static string Name(string key) => Content.Nations.Contains(key) ? Content.Nations[key].Name : key;

    /// <summary>
    /// The nation of a seat around the table when the player's is <paramref name="mine"/>: the player's own at seat 0, then
    /// the next ones in the content's order (with two nations: the other one, then the player's again).
    /// </summary>
    public static string AtSeat(string mine, int seat)
    {
        int start = Content.Nations.Contains(mine) ? Content.Nations.IndexOf(mine) : 0;
        return All[(start + seat) % All.Count].Key;
    }

    /// <summary>What the nation is: how it plays, its bonus, its genius, its own units. Several lines, for a tooltip or a panel.</summary>
    public static string Describe(string key)
    {
        if (!Content.Nations.Contains(key)) return "";
        var n = Content.Nations[key];
        var lines = new List<string>();
        if (n.Identity.Length > 0) lines.Add(n.Identity);
        lines.Add("Bonus : " + n.Description);
        if (Content.Geniuses.Contains(n.Genius)) lines.Add($"Génie : {Content.Geniuses[n.Genius].Name}, {Content.Geniuses[n.Genius].Title}");
        if (UniqueUnits(n) is { Length: > 0 } units) lines.Add("Unités propres : " + units);
        if (!string.IsNullOrEmpty(n.AiRace)) lines.Add("Course à l'IA : " + n.AiRace);
        return string.Join("\n", lines);
    }

    /// <summary>"Marine (Base militaire, remplace l'unité Fantassin)": each unique unit, where it trains and what it replaces.</summary>
    public static string UniqueUnits(NationDef n) => string.Join(" ; ", n.UniqueUnits.Select(nu =>
    {
        var u = Content.Units[nu.Unit];
        string where = Content.Buildings[nu.Building].Name;
        string age = u.Age > 1 ? $", âge {u.Age}" : "";
        string how = nu.Replaces ? $"remplace l'unité {Content.Units[u.BaseUnit!].Name}" : "en plus des unités communes";
        return $"{u.Name} ({where}, {how}{age})";
    }));

    /// <summary>"Unité propre aux États-Unis, à la place du Fantassin, dont elle a les améliorations." for a nation's unit.</summary>
    public static string UnitOrigin(UnitDef u)
    {
        if (u.Nation == null || u.BaseUnit == null) return "";
        var entry = Content.Nations[u.Nation].UniqueUnits.FirstOrDefault(nu => nu.Unit == u.Key);
        string common = Content.Units[u.BaseUnit].Name;
        string how = entry.Replaces ? $"à la place de l'unité {common}" : $"de la famille {common}";
        return $"Unité propre : {Name(u.Nation)}, {how}, dont elle reçoit les améliorations.";
    }

    /// <summary>A nation menu: one entry per nation, each with its description as a tooltip, and the chosen one's on the closed list.</summary>
    public static OptionButton Describe(OptionButton choice, string? lead = null)
    {
        string prefix = lead == null ? "" : lead + "\n";
        for (int i = 0; i < All.Count && i < choice.ItemCount; i++) choice.SetItemTooltip(i, Describe(All[i].Key));
        void Show(long i) => choice.TooltipText = prefix + (i >= 0 && i < All.Count ? Describe(All[(int)i].Key) : "");
        Show(choice.Selected);
        choice.ItemSelected += Show;
        return choice;
    }
}
