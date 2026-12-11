using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Bots.Skirmish;
using Kardashev.Client.Game;
using Kardashev.Client.Ui;
using Kardashev.Sim;

namespace Kardashev.Client.Watch;

/// <summary>
/// Runs a watched match (<see cref="WatchSettings"/>): turns the simulation's events into key moments (banner, timeline,
/// explanation card), sets the speed (<see cref="WatchPace"/>), drives the camera (<see cref="WatchDirector"/>), shows what
/// each AI is doing and writes the QA notes. Reads the match only: what it changes is the speed, the pause and the camera.
/// Keys: R camera, L dead times, E explanations, N next moment, I AI panel, B or F8 note, + and - reading speed. None of them
/// is a camera key on QWERTY or AZERTY (W A S D, Z Q S D).
/// </summary>
public sealed partial class WatchController : Node
{
    public const double IntentsEvery = 0.5, RecentMoment = 5;
    /// <summary>A countdown this close to its end is worth the reading speed.</summary>
    public const int EndingSeconds = 40;
    /// <summary>Game seconds of an attack's march watched at the reading speed; past that, only its fights are.</summary>
    public const int MarchSeconds = 45;
    private readonly Dictionary<int, int> _attackSince = new();

    private readonly MatchScene _match;
    private readonly WatchSettings _settings;
    private MomentFeed _feed = null!;
    private WatchDirector _director = null!;
    private WatchConsole _console = null!;
    private MomentBanner _banner = null!;
    private MomentCard _card = null!;
    private readonly Queue<KeyMoment> _cards = new();
    private bool _cardPaused;
    private double _sinceMoment = 100, _intentsLeft, _rateClock;
    private int _rateTick;
    private double _measured = 1;
    private string _reason = "", _flash = "";
    private double _flashLeft;

    public WatchController(MatchScene match, WatchSettings settings)
    {
        _match = match;
        _settings = settings;
        Pace = new WatchPace(settings);
        Explain = settings.Explain;
    }

    public WatchPace Pace { get; }
    public bool Explain { get; set; }
    public WatchDirector Director => _director;
    public WatchConsole Console => _console;
    public MomentBanner Banner => _banner;
    public MomentCard Card => _card;
    public IReadOnlyList<KeyMoment> Moments => _feed.All;
    /// <summary>The game speed really achieved over the last second (ticks run), against the speed asked.</summary>
    public double MeasuredSpeed => _measured;
    public string LastNote { get; private set; } = "";

    public override void _Ready()
    {
        Name = "Watch";
        _feed = new MomentFeed(_match.Sim);
        _director = new WatchDirector(_match);
        _director.TakenOver += () => Flash("Caméra libre : R pour rendre la main au réalisateur");
        _console = new WatchConsole { Name = "WatchConsole" };
        _banner = new MomentBanner { Name = "MomentBanner" };
        _card = new MomentCard { Name = "MomentCard" };
        _match.Hud.EnterWatchMode(_console, _banner, _card);
        _console.Timeline.Init(() => _match.Sim.Tick);
        _console.Timeline.Picked += m => Read(m, true);
        _console.ToggleCamera = () => _director.Enabled = !_director.Enabled;
        _console.ToggleDeadTime = () => Pace.SkipDeadTime = !Pace.SkipDeadTime;
        _console.ToggleExplain = ToggleExplain;
        _console.Next = SkipToNext;
        _console.Note = () => Note();
        _console.Quit = _match.LeaveMatch;
        _card.Closed += NextCard;
        _match.PlayerInput.SpeedOverride = d => { Pace.Step(d); return true; };
        _rateTick = _match.Sim.Tick;
        Handle(_feed.Chapter());
    }

    /// <summary>The events of the ticks just run, before the match clears them.</summary>
    public void HandleEvents(IReadOnlyList<SimEvent> events)
    {
        foreach (var m in _feed.Observe(events)) Handle(m);
    }

    private void Handle(KeyMoment m)
    {
        _console.Timeline.Add(m);
        _console.AddToJournal(m);
        bool card = Explain && m.Stop && m.Kind != MomentKind.End;
        // The card says it already: the banner would repeat it just above.
        if (!card) _banner.Show(m, MapName(m.Theatre));
        _sinceMoment = 0;
        Pace.MomentArrived();
        if (m.Stop || _director.ShootersAnywhere == 0) _director.Show(m);
        if (card) Read(m, false);
    }

    /// <summary>Shows a moment's card and pauses; while one is up, the next ones wait their turn.</summary>
    private void Read(KeyMoment m, bool rereading)
    {
        if (_match.Sim.IsOver && !rereading) return;
        if (_card.Visible) { if (!rereading) _cards.Enqueue(m); return; }
        _card.Show(m, MapName(m.Theatre), rereading);
        if (rereading) _director.Show(m);
        _banner.Visible = false;
        // The clock corner shows the speed the match will resume at, not the x32 of the skip that just ended.
        _match.Driver.Speed = Pace.Reading;
        if (!_match.Driver.Paused && !_match.Sim.IsOver) { _match.Driver.Paused = true; _cardPaused = true; }
    }

    private void NextCard()
    {
        if (_cards.Count > 0 && Explain) { var m = _cards.Dequeue(); _director.Show(m); _card.Show(m, MapName(m.Theatre), false); return; }
        _cards.Clear();
        if (_cardPaused) _match.Driver.Paused = false;
        _cardPaused = false;
        // What follows the moment plays at the reading speed, however long the card was read.
        _sinceMoment = 0;
    }

    private void ToggleExplain()
    {
        Explain = !Explain;
        if (!Explain && _card.Visible) { _cards.Clear(); _card.Close(); }
    }

    public void SkipToNext()
    {
        if (_match.Sim.IsOver) return;
        // The cards waiting their turn are skipped too: N goes to the next moment, not to the next card.
        _cards.Clear();
        _card.Close();
        Pace.StartSkip();
    }

    public override void _Process(double delta)
    {
        var sim = _match.Sim;
        if (sim.IsOver)
        {
            if (_card.Visible && _cardPaused) _card.Close();
            _match.Driver.Speed = 1;
        }
        _director.Update(delta);
        _sinceMoment += delta;
        // Under a card the clock shows the speed the match resumes at, which + and - may change while it is read.
        if (!sim.IsOver) _match.Driver.Speed = _card.Visible ? Pace.Reading : Pace.Update(Interesting(), delta);
        Measure(delta);
        _flashLeft -= delta;
        _intentsLeft -= delta;
        if (_intentsLeft <= 0 && _console.IntentsVisible)
        {
            _intentsLeft = IntentsEvery;
            _console.ShowIntents(WatchIntents.Read(sim, _match.Driver.Bots), p => Texts.PlayerName(sim, p, -1));
        }
        _console.ShowState(Phase(), SpeedText(), _flashLeft > 0 ? _flash : _reason, _director.Enabled, Pace.SkipDeadTime, Explain, Pace.Skipping);
    }

    /// <summary>A fight, an army on the march, a countdown near its end or a moment just told: the reading speed.</summary>
    private bool Interesting()
    {
        var sim = _match.Sim;
        int shooters = _director.ShootersAnywhere;
        if (shooters >= 3) { _reason = $"combat ({shooters} unités engagées)"; return true; }
        if (_sinceMoment < RecentMoment) { _reason = "moment clé"; return true; }
        int ending = EndingSeconds * Simulation.TicksPerSecond;
        foreach (var p in sim.Players)
        {
            if (p.Defeated) continue;
            if (p.PlanetaryActive && sim.PlanetaryTicksRemaining(p.Index) < ending
                || p.PetalActive && sim.PetalTicksRemaining(p.Index) < ending
                || p.GreatBeamActive && sim.GreatBeamTicksRemaining(p.Index) < ending) { _reason = "fin de décompte proche"; return true; }
        }
        foreach (var bot in _match.Driver.Bots.OfType<SkirmishBot>())
        {
            bool attacking = bot.Phase == "Attack" && !sim.Players[bot.Player].Defeated;
            if (!attacking) { _attackSince.Remove(bot.Player); continue; }
            if (!_attackSince.TryGetValue(bot.Player, out int since)) _attackSince[bot.Player] = since = sim.Tick;
            if (sim.Tick - since < MarchSeconds * Simulation.TicksPerSecond)
            {
                _reason = $"armée en marche : {Texts.PlayerName(sim, bot.Player, -1)}";
                return true;
            }
        }
        _reason = Pace.Calm < 1 ? "" : $"rien ne se passe depuis {(int)Pace.Calm} s";
        return false;
    }

    /// <summary>A dead time at x32 below this many frames per second is a stutter: dead times stop at x16.</summary>
    public const int SmoothFps = 30;

    private void Measure(double delta)
    {
        _rateClock += delta;
        _rateFrames++;
        if (_rateClock < 1) return;
        _measured = (_match.Sim.Tick - _rateTick) / (double)Simulation.TicksPerSecond / _rateClock;
        bool deadAtTop = !Pace.Skipping && Pace.Speed >= WatchPace.DeepDeadSpeed && Pace.Reading < WatchPace.DeepDeadSpeed && !_match.Driver.Paused;
        if (deadAtTop && _rateFrames / _rateClock < SmoothFps && Pace.DeepLimit > WatchPace.DeadSpeed)
        {
            Pace.DeepLimit = WatchPace.DeadSpeed;
            Flash($"Temps morts plafonnés à x16 : à x32 l'image tombait à {_rateFrames / _rateClock:0} images par seconde");
            GD.Print($"spectateur : temps morts plafonnés à x16 ({_rateFrames / _rateClock:0} images/s à x32, vitesse atteinte x{_measured:0.0})");
        }
        _rateTick = _match.Sim.Tick;
        _rateClock = 0;
        _rateFrames = 0;
    }

    private int _rateFrames;

    /// <summary>Why the match runs at the reading speed, or how long nothing has happened.</summary>
    public string Reason => _reason;

    private string Phase()
    {
        var sim = _match.Sim;
        int age = sim.Players.Where(p => !p.Defeated).Select(p => p.Age).DefaultIfEmpty(1).Max();
        return $"Âge {MatchSetupPanel.Ages[System.Math.Clamp(age - 1, 0, MatchSetupPanel.Ages.Length - 1)][4..].ToLowerInvariant()} ({age})";
    }

    private string SpeedText()
    {
        if (_match.Sim.IsOver) return "partie terminée";
        if (_match.Driver.Paused) return _card.Visible ? "pause : moment clé" : "pause (F3)";
        double s = _match.Driver.Speed;
        string mode = Pace.Skipping ? "vers le moment suivant" : s > Pace.Reading ? $"temps mort, lecture {WatchPace.Label(Pace.Reading)}" : "lecture";
        // Below what was asked: the machine does not keep up, say it.
        string real = _measured < s * 0.85 && _sinceMoment > 1.5 ? $" (réel {WatchPace.Label(System.Math.Round(_measured))})" : "";
        return $"{WatchPace.Label(s)}{real} · {mode}";
    }

    private void Flash(string text)
    {
        _flash = text;
        _flashLeft = 5;
    }

    /// <summary>B or F8: writes the QA note of this moment, its capture and a copy of the replay so far.</summary>
    public string Note()
    {
        var sim = _match.Sim;
        var cam = _match.Camera;
        _match.ArchiveReplay();
        var facts = new List<string>
        {
            $"partie {SystemsInfo.Clock(sim.Tick)} (tick {sim.Tick})",
            $"graine {sim.Setup.Seed}",
            $"départ {sim.Setup.Scenario}, âge max {sim.Setup.MaxAge}, {sim.Players.Count} joueurs",
            $"carte {MapName(_match.Views.Current)}",
            $"caméra x {cam.Focus.X:0.0} z {cam.Focus.Z:0.0} zoom {cam.Distance:0}",
            $"vitesse {WatchPace.Label(_match.Driver.Speed)} (lecture {WatchPace.Label(Pace.Reading)})",
            "IA : " + string.Join(" ; ", WatchIntents.Read(sim, _match.Driver.Bots).Select(i =>
                $"{Texts.PlayerName(sim, i.Player, -1)} âge {i.Age}, armée {i.Army} {i.Stance}, {i.Goal}")),
        };
        LastNote = QaNotes.Write(facts, NoWindow.Active ? null : GetViewport().GetTexture().GetImage(), _match.ArchivedReplay);
        GD.Print($"note QA : {QaNotes.NotesFile}");
        Flash($"Note QA enregistrée à {SystemsInfo.Clock(sim.Tick)} : {QaNotes.NotesFile}");
        return LastNote;
    }

    /// <summary>Before the player's input (which would take Space to centre on a selection): the spectator's keys come first.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || key.CtrlPressed || key.MetaPressed) return;
        bool handled = true;
        switch (key.Keycode)
        {
            case Key.Space or Key.Enter or Key.KpEnter or Key.Escape or Key.F3 when _card.Visible: _card.Close(); break;
            case Key.R: _director.Enabled = !_director.Enabled; break;
            case Key.L: Pace.SkipDeadTime = !Pace.SkipDeadTime; break;
            case Key.E: ToggleExplain(); break;
            case Key.N: SkipToNext(); break;
            case Key.I: _console.IntentsVisible = !_console.IntentsVisible; break;
            case Key.B or Key.F8: Note(); break;
            default: handled = false; break;
        }
        if (handled) GetViewport().SetInputAsHandled();
    }

    private string MapName(int theatre) => _match.Sim.Theatres[theatre].Def.Name;
}
