using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The sheet of a unit type, read from the content: what a player compares before a fight (hit points, damage, rate,
/// range, sight, speed, armour), for the selection panel and the production tooltips. Short labels, one value each, so a
/// whole sheet holds on one line of the panel at 1280 x 720.
/// </summary>
public static class UnitSheet
{
    /// <summary>One figure of the sheet: its short label, its value, and the word that says what it means.</summary>
    public readonly record struct Entry(string Label, string Value, string Hint);

    public static string ArmorName(ArmorClass armor) => armor switch
    {
        ArmorClass.Civilian => "Civil",
        ArmorClass.Infantry => "Infanterie",
        ArmorClass.Vehicle => "Véhicule",
        ArmorClass.Air => "Aérien",
        ArmorClass.Siege => "Siège",
        ArmorClass.Building => "Bâtiment",
        ArmorClass.Ship => "Vaisseau",
        ArmorClass.Fighter => "Chasseur",
        ArmorClass.Torpedo => "Torpilleur",
        ArmorClass.Drone => "Drone",
        _ => armor.ToString(),
    };

    /// <summary>Range in tiles, as the simulation reads it from the unit's edge.</summary>
    public static float Range(UnitDef u) => SimBridge.ToFloat(u.Range);

    /// <summary>
    /// Closest a unit can fire at, in tiles; zero while the content has no such field. The combat lot adds it to
    /// <see cref="UnitDef"/>: this is the one place to read it, the rings and the sheet follow.
    /// </summary>
    public static float MinRange(UnitDef u) => 0f;

    /// <summary>Radius of the area a shot hits, in tiles; zero for a single target (same note as <see cref="MinRange"/>).</summary>
    public static float SplashRadius(UnitDef u) => 0f;

    /// <summary>Seconds between two shots (or two heals).</summary>
    public static float Cooldown(UnitDef u) => (float)u.AttackCooldownTicks / Simulation.TicksPerSecond;

    /// <summary>Tiles per second.</summary>
    public static float Speed(UnitDef u) => SimBridge.ToFloat(u.Speed) * Simulation.TicksPerSecond;

    /// <summary>
    /// Damage taken less, in percent, from the armour upgrades of <paramref name="owner"/>: the same rule as
    /// Simulation.UpgradeArmor (50 at most). Only for the viewer's own units: an opponent's research stays hidden.
    /// </summary>
    public static int ArmorReduction(Simulation sim, int owner, ArmorClass armor)
    {
        if (owner < 0) return 0;
        var p = sim.Players[owner];
        int r = armor switch
        {
            ArmorClass.Infantry => p.Modifier(Stat.InfantryArmor),
            ArmorClass.Vehicle => p.Modifier(Stat.VehicleArmor),
            _ => 0,
        };
        return System.Math.Clamp(r, 0, 50);
    }

    /// <summary>
    /// The figures of a unit type. <paramref name="owner"/> is whose unit it is (its upgrades count only when it is the
    /// <paramref name="viewer"/>'s); <paramref name="maxHp"/> overrides the hit points of a unit already trained.
    /// </summary>
    public static List<Entry> Entries(Simulation sim, int viewer, int owner, UnitDef u, int? maxHp = null)
    {
        bool mine = owner == viewer && owner >= 0;
        var list = new List<Entry> { new("PV", (maxHp ?? (mine ? sim.UnitMaxHp(owner, u) : u.Hp)).ToString(), "points de vie") };
        if (u.Heal > 0) list.Add(new("Soin", u.Heal.ToString(), "points de vie rendus à un soldat blessé"));
        else if (u.Damage > 0) list.Add(new("Dégâts", u.Damage.ToString(), "par tir, avant les bonus"));
        if (u.Damage > 0 || u.Heal > 0)
        {
            list.Add(new("Cadence", Texts.Number(Cooldown(u), "0.##") + " s", "entre deux tirs"));
            float min = MinRange(u);
            list.Add(new("Portée", Texts.Number(Range(u)) + (min > 0 ? $" (min {Texts.Number(min)})" : ""), "cases"));
            if (SplashRadius(u) > 0) list.Add(new("Zone", Texts.Number(SplashRadius(u)), "cases autour de la cible"));
        }
        list.Add(new("Vision", u.SightTiles.ToString(), "cases"));
        if (u.Speed > Sim.Math.Fix.Zero) list.Add(new("Vitesse", Texts.Number(Speed(u)), "cases par seconde"));
        int reduction = mine ? ArmorReduction(sim, owner, u.Armor) : 0;
        list.Add(new("Armure", ArmorName(u.Armor) + (reduction > 0 ? $" -{reduction} %" : ""), reduction > 0 ? "dégâts subis en moins" : "classe d'armure"));
        list.Add(new("Pop", u.Pop.ToString(), "population"));
        return list;
    }

    /// <summary>The figures on one line, labels dim and values bright, for a RichTextLabel.</summary>
    public static string Bbcode(IEnumerable<Entry> entries)
    {
        string dim = UiTheme.TextDim.ToHtml(false);
        return string.Join("   ", entries.Select(e => $"[color=#{dim}]{e.Label}[/color] {e.Value.Replace("[", "[lb]")}"));
    }

    /// <summary>The figures as plain text, for a tooltip, at most <paramref name="perLine"/> per line.</summary>
    public static string Plain(IEnumerable<Entry> entries, int perLine = 4)
    {
        var all = entries.ToList();
        var lines = new List<string>();
        for (int i = 0; i < all.Count; i += perLine)
            lines.Add(string.Join("   ", all.Skip(i).Take(perLine).Select(e => $"{e.Label} {e.Value}")));
        return string.Join("\n", lines);
    }

    /// <summary>"Fort contre" and "Faible contre", read from the bonuses of the content (<see cref="Matchups"/>), on one line.</summary>
    public static string MatchupLine(GameContent content, UnitDef u) => string.Join("   ", Matchups.Lines(content, u));

    /// <summary>The short summary of a type in a mixed group: its name, how many, its range.</summary>
    public static string TypeChip(UnitDef u, int count) =>
        (count > 1 ? $"{u.Name} ×{count}" : u.Name) + (u.Damage > 0 || u.Heal > 0 ? $"  portée {Texts.Number(Range(u))}" : "");
}
