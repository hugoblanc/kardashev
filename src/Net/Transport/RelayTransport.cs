using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kardashev.Net.Relay;

namespace Kardashev.Net.Transport;

/// <summary>The online server refused this game, with a reason in French for the player.</summary>
public sealed class RelayRefusedException(string reason) : Exception(reason);

/// <summary>
/// Guest side of an online game: one WebSocket to the server, which relays to the room's host (<see cref="Peers.Host"/>).
/// Like <see cref="TcpClientTransport"/>, it does not reconnect by itself: the match makes a new one.
/// </summary>
public sealed class RelayClientTransport : ITransport
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(2);
    private readonly ConcurrentQueue<TransportEvent> _events = new();
    private readonly WebSocketLink _link;
    private long _queuedBytes;

    private RelayClientTransport(WebSocketLink link)
    {
        _link = link;
        _events.Enqueue(new TransportEvent(TransportEventKind.Connected, Peers.Host, []));
        _ = Task.Run(ReceiveLoop);
    }

    /// <exception cref="RelayRefusedException">The server refused: unknown room, full, other version, host away.</exception>
    /// <exception cref="TimeoutException">No answer in time.</exception>
    public static async Task<RelayClientTransport> JoinAsync(Uri server, RelayIdentity identity, string roomId, TimeSpan timeout)
    {
        var link = await WebSocketLink.ConnectAsync(server, timeout).ConfigureAwait(false);
        try
        {
            link.Send(RelayProtocol.EncodeHello(new RelayHello(RelayOp.Join, RelayProtocol.Version, identity, roomId, [])));
            var answer = await link.ReceiveAsync(timeout).ConfigureAwait(false);
            switch (answer)
            {
                case [(byte)RelayOp.Joined]: return new RelayClientTransport(link);
                case [(byte)RelayOp.Refused, ..]: throw new RelayRefusedException(RelayProtocol.ReadText(answer.AsSpan(1)));
                default: throw new RelayRefusedException("Le serveur a fermé la connexion.");
            }
        }
        catch
        {
            link.Abort();
            throw;
        }
    }

    public void Send(int peer, byte[] data)
    {
        if (peer == Peers.Host) _link.Send(RelayProtocol.Frame(RelayOp.Data, null, data));
    }

    public bool TryReceive(out TransportEvent e)
    {
        if (!_events.TryDequeue(out e)) return false;
        if (e.Kind == TransportEventKind.Data) Interlocked.Add(ref _queuedBytes, -e.Data.Length);
        return true;
    }

    public void Disconnect(int peer)
    {
        if (peer == Peers.Host) _link.Close();
    }

    public void Dispose() => _link.Close(DrainTimeout);

    private async Task ReceiveLoop()
    {
        while (await _link.ReceiveAsync().ConfigureAwait(false) is { } message)
        {
            if (message.Length == 0 || message[0] != (byte)RelayOp.Data) continue;
            var data = message.AsSpan(1).ToArray();
            // Same bound as a direct link to the host: a whole match history may come at once.
            if (Interlocked.Add(ref _queuedBytes, data.Length) > FramedConnection.MaxQueuedBytesFromHost) break;
            _events.Enqueue(new TransportEvent(TransportEventKind.Data, Peers.Host, data));
        }
        _link.Abort();
        _events.Enqueue(new TransportEvent(TransportEventKind.Disconnected, Peers.Host, []));
    }
}

/// <summary>
/// Host side of an online game: a room on the server, whose guests appear as peers 1, 2, ... like accepted TCP clients.
/// When the link to the server drops, every guest is reported gone and the room is taken back in the background with
/// its key; the guests then come back by themselves, as after a drop of their own.
/// </summary>
public sealed class RelayHostTransport : ITransport
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    /// <summary>After a refusal (server full, server of another version) retrying soon is pointless, giving up is wrong: the server may come back to normal.</summary>
    private static readonly TimeSpan RefusedRetryDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    // Guests are rate limited by the server; this only bounds a stalled game loop.
    private const long MaxQueuedBytes = 32L * 1024 * 1024;

    private readonly Uri _server;
    private readonly RelayIdentity _identity;
    private readonly byte[] _key;
    private readonly ConcurrentQueue<TransportEvent> _events = new();
    private readonly ConcurrentDictionary<int, bool> _peers = new();
    private readonly CancellationTokenSource _disposed = new();
    private volatile WebSocketLink? _link;
    private volatile byte[]? _announcement;
    private bool _refused;
    private long _queuedBytes;

    private RelayHostTransport(Uri server, RelayIdentity identity, string roomId, byte[] key, WebSocketLink link)
    {
        _server = server;
        _identity = identity;
        _key = key;
        RoomId = roomId;
        _link = link;
        _ = Task.Run(Run);
    }

    /// <summary>The room's id: never shown to a player, saved so that a resumed match gets the same room back.</summary>
    public string RoomId { get; }
    /// <summary>The proof that the room is ours, saved with the room id.</summary>
    public byte[] Key => _key;
    /// <summary>False while the link to the server is down and being reopened.</summary>
    public bool Online => _link != null;
    /// <summary>Why the last attempt to reopen the room failed, in French; null when online.</summary>
    public string? LastError { get; private set; }

    /// <param name="roomId">The room to take back (resumed save), or null for a new one. The server derives it from the key and refuses any other.</param>
    /// <param name="key">The room's key; a new one when null.</param>
    /// <exception cref="RelayRefusedException">The server refused (full, other relay version, too many rooms from this address).</exception>
    public static async Task<RelayHostTransport> OpenAsync(Uri server, RelayIdentity identity, string? roomId = null, byte[]? key = null)
    {
        key ??= RelayProtocol.NewHostKey();
        var (link, id) = await HandshakeAsync(server, identity, roomId ?? "", key).ConfigureAwait(false);
        return new RelayHostTransport(server, identity, id, key, link);
    }

    /// <summary>Shown in the server's list of open games until <see cref="RoomAnnouncement.Open"/> is false. Re-sent after a drop.</summary>
    public void Announce(RoomAnnouncement announcement)
    {
        var frame = RelayProtocol.EncodeAnnouncement(announcement);
        _announcement = frame;
        _link?.Send(frame);
    }

    public void Send(int peer, byte[] data)
    {
        if (_peers.ContainsKey(peer)) _link?.Send(RelayProtocol.Frame(RelayOp.ToPeer, peer, data));
    }

    public bool TryReceive(out TransportEvent e)
    {
        if (!_events.TryDequeue(out e)) return false;
        if (e.Kind == TransportEventKind.Data) Interlocked.Add(ref _queuedBytes, -e.Data.Length);
        return true;
    }

    /// <summary>The server closes the guest once what was sent to it is delivered, then reports it gone.</summary>
    public void Disconnect(int peer)
    {
        if (_peers.ContainsKey(peer)) _link?.Send(RelayProtocol.Frame(RelayOp.Kick, peer, []));
    }

    public void Dispose()
    {
        _disposed.Cancel();
        _link?.Close(DrainTimeout);
    }

    private static async Task<(WebSocketLink, string)> HandshakeAsync(Uri server, RelayIdentity identity, string roomId, byte[] key)
    {
        var link = await WebSocketLink.ConnectAsync(server, ConnectTimeout).ConfigureAwait(false);
        try
        {
            link.Send(RelayProtocol.EncodeHello(new RelayHello(RelayOp.Host, RelayProtocol.Version, identity, roomId, key)));
            var answer = await link.ReceiveAsync(ConnectTimeout).ConfigureAwait(false);
            switch (answer)
            {
                case [(byte)RelayOp.Hosted, ..] when RelayProtocol.ReadText(answer.AsSpan(1)) is var id && RelayProtocol.IsValidRoomId(id):
                    return (link, id);
                case [(byte)RelayOp.Refused, ..]: throw new RelayRefusedException(RelayProtocol.ReadText(answer.AsSpan(1)));
                default: throw new RelayRefusedException("Le serveur a fermé la connexion.");
            }
        }
        catch
        {
            link.Abort();
            throw;
        }
    }

    private async Task Run()
    {
        while (!_disposed.IsCancellationRequested)
        {
            var link = _link;
            if (link != null) await Pump(link).ConfigureAwait(false);
            _link = null;
            foreach (int peer in _peers.Keys.ToList()) Left(peer);
            if (_disposed.IsCancellationRequested) return;
            try { await Task.Delay(_refused ? RefusedRetryDelay : RetryDelay, _disposed.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            try
            {
                var (again, _) = await HandshakeAsync(_server, _identity, RoomId, _key).ConfigureAwait(false);
                if (_announcement is { } a) again.Send(a);
                LastError = null;
                _refused = false;
                _link = again;
                if (_disposed.IsCancellationRequested) again.Close(DrainTimeout);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LastError = e.Message;
                _refused = e is RelayRefusedException;
            }
        }
    }

    private async Task Pump(WebSocketLink link)
    {
        while (await link.ReceiveAsync().ConfigureAwait(false) is { } message)
        {
            if (message.Length < 5) continue;
            int peer = RelayProtocol.Peer(message);
            switch ((RelayOp)message[0])
            {
                case RelayOp.PeerJoined when peer > 0 && _peers.TryAdd(peer, true):
                    _events.Enqueue(new TransportEvent(TransportEventKind.Connected, peer, []));
                    break;
                case RelayOp.PeerLeft:
                    Left(peer);
                    break;
                case RelayOp.FromPeer when _peers.ContainsKey(peer):
                    var data = message.AsSpan(5).ToArray();
                    if (Interlocked.Add(ref _queuedBytes, data.Length) > MaxQueuedBytes) { link.Abort(); return; }
                    _events.Enqueue(new TransportEvent(TransportEventKind.Data, peer, data));
                    break;
            }
        }
        link.Abort();
    }

    private void Left(int peer)
    {
        if (_peers.TryRemove(peer, out _)) _events.Enqueue(new TransportEvent(TransportEventKind.Disconnected, peer, []));
    }
}
