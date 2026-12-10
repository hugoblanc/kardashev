using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Lot E2 in the client: the Centre spatial launches a Ravitaillement orbital that lands a Cargo at the Dock, the Cargo
/// offers the Habitat orbital, the Essaim the Anneau d'habitat and the Fonderie solaire, the Dock the Ravitaillement du
/// système. Captures e2-*.
/// </summary>
public sealed partial class SelfTest
{
    /// <summary>The orbit held, the Earth shown: a supply from the Centre spatial lands a Cargo in orbit, and says so.</summary>
    private async Task OrbitSupply(int orbit)
    {
        var port = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == Sim.Content.Rules.SpaceportKey).FirstOrDefault();
        if (port == null) { Check(false, "Centre spatial pour le ravitaillement"); return; }
        var supply = Sim.Content.Units[GameContent.OrbitSupplyKey];
        In.Select([port.Id]);
        await Frames(3);
        var button = Slot(CommandGrid.SlotOf[GameContent.OrbitSupplyKey]);
        string tip = button?.CurrentTooltip ?? "";
        Check(button != null && tip.Contains(supply.Name) && tip.Contains("Arrive à votre premier Dock orbital") && tip.Contains("Nourriture"),
              $"Centre spatial : Ravitaillement orbital en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.OrbitSupplyKey])}, payé en Nourriture, arrivée au Dock en infobulle");
        Save(Shot("e2-ravitaillement-centre-spatial"));
        if (button == null || !Me.CanAfford(Sim.UnitCost(MatchScene.LocalPlayer, supply))) { Check(false, "Ravitaillement orbital abordable en fin d'âge 1"); return; }

        int cargos = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CargoKey).Count();
        var food = Me.Food;
        button.OnUse(false);
        await Ticks(2);
        Check(Me.Food < food && port.ProductionQueue.Contains(supply.Index), "Ravitaillement orbital lancé : la Nourriture paie, il est dans la file du Centre spatial");
        _match.Driver.Speed = 20;
        await Until(() => Message($"{supply.Name} arrivé") != null, 3000, "Ravitaillement orbital arrivé");
        _match.Driver.Speed = 1;
        int now = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CargoKey).Count();
        Check(now == cargos + 1 && Message("Orbite terrestre : Ravitaillement orbital arrivé") != null,
              $"Ravitaillement orbital : un Cargo de plus en orbite ({cargos} puis {now}), alerte qui nomme l'orbite");
        Save(Shot("e2-ravitaillement-arrive"));
        In.Select([]);
        await Frames(2);
    }

    /// <summary>Shows this map by its tab, as the player would.</summary>
    private async Task ShowMap(int theatre)
    {
        if (_match.Views.Current == theatre) return;
        Click(Hud.Tabs!.TabButton(theatre).GetGlobalRect().GetCenter());
        await Until(() => _match.Views.Current == theatre, 20, $"onglet de la carte {theatre}");
        await Settled();
    }

    /// <summary>The housing of the orbit on the Cargo's grid, its tooltip telling the room it gives.</summary>
    private async Task OrbitHousing(int orbit)
    {
        int shown = _match.Views.Current;
        await ShowMap(orbit);
        var cargo = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CargoKey).FirstOrDefault();
        if (cargo == null) { Check(false, "Cargo pour l'Habitat orbital"); return; }
        In.Select([cargo.Id]);
        await Frames(3);
        var habitat = Slot(CommandGrid.SlotOf[GameContent.OrbitalHabitatKey]);
        Check(habitat != null && habitat.CurrentTooltip.Contains("Habitat orbital") && habitat.CurrentTooltip.Contains("20"),
              $"Cargo : Habitat orbital en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.OrbitalHabitatKey])}, ses 20 de population en infobulle");
        Save(Shot("e2-habitat-orbital-grille"));
        In.Select([]);
        await ShowMap(shown);
    }

    /// <summary>The system's housing and Fonderie on the Essaim's grid, both standing beside the Forge; the Dock's supply.</summary>
    private async Task SolarBridges(int solar, int orbit)
    {
        int shown = _match.Views.Current;
        await ShowMap(solar);
        var swarm = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).First();
        In.Select([swarm.Id]);
        await Frames(4);
        var ring = Slot(CommandGrid.SlotOf[GameContent.SolarHabitatKey]);
        var foundry = Slot(CommandGrid.SlotOf[GameContent.SolarFoundryKey]);
        Check(ring != null && ring.CurrentTooltip.Contains("Anneau d'habitat") && foundry != null && foundry.CurrentTooltip.Contains("Fonderie solaire") && foundry.CurrentTooltip.Contains("matériaux avancés"),
              $"Essaim : Anneau d'habitat en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.SolarHabitatKey])}, Fonderie solaire en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.SolarFoundryKey])}");

        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).First();
        Entity? built = null, home = null;
        for (int dy = 6; dy < 20 && built == null; dy++) built = Sim.SandboxSpawnBuilding(GameContent.SolarFoundryKey, MatchScene.LocalPlayer, forge.TileX, forge.TileY + dy, solar);
        for (int dy = 6; dy < 20 && home == null; dy++) home = Sim.SandboxSpawnBuilding(GameContent.SolarHabitatKey, MatchScene.LocalPlayer, forge.TileX + 5, forge.TileY + dy, solar);
        if (built == null || home == null) { Check(false, "Fonderie solaire et Anneau d'habitat : posés près de la Forge"); return; }
        In.Select([built.Id]);
        In.CenterOnSelection();
        await Frames(10);
        LayoutCheck("Fonderie solaire sélectionnée");
        Save(Shot("e2-fonderie-anneau"));

        var dock = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.OrbitalDockKey).FirstOrDefault();
        if (dock == null) { In.Select([]); return; }
        await ShowMap(orbit);
        In.Select([dock.Id]);
        await Frames(4);
        var supply = Slot(CommandGrid.SlotOf[GameContent.SolarSupplyKey]);
        Check(supply != null && supply.CurrentTooltip.Contains("Ravitaillement du système") && supply.CurrentTooltip.Contains("Arrive à votre première Forge stellaire"),
              $"Dock : Ravitaillement du système en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.SolarSupplyKey])}, arrivée à la Forge en infobulle");
        Save(Shot("e2-dock-ravitaillement"));
        In.Select([]);
        await ShowMap(shown);
    }

    /// <summary>
    /// Decision 83: a late arrival in the system gets warships with its catch-up, and the alert says all that landed. The
    /// ships are taken away afterwards, so that the rest of the section plays the sandbox's fleets as before (the stock and
    /// the Anneaux d'habitat stay).
    /// </summary>
    private async Task ArmedCatchUp(int solar)
    {
        const int late = 7;
        int me = MatchScene.LocalPlayer, shown = _match.Views.Current;
        await ShowMap(solar);
        var before = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit).Select(e => e.Id).ToHashSet();
        Sim.SandboxCatchUp(me, solar, late);
        // Between two ticks: the sandbox's event reaches the HUD the way a step's would.
        _match.Driver.PendingEvents.AddRange(Sim.Events.Where(e => e.Type == Kardashev.Sim.SimEventType.CatchUpGranted));
        await Frames(5);
        var gifted = Sim.CatchUpGift(Sim.Theatres[solar].Def, late).Units.Select(u => u.Unit.Key).ToHashSet();
        var landed = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && !before.Contains(e.Id) && gifted.Contains(Sim.UnitDef(e).Key)).ToList();
        int ships = landed.Count(e => !Sim.UnitDef(e).CanGather);
        var def = Sim.Theatres[solar].Def;
        string stock = Texts.CostText(Sim.CatchUpGift(def, late).Stock);
        var label = FindControl(Hud, c => c is Godot.Label l && l.Text.Contains($"arrivée {late} min après l'adversaire, rattrapage livré")) as Godot.Label;
        string? alert = label?.Text;
        Check(ships == late * def.CatchUpWarshipsPerMinute && alert != null && alert.StartsWith("Système solaire : ") && alert.Contains("Frégate ×") && alert.Contains("Anneau ×") && alert.Contains(stock),
              $"rattrapage armé : {ships} vaisseaux de guerre pour {late} min de retard, l'alerte dit tout ce qui arrive ({alert})");
        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).First();
        In.Select([]);
        _match.Camera.JumpTo(SimBridge.ToWorld(forge.Position));
        await Frames(10);
        LayoutCheck("rattrapage armé à l'arrivée");
        // The message panel is not clipped by the layout check: its text must end inside the window.
        var window = Hud.GetViewportRect().Size;
        Check(label != null && label.GetGlobalRect().End.X <= window.X && label.GetGlobalRect().End.Y <= window.Y,
              $"rattrapage armé : l'alerte tient dans la fenêtre ({label?.GetGlobalRect()} dans {window})");
        Save(Shot("rattrapage-arme-arrivee"));
        Submit(Kardashev.Sim.Commands.Command.Delete(me, landed.Select(e => e.Id).ToArray()));
        await Ticks(2);
        await ShowMap(shown);
    }
}
