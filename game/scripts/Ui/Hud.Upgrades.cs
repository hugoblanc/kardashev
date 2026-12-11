using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// Building upgrades in the HUD, Age of Empires style: two or three buttons on the selected building's grid,
/// which stay there ticked once acquired, and a line in the building's panel listing what it has.
/// </summary>
public sealed partial class Hud
{
    /// <summary>Upgrades offered by a building type, in grid order.</summary>
    /// <summary>A building or technology of no nation, or of the player's (another nation's stays off the grid).</summary>
    private bool Mine(string? nation) => GameContent.ForNation(nation, _sim.Players[_player].Nation);

    private List<TechDef> UpgradesOf(string buildingKey) =>
        _sim.Content.Techs.All.Where(t => t.IsUpgrade && t.Building == buildingKey && Mine(t.Nation)).ToList();

    private void AddUpgradeButtons(CommandButton?[] grid, List<Entity> buildings)
    {
        var upgrades = UpgradesOf(_sim.BuildingDef(buildings[0]).Key);
        var me = _sim.Players[_player];
        for (int i = 0; i < upgrades.Count; i++)
        {
            var tech = upgrades[i];
            int slot = CommandGrid.FirstUpgradeSlot + i;
            if (grid[slot] != null) continue;
            grid[slot] = new CommandButton(_icons.Get(SystemsInfo.IconKey(tech), _player), "", slot, ShortCost(_sim.TechCost(_player, tech)), tech.Name,
                _ => ResearchFrom(buildings, tech), stripe: tech.Tag == EthicsTag.Neutral ? UiTheme.Accent : SystemsInfo.TagColor(tech.Tag))
            {
                Done = () => me.HasTech(tech.Index),
                Blocker = () => ResearchBlocker(buildings, tech),
                TooltipSource = () => UpgradeTooltip(buildings, tech, slot),
                Price = () => _sim.TechCost(_player, tech), Payer = me,
            };
        }
    }

    /// <summary>The effect is national: bought on one building, it serves every building of the type.</summary>
    private string UpgradeScope(TechDef tech) => $"s'applique à chaque {_sim.Content.Buildings[tech.Building].Name}";

    private string UpgradeTooltip(List<Entity> buildings, TechDef tech, int slot)
    {
        var sb = new StringBuilder();
        var me = _sim.Players[_player];
        string scope = UpgradeScope(tech);
        sb.Append(tech.Name).Append("   (touche ").Append(CommandGrid.Label(slot)).Append(")\n");
        string kind = tech.Tag switch { EthicsTag.Virtuous => "vertueuse", EthicsTag.Predatory => "prédatrice", _ => "neutre" };
        sb.Append("Amélioration ").Append(kind).Append(" : ").Append(tech.Description).Append('\n');
        sb.Append(char.ToUpperInvariant(scope[0])).Append(scope[1..]).Append(", présente ou future.\n");
        sb.Append("Coût : ").Append(Texts.CostText(_sim.TechCost(_player, tech))).Append("   Durée : ").Append(SystemsInfo.Seconds(tech.ResearchTicks)).Append('\n');
        if (tech.Requires != null)
        {
            var req = _sim.Content.Techs[tech.Requires];
            sb.Append(me.HasTech(req.Index) ? "✓ " : "✗ ").Append("Prérequis : ").Append(req.Name).Append('\n');
        }
        if (Rival(tech) is { } rival) sb.Append("Au choix avec ").Append(rival.Name).Append(" : on ne peut avoir que l'une des deux.\n");
        if (me.HasTech(tech.Index)) return sb.Append("✓ Acquise").ToString();
        if (SystemsInfo.Researching(_sim, _player, tech.Index) is { } r) sb.Append($"En cours : {(int)(r.Progress * 100)} %\n");
        var blocker = ResearchBlocker(buildings, tech);
        sb.Append(blocker != null ? $"Impossible : {blocker}" : "Clic : acheter l'amélioration (une recherche à la fois par bâtiment).");
        return sb.ToString();
    }

    private TechDef? Rival(TechDef tech) =>
        _sim.Content.Techs.All.FirstOrDefault(t => t.Key == tech.Excludes || t.Excludes == tech.Key);

    /// <summary>Under the building's stats: its acquired upgrades, or where to find them.</summary>
    private void AddUpgradesLine(VBoxContainer col, Entity e)
    {
        if (e.Kind != EntityKind.Building || e.Owner != _player || !e.IsComplete) return;
        var upgrades = UpgradesOf(_sim.BuildingDef(e).Key);
        if (upgrades.Count == 0) return;
        var me = _sim.Players[_player];
        var owned = upgrades.Where(t => me.HasTech(t.Index)).Select(t => "✓ " + t.Name).ToList();
        string keys = string.Join(" ", Enumerable.Range(CommandGrid.FirstUpgradeSlot, upgrades.Count).Select(CommandGrid.Label));
        var line = UiTheme.Label(owned.Count > 0 ? "Améliorations : " + string.Join("   ", owned) : $"Améliorations : aucune pour l'instant ({keys} dans la grille)",
            13, owned.Count > 0 ? UiTheme.Good : UiTheme.TextDim);
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(line);
    }
}
