using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The ruins of the galaxy in the command panel (lot 6a of plan-technique-age4.md; design-age4-galactique.md, section 4.3):
/// a Replicator that stands at a ruin offers to study it (B) or plunder it (N), and the player hears when a study pays,
/// when a plunder is done, and when someone plunders a ruin it studied.
/// </summary>
public partial class Hud
{
    /// <summary>The two buttons, on every selection with a Replicator in the galaxy; greyed until one of them stands at a ruin.</summary>
    private void AddRuinButtons(CommandButton?[] grid, List<Entity> units)
    {
        var workers = units.Where(u => _sim.Theatres[u.Theatre].Def.Key == GameContent.GalaxyTheatre && _sim.UnitDef(u).CanBuild).ToList();
        if (workers.Count == 0) return;
        var c = _sim.Content;
        string study = CommandGrid.Label(CommandGrid.RuinStudySlot), plunder = CommandGrid.Label(CommandGrid.RuinPillageSlot);
        grid[CommandGrid.RuinStudySlot] = RuinButton(workers, pillage: false, "◎", CommandGrid.RuinStudySlot,
            $"Étudier la ruine ({study}) : {c.RuinStudySeconds} s sur place, puis +{c.RuinStudyPerMinute} Matière exotique par minute pendant {c.RuinStudyMinutes} minutes, tant qu'elle reste debout, et Cohésion +{c.RuinStudyCohesion}.\nPlusieurs joueurs peuvent étudier la même ruine. Celle d'une zone de départ est réservée à son joueur.");
        grid[CommandGrid.RuinPillageSlot] = RuinButton(workers, pillage: true, "✕", CommandGrid.RuinPillageSlot,
            $"Piller la ruine ({plunder}) : {c.RuinPillageSeconds} s sur place, {c.RuinPillageAmount} Matière exotique tout de suite, Cohésion {c.RuinPillageCohesion} pendant {c.RuinStudyMinutes} minutes.\nLa ruine disparaît pour tous : l'étude des autres s'arrête. Une ruine que vous avez étudiée ne se pille plus.");
    }

    private CommandButton RuinButton(List<Entity> workers, bool pillage, string glyph, int slot, string tooltip)
    {
        (Entity Worker, Ruin Ruin)? At() => workers.Where(w => w.Alive).Select(w => (w, _sim.RuinAt(w))).FirstOrDefault(x => x.Item2 != null) is ({ } w, { } r) ? (w, r) : null;
        return new CommandButton(null, glyph, slot, UiTheme.Caption(pillage ? "piller" : "étudier"), tooltip, _ =>
        {
            if (At() is { } at && _sim.RuinBlocker(_player, at.Ruin.Index, pillage) == null) _input.RuinWork(at.Worker.Id, at.Ruin.Index, pillage);
        })
        {
            Blocker = () => At() is not { } at ? "Amenez un Réplicateur à une ruine"
                : _sim.RuinBlocker(_player, at.Ruin.Index, pillage) is { } why ? why
                : at.Ruin.WorkerOf(_player) != 0 && at.Ruin.IsPlundering(_player) == pillage ? (pillage ? "Pillage en cours" : "Étude en cours")
                : null,
        };
    }

    /// <summary>The line of the selection panel for a Replicator at a ruin, "" for any other unit (self-test).</summary>
    public string RuinWorkText(Entity e) => RuinWorkLine(e) ?? "";

    /// <summary>"Étudie la ruine : 12 / 60 s" for our Replicator at work on a ruin, null for any other unit.</summary>
    private string? RuinWorkLine(Entity e)
    {
        if (e.Order != OrderKind.Ruin) return null;
        var ruin = _sim.Ruins.FirstOrDefault(r => r.WorkerOf(_player) == e.Id);
        if (ruin == null) return null;
        bool plunder = ruin.IsPlundering(_player);
        if (!_sim.InRuinReach(e, ruin)) return plunder ? "Va piller une ruine" : "Va étudier une ruine";
        int done = ruin.WorkTicksDone(_player) / Simulation.TicksPerSecond;
        int need = plunder ? _sim.Content.RuinPillageSeconds : _sim.Content.RuinStudySeconds;
        return $"{(plunder ? "Pille" : "Étudie")} la ruine : {done} / {need} s";
    }

    /// <summary>What the ruins tell this player: a study that pays, a plunder done, a studied ruin plundered by someone else.</summary>
    private void OnRuinEvent(Kardashev.Sim.SimEvent ev)
    {
        if (ev.B != _player) return;
        var c = _sim.Content;
        if (ev.Type == SimEventType.RuinStudied)
            ShowMessage($"Ruine étudiée : +{c.RuinStudyPerMinute} Matière exotique par minute pendant {c.RuinStudyMinutes} minutes, et Cohésion +{c.RuinStudyCohesion}", 0, null, UiTheme.Good);
        else if (ev.A != 0)
            ShowMessage($"Ruine pillée : +{c.RuinPillageAmount} Matière exotique, Cohésion {c.RuinPillageCohesion}", 0, null, UiTheme.Good);
        else
            ShowMessage("Une ruine que vous étudiiez a été pillée : son revenu s'arrête", 0, null, UiTheme.Warning);
    }
}
