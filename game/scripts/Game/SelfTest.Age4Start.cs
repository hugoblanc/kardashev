using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The "galaxie" start in the real client (lot 4 of plan-technique-age4.md): --theatre galaxy with that start plays a real
/// match, not the sandbox, shown on the galaxy; everyone holds the four maps; the Citadel offers the Vaisseau de retour
/// and the Forge the Graine galactique and the Ravitaillement galactique, each with its arrival and why it waits.
/// Captures age4-citadelle and age4-forge-galaxie.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4GalaxyStart()
    {
        await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), solar = Sim.TheatreIndex(GameContent.SolarTheatre);
        var views = _match.Views;
        Check(!_match.TheatreSandbox && galaxy == 3 && views.Views.Count == 4 && views.Current == galaxy && Hud.Tabs != null
              && Sim.Players.All(p => p.Age == 4 && p.EnteredTheatres == 0b1111 && Sim.FindGreatBeam(p.Index) is { IsComplete: true }),
              $"départ « galaxie » : vraie partie à quatre cartes, la galaxie affichée, chacun les tient et son Grand Faisceau est debout (carte {views.Current})");
        if (galaxy < 0 || solar < 0) return;
        await Settled();
        await MinimapOnThisMap("galaxie");

        var citadel = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.CitadelKey).FirstOrDefault();
        if (citadel == null) { Check(false, "départ « galaxie » : notre Citadelle"); return; }
        In.Select([citadel.Id]);
        In.CenterOnSelection();
        await Frames(6);
        int slot = CommandGrid.SlotOf[GameContent.GalacticReturnKey];
        var ship = Slot(slot);
        Check(ship != null && ship.CurrentTooltip.Contains("Vaisseau de retour") && ship.CurrentTooltip.Contains("Forge stellaire et un Essaim")
              && ship.CurrentTooltip.Contains("Vous tenez déjà le système solaire"),
              $"Citadelle : Vaisseau de retour en {CommandGrid.Label(slot)}, son arrivée et pourquoi il attend en infobulle");
        LayoutCheck("Citadelle sélectionnée");
        Save(Shot("age4-citadelle"));

        await ShowMap(solar);
        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).FirstOrDefault();
        if (forge == null) { Check(false, "départ « galaxie » : notre Forge stellaire"); return; }
        In.Select([forge.Id]);
        In.CenterOnSelection();
        await Frames(6);
        int seedSlot = CommandGrid.SlotOf[GameContent.GalacticSeedKey], supplySlot = CommandGrid.SlotOf[GameContent.GalacticSupplyKey];
        var seed = Slot(seedSlot);
        var supply = Slot(supplySlot);
        Check(seed != null && seed.CurrentTooltip.Contains("Graine galactique") && seed.CurrentTooltip.Contains("Vous tenez déjà la galaxie")
              && supply != null && supply.CurrentTooltip.Contains("Ravitaillement galactique") && supply.CurrentTooltip.Contains("Arrive à votre première Citadelle"),
              $"Forge : Graine galactique en {CommandGrid.Label(seedSlot)} (galaxie tenue), Ravitaillement galactique en {CommandGrid.Label(supplySlot)}, arrivées en infobulle");
        LayoutCheck("Forge sélectionnée, galaxie ouverte");
        Save(Shot("age4-forge-galaxie"));
        In.Select([]);
    }
}
