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
        Check(station != null && station.TooltipText.Contains("Station d'écopage") && station.TooltipText.Contains(flux) && station.TooltipText.Contains("Dépôt : hélium-3"),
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
        await Until(() => Hud.StockInRed(ResourceKind.Flux) && Hud.StockTip(ResourceKind.Flux).StartsWith("Bloque : Substrat de calcul à l'arrêt faute de flux"), 40,
                    "barre du haut : le Flux qui manque au Substrat clignote en rouge, la raison en tête de sa bulle");
        Save(Shot("age3-economie-substrat"));

        // Seen from the Earth, where the Flux is not shown: it takes the place of the "Autres stocks" box, in red.
        Click(Hud.Tabs!.TabButton(Kardashev.Sim.Simulation.Ground).GetGlobalRect().GetCenter());
        await Until(() => _match.Views.Current == Kardashev.Sim.Simulation.Ground, 20, "onglet de la Terre");
        await Until(() => Hud.OthersBox.Name == StockStyle.Title(ResourceKind.Flux) && Hud.StockInRed(ResourceKind.Flux)
                          && Hud.OthersBox.Tip.Contains("Bloque : Substrat de calcul"), 40,
                    $"Terre : le Flux en pénurie prend la place de « Autres stocks », en rouge ({Hud.OthersBox})");
        await Settled();
        Save(Shot("e3-penurie-vue-de-terre"));
        // A building in hand that the stocks cannot pay: its reason comes first, before the guide's.
        In.StartBuild(Sim.Content.Buildings.IndexOf("housing"));
        await Until(() => Hud.StockTip(ResourceKind.Materials).StartsWith("Bloque : Quartier résidentiel à poser : il manque"), 90,
                    $"barre du haut : le bâtiment en main trop cher met ses Matériaux en rouge ({Hud.StockTip(ResourceKind.Materials)})");
        In.CancelMode();
        Click(Hud.Tabs!.TabButton(solar).GetGlobalRect().GetCenter());
        await Until(() => _match.Views.Current == solar, 20, "retour au système");
        await Until(() => !_match.Settling, 200);
        In.Select([]);
        _match.Camera.LookAtPoint(focus);
        await Frames(5);
    }
}
