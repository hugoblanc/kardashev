using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Kardashev.Net.Transport;

/// <summary>Host side of a direct TCP game: listens on a port, every accepted client becomes peer 1, 2, ...</summary>
public sealed class TcpHostTransport : ITransport
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(2);

    private readonly TcpListener _listener;
    private readonly ConcurrentQueue<TransportEvent> _events = new();
    private readonly ConcurrentDictionary<int, FramedConnection> _connections = new();
    // One reader thread per connection: cap them so a flood of connections cannot exhaust the host.
    private const int MaxConnections = 32;
    // Several connections from one machine of the local network can only be a bug or an attack: a few are enough
    // to rejoin while the previous link is still believed alive. Loopback (tests, two windows on one Mac) is exempt.
    private const int MaxConnectionsPerAddress = 3;
    private readonly ConcurrentDictionary<int, IPAddress> _addresses = new();

    private readonly Thread _acceptor;
    private int _nextPeer;
    private volatile bool _disposed;

    private TcpHostTransport(TcpListener listener)
    {
        _listener = listener;
        _acceptor = new Thread(AcceptLoop) { IsBackground = true, Name = "net-accept" };
    }

    /// <summary>Listens on every interface, IPv4 and IPv6. Port 0 picks a free port (see <see cref="Port"/>).</summary>
    public static TcpHostTransport Listen(int port)
    {
        var listener = new TcpListener(IPAddress.IPv6Any, port);
        listener.Server.DualMode = true;
        listener.Start();
        var transport = new TcpHostTransport(listener);
        transport._acceptor.Start();
        return transport;
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Send(int peer, byte[] data)
    {
        if (_connections.TryGetValue(peer, out var c)) c.Send(data);
    }

    public bool TryReceive(out TransportEvent e)
    {
        if (!_events.TryDequeue(out e)) return false;
        if (e.Kind == TransportEventKind.Disconnected) { _connections.TryRemove(e.Peer, out _); _addresses.TryRemove(e.Peer, out _); }
        else if (e.Kind == TransportEventKind.Data && _connections.TryGetValue(e.Peer, out var c)) c.Consumed(e.Data.Length);
        return true;
    }

    public void Disconnect(int peer)
    {
        if (_connections.TryGetValue(peer, out var c)) c.BeginClose();
    }

    public void Dispose()
    {
        _disposed = true;
        _listener.Stop();
        // Every connection starts closing at once, then all share one bounded wait: a pile of silent sockets
        // cannot freeze the caller for 2 s each.
        var all = _connections.Values.ToList();
        foreach (var c in all) c.BeginClose();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var c in all) c.FinishClose(DrainTimeout - clock.Elapsed);
    }

    private static IPAddress? RemoteAddress(TcpClient client)
    {
        try
        {
            var a = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            return a is { IsIPv4MappedToIPv6: true } ? a.MapToIPv4() : a;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { return null; }
    }

    private bool TooManyFrom(IPAddress? address) =>
        address != null && !IPAddress.IsLoopback(address) && _addresses.Values.Count(a => a.Equals(address)) >= MaxConnectionsPerAddress;

    private void AcceptLoop()
    {
        while (!_disposed)
        {
            TcpClient client;
            try { client = _listener.AcceptTcpClient(); }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException) { return; }
            var address = RemoteAddress(client);
            if (_connections.Count >= MaxConnections || _disposed || TooManyFrom(address)) { client.Dispose(); continue; }
            int peer = Interlocked.Increment(ref _nextPeer);
            if (address != null) _addresses[peer] = address;
            var connection = new FramedConnection(client, peer, _events);
            _connections[peer] = connection;
            // Connected must be queued before the reader can queue any Data from this peer.
            _events.Enqueue(new TransportEvent(TransportEventKind.Connected, peer, []));
            connection.Start();
        }
    }
}

/// <summary>Client side of a direct TCP game: one connection to the host, addressed as <see cref="Peers.Host"/>.</summary>
public sealed class TcpClientTransport : ITransport
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(2);

    private readonly ConcurrentQueue<TransportEvent> _events = new();
    private readonly FramedConnection _connection;

    private TcpClientTransport(TcpClient client)
    {
        _connection = new FramedConnection(client, Peers.Host, _events, FramedConnection.MaxQueuedBytesFromHost);
        _events.Enqueue(new TransportEvent(TransportEventKind.Connected, Peers.Host, []));
        _connection.Start();
    }

    /// <exception cref="TimeoutException">The host did not answer in time.</exception>
    /// <exception cref="SocketException">The host refused the connection or the name does not resolve.</exception>
    public static TcpClientTransport Connect(string host, int port, TimeSpan timeout)
    {
        var client = new TcpClient(AddressFamily.InterNetworkV6) { NoDelay = true };
        client.Client.DualMode = true;
        bool connected;
        try
        {
            connected = client.ConnectAsync(host, port).Wait(timeout);
        }
        catch (AggregateException e) when (e.InnerException is SocketException se)
        {
            client.Dispose();
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(se);
            throw;
        }
        if (!connected)
        {
            client.Dispose();
            throw new TimeoutException($"No answer from {host}:{port} after {timeout.TotalSeconds:0}s.");
        }
        return new TcpClientTransport(client);
    }

    public void Send(int peer, byte[] data)
    {
        if (peer == Peers.Host) _connection.Send(data);
    }

    public bool TryReceive(out TransportEvent e)
    {
        if (!_events.TryDequeue(out e)) return false;
        if (e.Kind == TransportEventKind.Data) _connection.Consumed(e.Data.Length);
        return true;
    }

    public void Disconnect(int peer)
    {
        if (peer == Peers.Host) _connection.BeginClose();
    }

    public void Dispose() => _connection.Close(DrainTimeout);
}
