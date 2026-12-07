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
    // Larger than any legitimate message; protects against a hostile length prefix.
    private const int MaxFrameBytes = 4 * 1024 * 1024;

    private readonly TcpClient _client;
    private readonly Socket _socket;
    private readonly NetworkStream _stream;
    private readonly int _peer;
    private readonly ConcurrentQueue<TransportEvent> _events;
    private readonly object _sendLock = new();
    private readonly Thread _reader;
    private int _disconnected;

    public FramedConnection(TcpClient client, int peer, ConcurrentQueue<TransportEvent> events)
    {
        _client = client;
        _client.NoDelay = true;
        _socket = client.Client;
        _stream = client.GetStream();
        _peer = peer;
        _events = events;
        _reader = new Thread(ReadLoop) { IsBackground = true, Name = $"net-read-{peer}" };
    }

    public void Start() => _reader.Start();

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

    /// <summary>Sends FIN after pending data instead of resetting, so the peer reads everything we sent.</summary>
    public void Close(TimeSpan drain)
    {
        try { _socket.Shutdown(SocketShutdown.Send); }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
        if (Thread.CurrentThread != _reader) _reader.Join(drain);
        _client.Close();
        MarkDisconnected();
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
