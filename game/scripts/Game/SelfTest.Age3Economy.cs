using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The economy of the solar system in the client (lot 6a of plan-technique-age3.md): the Essaim offers the Station
/// d'écopage and the Substrat de calcul on its grid, their tooltips tell the Flux they cost, what the Station takes and
/// what the Substrat turns into what; a Substrat says it stopped exactly when it has no Flux. Capture age3-economie-substrat.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age3Economy(int solar)
    {
        var swarm = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).First();
        In.Select([swarm.Id]);
        await Frames(4);
        var station = Slot(CommandGrid.SlotOf[GameContent.ScoopStationKey]);
        var substrate = Slot(CommandGrid.SlotOf[GameContent.ComputeSubstrateKey]);
        string flux = StockStyle.Lower(ResourceKind.Flux);
        Check(station != null && station.TooltipText.Contains("Station d'écopage") && station.TooltipText.Contains(flux) && station.TooltipText.Contains("Dépôt de hélium-3"),
              $"Essaim : Station d'écopage en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.ScoopStationKey])}, coût en Flux et dépôt d'hélium-3 en infobulle");
        Check(substrate != null && substrate.TooltipText.Contains("Substrat de calcul") && substrate.TooltipText.Contains($"Transforme 30 {flux} en 60 calcul"),
              $"Essaim : Substrat de calcul en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.ComputeSubstrateKey])}, ce qu'il transforme en infobulle");

        // A Substrat beside the Forge: its panel says it stopped exactly when the simulation finds no Flux to burn.
        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).First();
        Entity? built = null;
        for (int dx = 6; dx < 20 && built == null; dx++) built = Sim.SandboxSpawnBuilding(GameContent.ComputeSubstrateKey, MatchScene.LocalPlayer, forge.TileX + dx, forge.TileY, solar);
        if (built == null) { Check(false, "Substrat de calcul : posé près de la Forge"); return; }
        // The Forge on strike makes no Flux; the stock drained to less than one, which the Substrat burns in two seconds.
        Sim.SandboxStrike(forge, 30 * Kardashev.Sim.Simulation.TicksPerSecond);
        Sim.SandboxGive(MatchScene.LocalPlayer, new Cost(0, 0, 0, Flux: -Me.Flux.ToIntFloor()));
        await Until(() => !Sim.ConverterFed(MatchScene.LocalPlayer, Sim.BuildingDef(built)), 600, "le Substrat brûle le reste du Flux");
        var focus = _match.Camera.Focus;
        In.Select([built.Id]);
        In.CenterOnSelection();
        await Frames(10);
        bool stopped = !Sim.ConverterFed(MatchScene.LocalPlayer, Sim.BuildingDef(built));
        var idle = FindControl(Hud, c => c is Label l && l.Text.Contains("À l'arrêt : plus de Flux")) as Label;
        Check(stopped && idle != null, $"Substrat de calcul sans Flux : le panneau dit qu'il est à l'arrêt ({stopped}, {idle != null})");
        Save(Shot("age3-economie-substrat"));
        In.Select([]);
        _match.Camera.LookAtPoint(focus);
        await Frames(5);
    }
}
