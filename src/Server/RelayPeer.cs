using System;
using System.Net;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Kardashev.Net.Relay;

namespace Kardashev.Server;

/// <summary>
/// One game connected to the server. What others send it waits in a bounded queue and is written by its own task,
/// so a slow player never slows down the rest of its room.
/// </summary>
internal sealed class RelayPeer
{
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

    private readonly WebSocket _socket;
    private readonly Channel<byte[]?> _outbox = Channel.CreateUnbounded<byte[]?>(
        // Two readers: the writer task, and ReleaseQueue once the connection is over, which may run before the writer has stopped.
        new UnboundedChannelOptions { SingleReader = false });
    private readonly CancellationTokenSource _abort = new();
    private readonly QueueBudget _budget;
    private readonly QueueBudget _addressBudget;
    private long _queued;
    private long _maxQueued;
    private int _closing;

    /// <param name="budget">The server's memory guard, all connections together.</param>
    /// <param name="addressBudget">The same for the connections of one address, so that one address cannot take it all.</param>
    public RelayPeer(WebSocket socket, IPAddress address, QueueBudget budget, QueueBudget addressBudget)
    {
        _socket = socket;
        Address = address;
        _budget = budget;
        _addressBudget = addressBudget;
    }

    public IPAddress Address { get; }
    /// <summary>Set by the hub once the hello is accepted.</summary>
    public RelayHub.Room? Room { get; set; }
    /// <summary>0 for the host, 1, 2, ... for guests.</summary>
    public int PeerId { get; set; }
    public bool IsHost => Room != null && PeerId == 0;
    public CancellationToken Aborted => _abort.Token;

    /// <summary>Starts the writer. <paramref name="maxQueued"/> is the queue's bound for this role.</summary>
    public Task RunSender(long maxQueued)
    {
        Interlocked.Exchange(ref _maxQueued, maxQueued);
        return Task.Run(SendLoop);
    }

    public void SetMaxQueued(long maxQueued) => Interlocked.Exchange(ref _maxQueued, maxQueued);

    /// <summary>Queues a message. A peer that lets too much pile up is cut: it does not read, or the server is short of memory.</summary>
    public void Enqueue(byte[] data)
    {
        if (Volatile.Read(ref _closing) != 0) return;
        bool fits = Interlocked.Add(ref _queued, data.Length) <= Volatile.Read(ref _maxQueued);
        bool address = fits && _addressBudget.TryTake(data.Length);
        if (!address || !_budget.TryTake(data.Length))
        {
            Interlocked.Add(ref _queued, -data.Length);
            if (address) _addressBudget.Give(data.Length);
            Abort();
            return;
        }
        if (!_outbox.Writer.TryWrite(data)) Release(data.Length);
    }

    /// <summary>Sends what is queued, then closes the WebSocket.</summary>
    public void CloseAfterFlush()
    {
        if (Interlocked.Exchange(ref _closing, 1) != 0) return;
        _outbox.Writer.TryWrite(null);
        _outbox.Writer.TryComplete();
        _ = Task.Delay(CloseTimeout + CloseTimeout).ContinueWith(_ => Abort(), TaskScheduler.Default);
    }

    /// <summary>Refuses with a reason the game shows, then closes.</summary>
    public void Refuse(string reason)
    {
        Enqueue(RelayProtocol.TextFrame(RelayOp.Refused, reason));
        CloseAfterFlush();
    }

    public void Abort()
    {
        Interlocked.Exchange(ref _closing, 1);
        _outbox.Writer.TryComplete();
        try { _abort.Cancel(); }
        catch (ObjectDisposedException) { }
        _socket.Abort();
    }

    /// <summary>Gives back to the server budget what is still queued, once the connection is over.</summary>
    public void ReleaseQueue()
    {
        while (_outbox.Reader.TryRead(out var data))
            if (data != null) Release(data.Length);
    }

    private void Release(int bytes)
    {
        Interlocked.Add(ref _queued, -bytes);
        _budget.Give(bytes);
        _addressBudget.Give(bytes);
    }

    private async Task SendLoop()
    {
        try
        {
            await foreach (var data in _outbox.Reader.ReadAllAsync(_abort.Token))
            {
                if (data == null)
                {
                    using var cts = new CancellationTokenSource(CloseTimeout);
                    await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cts.Token);
                    return;
                }
                try { await _socket.SendAsync(data, WebSocketMessageType.Binary, true, _abort.Token); }
                finally { Release(data.Length); }
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            Abort();
        }
    }
}

/// <summary>Bytes waiting to be sent, all connections together.</summary>
internal sealed class QueueBudget(long max)
{
    private long _used;

    public long Used => Interlocked.Read(ref _used);

    public bool TryTake(int bytes)
    {
        if (Interlocked.Add(ref _used, bytes) <= max) return true;
        Interlocked.Add(ref _used, -bytes);
        return false;
    }

    public void Give(int bytes) => Interlocked.Add(ref _used, -bytes);
}

/// <summary>A rate with a burst. Not thread safe: each one belongs to one loop or is used under the hub's lock.</summary>
internal sealed class TokenBucket(double perSecond, double burst, TimeProvider time)
{
    private readonly double _burst = burst;
    private double _tokens = burst;
    private long _last = time.GetTimestamp();

    /// <summary>Takes <paramref name="amount"/>, going into debt if needed; returns how long to wait to repay it.</summary>
    public TimeSpan Take(double amount)
    {
        Refill();
        _tokens -= amount;
        return _tokens >= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(-_tokens / perSecond);
    }

    public bool TryTake(double amount = 1)
    {
        Refill();
        if (_tokens < amount) return false;
        _tokens -= amount;
        return true;
    }

    /// <summary>Full again: nobody used it for a while, it can be forgotten.</summary>
    public bool IsFull { get { Refill(); return _tokens >= _burst; } }

    private void Refill()
    {
        long now = time.GetTimestamp();
        _tokens = Math.Min(_burst, _tokens + time.GetElapsedTime(_last, now).TotalSeconds * perSecond);
        _last = now;
    }
}
