using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace Kardashev.Net.Transport;

/// <summary>
/// One TCP connection carrying length-prefixed frames (int32 little endian + payload).
/// A background thread reads frames into the shared event queue.
/// </summary>
internal sealed class FramedConnection
{
    // Memory guard against a hostile length prefix, read before anything else. Above the protocol's
    // MessageLimits.MaxMessageBytes so that the session, not the transport, cuts a merely too big
    // message and can tell the peer why.
    internal const int MaxFrameBytes = 1024 * 1024;
    // Received but not yet polled: a peer sending faster than the game reads is cut, not buffered forever.
    // Honest traffic stays under 200 KB/s: 4 MB is many seconds of a stalled game loop.
    internal const long MaxQueuedBytes = 4L * 1024 * 1024;
    // A client only hears the host, which may send a whole match history at once on a reconnection.
    internal const long MaxQueuedBytesFromHost = 96L * 1024 * 1024;
    // A peer that stops reading must not freeze the game thread on a full send buffer.
    private const int SendTimeoutMs = 5000;
    // After we close our side, how long the peer gets to close its own before we cut.
    private const int LingerAfterCloseMs = 5000;

    private readonly TcpClient _client;
    private readonly Socket _socket;
    private readonly NetworkStream _stream;
    private readonly int _peer;
    private readonly ConcurrentQueue<TransportEvent> _events;
    private readonly object _sendLock = new();
    private readonly Thread _reader;
    private int _disconnected;
    private long _queuedBytes;
    private readonly long _maxQueued;

    public FramedConnection(TcpClient client, int peer, ConcurrentQueue<TransportEvent> events, long maxQueued = MaxQueuedBytes)
    {
        _maxQueued = maxQueued;
        _client = client;
        _client.NoDelay = true;
        _socket = client.Client;
        _socket.SendTimeout = SendTimeoutMs;
        _stream = client.GetStream();
        _peer = peer;
        _events = events;
        _reader = new Thread(ReadLoop) { IsBackground = true, Name = $"net-read-{peer}" };
    }

    public void Start() => _reader.Start();

    /// <summary>The game thread took a Data event of this many bytes out of the queue.</summary>
    public void Consumed(int bytes) => Interlocked.Add(ref _queuedBytes, -bytes);

    public void Send(byte[] data)
    {
        if (Volatile.Read(ref _disconnected) != 0) return;
        Span<byte> header = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, data.Length);
        try
        {
            lock (_sendLock)
            {
                _stream.Write(header);
                _stream.Write(data);
            }
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
        {
            MarkDisconnected();
            _client.Close();
        }
    }

    /// <summary>
    /// Sends FIN after pending data instead of resetting, so the peer reads everything we sent.
    /// Never blocks: the reader thread closes the socket when the peer closes its side or stays silent too long.
    /// </summary>
    public void BeginClose()
    {
        try { _socket.Shutdown(SocketShutdown.Send); }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
        System.Threading.Tasks.Task.Delay(LingerAfterCloseMs).ContinueWith(_ => _client.Close(), System.Threading.Tasks.TaskScheduler.Default);
        MarkDisconnected();
    }

    /// <summary>Like <see cref="BeginClose"/>, then waits up to <paramref name="drain"/> for the peer before closing.</summary>
    public void Close(TimeSpan drain)
    {
        BeginClose();
        FinishClose(drain);
    }

    /// <summary>After <see cref="BeginClose"/>: waits up to <paramref name="drain"/> for the peer, then closes the socket.</summary>
    public void FinishClose(TimeSpan drain)
    {
        if (Thread.CurrentThread != _reader && drain > TimeSpan.Zero) _reader.Join(drain);
        _client.Close();
    }

    private void ReadLoop()
    {
        var header = new byte[4];
        try
        {
            while (true)
            {
                _stream.ReadExactly(header);
                int length = BinaryPrimitives.ReadInt32LittleEndian(header);
                if (length < 0 || length > MaxFrameBytes) break;
                var data = new byte[length];
                _stream.ReadExactly(data);
                // Nothing a cut peer sends is worth keeping; it would also escape the queued bytes count.
                if (Volatile.Read(ref _disconnected) != 0 || Interlocked.Add(ref _queuedBytes, length) > _maxQueued) break;
                _events.Enqueue(new TransportEvent(TransportEventKind.Data, _peer, data));
            }
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or EndOfStreamException) { }
        MarkDisconnected();
        _client.Close();
    }

    private void MarkDisconnected()
    {
        if (Interlocked.Exchange(ref _disconnected, 1) == 0)
            _events.Enqueue(new TransportEvent(TransportEventKind.Disconnected, _peer, []));
    }
}
