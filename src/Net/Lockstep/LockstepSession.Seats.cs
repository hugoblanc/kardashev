using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

// Host side of absent players: a seat whose connection dropped is held (the match waits), may be taken back
// by its player with the seat's token, played by bots on the host, or dropped (its players resign).
// Also the exchange of state dumps after a desync, so that each machine holds both sides.
public sealed partial class LockstepSession
{
    private sealed class Proxy(IReadOnlyList<IBot> bots, IReadOnlyCollection<int> players, int nextSend)
    {
        public IReadOnlyList<IBot> Bots { get; } = bots;
        public IReadOnlyCollection<int> Players { get; } = players;
        public List<Command> Pending { get; } = new();
        public int NextSend { get; set; } = nextSend;
    }

    private readonly Dictionary<int, ulong> _tokens = new();
    private SessionIdentity? _identity;
    // Connected during the match, not yet identified: a rejoin is expected, anything else is refused.
    private readonly Dictionary<int, long> _newPeers = new();
    private readonly SortedDictionary<int, long> _absentSince = new();
    private readonly SortedDictionary<int, Proxy> _proxies = new();
    private readonly Dictionary<int, (DumpMessage Header, ChunkReceiver Data)> _incomingDumps = new();
    private readonly SortedDictionary<int, (int Tick, string Text)> _remoteDumps = new();
    private bool _dumpSent;
    /// <summary>Silence allowed to each peer before it is first heard: <see cref="LockstepConfig.ResumeGraceMs"/> for a resumed match.</summary>
    private long _startGraceMs;

    /// <summary>Raised on the host when a dropped player took its seat back.</summary>
    public event Action<int>? SeatRejoined;

    /// <summary>Host: seats whose player dropped and that nobody plays, with how long ago, in milliseconds.</summary>
    public IReadOnlyDictionary<int, long> AbsentSeats
    {
        get
        {
            long now = _clock();
            return _absentSince.ToDictionary(a => a.Key, a => now - a.Value);
        }
    }

    /// <summary>Host: seats of dropped players now played by bots on this machine.</summary>
    public IReadOnlyCollection<int> BotPlayedSeats => _proxies.Keys;

    /// <summary>The token a reconnecting client of this seat must present (client: only its own seat).</summary>
    public ulong? TokenOf(int seat) => _tokens.TryGetValue(seat, out var t) ? t : null;

    /// <summary>State dumps the other seats sent after a desync, by seat.</summary>
    public IReadOnlyDictionary<int, (int Tick, string Text)> RemoteDumps => _remoteDumps;

    /// <summary>
    /// Host: gives up on a seat for good. Its players resign at the first tick it has not sent, on every machine.
    /// Its connection, if any, is closed.
    /// </summary>
    public void DropSeat(int seat)
    {
        if (!IsHost || seat <= 0 || seat >= _match.SeatCount || _inputs.HasLeft(seat)) return;
        foreach (var (peer, s) in _seatByPeer.ToList())
            if (s == seat) { _seatByPeer.Remove(peer); _lastHeardMs.Remove(peer); _transport!.Disconnect(peer); }
        _absentSince.Remove(seat);
        _proxies.Remove(seat);
        // Every machine got this seat's inputs through us, so we know exactly where its stream ends.
        int from = _inputs.NextMissing(seat);
        _inputs.MarkLeft(seat, from);
        Broadcast(MessageCodec.Encode(new SeatLeftMessage(seat, from)));
    }

    /// <summary>
    /// Host: bots on this machine play an absent seat's players from the first tick it has not sent. Its player
    /// may still take the seat back later. <paramref name="bots"/> must cover the seat's players.
    /// </summary>
    public void ReplaceWithBots(int seat, IReadOnlyList<IBot> bots)
    {
        if (!IsHost || !_absentSince.ContainsKey(seat)) throw new InvalidOperationException($"Seat {seat} is not absent.");
        var players = _match.PlayersOf(seat).ToHashSet();
        if (bots.Any(b => !players.Contains(b.Player))) throw new ArgumentException($"A bot plays a player outside seat {seat}.");
        _absentSince.Remove(seat);
        _proxies[seat] = new Proxy(bots, players, _inputs.NextMissing(seat));
    }

    /// <summary>
    /// This machine quits the match on purpose: every peer is told why (a client then knows not to reconnect)
    /// and the connections close. The session runs no tick afterwards.
    /// </summary>
    public void Leave(string reason)
    {
        if (_transport == null) return;
        foreach (int peer in _seatByPeer.Keys.Concat(_newPeers.Keys).ToList())
        {
            _transport.Send(peer, MessageCodec.Encode(new RejectMessage(reason)));
            _transport.Disconnect(peer);
        }
        _seatByPeer.Clear();
        _newPeers.Clear();
        HostLost = !IsHost;
        _refused = true;
        _left = true;
    }

    private bool _left;

    private void OnLateConnection(int peer)
    {
        if (!IsHost || _seatByPeer.ContainsKey(peer)) return;
        _newPeers[peer] = _clock();
    }

    private void OnNewPeerData(int peer, byte[] raw)
    {
        if (raw.Length > MessageLimits.MaxMessageBytes) { _newPeers.Remove(peer); _transport!.Disconnect(peer); return; }
        switch (MessageCodec.TryDecode(raw))
        {
            case HelloMessage: Refuse(peer, "La partie a déjà commencé."); break;
            case RejoinMessage m: OnRejoin(peer, m); break;
        }
    }

    private void Refuse(int peer, string reason)
    {
        _newPeers.Remove(peer);
        _transport!.Send(peer, MessageCodec.Encode(new RejectMessage(reason)));
        _transport.Disconnect(peer);
    }

    private void OnRejoin(int peer, RejoinMessage m)
    {
        string? reason = _identity == null ? "Cette partie n'accepte pas de reconnexion."
            : _identity.Mismatch(m.ProtocolVersion, m.ContentFingerprint, m.SimBuild)
            ?? (m.Seat <= 0 || m.Seat >= _match.SeatCount || !_tokens.TryGetValue(m.Seat, out ulong token) || token != m.Token
                ? "Reprise refusée : ce siège n'est pas le vôtre."
                : _inputs.HasLeft(m.Seat) ? "Votre place dans la partie a été libérée : impossible de la reprendre." : null);
        if (reason != null) { Refuse(peer, reason); return; }

        _newPeers.Remove(peer);
        // An older connection of this seat that we still believe alive is stale: its player is here now.
        foreach (var (old, s) in _seatByPeer.ToList())
            if (s == m.Seat) { _seatByPeer.Remove(old); _lastHeardMs.Remove(old); _incomingDumps.Remove(old); _transport!.Disconnect(old); }
        _absentSince.Remove(m.Seat);
        _proxies.Remove(m.Seat);
        _seatByPeer[peer] = m.Seat;
        // It replays the whole match before it can answer anything.
        _lastHeardMs[peer] = _clock() + _config.ResumeGraceMs;

        byte[] history = Snapshot(m.Seat).Encode();
        _transport!.Send(peer, MessageCodec.Encode(new ResumeMessage(m.Seat, _match, m.Token, history.Length)));
        foreach (var chunk in Chunks.Encode(history)) _transport.Send(peer, chunk);
        SeatRejoined?.Invoke(m.Seat);
    }

    // Desync dumps -------------------------------------------------------------------------------

    /// <summary>Sends our dump at the desync tick to the other machines (client: to the host only), once.</summary>
    private void SendOwnDump(int tick)
    {
        if (_dumpSent || _transport == null || DumpAt(tick) is not { } dump) return;
        _dumpSent = true;
        byte[] bytes = Encoding.UTF8.GetBytes(dump);
        if (bytes.Length > MessageLimits.MaxDumpBytes) return;
        foreach (int peer in _seatByPeer.Keys)
        {
            _transport.Send(peer, MessageCodec.Encode(new DumpMessage(LocalSeat, tick, bytes.Length)));
            foreach (var chunk in Chunks.Encode(bytes)) _transport.Send(peer, chunk);
        }
    }

    private void OnDumpHeader(int peer, DumpMessage m)
    {
        // One dump per seat: a second one, or one still arriving, is ignored.
        if (_remoteDumps.ContainsKey(m.Seat) || _incomingDumps.ContainsKey(peer) || m.TotalBytes <= 0) return;
        try { _incomingDumps[peer] = (m, new ChunkReceiver(m.TotalBytes, MessageLimits.MaxDumpBytes)); }
        catch (InvalidDataException) { Cut(peer, "Diagnostic d'état trop grand."); }
    }

    private void OnDumpChunk(int peer, byte[] data)
    {
        if (!_incomingDumps.TryGetValue(peer, out var dump)) return;
        if (!dump.Data.Add(data)) { _incomingDumps.Remove(peer); Cut(peer, "Diagnostic d'état plus long qu'annoncé."); return; }
        if (!dump.Data.IsComplete) return;
        _incomingDumps.Remove(peer);
        _remoteDumps[dump.Header.Seat] = (dump.Header.Tick, Encoding.UTF8.GetString(dump.Data.ToArray()));
    }
}
