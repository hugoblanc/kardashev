using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Kardashev.Sim;

namespace Kardashev.Net.Protocol;

/// <summary>Binary encoding of the protocol. Little endian everywhere (BinaryWriter), so Mac ARM and Windows x86 agree.</summary>
public static class MessageCodec
{
    /// <summary>Bump on any change of the encoding or of the lockstep rules.</summary>
    public const int ProtocolVersion = 1;

    public static byte[] Encode(NetMessage message)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8);
        switch (message)
        {
            case HelloMessage m: w.Write((byte)MessageType.Hello); w.Write(m.ProtocolVersion); w.Write(m.ContentFingerprint); w.Write(m.Name); break;
            case RejectMessage m: w.Write((byte)MessageType.Reject); w.Write(m.Reason); break;
            case StartMessage m: w.Write((byte)MessageType.Start); w.Write((byte)m.Seat); WriteMatch(w, m.Match); break;
            case InputMessage m: w.Write((byte)MessageType.Input); w.Write((byte)m.Seat); w.Write(m.Tick); w.Write(m.Commands.Length); w.Write(m.Commands); break;
            case HashMessage m: w.Write((byte)MessageType.Hash); w.Write((byte)m.Seat); w.Write(m.Tick); w.Write(m.Hash); break;
            case SeatLeftMessage m: w.Write((byte)MessageType.SeatLeft); w.Write((byte)m.Seat); w.Write(m.FromTick); break;
            case PingMessage m: w.Write((byte)MessageType.Ping); w.Write(m.SentMs); break;
            case PongMessage m: w.Write((byte)MessageType.Pong); w.Write(m.SentMs); break;
            default: throw new ArgumentException($"Unknown message {message.GetType().Name}");
        }
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Returns null for a malformed message instead of throwing: a peer must not crash on garbage.</summary>
    public static NetMessage? TryDecode(byte[] data)
    {
        try { return Decode(data); }
        catch (Exception e) when (e is EndOfStreamException or IOException or ArgumentException or FormatException or InvalidDataException) { return null; }
    }

    private static NetMessage? Decode(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
        return (MessageType)r.ReadByte() switch
        {
            MessageType.Hello => new HelloMessage(r.ReadInt32(), r.ReadString(), r.ReadString()),
            MessageType.Reject => new RejectMessage(r.ReadString()),
            MessageType.Start => new StartMessage(r.ReadByte(), ReadMatch(r)),
            MessageType.Input => new InputMessage(r.ReadByte(), r.ReadInt32(), r.ReadBytes(r.ReadInt32())),
            MessageType.Hash => new HashMessage(r.ReadByte(), r.ReadInt32(), r.ReadUInt64()),
            MessageType.SeatLeft => new SeatLeftMessage(r.ReadByte(), r.ReadInt32()),
            MessageType.Ping => new PingMessage(r.ReadInt64()),
            MessageType.Pong => new PongMessage(r.ReadInt64()),
            _ => null,
        };
    }

    public static void WriteSetup(BinaryWriter w, MatchSetup setup)
    {
        w.Write(setup.Seed);
        w.Write(setup.MapSize);
        w.Write((byte)setup.Players.Count);
        foreach (var p in setup.Players) { w.Write(p.Nation); w.Write(p.Team); }
    }

    public static MatchSetup ReadSetup(BinaryReader r)
    {
        ulong seed = r.ReadUInt64();
        int size = r.ReadInt32();
        int count = r.ReadByte();
        var players = new List<PlayerSetup>(count);
        for (int i = 0; i < count; i++) players.Add(new PlayerSetup(r.ReadString(), r.ReadInt32()));
        return new MatchSetup { Seed = seed, MapSize = size, Players = players };
    }

    private static void WriteMatch(BinaryWriter w, NetMatch match)
    {
        WriteSetup(w, match.Setup);
        w.Write((byte)match.SeatCount);
        w.Write(match.HashInterval);
        w.Write(match.TickLimit);
        foreach (var s in match.Slots) { w.Write((byte)s.Seat); w.Write(s.IsBot); }
    }

    private static NetMatch ReadMatch(BinaryReader r)
    {
        var setup = ReadSetup(r);
        int seats = r.ReadByte();
        int interval = r.ReadInt32();
        int limit = r.ReadInt32();
        var slots = new List<PlayerSlot>(setup.Players.Count);
        for (int i = 0; i < setup.Players.Count; i++) slots.Add(new PlayerSlot(r.ReadByte(), r.ReadBoolean()));
        return new NetMatch { Setup = setup, Slots = slots, SeatCount = seats, HashInterval = interval, TickLimit = limit };
    }
}
