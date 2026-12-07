using System;

namespace Kardashev.Net.Transport;

public enum TransportEventKind : byte { Connected, Disconnected, Data }

/// <summary>Something that happened on a link. <see cref="Data"/> is empty unless Kind is Data.</summary>
public readonly record struct TransportEvent(TransportEventKind Kind, int Peer, byte[] Data);

/// <summary>
/// Reliable, ordered binary messages between this machine and its peers. Topology is a star:
/// a client only sees the host (peer 0), the host sees every client (peers 1, 2, ...).
/// Polled from the game loop thread; implementations may use background threads internally.
/// </summary>
public interface ITransport : IDisposable
{
    void Send(int peer, byte[] data);
    bool TryReceive(out TransportEvent e);
    void Disconnect(int peer);
}

public static class Peers
{
    /// <summary>How a client addresses the host.</summary>
    public const int Host = 0;
}
