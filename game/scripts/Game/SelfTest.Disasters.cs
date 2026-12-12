using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Climate disasters (biomes v2, rapport-biomes-v2.md), on the Pangée, which has all five: the warning's banner, its zone on
/// the map and the minimap, the climate page of the build grid and the countermeasures at the headquarters, then each
/// disaster striking, with a capture each (catastrophe-alerte, catastrophe-flood...).
/// </summary>
public sealed partial class SelfTest
{
    private async Task DisasterChecks()
    {
        try { await Disasters(); }
        catch (System.Exception e) { Check(false, $"catastrophes : exception {e.GetType().Name} : {e.Message}"); }
    }

    private async Task Disasters()
    {
        var original = _match.Options;
        await Restart(original with { Bench = true, MapType = MapType.Pangaea, Seed = 3 });
        var hq = Own(e => e.Kind == EntityKind.Building).First();
        var worker = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).First();

        // The grid: the Pangée has both shelters (page "Climat" from age 1) and both technologies at the headquarters.
        In.Select([worker.Id]);
        await Frames(3);
        int pageSlot = CommandGrid.Slots - 1;
        Check(Slot(pageSlot) is { } page && page.CostBbcode.Contains("climat") && page.CurrentTooltip.Contains("Digue"),
              $"âge 1 sur la Pangée : le bouton de page « Défense, climat » offre les parades ({Slot(pageSlot)?.CurrentTooltip})");
        Key(CommandGrid.PhysicalKeys[pageSlot]);
        await Frames(3);
        Check(Slot(CommandGrid.SlotOf[GameContent.DikeKey]) != null && Slot(CommandGrid.SlotOf[GameContent.CoolingKey]) != null
              && Slot(CommandGrid.SlotOf[GameContent.LaunchPadKey]) == null,
              "page « Climat » à l'âge 1 : Digue et Réseau de froid, aucun bâtiment de l'âge 2");
        Key(CommandGrid.PhysicalKeys[pageSlot]);
        In.Select([hq.Id]);
        await Frames(3);
        Check(Slot(CommandGrid.TechSlotOf[GameContent.FirebreakTechKey]) != null && Slot(CommandGrid.TechSlotOf[GameContent.FoundationsTechKey]) != null,
              "Centre de gouvernement : Pare-feu et Fondations renforcées à la recherche");

        // The warning: banner, zone drawn, minimap ping, Home goes there.
        Sim.SandboxAnnounceDisaster("flood");
        await Frames(5);
        var view = _match.World.Disasters;
        Check(Hud.DisasterBannerText.StartsWith("ALERTE INONDATION") && Hud.DisasterBannerText.Contains("Parade : Digue"),
              $"alerte : bandeau avec le délai, l'effet et la parade ({Hud.DisasterBannerText.Replace('\n', ' ')})");
        Check(view != null && view.ZonesShown >= 1 && Sim.DisasterZoneOf(MatchScene.LocalPlayer) is { } zone && view.Shown(zone),
              $"alerte : notre zone est dessinée sur la carte ({view?.ZonesShown} zones)");
        var enemyZones = Sim.DisasterZones.Where(z => Sim.AreEnemies(MatchScene.LocalPlayer, z.Player)).ToList();
        Check(enemyZones.Count > 0 && enemyZones.All(z => !view!.Shown(z)) && view!.ZonesShown == Sim.DisasterZones.Count - enemyZones.Count,
              $"alerte : la zone de l'adversaire n'est pas dessinée, elle dirait où est sa base ({view?.ZonesShown} zones dessinées sur {Sim.DisasterZones.Count})");
        Check(Hud.MinimapControl.ActivePings > 0, "alerte : la mini-carte signale notre zone");
        string liability = Texts.Capitalized(DisasterInfo.Liability(Sim, MatchScene.LocalPlayer));
        Check(Hud.DisasterBannerText.Contains(liability) && liability.Contains("% du réchauffement") && liability.Contains("% des dégâts"),
              $"alerte : le bandeau dit notre part du réchauffement et des dégâts ({liability})");
        Hud.Climate.DetailsPinned = true;
        await Frames(6);
        string blame = Hud.Climate.BlameText(MatchScene.LocalPlayer);
        Check(Hud.Climate.DetailsVisible && blame.EndsWith($"dégâts {Sim.DisasterLiabilityPercent(MatchScene.LocalPlayer)} %"), $"jauge Climat : part des dégâts de chaque pays ({blame})");
        Save(Shot("climat-pollueur-payeur"));
        Hud.Climate.DetailsPinned = false;
        await Frames(3);
        In.Select([]);
        Hud.ShowDisasterZone();
        await Frames(10);
        Save(Shot("catastrophe-alerte"));

        foreach (var def in Sim.Content.Disasters.All)
        {
            Sim.SandboxAnnounceDisaster(def.Key, strikeNow: true);
            await Until(() => Sim.DisasterStriking, 60, $"{def.Name} frappe");
            Hud.ShowDisasterZone();
            await Frames(45);
            Check(Hud.DisasterBannerText.StartsWith($"{def.Name.ToUpperInvariant()} EN COURS") && view!.ZonesShown >= 1,
                  $"{def.Name} : bandeau « en cours » et zone dessinée ({Hud.DisasterBannerText.Split('\n')[0]})");
            Save(Shot($"catastrophe-{def.Key}"));
        }
        // The sections after this one restart from the options of the match shown: back to the self-test's own.
        await Restart(original);
    }
}
