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
    /// <remarks>7: seat tokens in Start, reconnection (Rejoin, Resume, Chunk), lobby text, state dumps after a desync. 8: a state snapshot in the resume data. 9: a per-seat gathering bonus in the match setup (Extreme level). 10: a guest's nation chosen in the lobby (LobbyChoice). 11: cancelling a construction site and production in a loop (CancelBuild, SetProductionLoop, M14). 12: neutral objectives of the Earth in the state and the snapshot (M18). 13: walls and gates, the BuildLine command and a gate's open time in the snapshot (M2). 14: the AI programme (SetAiPolicy, its state in the snapshot). 15: the Siphon stellaire (SiphonStar, the siphons in the state and the snapshot, lot 6e). 16: the drift of an unbridled AI (its risk in the snapshot, rogue owners below -1).</remarks>
    public const int ProtocolVersion = 16;

    /// <summary>Largest piece of a chunked payload: well under <see cref="MessageLimits.MaxMessageBytes"/>.</summary>
    public const int ChunkBytes = 64 * 1024;

    private const int MaxBlobBytes = 16 * 1024 * 1024;

    public static byte[] Encode(NetMessage message)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8);
        switch (message)
        {
            case HelloMessage m: w.Write((byte)MessageType.Hello); w.Write(m.ProtocolVersion); w.Write(m.ContentFingerprint); w.Write(m.SimBuild); w.Write(m.Name); break;
            case RejectMessage m: w.Write((byte)MessageType.Reject); w.Write(m.Reason); break;
            case StartMessage m: w.Write((byte)MessageType.Start); w.Write((byte)m.Seat); WriteMatch(w, m.Match); w.Write(m.Token); break;
            case InputMessage m: w.Write((byte)MessageType.Input); w.Write((byte)m.Seat); w.Write(m.Tick); w.Write(m.Commands.Length); w.Write(m.Commands); break;
            case HashMessage m: w.Write((byte)MessageType.Hash); w.Write((byte)m.Seat); w.Write(m.Tick); w.Write(m.Hash); break;
            case SeatLeftMessage m: w.Write((byte)MessageType.SeatLeft); w.Write((byte)m.Seat); w.Write(m.FromTick); break;
            case PingMessage m: w.Write((byte)MessageType.Ping); w.Write(m.SentMs); break;
            case PongMessage m: w.Write((byte)MessageType.Pong); w.Write(m.SentMs); break;
            case RejoinMessage m: w.Write((byte)MessageType.Rejoin); w.Write(m.ProtocolVersion); w.Write(m.ContentFingerprint); w.Write(m.SimBuild); w.Write((byte)m.Seat); w.Write(m.Token); break;
            case ResumeMessage m: w.Write((byte)MessageType.Resume); w.Write((byte)m.Seat); WriteMatch(w, m.Match); w.Write(m.Token); w.Write(m.HistoryBytes); break;
            case ChunkMessage m: w.Write((byte)MessageType.Chunk); w.Write(m.Data.Length); w.Write(m.Data); break;
            case LobbyInfoMessage m: w.Write((byte)MessageType.LobbyInfo); w.Write(m.Text); break;
            case DumpMessage m: w.Write((byte)MessageType.Dump); w.Write((byte)m.Seat); w.Write(m.Tick); w.Write(m.TotalBytes); break;
            case LobbyChoiceMessage m: w.Write((byte)MessageType.LobbyChoice); w.Write(m.Nation); break;
            default: throw new ArgumentException($"Unknown message {message.GetType().Name}");
        }
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Returns null for a malformed message instead of throwing: a peer must not crash on garbage.</summary>
    public static NetMessage? TryDecode(byte[] data)
    {
        // Any failure means garbage from a buggy or hostile peer; lengths are bounded so nothing big is allocated.
        try { return Decode(data); }
        catch (Exception) { return null; }
    }

    private static NetMessage? Decode(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
        return (MessageType)r.ReadByte() switch
        {
            MessageType.Hello => new HelloMessage(r.ReadInt32(), ReadText(r), ReadText(r), ReadText(r)),
            MessageType.Reject => new RejectMessage(ReadText(r)),
            MessageType.Start => new StartMessage(r.ReadByte(), ReadMatch(r), r.ReadUInt64()),
            MessageType.Input => new InputMessage(r.ReadByte(), r.ReadInt32(), ReadBlob(r)),
            MessageType.Hash => new HashMessage(r.ReadByte(), r.ReadInt32(), r.ReadUInt64()),
            MessageType.SeatLeft => new SeatLeftMessage(r.ReadByte(), r.ReadInt32()),
            MessageType.Ping => new PingMessage(r.ReadInt64()),
            MessageType.Pong => new PongMessage(r.ReadInt64()),
            MessageType.Rejoin => new RejoinMessage(r.ReadInt32(), ReadText(r), ReadText(r), r.ReadByte(), r.ReadUInt64()),
            MessageType.Resume => new ResumeMessage(r.ReadByte(), ReadMatch(r), r.ReadUInt64(), r.ReadInt32()),
            MessageType.Chunk => new ChunkMessage(ReadBlob(r)),
            MessageType.LobbyInfo => new LobbyInfoMessage(ReadText(r)),
            MessageType.Dump => new DumpMessage(r.ReadByte(), r.ReadInt32(), r.ReadInt32()),
            MessageType.LobbyChoice => new LobbyChoiceMessage(ReadText(r)),
            _ => null,
        };
    }

    /// <summary>A length-prefixed byte array whose length is checked against what the stream really holds.</summary>
    public static byte[] ReadBlob(BinaryReader r)
    {
        int length = r.ReadInt32();
        long remaining = r.BaseStream.CanSeek ? r.BaseStream.Length - r.BaseStream.Position : MaxBlobBytes;
        if (length < 0 || length > remaining || length > MaxBlobBytes) throw new InvalidDataException($"Bad length {length}.");
        return r.ReadBytes(length);
    }

    /// <summary>BinaryReader.ReadString with the same bound as <see cref="ReadBlob"/> on the announced length.</summary>
    public static string ReadText(BinaryReader r)
    {
        long start = r.BaseStream.Position;
        int length = r.Read7BitEncodedInt();
        if (length < 0 || length > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException($"Bad string length {length}.");
        r.BaseStream.Position = start;
        return r.ReadString();
    }

    public static void WriteSetup(BinaryWriter w, MatchSetup setup)
    {
        w.Write(setup.Seed);
        w.Write(setup.MapSize);
        w.Write((byte)setup.MapType);
        w.Write((byte)setup.StartingResources);
        w.Write(setup.PlanetaryVictory);
        w.Write(checked((byte)setup.MaxAge));
        w.Write((byte)setup.Players.Count);
        foreach (var p in setup.Players) { w.Write(p.Nation); w.Write(p.Team); w.Write(checked((byte)p.GatherBonusPercent)); }
        w.Write(setup.Scenario);
    }

    /// <param name="gatherBonus">False for replays written before the seats had a gathering bonus (format 6).</param>
    public static MatchSetup ReadSetup(BinaryReader r, bool gatherBonus = true)
    {
        ulong seed = r.ReadUInt64();
        int size = r.ReadInt32();
        var type = r.ReadByte();
        var resources = r.ReadByte();
        bool planetary = r.ReadBoolean();
        int maxAge = r.ReadByte();
        if (!System.Enum.IsDefined((MapType)type) || resources > (byte)ResourceLevel.High) throw new InvalidDataException($"Bad map type {type} or resource level {resources}.");
        int count = r.ReadByte();
        var players = new List<PlayerSetup>(count);
        for (int i = 0; i < count; i++)
        {
            var player = new PlayerSetup(ReadText(r), r.ReadInt32(), gatherBonus ? r.ReadByte() : 0);
            if (player.GatherBonusPercent > PlayerSetup.MaxGatherBonusPercent) throw new InvalidDataException($"Bad gathering bonus {player.GatherBonusPercent}.");
            players.Add(player);
        }
        string scenario = ReadText(r);
        if (Kardashev.Sim.Scenarios.ScenarioCatalog.Find(scenario) == null) throw new InvalidDataException($"Unknown scenario \"{scenario}\".");
        var setup = new MatchSetup
        {
            Seed = seed, MapSize = size, MapType = (MapType)type, StartingResources = (ResourceLevel)resources,
            PlanetaryVictory = planetary, MaxAge = maxAge, Players = players, Scenario = scenario,
        };
        try { setup.Validate(); }
        catch (ArgumentException e) { throw new InvalidDataException(e.Message); }
        return setup;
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
