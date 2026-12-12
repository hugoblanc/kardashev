using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// M14 (Simulation.ProductionLoop.cs): the production loop of a building on X, beside the shelter button of the bottom row,
/// and the cancel button of a construction site on G, where a working building cancels its last unit.
/// </summary>
public sealed partial class Hud
{
    public const string LoopGlyph = "↻";

    /// <summary>On one or more own buildings of a type: the loop if they train units, the cancel button if one is a site.</summary>
    private void AddProductionLoopButtons(CommandButton?[] grid, List<Entity> buildings)
    {
        var own = buildings.Where(b => b.Owner == _player).ToList();
        var sites = own.Where(b => _sim.CanCancelSite(_player, b)).ToList();
        if (sites.Count > 0 && grid[CommandGrid.CancelSiteSlot] == null)
            grid[CommandGrid.CancelSiteSlot] = new CommandButton(null, "✕", CommandGrid.CancelSiteSlot, UiTheme.Caption("chantier"), "",
                _ => _input.CancelBuild(sites.Where(s => _sim.CanCancelSite(_player, s)).Select(s => s.Id).ToArray()))
            {
                TooltipSource = () => CancelSiteTooltip(sites),
                Blocker = () => sites.Any(s => _sim.CanCancelSite(_player, s)) ? null : "Construction terminée",
            };

        var producers = own.Where(b => _sim.Trains(b).Length > 0).ToList();
        if (producers.Count == 0 || grid[CommandGrid.LoopSlot] != null) return;
        grid[CommandGrid.LoopSlot] = new CommandButton(null, LoopGlyph, CommandGrid.LoopSlot, UiTheme.Caption("boucle"), "",
            _ => _input.SetProductionLoop(producers.Select(b => b.Id).ToArray(), !AllLoop(producers)))
        {
            TooltipSource = () => LoopTooltip(producers),
            Badge = () => AllLoop(producers) ? "●" : "",
        };
    }

    private static bool AllLoop(List<Entity> producers) => producers.All(b => !b.Alive || b.LoopsProduction);

    private string LoopTooltip(List<Entity> producers)
    {
        string key = CommandGrid.Label(CommandGrid.LoopSlot);
        string state = AllLoop(producers) ? "Production en boucle : activée" : "Production en boucle : désactivée";
        return $"{state}   ({key})\nChaque unité sortie repart en fin de file, payée de nouveau dès que les stocks le permettent."
               + "\nUne seule unité en file : elle est produite sans fin. Clic sur une unité de la file : la retirer de la boucle.";
    }

    private string CancelSiteTooltip(List<Entity> sites)
    {
        var refund = sites.Where(s => _sim.CanCancelSite(_player, s)).Select(_sim.SiteRefund).Aggregate(Cost.None, (a, c) => a + c);
        string back = refund == Cost.None ? "rien" : Texts.CostText(refund);
        return $"Annuler le chantier   ({CommandGrid.Label(CommandGrid.CancelSiteSlot)})\n"
               + $"Remboursé : {back}\nTout le coût avant le premier coup de pioche, puis la part du travail qui reste.";
    }

    /// <summary>The loop's mark after a queue's label: what waits for stocks, or only that the queue loops.</summary>
    private static string LoopLabel(Entity b) =>
        !b.LoopsProduction ? "" : b.LoopWaiting.Count > 0 ? $"   {LoopGlyph} en boucle, {b.LoopWaiting.Count} en attente de ressources" : $"   {LoopGlyph} en boucle";

    private void OnSiteCancelled(SimEvent ev)
    {
        if (ev.Type != SimEventType.SiteCancelled || ev.B != _player) return;
        ShowMessage(ev.C > 0 ? $"Chantier annulé : {ev.C} % du coût remboursé" : "Chantier annulé", 0);
    }
}
