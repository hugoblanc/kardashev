using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// M14 (Simulation.ProductionLoop.cs): a construction site cancelled by a click on its button, refunded; the production loop
/// of the Centre de gouvernement switched on by a click, a unit trained again, then switched off by its key.
/// </summary>
public sealed partial class SelfTest
{
    private async Task ProductionLoopChecks(Entity hq)
    {
        await CancelSiteCheck(hq);
        await LoopCheck(hq);
    }

    private async Task CancelSiteCheck(Entity hq)
    {
        var def = Sim.Content.Buildings["housing"];
        var builder = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).First();
        var spot = OpenGround(hq, def.Size);
        var paid = Sim.BuildingCost(MatchScene.LocalPlayer, def);
        Submit(Kardashev.Sim.Commands.Command.Build(MatchScene.LocalPlayer, [builder.Id], def.Index, spot.X, spot.Y));
        await Ticks(1);
        // Untouched until the click: the refund read now is the one the click gives (all of it).
        Submit(Kardashev.Sim.Commands.Command.Stop(MatchScene.LocalPlayer, [builder.Id]));
        await Ticks(2);
        var site = Own(e => e.Kind == EntityKind.Building && !e.IsComplete && e.TileX == spot.X && e.TileY == spot.Y).FirstOrDefault();
        Check(site != null, "chantier posé pour l'annulation");
        if (site == null) return;
        // Frozen while the pointer hovers: an idle worker reaching the site would start it and cut the full refund.
        _match.Driver.Paused = true;

        In.Select(new[] { site.Id });
        In.CenterOnSelection();
        await Frames(6);
        var button = Slot(CommandGrid.CancelSiteSlot);
        Check(button != null && button.CurrentTooltip.Contains("Annuler le chantier") && button.CurrentTooltip.Contains("Remboursé"),
              $"chantier sélectionné : bouton d'annulation en {CommandGrid.Label(CommandGrid.CancelSiteSlot)}, remboursement en infobulle");
        Check(Slot(CommandGrid.LoopSlot) == null, "pas de boucle sur un bâtiment qui ne produit pas");
        if (button == null) { _match.Driver.Paused = false; return; }
        var at = button.GetGlobalRect().GetCenter();
        Move(at + new Vector2(-2, 0));
        Move(at);
        await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        Save(Shot("annuler-chantier"));

        var materials = Me.Materials;
        var expected = Sim.SiteRefund(site);
        _match.Driver.Paused = false;
        Click(at);
        await Ticks(2);
        Move(new Vector2(700, 300));
        Check(Sim.Get(site.Id) == null, "clic sur ✕ : le chantier disparaît");
        Check(Me.Materials >= materials + Kardashev.Sim.Math.Fix.FromInt(expected.Materials) && expected == paid,
              $"chantier annulé : {expected.Materials} Matériaux sur {paid.Materials} rendus ({materials.ToIntFloor()} puis {Me.Materials.ToIntFloor()})");
    }

    private async Task LoopCheck(Entity hq)
    {
        In.Select(new[] { hq.Id });
        In.CenterOnSelection();
        await Frames(4);
        // A clean queue to start from: whatever earlier checks left is taken out, refunded.
        await EmptyQueue(hq);
        var worker = Sim.Content.Units[Sim.Trains(hq)[0]];
        var loop = Slot(CommandGrid.LoopSlot);
        Check(loop != null && loop.CurrentTooltip.Contains("désactivée"), $"Centre de gouvernement : bouton de production en boucle en {CommandGrid.Label(CommandGrid.LoopSlot)}");
        if (loop == null) return;

        Key(CommandGrid.PhysicalKeys[CommandGrid.TrainSlot(worker, new CommandButton?[CommandGrid.Slots])]);
        await Ticks(2);
        await Frames(2);
        loop = Slot(CommandGrid.LoopSlot); // the grid was rebuilt with the queue
        if (loop == null) { Check(false, "bouton de boucle après la mise en file"); return; }
        Click(loop.GetGlobalRect().GetCenter());
        await Ticks(2);
        await Frames(4);
        Check(hq.LoopsProduction, "clic sur ↻ : la production tourne en boucle");
        loop = Slot(CommandGrid.LoopSlot);
        Check(loop != null && loop.CurrentTooltip.Contains("activée") && loop.Badge?.Invoke() == "●", "bouton de boucle marqué, infobulle « activée »");
        var label = FindControl(Hud, c => c is Label l && l.Text.Contains("en boucle")) as Label;
        Check(label != null, $"file du Centre de gouvernement : « {Hud.LoopGlyph} en boucle » affiché ({label?.Text})");

        int before = Own(e => e.Kind == EntityKind.Unit && e.DefIndex == worker.Index).Count();
        _match.Driver.Speed = 20;
        await Until(() => Own(e => e.Kind == EntityKind.Unit && e.DefIndex == worker.Index).Count() >= before + 2, 3000, "deux ouvriers sortis de la boucle");
        _match.Driver.Speed = 1;
        Check(Simulation.QueueLength(hq) == 1 && hq.ProductionQueue.Concat(hq.LoopWaiting).First() == worker.Index,
              $"boucle : l'ouvrier sorti repart en file ({Simulation.QueueLength(hq)} en file)");
        await Frames(4);
        Save(Shot("boucle"));

        Key(CommandGrid.PhysicalKeys[CommandGrid.LoopSlot]);
        await Ticks(2);
        Check(!hq.LoopsProduction, $"{CommandGrid.Label(CommandGrid.LoopSlot)} : boucle désactivée");
        await EmptyQueue(hq);
    }

    /// <summary>Takes out what the queue holds, refunded, one unit a tick.</summary>
    private async Task EmptyQueue(Entity hq)
    {
        for (int i = 0; i < 2 * Simulation.MaxQueue && Simulation.QueueLength(hq) > 0; i++) { In.CancelTrain(hq.Id); await Ticks(1); }
    }
}
