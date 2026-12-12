using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The age 4 upgrades and the Siphon stellaire in the real client (lot 6e of plan-technique-age4.md), on the "galaxie"
/// start: a Collector placed on our own star offers its three upgrades on R T Y (the virtuous and the predatory one
/// exclusive) and « Siphonner cette étoile » with its price in tooltip; the order goes through, the panel tells the
/// reserve left and the star's disk turns red. Staged with the Sandbox helpers (bench).
/// Capture: age4-siphon (the siphoned star and its Collector's panel).
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4Techs()
    {
        try { await Age4TechsStaged(); }
        // The sections after this one restart from these options: none of them may keep the Sandbox helpers.
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task Age4TechsStaged()
    {
        await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, Bench = true });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), me = MatchScene.LocalPlayer;
        await ShowMap(galaxy);
        var stars = Sim.Theatres[galaxy].Stars;
        int star = Enumerable.Range(0, stars.Count).FirstOrDefault(i => stars[i].Seat == me, -1);
        if (star < 0) { Check(false, "Siphon : une étoile de départ"); return; }
        var disk = stars[star];
        int cx = (int)SimBridge.ToFloat(disk.Centre.X), cy = (int)SimBridge.ToFloat(disk.Centre.Y);
        Entity? collector = null;
        for (int r = disk.Body + 1; r <= disk.Outer && collector == null; r++)
            for (int dx = -r; dx <= r && collector == null; dx++)
            {
                var spot = Sim.SandboxSpawnBuilding(GameContent.StellarCollectorKey, me, cx + dx, cy + r, galaxy);
                if (spot != null && Sim.StarOf(spot) != star) Check(false, "Siphon : Collecteur posé hors du disque");
                collector = spot;
            }
        if (collector == null) { Check(false, "Siphon : un Collecteur dans le disque de notre étoile"); return; }
        await Ticks(2);

        var (focus, distance) = (_match.Camera.Focus, _match.Camera.Distance);
        In.Select([collector.Id]);
        _match.Camera.LookAtPoint(SimBridge.ToWorld(disk.Centre));
        _match.Camera.SetZoom(_match.Camera.MinDistance + 30);
        await Frames(6);
        string[] upgrades = ["collector_mirrors", "collector_preserved", "collector_bare"];
        var names = upgrades.Select(k => Sim.Content.Techs[k].Name).ToList();
        var shown = Enumerable.Range(CommandGrid.FirstUpgradeSlot, 3).Select(s => Slot(s)?.TooltipText).ToList();
        Check(names.All(shown.Contains), $"Collecteur : trois améliorations sur R T Y ({string.Join(", ", shown)})");

        // The virtuous choice made, the predatory one is greyed with why.
        Sim.SandboxGrantTech(me, "collector_preserved");
        await Ticks(2);
        await Frames(3);
        var bare = Hud.Buttons.FirstOrDefault(b => b.TooltipText == names[2]);
        Check(bare != null && bare.Disabled && bare.CurrentTooltip.Contains($"Incompatible avec {names[1]}"),
              $"{names[2]} grisée une fois {names[1]} acquise");

        var siphon = Slot(CommandGrid.SiphonSlot);
        Check(siphon != null && !siphon.Disabled && siphon.CurrentTooltip.Contains("Siphonner cette étoile") && siphon.CurrentTooltip.Contains("s'éteint")
              && siphon.CurrentTooltip.Contains($"{GameContent.ExtinctStarMatter} Matière exotique"),
              $"Collecteur : « Siphonner cette étoile » en {CommandGrid.Label(CommandGrid.SiphonSlot)}, ce qu'elle coûte en infobulle");
        Key(CommandGrid.PhysicalKeys[CommandGrid.SiphonSlot]);
        await Until(() => Sim.SiphonOf(galaxy, star) != null, 300, "Siphon : l'ordre passe");
        await Frames(6);
        var line = FindControl(Hud, c => c is Label l && l.Text.Contains("étoile siphonnée")) as Label;
        Check(line != null && line.Text.Contains("de réserve"), $"Siphon : le panneau du Collecteur dit la réserve ({line?.Text.Replace('\n', ' ')})");
        siphon = Slot(CommandGrid.SiphonSlot);
        Check(siphon != null && siphon.IsDone && Sim.SiphonBlocker(me, collector) == "Étoile déjà siphonnée", "Siphon : le bouton se coche, l'étoile ne se siphonne qu'une fois");
        LayoutCheck("Siphon");
        Save(Shot("age4-siphon"));

        In.Select([]);
        _match.Camera.LookAtPoint(focus);
        _match.Camera.SetZoom(distance);
        await Frames(5);
    }
}
