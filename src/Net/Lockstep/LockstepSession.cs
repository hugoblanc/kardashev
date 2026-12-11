using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Net.Diagnostics;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

/// <summary>
/// Deterministic lockstep for one machine. Orders issued while the simulation is at tick T run at
/// T + <see cref="InputDelay"/> on every machine; a tick runs only once every seat has sent its
/// commands for it (possibly none). Pull API for a fixed-step game loop: call <see cref="Update"/>
/// each frame, or <see cref="TryAdvance"/> to run at most one tick. A driver that steps the simulation
/// itself uses <see cref="TryTakeNext"/> then <see cref="CompleteTick"/>.
/// </summary>
public sealed partial class LockstepSession
{
    private const int DumpsKept = 8;

    private readonly NetMatch _match;
    private readonly ITransport? _transport;
    private readonly LockstepConfig _config;
    private readonly IReadOnlyList<IBot> _bots;
    private readonly HashSet<int> _localPlayers;
    private readonly List<Command> _pending = new();
    private readonly InputBuffer _inputs;
    private readonly HashChecker _hashes;
    private readonly DelayEstimator _delay;
    private readonly Func<long> _clock;
    private readonly Dictionary<int, string> _dumps = new();
    // Canonical commands of every tick run, from tick 0: what a reconnecting machine replays.
    private readonly List<ReplayFrame> _history = new();
    private int _nextTick;
    private int _nextSendTick;
    private int _thoughtTick = -1;
    private double _accumulator;
    private bool _desyncRaised;
    private bool _awaitingStep;
    /// <summary>The simulation this session steps (the one given to <see cref="TryTakeNext"/>): a reconnecting machine gets a snapshot of it.</summary>
    private Simulation? _sim;

    /// <param name="seatByPeer">Transport peer to seat. Host: every client. Client: {0: 0}.</param>
    /// <param name="bots">Players driven by AI on this machine. Their player must belong to <paramref name="localSeat"/>.</param>
    /// <param name="resume">The match goes on from <see cref="ResumeData.Tick"/>: the simulation must already be there.</param>
    public LockstepSession(NetMatch match, int localSeat, ITransport? transport, IReadOnlyDictionary<int, int>? seatByPeer,
                           IReadOnlyList<IBot>? bots = null, LockstepConfig? config = null, ResumeData? resume = null)
    {
        match.Validate();
        _match = match;
        LocalSeat = localSeat;
        _transport = transport;
        _config = config ?? new LockstepConfig();
        _bots = bots ?? [];
        _localPlayers = match.PlayersOf(localSeat).ToHashSet();
        foreach (var bot in _bots)
            if (!_localPlayers.Contains(bot.Player)) throw new ArgumentException($"Bot player {bot.Player} is not on seat {localSeat}.");
        if (match.SeatCount > 1 && transport == null) throw new ArgumentException("A multi-seat match needs a transport.");
        _inputs = new InputBuffer(match, resume?.Tick ?? 0);
        _hashes = new HashChecker(localSeat);
        _delay = new DelayEstimator(_config);
        var sw = Stopwatch.StartNew();
        _clock = _config.ClockMs ?? (() => sw.ElapsedMilliseconds);
        foreach (var (peer, seat) in seatByPeer ?? new Dictionary<int, int>()) _seatByPeer[peer] = seat;
        // Every machine of a resumed match first replays its history, each at its own pace: no one is silent yet.
        if (resume != null) { Restore(resume); _startGraceMs = _config.ResumeGraceMs; }
    }

    /// <summary>One machine, no network: orders run on the next tick (zero input delay by default).</summary>
    public static LockstepSession Offline(NetMatch match, IReadOnlyList<IBot>? bots = null, LockstepConfig? config = null) =>
        new(match, 0, null, null, bots, config ?? LockstepConfig.Offline);

    public static LockstepSession FromLobby(LobbyResult lobby, IReadOnlyList<IBot>? bots = null, LockstepConfig? config = null)
    {
        var session = new LockstepSession(lobby.Match, lobby.LocalSeat, lobby.Transport, lobby.SeatByPeer, bots, config, lobby.Resume);
        foreach (var (seat, token) in lobby.Tokens) session._tokens[seat] = token;
        session._identity = lobby.Identity;
        return session;
    }

    /// <summary>Raised after every executed tick, for replays and the renderer.</summary>
    public event Action<ExecutedTick>? TickExecuted;
    /// <summary>Raised once, on the first state hash mismatch with another seat.</summary>
    public event Action<DesyncReport>? Desynced;

    public NetMatch Match => _match;
    public int LocalSeat { get; }
    public bool IsHost => LocalSeat == 0;
    public IReadOnlyCollection<int> LocalPlayers => _localPlayers;
    /// <summary>Next tick to execute; always equals the simulation's Tick.</summary>
    public int Tick => _nextTick;
    public int InputDelay => _delay.Current;
    public bool HostLost { get; private set; }
    /// <summary>
    /// Why the last peer was cut for breaking the protocol's bounds, or why the host cut us.
    /// In French, for the player and the logs. Null while nothing happened.
    /// </summary>
    public string? DisconnectReason { get; private set; }
    /// <summary>The match's agreed <see cref="NetMatch.TickLimit"/> is reached: no tick runs anymore.</summary>
    public bool ReachedTickLimit => _match.TickLimit > 0 && _nextTick >= _match.TickLimit;
    public DesyncReport? Desync => _hashes.Desync;
    /// <summary>True when the next tick waits for another machine: show "en attente".</summary>
    public bool IsWaiting => !_inputs.IsReady(_nextTick);
    public IReadOnlyList<int> WaitingForSeats => _inputs.MissingSeats(_nextTick);
    /// <summary>Seats gone for good: their players resigned.</summary>
    public IReadOnlyList<int> LeftSeats => _inputs.LeftSeats().Select(l => l.Seat).ToList();

    /// <summary>
    /// How many ticks ahead every remote seat has already sent. Much larger than the input delay
    /// means this machine lags behind the others and should run extra ticks.
    /// </summary>
    public int RemoteLead
    {
        get
        {
            int lead = int.MaxValue;
            for (int seat = 0; seat < _match.SeatCount; seat++)
                if (seat != LocalSeat && !_inputs.HasLeft(seat)) lead = System.Math.Min(lead, _inputs.NextMissing(seat) - _nextTick);
            return lead == int.MaxValue ? 0 : lead;
        }
    }

    /// <summary>Ticks this machine may run on top of real time to catch up with the others (0 to 4).</summary>
    public int CatchUpTicks => System.Math.Clamp(RemoteLead - InputDelay - 2, 0, 4);

    /// <summary>Queues an order from a local human. It runs at the current tick + <see cref="InputDelay"/>.</summary>
    public void SubmitLocal(Command command)
    {
        if (!_localPlayers.Contains(command.Player))
            throw new ArgumentException($"Player {command.Player} is not controlled by seat {LocalSeat}.");
        _pending.Add(command);
    }

    /// <summary>
    /// Real-time driver for a fixed-step loop: runs the ticks due after <paramref name="deltaSeconds"/>,
    /// plus a few more when lagging behind the other machines. Returns the number of ticks run.
    /// </summary>
    public int Update(Simulation sim, double deltaSeconds, int maxTicks = 8)
    {
        const double tickSeconds = 1.0 / Simulation.TicksPerSecond;
        _accumulator += deltaSeconds;
        int due = (int)(_accumulator / tickSeconds);
        int budget = System.Math.Min(maxTicks, due + CatchUpTicks);
        int ran = 0;
        while (ran < budget && TryAdvance(sim)) ran++;
        _accumulator = System.Math.Max(0, _accumulator - ran * tickSeconds);
        // While waiting, do not bank time: a burst of ticks afterwards would just stall again.
        if (ran < due) _accumulator = System.Math.Min(_accumulator, tickSeconds);
        return ran;
    }

    /// <summary>Runs at most one tick. False when waiting for another machine, the host is gone, the match is over or the tick limit is reached.</summary>
    public bool TryAdvance(Simulation sim)
    {
        if (!TryTakeNext(sim, out var commands)) return false;
        sim.Step(commands);
        CompleteTick(sim, commands);
        return true;
    }

    /// <summary>
    /// The commands of the next tick once every seat sent them; the caller then steps the simulation with them and
    /// calls <see cref="CompleteTick"/>. False when waiting for another machine, the host is gone, the match is over
    /// or the tick limit is reached.
    /// </summary>
    public bool TryTakeNext(Simulation sim, out List<Command> commands)
    {
        commands = [];
        if (_awaitingStep) throw new InvalidOperationException("CompleteTick was not called for the previous tick.");
        if (sim.Tick != _nextTick) throw new InvalidOperationException($"Simulation at tick {sim.Tick}, session at {_nextTick}: only the session may step it.");
        _sim = sim;
        Poll();
        // Stopping at victory keeps every machine on the same final tick, whatever batch of ticks Update was running.
        if (HostLost || _left || ReachedTickLimit || sim.IsOver) return false;
        ThinkBots(sim);
        SendLocalInputs();
        if (!_inputs.IsReady(_nextTick)) return false;

        commands = _inputs.Take(_nextTick);
        if (commands.Count > 0) _history.Add(new ReplayFrame(_nextTick, Command.Serialize(commands)));
        _nextTick++;
        _awaitingStep = true;
        return true;
    }

    /// <summary>After stepping the simulation with what <see cref="TryTakeNext"/> gave: shares the state hash at checkpoints.</summary>
    public void CompleteTick(Simulation sim, IReadOnlyList<Command> commands)
    {
        if (!_awaitingStep || sim.Tick != _nextTick) throw new InvalidOperationException($"Simulation at tick {sim.Tick}, expected {_nextTick} after the step.");
        _awaitingStep = false;
        ulong? hash = _nextTick % _match.HashInterval == 0 ? ShareHash(sim) : null;
        TickExecuted?.Invoke(new ExecutedTick(_nextTick - 1, commands, hash));
    }

    /// <summary>
    /// Sends the current state hash to every seat. Done automatically every HashInterval ticks;
    /// call it at the end of a match to compare final states.
    /// </summary>
    public ulong ShareHash(Simulation sim)
    {
        ulong hash = sim.ComputeHash();
        if (!_hashes.AddLocal(sim.Tick, hash)) return hash;
        if (_config.KeepDumps) KeepDump(sim);
        Broadcast(MessageCodec.Encode(new HashMessage(LocalSeat, sim.Tick, hash)));
        RaiseDesyncIfAny();
        return hash;
    }

    /// <summary>True when every seat that was still playing at this tick reported the same hash as ours.</summary>
    public bool IsHashConfirmed(int tick) =>
        _hashes.IsConfirmed(tick, Enumerable.Range(0, _match.SeatCount).Where(s => _inputs.LeftFrom(s) > tick));

    /// <summary>Text dump of the local state at a recent checkpoint (needs <see cref="LockstepConfig.KeepDumps"/>).</summary>
    public string? DumpAt(int tick) => _dumps.GetValueOrDefault(tick);

    private void Restore(ResumeData resume)
    {
        _nextTick = resume.Tick;
        _nextSendTick = resume.NextSendTick;
        _history.AddRange(resume.Frames);
        foreach (var (seat, from) in resume.Left) _inputs.RestoreLeft(seat, from);
        foreach (var p in resume.Pending)
            if (_inputs.CanAdd(p.Seat, p.Tick)) _inputs.Add(p.Seat, p.Tick, Command.Deserialize(p.Commands));
    }

    /// <summary>
    /// What a machine needs to join this match now, as <paramref name="seat"/>: the state of the simulation when it stands
    /// between two ticks at <see cref="ResumeData.Tick"/>, and the whole history in any case.
    /// </summary>
    public ResumeData Snapshot(int seat) => new()
    {
        Tick = _nextTick,
        NextSendTick = System.Math.Max(_nextTick, _inputs.NextMissing(seat) == int.MaxValue ? _nextTick : _inputs.NextMissing(seat)),
        Frames = _history.ToList(),
        Pending = _inputs.Pending(),
        Left = _inputs.LeftSeats(),
        Checkpoint = _hashes.LastLocal,
        State = _sim is { IsSandbox: false } sim && sim.Tick == _nextTick && !_awaitingStep ? StateSnapshot.Take(sim) : null,
    };

    private void ThinkBots(Simulation sim)
    {
        if (_thoughtTick == _nextTick) return;
        _thoughtTick = _nextTick;
        foreach (var bot in _bots) _pending.AddRange(bot.Think(sim));
        foreach (var proxy in _proxies.Values)
            foreach (var bot in proxy.Bots) proxy.Pending.AddRange(bot.Think(sim));
    }

    private void SendLocalInputs()
    {
        int target = _nextTick + InputDelay;
        while (_nextSendTick <= target)
        {
            SendInput(LocalSeat, _nextSendTick, _pending, _localPlayers);
            _nextSendTick++;
        }
        foreach (var (seat, proxy) in _proxies)
            while (proxy.NextSend <= target)
            {
                if (_inputs.CanAdd(seat, proxy.NextSend)) SendInput(seat, proxy.NextSend, proxy.Pending, proxy.Players);
                proxy.NextSend++;
            }
    }

    private void SendInput(int seat, int tick, List<Command> pending, IReadOnlyCollection<int> players)
    {
        // Never send what the other machines would refuse; the excess waits for the next tick.
        byte[] payload = Command.Serialize(MessageLimits.TakeSendable(pending, players));
        // Store what the wire carries, not the originals, so this machine runs exactly what the others decode.
        _inputs.Add(seat, tick, Command.Deserialize(payload));
        Broadcast(MessageCodec.Encode(new InputMessage(seat, tick, payload)));
    }

    private void KeepDump(Simulation sim)
    {
        _dumps[sim.Tick] = StateDump.Write(sim);
        _dumps.Remove(sim.Tick - DumpsKept * _match.HashInterval);
    }

    private void RaiseDesyncIfAny()
    {
        if (_desyncRaised || _hashes.Desync == null) return;
        _desyncRaised = true;
        SendOwnDump(_hashes.Desync.Tick);
        Desynced?.Invoke(_hashes.Desync);
    }
}
