using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

// Star topology: clients talk to the host only, the host relays inputs and hashes to the other
// clients. The host is the single source of truth for what a departed seat managed to send.
public sealed partial class LockstepSession
{
    private const int PingsRemembered = 16;

    private readonly SortedDictionary<int, int> _seatByPeer = new();
    private readonly Dictionary<int, long> _lastHeardMs = new();
    private readonly Queue<long> _pingsSent = new();
    private long _lastPingMs = long.MinValue;
    private bool _refused;

    /// <summary>Processes everything the transport received. Called by TryAdvance; call it while paused to keep relaying.</summary>
    public void Poll()
    {
        if (_transport == null) return;
        MaybePing();
        while (_transport.TryReceive(out var e))
        {
            switch (e.Kind)
            {
                case TransportEventKind.Connected: OnLateConnection(e.Peer); break;
                case TransportEventKind.Disconnected: OnPeerLost(e.Peer, cut: false); break;
                case TransportEventKind.Data: OnData(e.Peer, e.Data); break;
            }
        }
        DropSilentPeers();
        RaiseDesyncIfAny();
    }

    /// <summary>Client: the host is gone but may come back (a drop, not a refusal): worth reconnecting with <see cref="ClientLobby.Rejoin"/>.</summary>
    public bool CanRejoin => !IsHost && HostLost && !_refused;

    private void OnData(int peer, byte[] raw)
    {
        if (!IsHost && HostLost) return;
        if (_newPeers.ContainsKey(peer)) { OnNewPeerData(peer, raw); return; }
        if (_seatByPeer.ContainsKey(peer)) _lastHeardMs[peer] = _clock();
        // Checked before decoding anything: nothing bigger is ever worth reading.
        if (raw.Length > MessageLimits.MaxMessageBytes)
        {
            if (_seatByPeer.ContainsKey(peer)) Cut(peer, MessageLimits.TooLarge(raw.Length));
            return;
        }
        switch (MessageCodec.TryDecode(raw))
        {
            case InputMessage m when Accepts(peer, m.Seat):
                OnInput(peer, m, raw);
                break;
            case HashMessage m when Accepts(peer, m.Seat) && m.Tick < 0:
                Cut(peer, $"Empreinte d'état pour un tick impossible ({m.Tick}).");
                break;
            case HashMessage m when Accepts(peer, m.Seat) && m.Tick <= _nextTick + InputBuffer.MaxTicksAhead:
                if (_hashes.AddRemote(m.Seat, m.Tick, m.Hash)) Relay(peer, raw);
                break;
            case RejectMessage m when !IsHost && peer == Peers.Host:
                DisconnectReason = MessageLimits.TrimText(m.Reason, MessageLimits.MaxReasonLength);
                _refused = true;
                break;
            case SeatLeftMessage m when !IsHost && m.Seat < _match.SeatCount:
                _inputs.MarkLeft(m.Seat, m.FromTick);
                break;
            case PingMessage m when _seatByPeer.ContainsKey(peer):
                _transport!.Send(peer, MessageCodec.Encode(new PongMessage(m.SentMs)));
                break;
            // Only echoes of our own pings count, so nobody can inflate our delay with a forged old timestamp.
            case PongMessage m when _pingsSent.Contains(m.SentMs):
                _delay.AddRoundTrip(_clock() - m.SentMs);
                break;
            case DumpMessage m when Accepts(peer, m.Seat):
                OnDumpHeader(peer, m);
                break;
            case ChunkMessage m when _seatByPeer.ContainsKey(peer):
                OnDumpChunk(peer, m.Data);
                break;
        }
    }

    /// <summary>The host trusts a client only for its own seat; a client trusts the host for every seat.</summary>
    private bool Accepts(int peer, int seat) =>
        seat >= 0 && seat < _match.SeatCount && seat != LocalSeat &&
        (IsHost ? _seatByPeer.TryGetValue(peer, out int s) && s == seat : peer == Peers.Host);

    /// <summary>Validates before relaying: what the host forwards, every machine will execute and record.</summary>
    private void OnInput(int peer, InputMessage m, byte[] raw)
    {
        // Stale, duplicate or far-future inputs are dropped unread: replaying them costs nothing.
        if (!_inputs.CanAdd(m.Seat, m.Tick)) return;
        var players = _match.PlayersOf(m.Seat).ToList();
        if (MessageLimits.CheckCommandCount(m.Commands, players.Count) is { } tooMany) { Cut(peer, tooMany); return; }
        // Undecodable garbage is ignored like any other malformed message; the size bound caps its cost.
        if (TryDecodeCommands(m.Commands) is not { } commands) return;
        if (MessageLimits.CheckCommands(commands, players) is { } reason) { Cut(peer, reason); return; }
        if (_inputs.Add(m.Seat, m.Tick, commands)) Relay(peer, raw);
    }

    private static List<Command>? TryDecodeCommands(byte[] payload)
    {
        try { return Command.Deserialize(payload); }
        catch (Exception) { return null; }
    }

    /// <summary>
    /// Cuts a peer that broke the protocol's bounds and tells it why. The host drops its seat as for
    /// a lost connection; a client stops as if the host were gone.
    /// </summary>
    private void Cut(int peer, string reason)
    {
        if (IsHost)
        {
            if (!_seatByPeer.TryGetValue(peer, out int seat)) return;
            DisconnectReason = $"Siège {seat} déconnecté : {reason}";
        }
        else DisconnectReason = $"Déconnecté de l'hôte : {reason}";
        _transport!.Send(peer, MessageCodec.Encode(new RejectMessage(reason)));
        _transport.Disconnect(peer);
        if (IsHost) OnPeerLost(peer, cut: true);
        else { HostLost = true; _refused = true; }
    }

    private void Relay(int fromPeer, byte[] raw)
    {
        if (!IsHost) return;
        foreach (int peer in _seatByPeer.Keys)
            if (peer != fromPeer) _transport!.Send(peer, raw);
    }

    private void Broadcast(byte[] raw)
    {
        if (_transport == null) return;
        foreach (int peer in _seatByPeer.Keys) _transport.Send(peer, raw);
    }

    private void OnPeerLost(int peer, bool cut)
    {
        _incomingDumps.Remove(peer);
        if (!IsHost)
        {
            _seatByPeer.Remove(peer);
            HostLost = true;
            return;
        }
        _newPeers.Remove(peer);
        if (!_seatByPeer.Remove(peer, out int seat)) return;
        _lastHeardMs.Remove(peer);
        if (_config.HoldAbsentSeats && !cut) _absentSince[seat] = _clock();
        else DropSeat(seat);
    }

    private void DropSilentPeers()
    {
        long now = _clock();
        foreach (int peer in _seatByPeer.Keys.ToList())
        {
            if (!_lastHeardMs.TryGetValue(peer, out long heard)) _lastHeardMs[peer] = heard = now + _startGraceMs;
            if (now - heard <= _config.PeerTimeoutMs) continue;
            _transport!.Disconnect(peer);
            OnPeerLost(peer, cut: false);
        }
        foreach (var (peer, since) in _newPeers.ToList())
        {
            if (now - since <= _config.NewPeerTimeoutMs) continue;
            _newPeers.Remove(peer);
            _transport!.Disconnect(peer);
        }
    }

    private void MaybePing()
    {
        if (_seatByPeer.Count == 0) return;
        long now = _clock();
        if (_lastPingMs != long.MinValue && now - _lastPingMs < _config.PingIntervalMs) return;
        _lastPingMs = now;
        _pingsSent.Enqueue(now);
        if (_pingsSent.Count > PingsRemembered) _pingsSent.Dequeue();
        Broadcast(MessageCodec.Encode(new PingMessage(now)));
    }
}
