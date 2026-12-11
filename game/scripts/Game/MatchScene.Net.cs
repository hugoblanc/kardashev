using System;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Client.Match;
using Kardashev.Client.Network;
using Kardashev.Client.Render;
using Kardashev.Net;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Game;

/// <summary>
/// A network match: the lockstep session drives the ticks through <see cref="NetCommandChannel"/>, bots of this
/// machine's seat think here, and a match joined late (reconnection, resumed save) is rebuilt from its history.
/// </summary>
public sealed partial class MatchScene
{
    private NetMatchController? _net;

    /// <summary>The network side of the match; null in solo.</summary>
    public NetMatchController? Net => _net;

    private void SetupNet(MatchOptions options, NetLaunch launch, GameContent content)
    {
        var lobby = launch.Lobby;
        var match = lobby.Match;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? refused = null;
        _sim = lobby.Resume?.Begin(match.Setup, content, out refused) ?? Simulation.Create(match.Setup, content);
        var session = LockstepSession.FromLobby(lobby, bots: null, new LockstepConfig { HoldAbsentSeats = launch.IsHost, KeepDumps = true });
        Driver = new MatchDriver(_sim, new NetCommandChannel(session, _sim)) { Speed = options.Speed };
        foreach (int p in match.PlayersOf(lobby.LocalSeat))
            if (match.Slots[p].IsBot) Driver.AddBot(BotFactory.CreateBot(options.Seats[p].Bot ?? BotLevel.Easy, p, options.FoeProfile, options.Seed));
        if (options.Autoplay) Driver.AddBot(BotFactory.CreateBot(BotLevel.Normal, LocalPlayer, options.HumanBotProfile, options.Seed));
        _stats = new MatchStats(_sim, Driver);
        Palette.AssignSeatColors(_sim.Players.Select(p => p.Team).ToList(), LocalPlayer);

        if (lobby.Resume is { } history)
        {
            int from = _sim.Tick;
            NoteResignsBefore(history.Frames, from);
            // The host resuming its own save keeps the end screen's history; a guest's starts at its return.
            if (launch.Save is { } own && from == history.Tick && from == own.Replay.FinalTick && own.ClientState is { } past) _stats.Load(past);
            history.Rebuild(_sim, Driver.Bots, (sim, commands) =>
            {
                Driver.NoteResigns(commands);
                _stats.Observe(sim.Events);
            });
            RestoreTime = clock.Elapsed;
            Godot.GD.Print($"partie réseau reprise en {RestoreTime.TotalMilliseconds:0} ms : " + (from > 0
                ? $"instantané du tick {from}, {history.Tick - from} ticks rejoués"
                : $"{history.Tick} ticks rejoués depuis le début") + (refused is { } why ? $" ({why})" : ""));
            _recorder = new ReplayRecorder(new Replay
            {
                ContentFingerprint = ContentFingerprint.Compute(content), Setup = match.Setup,
                Frames = history.Frames.ToList(), FinalTick = history.Tick,
            });
        }
        else _recorder = new ReplayRecorder(match.Setup, content);
        Driver.TickExecuted += _recorder.Record;
        _net = new NetMatchController(this, session, launch);
        _net.QuitRequested += () => Exit?.Invoke();
    }

    private void ReadyNet()
    {
        if (_net == null) return;
        AddChild(_net);
        // Above the HUD and the end screen's layer: a network dialog must stay on top.
        var layer = new Godot.CanvasLayer { Name = "NetLayer", Layer = 5 };
        AddChild(layer);
        layer.AddChild(_net.Overlay);
    }
}
