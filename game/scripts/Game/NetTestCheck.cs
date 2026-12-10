using System.IO;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>
/// --nettest: one side of an automatic network match between two game processes. AIs play every player; at the
/// agreed tick limit both machines compare their final state hash. Writes its verdict and a capture, then quits
/// with 0 when the states agree. With a drop time, the guest cuts its connection and must reconnect by itself.
/// Follows the match on screen, which is replaced when the guest reconnects.
/// </summary>
public sealed partial class NetTestCheck(Main main, string dir, double dropAtSeconds) : Node
{
    private const double ConfirmTimeout = 60;
    private const double StallTimeout = 120;
    private bool _dropped;
    private int _rejoins;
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
            Finish(match, true, $"tick {sim.Tick}, empreinte {sim.ComputeHash():x16} identique chez tous les joueurs");
        else if ((_waiting += delta) > ConfirmTimeout)
            Finish(match, false, $"empreinte finale non confirmée après {ConfirmTimeout} s (tick {sim.Tick})");
    }

    private void Finish(MatchScene match, bool ok, string detail)
    {
        _done = true;
        var session = match.Net!.Session;
        string me = session.IsHost ? "hote" : $"invite{session.LocalSeat}";
        string verdict = $"NETTEST {(ok ? "OK" : "ÉCHEC")} siège {session.LocalSeat} : {detail} ; reconnexions {_rejoins}, délai {session.InputDelay} ticks";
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
