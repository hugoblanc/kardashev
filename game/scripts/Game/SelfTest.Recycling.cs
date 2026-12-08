using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The Centre de recyclage (rapport-materiaux.md): its button on the workers' grid (B), its flow in the tooltip,
/// then built, it turns Food or Credits into Materials and says which in the selection panel.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Recycling(Entity hq)
    {
        var worker = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).First();
        In.Select(new[] { worker.Id });
        await Frames(4);
        int slot = CommandGrid.SlotOf[GameContent.RecyclingKey];
        var button = Slot(slot);
        Check(button != null && button.TooltipText.Contains("Centre de recyclage") && button.TooltipText.Contains("nourriture ou")
              && button.TooltipText.Contains("plus gros des deux stocks") && button.TooltipText.Contains("Nécessite : Centre d'affaires"),
              $"bouton du Centre de recyclage en {CommandGrid.Label(slot)} : flux et prérequis en infobulle");
        if (button != null)
        {
            var at = button.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("infobulle-recyclage"));
            Move(new Vector2(700, 300));
        }

        if (!Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == "business").Any()) await BuildForTest(hq, "business");
        var recycling = await BuildForTest(hq, GameContent.RecyclingKey);
        if (recycling == null) return;
        var materials = Me.Materials;
        await Ticks(5 * Kardashev.Sim.Simulation.TicksPerSecond);
        Check(Me.Materials > materials, $"Centre de recyclage : les Matériaux montent ({materials.ToIntFloor()} puis {Me.Materials.ToIntFloor()})");

        In.Select(new[] { recycling.Id });
        In.CenterOnSelection();
        await Frames(10);
        var now = FindControl(Hud, c => c is Label l && l.Text.Contains("En ce moment :")) as Label;
        Check(now != null && now.Text.Contains("matériaux"), $"panneau du Centre de recyclage : ce qu'il change en ce moment ({now?.Text})");
        Save(Shot("recyclage"));
    }
}
