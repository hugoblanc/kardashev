using System;
using System.Collections.Generic;

namespace Kardashev.Net.Transport;

/// <param name="LatencyMs">One-way base latency.</param>
/// <param name="JitterMs">Extra random delay, 0 to JitterMs, drawn per message.</param>
/// <param name="Reorder">
/// When false a link is FIFO like TCP. When true messages overtake each other, which a future
/// UDP transport could do: the lockstep layer must not rely on arrival order.
/// </param>
public sealed record NetworkConditions(int LatencyMs = 0, int JitterMs = 0, bool Reorder = false)
{
    public static readonly NetworkConditions Perfect = new();
}

/// <summary>
/// A star network living in memory, driven by a virtual clock, for fast deterministic tests.
/// Same seed and same calls give the same deliveries.
/// </summary>
public sealed class InMemoryNetwork
{
    private readonly NetworkConditions _conditions;
    private ulong _rng;
    private long _sequence;
    private InMemoryEndpoint? _host;
    private int _nextClientPeer = 1;

    public InMemoryNetwork(NetworkConditions? conditions = null, ulong seed = 1)
    {
        _conditions = conditions ?? NetworkConditions.Perfect;
        _rng = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
    }

    public long NowMs { get; private set; }

    public void Advance(long ms) => NowMs += ms;

    public ITransport CreateHost()
    {
        if (_host != null) throw new InvalidOperationException("The network already has a host.");
        _host = new InMemoryEndpoint(this);
        return _host;
    }

    /// <summary>
    /// The link between this client and the host goes dead both ways, like a wifi drop: what is in flight and
    /// everything sent afterwards is lost, and neither side gets any event. Sessions notice only by silence.
    /// </summary>
    public void Blackhole(ITransport client) => ((InMemoryEndpoint)client).BreakLinkToHost();

    /// <summary>Connects a new client to the host. Both sides get a Connected event right away.</summary>
    public ITransport Connect()
    {
        var host = _host ?? throw new InvalidOperationException("Create the host first.");
        var client = new InMemoryEndpoint(this);
        int peerOnHost = _nextClientPeer++;
        client.Link(Peers.Host, host, peerOnHost);
        host.Link(peerOnHost, client, Peers.Host);
        client.Enqueue(new TransportEvent(TransportEventKind.Connected, Peers.Host, []), NowMs);
        host.Enqueue(new TransportEvent(TransportEventKind.Connected, peerOnHost, []), NowMs);
        return client;
    }

    internal long DeliveryTime(long lastOnLink)
    {
        long at = NowMs + _conditions.LatencyMs + (_conditions.JitterMs > 0 ? (long)(NextRandom() % (ulong)(_conditions.JitterMs + 1)) : 0);
        return _conditions.Reorder ? at : System.Math.Max(at, lastOnLink);
    }

    internal long NextSequence() => _sequence++;

    private ulong NextRandom()
    {
        _rng ^= _rng << 13;
        _rng ^= _rng >> 7;
        _rng ^= _rng << 17;
        return _rng;
    }
}

internal sealed class InMemoryEndpoint : ITransport
{
    internal sealed class LinkState
    {
        public required InMemoryEndpoint Remote;
        public required int PeerOnRemote;
        public long LastDelivery;
        public bool Closed;
        public bool Dead;
    }

    private readonly InMemoryNetwork _network;
    private readonly Dictionary<int, LinkState> _links = new();
    // Each event remembers the link it came through, so that a blackholed link also loses what was in flight.
    private readonly PriorityQueue<(TransportEvent Event, LinkState? From), (long At, long Seq)> _inbox = new();

    public InMemoryEndpoint(InMemoryNetwork network) => _network = network;

    public void Link(int peer, InMemoryEndpoint remote, int peerOnRemote) =>
        _links[peer] = new LinkState { Remote = remote, PeerOnRemote = peerOnRemote };

    public void Enqueue(TransportEvent e, long at, LinkState? from = null) => _inbox.Enqueue((e, from), (at, _network.NextSequence()));

    public void Send(int peer, byte[] data)
    {
        if (!_links.TryGetValue(peer, out var link) || link.Closed || link.Dead) return;
        link.LastDelivery = _network.DeliveryTime(link.LastDelivery);
        link.Remote.Enqueue(new TransportEvent(TransportEventKind.Data, link.PeerOnRemote, (byte[])data.Clone()), link.LastDelivery, link);
    }

    public bool TryReceive(out TransportEvent e)
    {
        while (_inbox.TryPeek(out var item, out var when) && when.At <= _network.NowMs)
        {
            _inbox.Dequeue();
            if (item.From is { Dead: true }) continue;
            e = item.Event;
            return true;
        }
        e = default;
        return false;
    }

    internal void BreakLinkToHost()
    {
        var link = _links[Peers.Host];
        link.Dead = true;
        link.Remote._links[link.PeerOnRemote].Dead = true;
    }

    /// <summary>Graceful close: what was already sent still arrives, then both sides see Disconnected.</summary>
    public void Disconnect(int peer)
    {
        if (!_links.TryGetValue(peer, out var link) || link.Closed) return;
        link.Closed = true;
        var back = link.Remote._links[link.PeerOnRemote];
        back.Closed = true;
        link.Remote.Enqueue(new TransportEvent(TransportEventKind.Disconnected, link.PeerOnRemote, []), System.Math.Max(link.LastDelivery, _network.NowMs), link);
        Enqueue(new TransportEvent(TransportEventKind.Disconnected, peer, []), System.Math.Max(back.LastDelivery, _network.NowMs));
    }

    public void Dispose()
    {
        foreach (var peer in new List<int>(_links.Keys)) Disconnect(peer);
    }
}
