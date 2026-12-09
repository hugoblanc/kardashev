using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The war in the solar system in the client (lot 6b of plan-technique-age3.md): the Essaim offers the Chantier
/// stellaire and the Lance-faisceau on its grid, the Chantier trains its five ships each at its own slot, clear of the
/// upgrade slots (R T Y), and their tooltips say who beats whom in the system. Capture age3-flotte-chantier: the
/// Chantier, a Lance-faisceau and one ship of each kind beside the Forge.
/// </summary>
public sealed partial class SelfTest
{
    private static readonly string[] SystemShips =
        [GameContent.CorvetteKey, GameContent.DroneSwarmKey, GameContent.StellarFrigateKey, GameContent.SolarSailKey, GameContent.TugKey];

    private async Task Age3Fleet(int solar)
    {
        var swarm = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).First();
        In.Select([swarm.Id]);
        await Frames(4);
        string flux = StockStyle.Lower(ResourceKind.Flux);
        var yardSlot = Slot(CommandGrid.SlotOf[GameContent.StellarYardKey]);
        var lanceSlot = Slot(CommandGrid.SlotOf[GameContent.BeamLanceKey]);
        Check(yardSlot != null && yardSlot.TooltipText.Contains("Chantier stellaire") && yardSlot.TooltipText.Contains(flux),
              $"Essaim : Chantier stellaire en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.StellarYardKey])}, coût en Flux en infobulle");
        Check(lanceSlot != null && lanceSlot.TooltipText.Contains("Lance-faisceau") && lanceSlot.TooltipText.Contains($"{Sim.Content.Buildings[GameContent.BeamLanceKey].FluxPerShot} Flux"),
              $"Essaim : Lance-faisceau en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.BeamLanceKey])}, tir payé en Flux en infobulle");

        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).First();
        Entity? yard = null, lance = null;
        for (int dy = 7; dy < 24 && yard == null; dy++) yard = Sim.SandboxSpawnBuilding(GameContent.StellarYardKey, MatchScene.LocalPlayer, forge.TileX - 2, forge.TileY + dy, solar);
        if (yard == null) { Check(false, "Chantier stellaire : posé près de la Forge"); return; }
        for (int dx = 6; dx < 20 && lance == null; dx++) lance = Sim.SandboxSpawnBuilding(GameContent.BeamLanceKey, MatchScene.LocalPlayer, yard.TileX + dx, yard.TileY, solar);
        var ships = SystemShips.Select((k, i) => Sim.SandboxSpawnUnit(k, MatchScene.LocalPlayer,
            Kardashev.Sim.Math.FixVec2.TileCenter(yard.TileX + i * 2, yard.TileY + 6), solar)).ToList();

        var (focus, distance) = (_match.Camera.Focus, _match.Camera.Distance);
        In.Select([yard.Id]);
        In.CenterOnSelection();
        _match.Camera.SetZoom(_match.Camera.MinDistance + 4);
        await Frames(10);
        var slots = SystemShips.Select(k => CommandGrid.SlotOf[k]).ToList();
        var buttons = slots.Select(Slot).ToList();
        Check(buttons.All(b => b != null) && slots.Distinct().Count() == slots.Count && slots.All(s => s < CommandGrid.FirstUpgradeSlot || s >= CommandGrid.Columns),
              $"Chantier stellaire : cinq vaisseaux, chacun à sa touche, hors des améliorations ({string.Join(" ", slots.Select(CommandGrid.Label))})");
        string Tip(string key) => Slot(CommandGrid.SlotOf[key])?.TooltipText ?? "";
        Check(Tip(GameContent.CorvetteKey).Contains("Fort contre : Nuée de drones") && Tip(GameContent.DroneSwarmKey).Contains("Fort contre : Frégate à bouclier de glace")
              && Tip(GameContent.StellarFrigateKey).Contains("Fort contre : Corvette à laser"),
              "Chantier stellaire : le triangle Corvette > Nuée > Frégate > Corvette dit en infobulle");
        Check(Tip(GameContent.SolarSailKey).Contains("Fort contre : Essaims de construction") && Tip(GameContent.SolarSailKey).Contains("près du Soleil")
              && Tip(GameContent.TugKey).Contains("Fort contre : bâtiments"),
              "Chantier stellaire : la Voile chasse les Essaims, le Remorqueur les bâtiments, en infobulle");
        Check(ships.All(s => _match.Views.View.Visuals.ContainsKey(s.Id)) && lance != null && _match.Views.View.Visuals.ContainsKey(lance.Id),
              "système : chaque vaisseau et le Lance-faisceau sont dessinés");
        Save(Shot("age3-flotte-chantier"));
        In.Select([]);
        _match.Camera.LookAtPoint(focus);
        _match.Camera.SetZoom(distance);
        await Frames(5);
    }
}
