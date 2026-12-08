using System;
using System.Collections.Generic;
using System.IO;

namespace Kardashev.Net.Protocol;

/// <summary>Large payloads (history, state dump) cut into <see cref="ChunkMessage"/>s that each fit the message bound.</summary>
public static class Chunks
{
    public static IEnumerable<byte[]> Encode(byte[] payload)
    {
        for (int at = 0; at < payload.Length; at += MessageCodec.ChunkBytes)
            yield return MessageCodec.Encode(new ChunkMessage(payload.AsSpan(at, Math.Min(MessageCodec.ChunkBytes, payload.Length - at)).ToArray()));
    }
}

/// <summary>Reassembles a payload announced with its size. Refuses more bytes than announced.</summary>
public sealed class ChunkReceiver
{
    private readonly MemoryStream _data;
    private readonly int _total;

    /// <exception cref="InvalidDataException">The announced size is negative or above <paramref name="max"/>.</exception>
    public ChunkReceiver(int total, int max)
    {
        if (total < 0 || total > max) throw new InvalidDataException($"Bad payload size {total}.");
        _total = total;
        _data = new MemoryStream(Math.Min(total, 1024 * 1024));
    }

    public bool IsComplete => _data.Length == _total;

    /// <returns>False when the chunk overflows the announced size: the sender is buggy or hostile.</returns>
    public bool Add(byte[] chunk)
    {
        if (_data.Length + chunk.Length > _total) return false;
        _data.Write(chunk);
        return true;
    }

    public byte[] ToArray() => _data.ToArray();
}
