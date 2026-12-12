using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The Siphon stellaire in the command panel (lot 6e of plan-technique-age4.md; design-age4-galactique.md, section 4.2): a
/// selection of our Collectors offers to siphon the star of the first one that may (CommandGrid.SiphonSlot), the Collector's panel tells the reserve
/// left, and the player hears when a star of theirs is siphoned and when one goes out.
/// </summary>
public partial class Hud
{
    private void AddSiphonButton(CommandButton?[] grid, List<Entity> buildings)
    {
        if (_sim.BuildingDef(buildings[0]).Key != GameContent.StellarCollectorKey || grid[CommandGrid.SiphonSlot] != null) return;
        var c = _sim.Content;
        Entity? Target() => buildings.FirstOrDefault(b => b.Alive && _sim.SiphonBlocker(_player, b) == null) ?? buildings.FirstOrDefault(b => b.Alive);
        string key = CommandGrid.Label(CommandGrid.SiphonSlot);
        int minutes = c.SiphonReserveSeconds / 60;
        grid[CommandGrid.SiphonSlot] = new CommandButton(_icons.Get(GameContent.StellarCollectorKey, _player), "", CommandGrid.SiphonSlot,
            UiTheme.Caption("siphon"),
            $"Siphonner cette étoile ({key}) : ses Collecteurs font +{c.SiphonFluxPercent} % de Flux pendant {minutes} minutes de siphon,\n"
            + $"puis l'étoile s'éteint pour tout le monde : plus de Flux, plus jamais tenue, et un gisement de {GameContent.ExtinctStarMatter} Matière exotique.\n"
            + $"Elle compte toujours dans le total des étoiles : la victoire Type III devient plus dure pour tous.\n"
            + $"Cohésion {c.SiphonCohesionPerStar} par étoile siphonnée (au plus {c.SiphonCohesionMax}). Sans retour possible.\n"
            + "Seulement sur une étoile que votre camp tient seul ; la réserve ne baisse que tant qu'il la tient.",
            _ =>
            {
                if (Target() is { } b && _sim.SiphonBlocker(_player, b) == null) _input.SiphonStar(b.Id);
            },
            stripe: SystemsInfo.TagColor(EthicsTag.Predatory))
        {
            Blocker = () => Target() is { } b ? _sim.SiphonBlocker(_player, b) : "Sélectionnez un de vos Collecteurs stellaires",
            Done = () => Target() is { } b && _sim.StarOf(b) is var star and >= 0 && _sim.SiphonOf(b.Theatre, star) is { Extinct: false },
        };
    }

    /// <summary>" - étoile siphonnée, 12 min 30 de réserve" for a Collector on a siphoned star, " - étoile éteinte", or "".</summary>
    private string SiphonState(Entity collector)
    {
        int star = _sim.StarOf(collector);
        if (star < 0 || _sim.SiphonOf(collector.Theatre, star) is not { } s) return "";
        if (s.Extinct) return " - étoile éteinte";
        int seconds = s.TicksLeft / Simulation.TicksPerSecond;
        string left = $"{seconds / 60} min {seconds % 60:00}";
        return s.Draining ? $" - étoile siphonnée (+{_sim.Content.SiphonFluxPercent} %), {left} de réserve" : $" - siphon en attente (étoile perdue), {left} de réserve";
    }

    /// <summary>What this player hears: its order taken, one of its siphoned stars gone out, a star it held put out by an ally.</summary>
    private void OnSiphonEvent(SimEvent ev)
    {
        var c = _sim.Content;
        if (ev.Type == SimEventType.StarSiphoned && ev.B == _player)
            ShowMessage($"Étoile siphonnée : +{c.SiphonFluxPercent} % de Flux pendant {c.SiphonReserveSeconds / 60} minutes, Cohésion {c.SiphonCohesionPerStar}", 0, null, UiTheme.Warning);
        else if (ev.Type == SimEventType.StarExtinguished && ev.B == _player)
            ShowMessage(ev.A == 0 ? "Une étoile siphonnée s'est éteinte : son disque est trop encombré pour un gisement"
                : $"Une étoile siphonnée s'est éteinte : un gisement de {GameContent.ExtinctStarMatter} Matière exotique est apparu près d'elle", 0, null, UiTheme.Warning);
        else if (ev.Type == SimEventType.StarExtinguished && !_sim.AreEnemies(_player, ev.B))
            ShowMessage("Un allié a éteint une étoile en la siphonnant", 0, null, UiTheme.Warning);
    }
}
