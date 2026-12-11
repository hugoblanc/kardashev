using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Kardashev.Net.Transport;

/// <summary>
/// One WebSocket to the online server, client side. Sends from a queue on a background task, so the game thread never
/// waits on the network while playing (only a closing transport waits, at most 2 s, for its last messages to leave, as
/// the TCP transport does); receives whole messages on another task. Every message is binary and bounded.
/// </summary>
internal sealed class WebSocketLink
{
    // A link that cannot send this much is dead or hopeless: cut it rather than grow the memory forever.
    private const long MaxQueuedSendBytes = 128L * 1024 * 1024;
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private readonly ClientWebSocket _socket;
    private readonly Channel<byte[]?> _outbox = Channel.CreateUnbounded<byte[]?>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private long _queued;
    private int _closed;
    private Task _sender = Task.CompletedTask;

    private WebSocketLink(ClientWebSocket socket) => _socket = socket;

    public static async Task<WebSocketLink> ConnectAsync(Uri uri, TimeSpan timeout)
    {
        var socket = new ClientWebSocket();
        // The server pings too; ours keeps proxies and home routers from dropping a quiet lobby, and detects a dead server.
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(20);
        using var cts = new CancellationTokenSource(timeout);
        try { await socket.ConnectAsync(uri, cts.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            socket.Dispose();
            throw new TimeoutException($"Aucune réponse du serveur {uri.Host} après {timeout.TotalSeconds:0} s.");
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        var link = new WebSocketLink(socket);
        link._sender = Task.Run(link.SendLoop);
        return link;
    }

    public bool IsOpen => Volatile.Read(ref _closed) == 0 && _socket.State == WebSocketState.Open;

    public void Send(byte[] data)
    {
        if (Volatile.Read(ref _closed) != 0) return;
        if (Interlocked.Add(ref _queued, data.Length) > MaxQueuedSendBytes) { Abort(); return; }
        _outbox.Writer.TryWrite(data);
    }

    /// <summary>One whole message, or null when the link is closed. <paramref name="timeout"/> bounds the wait.</summary>
    public async Task<byte[]?> ReceiveAsync(TimeSpan? timeout = null)
    {
        using var cts = timeout is { } t ? CancellationTokenSource.CreateLinkedTokenSource(_stop.Token) : null;
        cts?.CancelAfter(timeout!.Value);
        var token = cts?.Token ?? _stop.Token;
        var buffer = new byte[16 * 1024];
        int length = 0;
        try
        {
            while (true)
            {
                if (length == buffer.Length)
                {
                    if (buffer.Length >= Relay.RelayProtocol.MaxMessageBytes) return null;
                    Array.Resize(ref buffer, Math.Min(buffer.Length * 2, Relay.RelayProtocol.MaxMessageBytes));
                }
                var result = await _socket.ReceiveAsync(buffer.AsMemory(length), token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close) return null;
                length += result.Count;
                if (result.EndOfMessage) return buffer.AsSpan(0, length).ToArray();
            }
        }
        catch (OperationCanceledException) when (timeout != null && !_stop.IsCancellationRequested)
        {
            throw new TimeoutException("Le serveur ne répond pas.");
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Delivers what is queued, then closes. Never blocks the caller.</summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        _outbox.Writer.TryWrite(null);
        _outbox.Writer.TryComplete();
        Task.Delay(CloseTimeout + CloseTimeout).ContinueWith(_ => Abort(), TaskScheduler.Default);
    }

    /// <summary>Like <see cref="Close"/>, then waits up to <paramref name="drain"/> for the queue to be sent.</summary>
    public void Close(TimeSpan drain)
    {
        Close();
        _sender.Wait(drain);
        Abort();
    }

    public void Abort()
    {
        Interlocked.Exchange(ref _closed, 1);
        _outbox.Writer.TryComplete();
        _stop.Cancel();
        _socket.Abort();
    }

    private async Task SendLoop()
    {
        try
        {
            await foreach (var data in _outbox.Reader.ReadAllAsync(_stop.Token).ConfigureAwait(false))
            {
                if (data == null)
                {
                    using var cts = new CancellationTokenSource(CloseTimeout);
                    await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cts.Token).ConfigureAwait(false);
                    return;
                }
                await _socket.SendAsync(data, WebSocketMessageType.Binary, true, _stop.Token).ConfigureAwait(false);
                Interlocked.Add(ref _queued, -data.Length);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            Abort();
        }
    }
}
