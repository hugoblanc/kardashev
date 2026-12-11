using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The army tiers (M8, GameContent.ArmyTiers.cs) in the HUD: on the Base militaire and the Complexe industriel, one button
/// per line showing its next tier (attack on B, armour on N, the two keys row 3 keeps for what rows 1 and 2 have no room
/// for), ticked once the third is owned; a line in the building's panel saying where each line stands.
/// </summary>
public sealed partial class Hud
{
    public const int AttackTierSlot = 16;
    public const int ArmorTierSlot = 17;

    private static GameContent.ArmyFamily? ArmyFamilyOf(string buildingKey) =>
        GameContent.ArmyFamilies.FirstOrDefault(f => f.Building == buildingKey);

    /// <summary>Tiers of the line the player owns, 0 to 3.</summary>
    private int OwnedTiers(GameContent.ArmyFamily f, bool attack)
    {
        int n = 0;
        for (int t = 1; t <= 3; t++)
            if (_sim.HasTech(_player, GameContent.ArmyTierKey(f.Key, attack, t))) n = t;
        return n;
    }

    /// <summary>The tier the line's button offers: the next one, or the third once all are owned.</summary>
    private TechDef ShownTier(GameContent.ArmyFamily f, bool attack) =>
        _sim.Content.Techs[GameContent.ArmyTierKey(f.Key, attack, System.Math.Min(3, OwnedTiers(f, attack) + 1))];

    private void AddArmyTierButtons(CommandButton?[] grid, List<Entity> buildings)
    {
        if (ArmyFamilyOf(_sim.BuildingDef(buildings[0]).Key) is not { } family) return;
        AddArmyTierButton(grid, buildings, family, attack: true, AttackTierSlot);
        AddArmyTierButton(grid, buildings, family, attack: false, ArmorTierSlot);
    }

    private void AddArmyTierButton(CommandButton?[] grid, List<Entity> buildings, GameContent.ArmyFamily family, bool attack, int slot)
    {
        if (grid[slot] != null) return;
        var me = _sim.Players[_player];
        var tech = ShownTier(family, attack);
        var art = new VectorIcon(attack ? VectorGlyph.Crosshair : VectorGlyph.Shield);
        grid[slot] = new CommandButton(null, "", slot, ShortCost(_sim.TechCost(_player, tech)), tech.Name, _ => ResearchFrom(buildings, tech), art: art,
            stripe: UiTheme.Accent)
        {
            Done = () => me.HasTech(tech.Index),
            Blocker = () => ResearchBlocker(buildings, tech),
            TooltipSource = () => ArmyTierTooltip(buildings, family, tech, attack, slot),
            Badge = () => Roman(tech.Tier),
            Price = () => _sim.TechCost(_player, tech), Payer = me,
        };
    }

    private static string Roman(int tier) => tier switch { 1 => "I", 2 => "II", _ => "III" };

    /// <summary>What the line gives now, in the words of the unit sheet: "dégâts +15 %" or "dégâts subis -10 %".</summary>
    private string LineEffect(GameContent.ArmyFamily f, bool attack, int tiers)
    {
        int[] steps = attack ? GameContent.AttackTierPercent : GameContent.ArmorTierPercent;
        int total = steps.Take(tiers).Sum();
        return tiers == 0 ? "rien encore" : attack ? $"dégâts +{total} %" : $"dégâts subis -{total} %";
    }

    private string ArmyTierTooltip(List<Entity> buildings, GameContent.ArmyFamily family, TechDef tech, bool attack, int slot)
    {
        var me = _sim.Players[_player];
        var sb = new StringBuilder();
        sb.Append(tech.Name).Append("   (touche ").Append(CommandGrid.Label(slot)).Append(")\n");
        sb.Append("Palier d'armée ").Append(tech.Tier).Append(" sur 3 : ").Append(tech.Description).Append('\n');
        int owned = OwnedTiers(family, attack);
        sb.Append("Vos ").Append(family.Name).Append(" aujourd'hui : ").Append(LineEffect(family, attack, owned));
        if (owned < 3) sb.Append(", ensuite ").Append(LineEffect(family, attack, owned + 1));
        sb.Append(". Unités présentes et futures.\n");
        if (!attack) sb.Append("S'ajoute aux ").Append(family.Food ? "Gilets pare-balles" : "Blindage réactif").Append(", 50 % au plus en tout.\n");
        else if (family.Food) sb.Append("La Tourelle n'en profite pas, mais les fantassins abrités dedans tirent avec cet armement.\n");
        sb.Append("Coût : ").Append(Texts.CostText(_sim.TechCost(_player, tech))).Append("   Durée : ").Append(SystemsInfo.Seconds(tech.ResearchTicks)).Append('\n');
        if (tech.Requires != null)
        {
            var req = _sim.Content.Techs[tech.Requires];
            sb.Append(me.HasTech(req.Index) ? "✓ " : "✗ ").Append("Prérequis : ").Append(req.Name).Append('\n');
        }
        if (tech.RequiresBuilding != null)
        {
            var b = _sim.Content.Buildings[tech.RequiresBuilding];
            sb.Append(_sim.HasCompletedBuilding(_player, b.Key) ? "✓ " : "✗ ").Append("Prérequis : un ").Append(b.Name).Append(" (fin de l'âge 1)\n");
        }
        if (me.HasTech(tech.Index)) return sb.Append("✓ Les trois paliers sont acquis").ToString();
        if (SystemsInfo.Researching(_sim, _player, tech.Index) is { } r) sb.Append($"En cours : {(int)(r.Progress * 100)} %\n");
        var blocker = ResearchBlocker(buildings, tech);
        sb.Append(blocker != null ? $"Impossible : {blocker}" : "Clic : lancer la recherche (une à la fois par bâtiment).");
        return sb.ToString();
    }

    /// <summary>Under a military building's stats: where its two lines stand.</summary>
    private void AddArmyTiersLine(VBoxContainer col, Entity e)
    {
        if (e.Kind != EntityKind.Building || e.Owner != _player || !e.IsComplete || ArmyFamilyOf(_sim.BuildingDef(e).Key) is not { } family) return;
        int attack = OwnedTiers(family, true), armor = OwnedTiers(family, false);
        string Line(bool atk, int n) => (atk ? "Armement " : "Protection ") + (n == 0 ? "0" : Roman(n)) + " (" + LineEffect(family, atk, n) + ")";
        var text = $"Paliers de l'{(family.Food ? "infanterie" : "armée motorisée")} : {Line(true, attack)}   {Line(false, armor)}";
        if (attack + armor == 0) text += $"   ({CommandGrid.Label(AttackTierSlot)} {CommandGrid.Label(ArmorTierSlot)} dans la grille)";
        var label = UiTheme.Label(text, 13, attack + armor > 0 ? UiTheme.Good : UiTheme.TextDim);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(label);
    }
}
