using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The war in the galaxy in the real client (lot 6b of plan-technique-age4.md), on the "galaxie" start: the Replicator offers
/// the Chantier galactique and the Bastion, their price in Flux and Exotic matter; the Chantier trains its four ships each at
/// its own slot, clear of the upgrade slots (R T Y), and their tooltips say the triangle and the Lanceur's prey. The ships and
/// the buildings are staged with the Sandbox helpers (bench), the bots not playing the galaxy before lot 7b.
/// Capture age4-flotte-chantier: the Chantier, a Bastion and one ship of each kind beside the Citadel.
/// </summary>
public sealed partial class SelfTest
{
    private static readonly string[] GalaxyShips =
        [GameContent.SentinelKey, GameContent.HullBreakerKey, GameContent.WorldShipKey, GameContent.RelativisticLauncherKey];

    private async Task Age4Fleet()
    {
        try { await Age4FleetStaged(); }
        // The sections after this one restart from these options: none of them may keep the Sandbox helpers.
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task Age4FleetStaged()
    {
        await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, Bench = true });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), me = MatchScene.LocalPlayer;
        await ShowMap(galaxy);
        var replicator = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ReplicatorKey).FirstOrDefault();
        if (replicator == null) { Check(false, "flotte de la galaxie : un Réplicateur"); return; }
        In.Select([replicator.Id]);
        await Frames(4);
        string exotic = StockStyle.Lower(ResourceKind.ExoticMatter);
        foreach (var key in new[] { GameContent.GalacticYardKey, GameContent.BastionKey })
        {
            var def = Sim.Content.Buildings[key];
            int slot = CommandGrid.SlotOf[key];
            var button = Slot(slot);
            Check(button != null && button.TooltipText.Contains(def.Name) && button.TooltipText.Contains($"{def.Cost.ExoticMatter} {exotic}"),
                  $"Réplicateur : {def.Name} en {CommandGrid.Label(slot)}, son prix en Matière exotique en infobulle");
        }

        var citadel = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.CitadelKey).First();
        Entity? yard = null, bastion = null;
        for (int dy = 8; dy < 30 && yard == null; dy++) yard = Sim.SandboxSpawnBuilding(GameContent.GalacticYardKey, me, citadel.TileX, citadel.TileY + dy, galaxy);
        if (yard == null) { Check(false, "Chantier galactique : posé près de la Citadelle"); return; }
        for (int dx = 6; dx < 20 && bastion == null; dx++) bastion = Sim.SandboxSpawnBuilding(GameContent.BastionKey, me, yard.TileX + dx, yard.TileY, galaxy);
        var ships = GalaxyShips.Select((k, i) => Sim.SandboxSpawnUnit(k, me, Kardashev.Sim.Math.FixVec2.TileCenter(yard.TileX + i * 3, yard.TileY + 7), galaxy)).ToList();

        var (focus, distance) = (_match.Camera.Focus, _match.Camera.Distance);
        In.Select([yard.Id]);
        In.CenterOnSelection();
        _match.Camera.SetZoom(_match.Camera.MinDistance + 6);
        await Frames(10);
        var slots = GalaxyShips.Select(k => CommandGrid.SlotOf[k]).ToList();
        var buttons = slots.Select(Slot).ToList();
        Check(buttons.All(b => b != null) && slots.Distinct().Count() == slots.Count && slots.All(s => s < CommandGrid.FirstUpgradeSlot || s >= CommandGrid.Columns),
              $"Chantier galactique : quatre vaisseaux, chacun à sa touche, hors des améliorations ({string.Join(" ", slots.Select(CommandGrid.Label))})");
        string Tip(string key) => Slot(CommandGrid.SlotOf[key])?.TooltipText ?? "";
        Check(Tip(GameContent.SentinelKey).Contains("Fort contre : Brise-coque") && Tip(GameContent.HullBreakerKey).Contains("Fort contre : Vaisseau-monde")
              && Tip(GameContent.WorldShipKey).Contains("Fort contre : Sentinelle"),
              "Chantier galactique : le triangle Sentinelle > Brise-coque > Vaisseau-monde > Sentinelle dit en infobulle");
        Check(Tip(GameContent.RelativisticLauncherKey).Contains("Fort contre : bâtiments") && Tip(GameContent.SentinelKey).Contains("Lanceur relativiste")
              && Tip(GameContent.SentinelKey).Contains("Réplicateurs"),
              "Chantier galactique : le Lanceur abat les bâtiments, la Sentinelle le chasse avec les Réplicateurs, en infobulle");
        Check(ships.All(s => _match.Views.View.Visuals.ContainsKey(s.Id)) && bastion != null && _match.Views.View.Visuals.ContainsKey(bastion.Id),
              "galaxie : chaque vaisseau et le Bastion sont dessinés");
        LayoutCheck("Chantier galactique");
        Save(Shot("age4-flotte-chantier"));
        In.Select([]);
        _match.Camera.LookAtPoint(focus);
        _match.Camera.SetZoom(distance);
        await Frames(5);
    }
}
