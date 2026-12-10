using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Game;

/// <summary>
/// --endcheck: an accelerated autoplay match played to its end. Captures the climate alert and the climate
/// detail panel when the first tier falls, then every tab of the end screen and the revealed map, checks the
/// basics and quits. Prints ENDCHECK OK or ENDCHECK ÉCHEC.
/// </summary>
public sealed partial class EndScreenCheck : Node
{
    /// <summary>Without a tier by then, the climate captures are taken anyway (without the alert).</summary>
    private const int ClimateDeadlineSeconds = 780;

    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly List<string> _failures = new();

    public EndScreenCheck(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _ = Guarded();
    }

    /// <summary>An exception must end the run, or captures.sh would wait forever.</summary>
    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"ENDCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(5);
        var gauge = Find<ClimateGauge>(_match.Hud);
        Check(gauge != null, "jauge climat dans la barre du haut");
        await Climate(gauge);

        while (!_match.Sim.IsOver) await Frames(1);
        await Frames(10);
        var end = _match.EndScreen;
        Check(end != null && end.SummaryVisible, "écran de fin affiché");
        if (end != null) await EndScreen(end);

        GD.Print(_failures.Count == 0 ? "ENDCHECK OK" : "ENDCHECK ÉCHEC : " + string.Join(" ; ", _failures));
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private async Task Climate(ClimateGauge? gauge)
    {
        var sim = _match.Sim;
        while (sim.ClimateTier == 0 && sim.Tick < ClimateDeadlineSeconds * Sim.Simulation.TicksPerSecond && !sim.IsOver) await Frames(1);
        // Normal speed for the pictures: the alert lasts twelve seconds of game.
        double speed = _match.Driver.Speed;
        _match.Driver.Speed = 1;
        await Frames(20);
        if (sim.ClimateTier == 0) GD.Print("  (alerte de palier non testée : aucun palier franchi à temps)");
        if (sim.ClimateTier > 0)
        {
            Check(gauge?.AlertVisible == true, "alerte de palier climatique");
            await Shot("climat-alerte.png");
        }
        if (gauge != null)
        {
            gauge.DetailsPinned = true;
            await Frames(6);
            Check(gauge.DetailsVisible, "panneau de détail du climat");
            await Shot("climat-detail.png");
            gauge.DetailsPinned = false;
        }
        _match.Driver.Speed = speed;
    }

    private async Task EndScreen(EndScreen end)
    {
        Check(_match.Stats.Of(0).Count > 60, $"historique échantillonné ({_match.Stats.Of(0).Count} secondes)");
        // With its default profiles (no --profiles), Main plays a predator bot for the player against a virtuous one.
        Check(Kardashev.Client.Match.EthicsVerdict.For(_match.Stats, 0).Lean == Kardashev.Client.Match.EthicsLean.Predatory, "verdict du bot prédateur");
        Check(Kardashev.Client.Match.EthicsVerdict.For(_match.Stats, 1).Lean == Kardashev.Client.Match.EthicsLean.Virtuous, "verdict du bot vertueux");
        string[] files = ["fin-resume.png", "fin-economie.png", "fin-armee.png", "fin-energie-climat.png", "fin-societe.png"];
        for (int i = 0; i < EndScreenTabs; i++)
        {
            end.ShowTab(i);
            await Frames(3);
            Check(end.CurrentTab == i && end.Pages[i].Visible, $"onglet {Kardashev.Client.Ui.EndScreen.TabNames[i]}");
            var small = Kardashev.Client.Ui.UiTheme.TextsTooSmall(end);
            Check(small.Count == 0, $"onglet {Kardashev.Client.Ui.EndScreen.TabNames[i]} : aucun texte sous {Kardashev.Client.Ui.UiTheme.MinTextSize}" + (small.Count > 0 ? " - " + string.Join(" ; ", System.Linq.Enumerable.Take(small, 6)) : ""));
            if (Find<StatChart>(end.Pages[i]) is { } chart) chart.HoverAt(0.62f);
            await Frames(3);
            await Shot(files[i]);
        }
        end.ShowTab(0);
        end.ViewMap();
        _match.Camera.SetZoom(40);
        await Frames(40);
        Check(!end.SummaryVisible && end.MapMode && _match.World.Fog.Disabled, "voir la carte : bilan masqué, brouillard levé");
        await Shot("fin-carte.png");
        end.BackToSummary();
        await Frames(3);
        Check(end.SummaryVisible && !end.MapMode, "retour au bilan");
    }

    private static int EndScreenTabs => Kardashev.Client.Ui.EndScreen.TabNames.Length;

    private async Task Shot(string name)
    {
        await Frames(2);
        string path = System.IO.Path.Combine(_dir, name);
        if (NoWindow.Capture(GetViewport(), path) is not { } img) return;
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} ({img.GetWidth()}x{img.GetHeight()}, tick {_match.Sim.Tick})" : $"échec de la capture {name} : {err}");
    }

    private void Check(bool ok, string what)
    {
        GD.Print((ok ? "  ok     " : "  ÉCHEC  ") + what);
        if (!ok) _failures.Add(what);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T? Find<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T t) return t;
            if (Find<T>(child) is { } deeper) return deeper;
        }
        return null;
    }
}
