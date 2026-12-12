using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// The civilisations (GameContent.Nations.cs) on screen: the menus' nations come from the content, a Base militaire of the
/// player's nation offers its own unit at the common unit's key, with a tooltip that says where it comes from, and the
/// unit is drawn with its family's model until it has its own. Capture nation-unite.
/// </summary>
public sealed partial class SelfTest
{
    private async Task NationChecks()
    {
        NationCatalogRules();
        var before = _match.Options;
        try
        {
            await NationUnitOnScreen();
            // On the same bench start: no restart of its own (Hp is set through SandboxWound).
            await MachineRepairOnScreen();
            await NationTechOnScreen();
        }
        catch (System.Exception e) { Check(false, $"nations : exception {e.GetType().Name} : {e.Message}"); }
        finally { if (_match.Options.Bench || _match.Options.Seats != before.Seats) await Restart(before with { Bench = false }); }
    }

    private void NationCatalogRules()
    {
        var keys = NationCatalog.All.Select(n => n.Key).ToList();
        Check(keys.Count >= 2 && keys.All(k => NationCatalog.Describe(k).Contains("Bonus : ")), $"nations : toutes décrites dans le menu ({string.Join(", ", keys)})");
        Check(Enumerable.Range(0, keys.Count).Select(p => NationCatalog.AtSeat(keys[^1], p)).Distinct().Count() == keys.Count,
            "nations : autour de la table, chaque nation une fois avant qu'une revienne");
        Check(NationCatalog.Describe("usa").Contains("Marine (Base militaire, remplace l'unité Fantassin)"),
            $"nations : les unités propres dans la description ({NationCatalog.Describe("usa").Replace('\n', ' ')})");
        Check(ModelFactory.ModelKey(GameContent.MarineKey, "usa") == ModelFactory.ModelKey("infantry", "usa") && ModelFactory.Family(GameContent.ExosoldierKey) == "infantry",
            "nations : une unité propre sans modèle prend celui de son unité commune");
    }

    private async Task NationUnitOnScreen()
    {
        await Restart(_match.Options with { Bench = true, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default });
        int me = MatchScene.LocalPlayer;
        string nation = Sim.Players[me].Nation;
        var unique = Sim.Content.Nations[nation].UniqueUnits.FirstOrDefault(nu => nu.Building == "barracks");
        Check(unique.Unit != null, $"nations : {nation} a une unité propre à la Base militaire");
        if (unique.Unit == null) return;
        var hq = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        var spot = OpenGround(hq, Sim.Content.Buildings["barracks"].Size);
        var barracks = Sim.SandboxSpawnBuilding("barracks", me, spot.X, spot.Y);
        Check(barracks != null, "nations : une Base militaire posée");
        if (barracks == null) return;
        var unit = Sim.Content.Units[unique.Unit];
        var soldier = Sim.SandboxSpawnUnit(unit.Key, me, new FixVec2(barracks.Position.X - Fix.FromInt(2), barracks.Position.Y + Fix.FromInt(3)));
        Sim.SandboxSpawnUnit(unit.BaseUnit!, me, new FixVec2(barracks.Position.X - Fix.FromInt(3), barracks.Position.Y + Fix.FromInt(3)));

        In.Select(new[] { barracks.Id });
        In.CenterOnSelection();
        await Frames(6);
        int slot = CommandGrid.SlotOf[unit.BaseUnit!];
        var button = Hud.Buttons.FirstOrDefault(b => b.Slot == slot);
        var shown = Hud.Buttons.Select(b => b.TooltipText.Split('\n')[0]).ToList();
        if (unique.Replaces)
            Check(button != null && button.TooltipText.StartsWith(unit.Name), $"nations : {unit.Name} à la touche du {Sim.Content.Units[unit.BaseUnit!].Name} ({string.Join(" | ", shown)})");
        else
            Check(Hud.Buttons.Any(b => b.TooltipText.StartsWith(unit.Name)) && button != null && button.TooltipText.StartsWith(Sim.Content.Units[unit.BaseUnit!].Name),
                $"nations : {unit.Name} en plus de l'unité commune ({string.Join(" | ", shown)})");
        string tip = Hud.TrainTooltip(unit, slot);
        Check(tip.Contains("Unité propre : ") && tip.Contains(unit.Description), $"nations : l'infobulle dit d'où vient l'unité ({tip.Replace('\n', ' ')})");
        await UntilShown(soldier, "unité propre affichée");
        Move(new Vector2(700, 300));
        await Frames(4);
        LayoutCheck("nation-unite");
        Save(Shot("nation-unite"));
    }

    /// <summary>
    /// A nation's own technology on its building's grid at its slot: the local player's nation when it has one, else the
    /// first nation of the content that has one, played from seat 0 for this check. Capture nation-technologie.
    /// </summary>
    private async Task NationTechOnScreen()
    {
        string mine = Sim.Players[MatchScene.LocalPlayer].Nation;
        var tech = Sim.Content.Techs.All.FirstOrDefault(t => t.Nation == mine)
                   ?? Sim.Content.Techs.All.FirstOrDefault(t => t.Nation != null && t.Building == "hq");
        if (tech == null) return;
        if (tech.Nation != mine)
        {
            var seats = _match.Options.Seats.Select((s, p) => p == 0 ? s with { Nation = tech.Nation! } : s).ToList();
            await Restart(_match.Options with { Bench = true, Seats = seats, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default });
        }
        var where = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == tech.Building).FirstOrDefault();
        Check(where != null, $"nations : un {Sim.Content.Buildings[tech.Building].Name} pour {tech.Name}");
        if (where == null) return;
        In.Select(new[] { where.Id });
        In.CenterOnSelection();
        await Frames(6);
        bool shown = CommandGrid.TechSlotOf.TryGetValue(tech.Key, out int slot)
            && Hud.Buttons.Any(b => b.Slot == slot && b.TooltipText.StartsWith(tech.Name));
        Check(shown, $"nations : {tech.Name} ({tech.Nation}) au {Sim.BuildingDef(where).Name} ({string.Join(" | ", Hud.Buttons.Select(b => b.TooltipText.Split('\n')[0]))})");
        Save(Shot("nation-technologie"));
    }
}
