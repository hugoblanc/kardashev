using System.Collections.Generic;
using System.IO;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

// Star topology: clients talk to the host only, the host relays inputs and hashes to the other
// clients. The host is the single source of truth for what a departed seat managed to send.
public sealed partial class LockstepSession
{
    private readonly SortedDictionary<int, int> _seatByPeer = new();
    private long _lastPingMs = long.MinValue;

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
                case TransportEventKind.Disconnected: OnPeerLost(e.Peer); break;
                case TransportEventKind.Data: OnData(e.Peer, e.Data); break;
            }
        }
        RaiseDesyncIfAny();
    }

    private void OnData(int peer, byte[] raw)
    {
        switch (MessageCodec.TryDecode(raw))
        {
            case InputMessage m when Accepts(peer, m.Seat):
                var commands = TryDecodeCommands(m.Commands);
                if (commands == null) return;
                Relay(peer, raw);
                _inputs.Add(m.Seat, m.Tick, commands);
                break;
            case HashMessage m when Accepts(peer, m.Seat):
                Relay(peer, raw);
                _hashes.AddRemote(m.Seat, m.Tick, m.Hash);
                break;
            case SeatLeftMessage m when !IsHost && m.Seat < _match.SeatCount:
                _inputs.MarkLeft(m.Seat, m.FromTick);
                break;
            case PingMessage m:
                _transport!.Send(peer, MessageCodec.Encode(new PongMessage(m.SentMs)));
                break;
            case PongMessage m:
                _delay.AddRoundTrip(_clock() - m.SentMs);
                break;
            case HelloMessage when IsHost:
                OnLateConnection(peer);
                break;
        }
    }

    /// <summary>The host trusts a client only for its own seat; a client trusts the host for every seat.</summary>
    private bool Accepts(int peer, int seat) =>
        seat >= 0 && seat < _match.SeatCount && seat != LocalSeat &&
        (IsHost ? _seatByPeer.TryGetValue(peer, out int s) && s == seat : peer == Peers.Host);

    private static List<Command>? TryDecodeCommands(byte[] payload)
    {
        try { return Command.Deserialize(payload); }
        catch (EndOfStreamException) { return null; }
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

    private void OnLateConnection(int peer)
    {
        if (!IsHost || _seatByPeer.ContainsKey(peer)) return;
        _transport!.Send(peer, MessageCodec.Encode(new RejectMessage("La partie a déjà commencé.")));
        _transport.Disconnect(peer);
    }

    private void OnPeerLost(int peer)
    {
        if (!IsHost)
        {
            HostLost = true;
            return;
        }
        if (!_seatByPeer.Remove(peer, out int seat)) return;
        // Every machine got this seat's inputs through us, so we know exactly where its stream ends.
        int from = _inputs.NextMissing(seat);
        _inputs.MarkLeft(seat, from);
        Broadcast(MessageCodec.Encode(new SeatLeftMessage(seat, from)));
    }

    private void MaybePing()
    {
        if (!_config.AdaptiveDelay || _seatByPeer.Count == 0) return;
        long now = _clock();
        if (_lastPingMs != long.MinValue && now - _lastPingMs < _config.PingIntervalMs) return;
        _lastPingMs = now;
        Broadcast(MessageCodec.Encode(new PingMessage(now)));
    }
}
