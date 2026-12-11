using System.IO;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>
/// --nettest: one side of an automatic network match between game processes (a host and up to three guests). AIs play
/// every player; at the agreed tick limit every machine compares its final state hash. Writes its verdict and a capture,
/// then quits with 0 when the states agree; the host then saves the match, for a run that resumes it (--net-resume).
/// With a drop time, the guest cuts its connection and must reconnect by itself. With a quit time, the guest saves and
/// closes its game, to be started again from its save (--join FILE) as a player would after a crash.
/// Follows the match on screen, which is replaced when the guest reconnects.
/// </summary>
public sealed partial class NetTestCheck(Main main, string dir, double dropAtSeconds, double quitAtSeconds = -1) : Node
{
    private const double ConfirmTimeout = 60;
    private const double StallTimeout = 120;
    private bool _dropped;
    private int _rejoins;
    private int _startedAt = -1;
    private MatchScene? _seen;
    private double _waiting;
    private double _stalled;
    private int _lastTick = -1;
    private bool _done;

    public override void _Process(double delta)
    {
        if (_done || main.CurrentMatch is not { Net: { } net } match) return;
        if (match != _seen)
        {
            if (_seen != null) { _rejoins++; Log($"reconnecté : partie reprise au tick {match.Sim.Tick}"); }
            // This process joined a match already under way: a saved one, or its own seat taken back from its save.
            else if (net.Launch.Lobby.Resume is { } resume) _startedAt = resume.Tick;
            _seen = match;
        }
        var session = net.Session;
        var sim = match.Sim;
        if (sim.Tick != _lastTick) { _lastTick = sim.Tick; _stalled = 0; }
        else if ((_stalled += delta) > StallTimeout) { Finish(match, false, $"bloqué au tick {sim.Tick} depuis {StallTimeout} s"); return; }

        if (dropAtSeconds >= 0 && !_dropped && !session.IsHost && sim.Tick >= dropAtSeconds * Kardashev.Sim.Simulation.TicksPerSecond)
        {
            _dropped = true;
            Log($"coupure simulée au tick {sim.Tick}");
            net.SimulateDrop();
        }
        if (quitAtSeconds >= 0 && !session.IsHost && sim.Tick >= quitAtSeconds * Kardashev.Sim.Simulation.TicksPerSecond)
        {
            Quit(net);
            return;
        }
        if (session.Desync is { } desync)
        {
            // Give the other side's dump a few seconds to arrive, so that the folder holds both.
            if ((_waiting += delta) > 10 || session.RemoteDumps.Count > 0)
                Finish(match, false, $"{desync} ; diagnostic dans {net.DesyncFolder}");
            return;
        }
        if (!session.ReachedTickLimit) return;
        session.ShareHash(sim);
        if (session.IsHashConfirmed(sim.Tick))
            Finish(match, true, $"tick {sim.Tick}, {sim.Players.Count} joueurs sur {sim.Theatres.Count} cartes, empreinte {sim.ComputeHash():x16} identique chez tous les joueurs");
        else if ((_waiting += delta) > ConfirmTimeout)
            Finish(match, false, $"empreinte finale non confirmée après {ConfirmTimeout} s (tick {sim.Tick})");
    }

    /// <summary>The guest closes its game mid-match, its save written first, like a player who quits and comes back.</summary>
    private void Quit(Network.NetMatchController net)
    {
        _done = true;
        bool saved = net.SaveNow();
        Log($"jeu fermé au tick {_lastTick}, {(saved ? $"sauvegarde {net.AutosavePath}" : "SAUVEGARDE IMPOSSIBLE")}");
        GetTree().Quit(saved ? 0 : 1);
    }

    private void Finish(MatchScene match, bool ok, string detail)
    {
        _done = true;
        var net = match.Net!;
        var session = net.Session;
        string me = session.IsHost ? "hote" : $"invite{session.LocalSeat}";
        // The host keeps the match at its last tick, for a run that resumes it (game/tools/nettest.sh, second step, which
        // checks the file is there). The verdict is about the hashes: a save that could not be written is only said.
        if (ok && session.IsHost) detail += net.SaveNow() ? $" ; partie sauvegardée dans {net.AutosavePath}" : " ; sauvegarde non écrite";
        string verdict = $"NETTEST {(ok ? "OK" : "ÉCHEC")} siège {session.LocalSeat} : {detail} ; reconnexions {_rejoins}, délai {session.InputDelay} ticks" +
                         (_startedAt >= 0 ? $" ; parti du tick {_startedAt} d'une partie en cours" : "");
        Log(verdict);
        string folder = System.IO.Path.GetFullPath(dir);
        Directory.CreateDirectory(folder);
        File.WriteAllText(System.IO.Path.Combine(folder, $"nettest-{me}.txt"), verdict + "\n");
        string shot = System.IO.Path.Combine(folder, $"nettest-{me}.png");
        NoWindow.Capture(GetViewport(), shot)?.SavePng(shot);
        GetTree().Quit(ok ? 0 : 1);
    }

    private static void Log(string text) => GD.Print($"[nettest] {text}");
}
