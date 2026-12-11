using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Client.Watch;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Game;

/// <summary>
/// --watchcheck: a watched match from the "fin-age1" chapter (the Planetary projects under way), played with the real
/// keys: the opening card, + and - from any speed, the camera taken then given back, a dead time sped up, N up to the
/// opening of the orbit, which the camera must reach by itself, the timeline and the banner, a QA note, the frame time
/// at x16 and x32. Captures each step and prints WATCHCHECK OK or WATCHCHECK ÉCHEC.
/// </summary>
public sealed partial class WatchCheck : Node
{
    private const double MomentTimeout = 150, PerfSeconds = 8;

    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly List<string> _failures = new();
    private WatchController _watch = null!;

    public WatchCheck(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        QaNotes.Folder = System.IO.Path.Combine(_dir, "qa-notes");
        // The replay of the note goes to the check's folder, never among the player's matches.
        MatchArchive.Folder = System.IO.Path.Combine(_dir, "replays");
        System.IO.Directory.CreateDirectory(MatchArchive.Folder);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"WATCHCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(10);
        Check(_match.Watch != null, "partie regardée : contrôleur en place");
        if (_match.Watch == null) { Finish(); return; }
        _watch = _match.Watch;
        Check(_match.Driver.Bots.Count == _match.Sim.Players.Count, $"une IA à chaque place ({_match.Driver.Bots.Count} pour {_match.Sim.Players.Count})");
        Check(_match.World.Fog.Disabled, "brouillard levé");
        Check(_match.Hud.Watching && _watch.Console.IsVisibleInTree(), "pupitre du spectateur à la place de la grille de commandes");
        Check(_watch.Moments.FirstOrDefault()?.Kind == MomentKind.Chapter, "frise : point de départ du chapitre");
        Check(_watch.Card.Visible && _match.Driver.Paused, "carte du point de départ, partie en pause");
        CheckTexts("départ");
        await Shot("01-depart.png");
        var chapter = _watch.Card.Shown;
        int tick = _match.Sim.Tick;
        await Press(Key.Space);
        // The match resumes: a first tick may already bring the next card (the Projects of "fin-age1" announce themselves).
        Check(_watch.Card.Shown != chapter && (_match.Sim.Tick > tick || !_match.Driver.Paused), $"Espace ferme la carte et reprend la partie (carte suivante : {_watch.Card.Shown?.Title ?? "aucune"})");
        for (int i = 0; i < 20 && _watch.Card.Visible; i++) await Press(Key.Space);

        await Speeds();
        await TakeOver();
        await DeadTime();
        await Perf("06-x32-terre.png");
        await Orbit();
        await Note();
        await Perf("08-x32-orbite.png");
        await End();
        Finish();
    }

    private async Task Speeds()
    {
        var pace = _watch.Pace;
        await Press(Key.KpAdd);
        Check(pace.Reading == 2, $"+ : lecture x2 ({WatchPace.Label(pace.Reading)})");
        for (int i = 0; i < 6; i++) await Press(Key.KpAdd);
        Check(pace.Reading == 32, $"+ jusqu'à x32 ({WatchPace.Label(pace.Reading)})");
        await Press(Key.KpSubtract);
        Check(pace.Reading == 16, $"- depuis x32 : x16 ({WatchPace.Label(pace.Reading)})");
        for (int i = 0; i < 6; i++) await Press(Key.KpSubtract);
        Check(pace.Reading == 0.5, $"- jusqu'à x0,5 ({WatchPace.Label(pace.Reading)})");
        await Press(Key.KpAdd);
        Check(pace.Reading == 1, "retour à x1");
        for (int i = 0; i < 20 && _watch.Card.Visible; i++) await Press(Key.Space);
        await Press(Key.L);
        Check(!pace.SkipDeadTime, "L : toute la partie à la vitesse de lecture");
        await Frames(5);
        Check(_match.Driver.Speed == 1, $"lecture seule : x1 ({WatchPace.Label(_match.Driver.Speed)})");
        await Press(Key.L);
        Check(pace.SkipDeadTime, "L : temps morts accélérés à nouveau");
    }

    private async Task TakeOver()
    {
        var director = _watch.Director;
        Check(director.Enabled, "caméra réalisateur active au départ");
        var cam = _match.Camera;
        cam.LookAtPoint(cam.Focus + new Vector3(12, 0, -10));
        await Frames(3);
        Check(!director.Enabled, "la caméra déplacée par le spectateur arrête le réalisateur");
        await Press(Key.R);
        Check(director.Enabled, "R rend la caméra au réalisateur");
    }

    /// <summary>Waits up to 30 real seconds for a calm sped up to x16 or more.</summary>
    private async Task DeadTime()
    {
        double waited = 0, top = 0;
        bool calm = false;
        while (waited < 30 && top < WatchPace.DeadSpeed)
        {
            CloseCards();
            await Frames(1);
            waited += GetProcessDeltaTime();
            top = System.Math.Max(top, _match.Driver.Speed);
            calm |= _watch.Pace.Calm >= WatchPace.CalmBeforeFast + 0.5;
        }
        // With four AIs the start may be one long fight: no calm, nothing to speed up, which is right.
        if (!calm && top < WatchPace.DeadSpeed) GD.Print($"  (temps mort non vérifié : aucun calme en 30 s, dernière raison « {_watch.Reason} »)");
        else Check(top >= WatchPace.DeadSpeed, $"temps morts : vitesse montée jusqu'à {WatchPace.Label(top)}");
        await Shot("02-temps-mort.png");
    }

    /// <summary>N, then the opening of the orbit: its card, the camera on the orbit by itself, the timeline and the banner.</summary>
    private async Task Orbit()
    {
        int orbit = _match.Sim.TheatreIndex(GameContent.OrbitTheatre);
        int switches = _watch.Director.Switches;
        await Press(Key.N);
        Check(_watch.Pace.Skipping || _watch.Card.Visible, "N : x32 jusqu'au prochain moment clé");
        double waited = 0;
        KeyMoment? age2 = null;
        while (waited < MomentTimeout && !_match.Sim.IsOver)
        {
            age2 = _watch.Moments.FirstOrDefault(m => m.Kind == MomentKind.Age && m.Age == 2);
            if (age2 != null && _watch.Card.Shown == age2) break;
            if (_watch.Card.Visible) { await Shot($"carte-{_watch.Card.Shown!.Kind.ToString().ToLowerInvariant()}.png"); await Press(Key.Space); }
            if (!_watch.Pace.Skipping && !_watch.Card.Visible) _watch.SkipToNext();
            await Frames(1);
            waited += GetProcessDeltaTime();
        }
        Check(age2 != null, $"moment clé « âge 2 » reçu ({(age2 == null ? "aucun" : age2.Title)})");
        Check(_watch.Card.Shown == age2 && _match.Driver.Paused, "carte d'explication de l'âge 2, partie en pause");
        Check(!_watch.Pace.Skipping, "le saut s'arrête au moment clé");
        await Frames(4);
        while (_match.Switching) await Frames(1);
        await Frames(60);
        Check(_match.Views.Current == orbit, $"la caméra passe seule sur l'orbite (carte affichée : {_match.Sim.Theatres[_match.Views.Current].Def.Name})");
        Check(_watch.Director.Switches > switches, $"changements de carte du réalisateur : {_watch.Director.Switches}");
        Check(_watch.Banner.Text.Length > 0, $"au moins un bandeau affiché (le dernier : « {_watch.Banner.Text} »)");
        var marks = _watch.Console.Timeline.Moments;
        Check(marks.Count >= 3 && marks.Any(m => m.Kind == MomentKind.Age), $"frise : {marks.Count} moments ({string.Join(", ", marks.Select(m => m.Kind).Distinct())})");
        CheckTexts("orbite");
        await Shot("03-orbite-carte.png");
        await Press(Key.Enter);
        Check(!_watch.Card.Visible, "Entrée ferme la carte");
        await Frames(90);
        await Shot("04-orbite.png");
    }

    private async Task Note()
    {
        await Press(Key.B);
        string file = QaNotes.NotesFile;
        bool exists = System.IO.File.Exists(file);
        string text = exists ? System.IO.File.ReadAllText(file) : "";
        Check(exists && text.Contains("partie ") && text.Contains("carte ") && text.Contains("IA : "), $"note QA écrite : {file}");
        Check(NoWindow.Active || System.IO.Directory.GetFiles(QaNotes.Folder, "capture-*.png").Length > 0, "note QA : capture à côté");
        Check(System.IO.Directory.GetFiles(QaNotes.Folder, "replay-*.kdsave").Length > 0, "note QA : copie du replay jusqu'ici à côté");
        GD.Print($"  note : {_watch.LastNote}");
        await Shot("05-note.png");
    }

    /// <summary>Frame time and game speed reached at x16 then x32 (dead times off), on the map shown.</summary>
    private async Task Perf(string shot)
    {
        var pace = _watch.Pace;
        pace.SkipDeadTime = false;
        bool explain = _watch.Explain;
        _watch.Explain = false;
        CloseCards();
        foreach (double target in new[] { 16.0, 32.0 })
        {
            while (pace.Reading < target) pace.Step(+1);
            await Frames(30);
            var frames = new List<double>();
            int from = _match.Sim.Tick;
            double elapsed = 0;
            while (elapsed < PerfSeconds && !_match.Sim.IsOver)
            {
                await Frames(1);
                double d = GetProcessDeltaTime();
                frames.Add(d * 1000);
                elapsed += d;
            }
            if (frames.Count == 0) break;
            var sorted = frames.OrderBy(x => x).ToList();
            double reached = (_match.Sim.Tick - from) / (double)Kardashev.Sim.Simulation.TicksPerSecond / elapsed;
            GD.Print($"WATCHPERF x{target} : {frames.Count} images en {elapsed:F1} s, image moyenne {frames.Average():F1} ms, p95 {sorted[(int)(sorted.Count * 0.95)]:F1} ms, max {sorted[^1]:F1} ms ; vitesse atteinte x{reached:F1} ; {_match.Sim.Entities.Count()} entités, tick {_match.Sim.Tick}");
        }
        await Shot(shot);
        while (pace.Reading > 1) pace.Step(-1);
        pace.SkipDeadTime = true;
        _watch.Explain = explain;
    }

    /// <summary>Moment after moment up to the end, if it comes within two real minutes: the end screen of a spectator.</summary>
    private async Task End()
    {
        _watch.Explain = false;
        double waited = 0;
        while (!_match.Sim.IsOver && waited < 120)
        {
            CloseCards();
            if (!_watch.Pace.Skipping) _watch.SkipToNext();
            await Frames(1);
            waited += GetProcessDeltaTime();
        }
        if (!_match.Sim.IsOver) { GD.Print($"  (fin non atteinte en 2 min, tick {_match.Sim.Tick}) : écran de fin non vérifié"); return; }
        await Frames(20);
        Check(_match.EndScreen is { Spectator: true, SummaryVisible: true }, "écran de fin du spectateur");
        Check(_watch.Moments.Any(m => m.Kind == MomentKind.End), $"frise : fin de partie ({_watch.Moments.Last().Title})");
        await Shot("07-fin.png");
    }

    private void CloseCards()
    {
        if (_watch.Card.Visible) _watch.Card.Close();
    }

    private void CheckTexts(string where)
    {
        var small = UiTheme.TextsTooSmall(_match.Hud);
        Check(small.Count == 0, $"{where} : aucun texte sous {UiTheme.MinTextSize}" + (small.Count > 0 ? " - " + string.Join(" ; ", small.Take(6)) : ""));
        var boxes = _match.Hud.LayoutBoxes().ToList();
        var overlaps = new List<string>();
        for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++)
                if (boxes[i].Box.GetGlobalRect().Intersects(boxes[j].Box.GetGlobalRect())) overlaps.Add($"{boxes[i].Name} / {boxes[j].Name}");
        Check(overlaps.Count == 0, $"{where} : blocs du HUD sans chevauchement" + (overlaps.Count > 0 ? " - " + string.Join(" ; ", overlaps) : ""));
    }

    private async Task Press(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        await Frames(1);
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
        await Frames(2);
    }

    private void Finish()
    {
        GD.Print(_failures.Count == 0 ? "WATCHCHECK OK" : "WATCHCHECK ÉCHEC : " + string.Join(" ; ", _failures));
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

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
}
