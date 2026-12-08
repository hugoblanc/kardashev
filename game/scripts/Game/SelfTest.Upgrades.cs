using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>Building upgrades: bought on a farm through its grid, effect checked in the simulation and shown in the HUD.</summary>
public sealed partial class SelfTest
{
    private async Task Upgrades(Entity hq)
    {
        Key(Godot.Key.Escape);
        await Frames(2);
        // Headquarters research still running would move the farm numbers under the check.
        _match.Driver.Speed = 20;
        await Until(() => hq.ResearchQueue.Count == 0, 3000, "recherches du Centre de gouvernement terminées");
        var farm = await BuildForTest(hq, "farm");
        var thermal = await BuildForTest(hq, "thermal");
        if (farm == null || thermal == null) return;

        In.Select(new[] { thermal.Id });
        await Frames(4);
        var capture = Sim.Content.Techs["thermal_capture"];
        var captureButton = Hud.Buttons.FirstOrDefault(b => b.TooltipText == capture.Name);
        Check(captureButton != null && captureButton.Disabled && captureButton.CurrentTooltip.Contains("✗ Prérequis : Turbines à cycle combiné"),
              $"Centrale thermique : « {capture.Name} » grisée, prérequis manquant en infobulle");

        In.Select(new[] { farm.Id });
        In.CenterOnSelection();
        await Frames(4);
        var drip = Sim.Content.Techs["farm_drip"];
        var basins = Sim.Content.Techs["farm_megabasins"];
        int dripSlot = CommandGrid.FirstUpgradeSlot + 1, basinsSlot = CommandGrid.FirstUpgradeSlot + 2;
        var dripButton = Slot(dripSlot);
        Check(Enumerable.Range(CommandGrid.FirstUpgradeSlot, 3).All(s => Slot(s) != null)
              && dripButton != null && dripButton.TooltipText == drip.Name && !dripButton.Disabled
              && dripButton.CurrentTooltip.Contains("Coût") && dripButton.CurrentTooltip.Contains("Durée : 30 s") && dripButton.CurrentTooltip.Contains("Amélioration vertueuse"),
              "Ferme : trois améliorations dans la grille, coût, durée et effet en infobulle");

        int yield = Me.Modifier(Stat.FarmYield), resilience = Me.Modifier(Stat.ClimateFarmResilience);
        Key(CommandGrid.PhysicalKeys[dripSlot]);
        await Ticks(2);
        await Frames(3);
        Check(farm.ResearchQueue.FirstOrDefault(-1) == drip.Index, $"{CommandGrid.Label(dripSlot)} : achète {drip.Name} sur la Ferme");
        var basinsButton = Slot(basinsSlot);
        Check(basinsButton != null && basinsButton.Disabled && basinsButton.CurrentTooltip.Contains($"Incompatible avec {drip.Name}"),
              $"{basins.Name} grisée : choix exclusif en infobulle");

        _match.Driver.Speed = 10;
        await Until(() => Me.HasTech(drip.Index), 1500, $"{drip.Name} acquise");
        _match.Driver.Speed = 1;
        await Frames(4);
        Check(Me.Modifier(Stat.FarmYield) == yield + 5 && Me.Modifier(Stat.ClimateFarmResilience) == resilience + 25,
              $"effet de {drip.Name} : Fermes +5 %, pertes climatiques -25 % ({Me.Modifier(Stat.FarmYield) - yield}, {Me.Modifier(Stat.ClimateFarmResilience) - resilience})");
        dripButton = Slot(dripSlot);
        Check(dripButton != null && dripButton.IsDone && dripButton.CurrentTooltip.Contains("✓ Acquise"), "bouton de l'amélioration acquise : coché, reste dans la grille");
        var line = FindControl(Hud, c => c is Label l && l.Text.StartsWith("Améliorations :")) as Label;
        Check(line != null && line.Text.Contains("✓ " + drip.Name), $"panneau de la Ferme : amélioration acquise listée ({line?.Text})");

        if (Slot(basinsSlot) is { } hover)
        {
            var at = hover.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        }
        Save(Shot("ameliorations"));
        Move(new Vector2(700, 300));
    }

    /// <summary>Builds a building with every worker at high speed, the way the spaceport test does.</summary>
    private async Task<Entity?> BuildForTest(Entity hq, string key)
    {
        var def = Sim.Content.Buildings[key];
        var builders = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).Select(e => e.Id).ToArray();
        var spot = OpenGround(hq, def.Size);
        _match.Driver.Speed = 20;
        _match.Driver.Submit(Kardashev.Sim.Commands.Command.Build(MatchScene.LocalPlayer, builders, def.Index, spot.X, spot.Y));
        await Until(() => Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == key && e.TileX == spot.X && e.TileY == spot.Y).Any(), 3000, $"{def.Name} construite");
        _match.Driver.Speed = 1;
        var built = Own(e => e.Kind == EntityKind.Building && e.IsComplete && e.TileX == spot.X && e.TileY == spot.Y).FirstOrDefault();
        Check(built != null, $"{def.Name} construite pour les améliorations");
        return built;
    }
}
