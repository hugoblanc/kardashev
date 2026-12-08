using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Net.Diagnostics;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

/// <summary>
/// Deterministic lockstep for one machine. Orders issued while the simulation is at tick T run at
/// T + <see cref="InputDelay"/> on every machine; a tick runs only once every seat has sent its
/// commands for it (possibly none). Pull API for a fixed-step game loop: call <see cref="Update"/>
/// each frame, or <see cref="TryAdvance"/> to run at most one tick.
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
    private int _nextTick;
    private int _nextSendTick;
    private int _thoughtTick = -1;
    private double _accumulator;
    private bool _desyncRaised;

    /// <param name="seatByPeer">Transport peer to seat. Host: every client. Client: {0: 0}.</param>
    /// <param name="bots">Players driven by AI on this machine. Their player must belong to <paramref name="localSeat"/>.</param>
    public LockstepSession(NetMatch match, int localSeat, ITransport? transport, IReadOnlyDictionary<int, int>? seatByPeer,
                           IReadOnlyList<IBot>? bots = null, LockstepConfig? config = null)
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
        _inputs = new InputBuffer(match);
        _hashes = new HashChecker(localSeat);
        _delay = new DelayEstimator(_config);
        var sw = Stopwatch.StartNew();
        _clock = _config.ClockMs ?? (() => sw.ElapsedMilliseconds);
        foreach (var (peer, seat) in seatByPeer ?? new Dictionary<int, int>()) _seatByPeer[peer] = seat;
    }

    /// <summary>One machine, no network: orders run on the next tick (zero input delay by default).</summary>
    public static LockstepSession Offline(NetMatch match, IReadOnlyList<IBot>? bots = null, LockstepConfig? config = null) =>
        new(match, 0, null, null, bots, config ?? LockstepConfig.Offline);

    public static LockstepSession FromLobby(LobbyResult lobby, IReadOnlyList<IBot>? bots = null, LockstepConfig? config = null) =>
        new(lobby.Match, lobby.LocalSeat, lobby.Transport, lobby.SeatByPeer, bots, config);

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
        int lag = RemoteLead - InputDelay - 2;
        int budget = System.Math.Min(maxTicks, due + System.Math.Max(0, System.Math.Min(lag, 4)));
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
        if (sim.Tick != _nextTick) throw new InvalidOperationException($"Simulation at tick {sim.Tick}, session at {_nextTick}: only the session may step it.");
        Poll();
        // Stopping at victory keeps every machine on the same final tick, whatever batch of ticks Update was running.
        if (HostLost || ReachedTickLimit || sim.IsOver) return false;
        ThinkBots(sim);
        SendLocalInputs();
        if (!_inputs.IsReady(_nextTick)) return false;

        var commands = _inputs.Take(_nextTick);
        sim.Step(commands);
        _nextTick++;
        ulong? hash = _nextTick % _match.HashInterval == 0 ? ShareHash(sim) : null;
        TickExecuted?.Invoke(new ExecutedTick(_nextTick - 1, commands, hash));
        return true;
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

    private void ThinkBots(Simulation sim)
    {
        if (_thoughtTick == _nextTick) return;
        _thoughtTick = _nextTick;
        foreach (var bot in _bots) _pending.AddRange(bot.Think(sim));
    }

    private void SendLocalInputs()
    {
        int target = _nextTick + InputDelay;
        while (_nextSendTick <= target)
        {
            // Never send what the other machines would refuse; the excess waits for the next tick.
            byte[] payload = Command.Serialize(MessageLimits.TakeSendable(_pending, _localPlayers));
            // Store what the wire carries, not the originals, so this machine runs exactly what the others decode.
            _inputs.Add(LocalSeat, _nextSendTick, Command.Deserialize(payload));
            Broadcast(MessageCodec.Encode(new InputMessage(LocalSeat, _nextSendTick, payload)));
            _nextSendTick++;
        }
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
        Desynced?.Invoke(_hashes.Desync);
    }
}
