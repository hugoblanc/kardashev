using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Game;
using Kardashev.Client.Ui;
using Kardashev.Net.Diagnostics;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Transport;

namespace Kardashev.Client.Network;

/// <summary>
/// The network side of a match on screen: says who the game waits for, lets the host decide about a player who
/// dropped (wait, AI, quit), reconnects a guest to its host, stops and writes both state dumps after a desync,
/// and saves the match automatically.
/// </summary>
public sealed partial class NetMatchController : Node
{
    /// <summary>A player gone this long lets the host choose: before, the match just waits for the reconnection.</summary>
    public const double DecisionSeconds = 45;
    private const double AutosaveSeconds = 30;
    private const double RetrySeconds = 2;

    private readonly MatchScene _match;
    private readonly LockstepSession _session;
    private readonly NetLaunch _launch;
    private int _lastTick = -1;
    private double _stalled;
    // The first save comes one second in: a guest that crashes early must hold this match's seat token, not an old one.
    private double _sinceSave = AutosaveSeconds - 1;
    private bool _finished;
    private string? _desyncDir;
    private string? _desyncWriteError;
    private readonly HashSet<int> _dumpsWritten = new();
    private readonly Dictionary<int, double> _extraWait = new();

    // Guest reconnection.
    private double _lostFor;
    private double _retryIn;
    private int _attempts;
    private Task<ITransport>? _connecting;
    private ClientLobby? _rejoin;
    private ITransport? _rejoinTransport;
    private string? _lastError;
    private string? _refusal;

    public NetMatchController(MatchScene match, LockstepSession session, NetLaunch launch)
    {
        _match = match;
        _session = session;
        _launch = launch;
        Name = "Net";
        Overlay = new NetOverlay { Name = "NetOverlay" };
    }

    /// <summary>Guest: the host took us back; Main swaps this match for the rebuilt one.</summary>
    public event Action<LobbyResult>? Rejoined;
    /// <summary>The player chose to leave the match from a network dialog.</summary>
    public event Action? QuitRequested;

    public NetOverlay Overlay { get; }
    public LockstepSession Session => _session;
    public NetLaunch Launch => _launch;
    /// <summary>Folder where the state dumps of a desync were written, once there was one.</summary>
    public string? DesyncFolder => _desyncDir;
    public string AutosavePath => _launch.IsHost ? NetSaves.HostPath : NetSaves.GuestPath;
    /// <summary>Test hook: the guest cuts its connection like a wifi drop would, then reconnects by itself.</summary>
    public void SimulateDrop() => _launch.Lobby.Transport.Dispose();

    public override void _Process(double delta)
    {
        var sim = _match.Sim;
        // Paused after a desync, nothing polls the session for the driver: keep receiving the other side's dump.
        if (_match.Driver.Paused) _session.Poll();
        if (sim.Tick != _lastTick) { _lastTick = sim.Tick; _stalled = 0; } else _stalled += delta;

        if (sim.IsOver) { Finish(); return; }
        if (_session.Desync != null) { OnDesync(); return; }
        if (!_launch.IsHost && _session.HostLost) { Reconnect(delta); return; }
        if (_launch.IsHost && _session.AbsentSeats.Count > 0) { OnAbsent(); }
        else Overlay.HideDialog();
        Overlay.ShowBanner(ServerLost() ?? (_stalled > 1.0 && _session.IsWaiting ? WaitingText() : null));
        Autosave(delta);
    }

    public override void _Ready() => _session.SeatRejoined += OnSeatRejoined;

    private void OnSeatRejoined(int seat)
    {
        _extraWait.Remove(seat);
        Overlay.HideDialog();
        _match.Hud.ShowMessage($"{Capitalize(_launch.NameOf(seat))} est revenu dans la partie");
    }

    private void DropRejoin()
    {
        _rejoin = null;
        _rejoinTransport?.Dispose();
        _rejoinTransport = null;
    }

    public override void _ExitTree()
    {
        // A host leaving on purpose tells its guests, so they do not try to reconnect to nobody.
        if (_launch.IsHost && !_match.Sim.IsOver)
            _session.Leave("L'hôte a quitté la partie. Elle est sauvegardée : il pourra la reprendre depuis le menu Multijoueur.");
        else if (!_launch.IsHost && !_session.HostLost)
            _session.Leave("Le joueur a quitté la partie.");
        _session.SeatRejoined -= OnSeatRejoined;
        _launch.Lobby.Transport.Dispose();
        DropRejoin();
        _connecting?.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Dispose(); }, TaskScheduler.Default);
    }

    /// <summary>Host of an online game: its own link to the server is down (the transport reopens it by itself).</summary>
    private string? ServerLost() =>
        _launch.Lobby.Transport is RelayHostTransport { Online: false } relay
            ? "Connexion au serveur en ligne perdue, reconnexion…" + (relay.LastError is { } e ? $" ({e})" : "")
            : null;

    private string WaitingText()
    {
        var names = _session.WaitingForSeats.Select(_launch.NameOf).ToList();
        return names.Count == 0 ? "Synchronisation…" : $"En attente de {string.Join(", ", names)}…";
    }

    // Host: a player dropped ------------------------------------------------------------------

    private void OnAbsent()
    {
        var (seat, ms) = _session.AbsentSeats.First();
        double seconds = ms / 1000.0;
        string name = _launch.NameOf(seat);
        double decideAt = DecisionSeconds + _extraWait.GetValueOrDefault(seat);
        if (seconds < decideAt)
        {
            Overlay.ShowDialog($"{Capitalize(name)} s'est déconnecté",
                $"La partie est en pause et attend son retour : il lui suffit de relancer le jeu et de choisir « Revenir dans la partie ».\n" +
                $"Encore {Math.Ceiling(decideAt - seconds):0} s avant de pouvoir continuer sans lui.",
                ("Quitter (partie sauvegardée)", Quit));
            return;
        }
        Overlay.ShowDialog($"{Capitalize(name)} ne revient pas",
            $"Déconnecté depuis {seconds:0} s. Vous pouvez attendre encore, confier ses troupes à l'IA (il pourra reprendre sa place s'il revient), " +
            "ou quitter : la partie est sauvegardée et pourra être reprise depuis le menu Multijoueur.",
            ("Quitter (partie sauvegardée)", Quit),
            // Read at the click, not when the dialog was built: the buttons outlive many frames.
            ("Attendre encore", () => _extraWait[seat] = _session.AbsentSeats.GetValueOrDefault(seat) / 1000.0),
            ("Continuer contre l'IA", () => ReplaceWithAi(seat)));
    }

    private void ReplaceWithAi(int seat)
    {
        if (!_session.AbsentSeats.ContainsKey(seat)) return;
        var bots = _session.Match.PlayersOf(seat).Select(p => BotFactory.CreateBot(BotLevel.Normal, p, BotProfile.Balanced, _match.Sim.Setup.Seed)).ToList();
        _session.ReplaceWithBots(seat, bots);
        Overlay.HideDialog();
        _match.Hud.ShowMessage($"L'IA joue pour {_launch.NameOf(seat)} : s'il revient, il reprend sa place");
    }

    // Guest: the host is lost ------------------------------------------------------------------

    private void Reconnect(double delta)
    {
        _lostFor += delta;
        if (!_session.CanRejoin || _refusal != null)
        {
            Overlay.ShowDialog("Partie interrompue", _refusal ?? _session.DisconnectReason ?? "L'hôte a fermé la connexion.", ("Retour au menu", Quit));
            return;
        }
        PumpRejoin(delta);
        if (_refusal != null) return;
        Overlay.ShowBanner(null);
        Overlay.ShowDialog("Connexion à l'hôte perdue",
            $"Reconnexion à {_launch.Route?.Describe()} en cours (tentative {Math.Max(1, _attempts)}, {_lostFor:0} s).\n" +
            "Vérifiez le wifi des deux machines. La partie reprendra là où elle s'est arrêtée." +
            (_lastError != null ? $"\nDernière erreur : {_lastError}" : ""),
            ("Retour au menu", Quit));
    }

    private void PumpRejoin(double delta)
    {
        if (_rejoin != null)
        {
            _rejoin.Poll();
            switch (_rejoin.State)
            {
                case ClientLobbyState.Started:
                    var result = _rejoin.Result!;
                    _rejoin = null;
                    _rejoinTransport = null; // Now the new match's transport.
                    Rejoined?.Invoke(result);
                    return;
                case ClientLobbyState.Rejected:
                    // The host is there but will not take us back (seat freed, other version): retrying cannot help.
                    _refusal = _rejoin.RejectReason ?? "L'hôte a refusé la reconnexion.";
                    DropRejoin();
                    return;
                case ClientLobbyState.Lost:
                    _lastError = "connexion refermée par l'hôte";
                    DropRejoin();
                    _retryIn = RetrySeconds;
                    return;
            }
            return;
        }
        if (_connecting != null)
        {
            if (!_connecting.IsCompleted) return;
            if (_connecting.IsCompletedSuccessfully)
            {
                _rejoinTransport = _connecting.Result;
                _rejoin = ClientLobby.Rejoin(_rejoinTransport, _match.Sim.Content, _session.LocalSeat, _session.TokenOf(_session.LocalSeat) ?? 0);
            }
            else
            {
                _lastError = _connecting.Exception?.InnerException?.Message ?? "hôte injoignable";
                _retryIn = RetrySeconds;
            }
            _connecting = null;
            return;
        }
        _retryIn -= delta;
        if (_retryIn > 0) return;
        _attempts++;
        _connecting = _launch.Route!.ConnectAsync(_match.Sim.Content, TimeSpan.FromSeconds(3));
    }

    // Desync --------------------------------------------------------------------------------------

    private void OnDesync()
    {
        if (_desyncWriteError == null)
        {
            try { WriteDesync(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _desyncWriteError = e.Message;
                GD.PushError($"diagnostic de désynchronisation impossible à écrire : {e.Message}");
            }
        }
        _match.Driver.Paused = true;
        Overlay.ShowBanner(null);
        Overlay.ShowDialog("Désynchronisation",
            $"Les deux machines ne voient plus la même partie (tick {_session.Desync!.Tick}, version {Kardashev.Net.SimBuild.Current}) : elle est arrêtée pour ne pas continuer faussée.\n" +
            (_desyncWriteError != null ? $"Le diagnostic n'a pas pu être écrit : {_desyncWriteError}"
             : $"Diagnostic écrit dans {_desyncDir}" + (_dumpsWritten.Count > 0 ? " (état des deux machines et différences)." : " (état de cette machine ; celui de l'autre arrive).")),
            ("Retour au menu", Quit));
    }

    private void WriteDesync()
    {
        var report = _session.Desync!;
        if (_desyncDir == null)
        {
            _desyncDir = ProjectSettings.GlobalizePath($"user://reseau/desync-{DateTime.Now:yyyyMMdd-HHmmss}-siege{_session.LocalSeat}");
            Directory.CreateDirectory(_desyncDir);
            File.WriteAllText(Path.Combine(_desyncDir, "rapport.txt"),
                $"{report}\nversion {Kardashev.Net.SimBuild.Current}, protocole {Kardashev.Net.Protocol.MessageCodec.ProtocolVersion}, {OS.GetName()} {Engine.GetArchitectureName()}\n");
            string local = _session.DumpAt(report.Tick) ?? StateDump.Write(_match.Sim);
            File.WriteAllText(Path.Combine(_desyncDir, $"etat-siege{_session.LocalSeat}-tick{report.Tick}.txt"), local);
            GD.PrintErr($"{report} : diagnostic dans {_desyncDir}");
        }
        foreach (var (seat, (tick, text)) in _session.RemoteDumps)
        {
            if (!_dumpsWritten.Add(seat)) continue;
            File.WriteAllText(Path.Combine(_desyncDir, $"etat-siege{seat}-tick{tick}.txt"), text);
            string local = _session.DumpAt(tick) ?? "";
            File.WriteAllText(Path.Combine(_desyncDir, $"diff-siege{_session.LocalSeat}-siege{seat}.txt"), string.Join("\n", StateDump.Diff(local, text, 60)));
        }
    }

    // Saves -------------------------------------------------------------------------------------

    private void Autosave(double delta)
    {
        _sinceSave += delta;
        if (_sinceSave < AutosaveSeconds || _session.IsWaiting && _stalled > 1) return;
        _sinceSave = 0;
        SaveNow();
    }

    /// <summary>Writes the automatic save now. False (and logged) when the disk refuses.</summary>
    public bool SaveNow()
    {
        if (_match.Sim.IsOver) return false;
        try
        {
            _match.CreateSave().Save(AutosavePath);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"sauvegarde automatique impossible : {e.Message}");
            return false;
        }
    }

    private void Finish()
    {
        Overlay.ShowBanner(null);
        Overlay.HideDialog();
        if (_finished) return;
        _finished = true;
        // A finished match has nothing to resume.
        DeleteSave();
    }

    private void DeleteSave()
    {
        try { File.Delete(AutosavePath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void Quit()
    {
        // A guest the host will not take back has nothing to come back to.
        if (!_launch.IsHost && _refusal != null) DeleteSave();
        else if (!_match.Sim.IsOver && _session.Desync == null) SaveNow();
        QuitRequested?.Invoke();
    }

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
