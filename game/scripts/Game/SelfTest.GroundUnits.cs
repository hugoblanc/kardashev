using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The ground units of docs/design/unites-sol-age1.md: each one is trained from its building with its key, its tooltip
/// says what it beats and what beats it, and each one comes out of the building with a 3D model of its own.
/// </summary>
public sealed partial class SelfTest
{
    private async Task GroundUnits()
    {
        Key(Godot.Key.Escape);
        await Frames(2);
        foreach (var (building, units) in new[]
                 {
                     ("barracks", new[] { GameContent.SniperKey, GameContent.MedicKey }),
                     ("factory", new[] { GameContent.ReconKey, GameContent.AntiAirKey }),
                 })
        {
            var b = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == building).FirstOrDefault();
            Check(b != null, $"{Sim.Content.Buildings[building].Name} disponible pour les nouvelles unités");
            if (b == null) return;
            In.Select([b.Id]);
            await Frames(4);
            foreach (var key in units)
            {
                var def = Sim.Content.Units[key];
                int slot = CommandGrid.SlotOf[key];
                var button = Slot(slot);
                string tip = button?.CurrentTooltip ?? "";
                bool matchups = def.Damage <= 0 || tip.Contains("Fort contre") && tip.Contains("Faible contre");
                Check(button != null && !button.Disabled && tip.Contains(def.Name) && matchups,
                      $"{Sim.Content.Buildings[building].Name} : {def.Name} sur {CommandGrid.Label(slot)}, forces et faiblesses en infobulle");
                Key(CommandGrid.PhysicalKeys[slot]);
                await Ticks(2);
                Check(b.ProductionQueue.Contains(def.Index), $"{CommandGrid.Label(slot)} : met {def.Name} en production");
            }
            if (building == "factory" && Slot(CommandGrid.SlotOf[GameContent.AntiAirKey]) is { } aa)
            {
                var at = aa.GetGlobalRect().GetCenter();
                Move(at + new Vector2(-2, 0));
                Move(at);
                await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
                Save(Shot("unites-infobulle"));
                Move(new Vector2(700, 300));
            }
        }

        string[] keys = [GameContent.SniperKey, GameContent.MedicKey, GameContent.ReconKey, GameContent.AntiAirKey];
        _match.Driver.Speed = 20;
        await Until(() => keys.All(k => Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == k).Any()), 3000, "les quatre nouvelles unités formées");
        _match.Driver.Speed = 1;
        var fresh = Own(e => e.Kind == EntityKind.Unit && keys.Contains(Sim.UnitDef(e).Key)).ToList();
        Check(keys.All(k => Kardashev.Client.Render.Models.ModelRegistry.Find(k) != null), "un modèle 3D pour chacune des quatre nouvelles unités");
        In.Select(fresh.Select(e => e.Id));
        In.CenterOnSelection();
        await Frames(30);
        Check(Slot(CommandGrid.AttackMoveSlot) != null, "nouvelles unités sélectionnées : attaque-déplacement proposé");
        Save(Shot("unites-formees"));
        Key(Godot.Key.Escape);
        await Frames(2);
    }
}
