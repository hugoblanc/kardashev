using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Kardashev.Net.Relay;

/// <summary>
/// First byte of every WebSocket message between a game and the online server (src/Server).
/// The server relays the game's own messages (Protocol/) untouched and never reads them: it only knows rooms and peers.
/// </summary>
public enum RelayOp : byte
{
    /// <summary>Game to server, first message of a host: opens a room, or takes back its own room after a drop.</summary>
    Host = 1,
    /// <summary>Game to server, first message of a guest: enters a room.</summary>
    Join = 2,
    /// <summary>Server to host: the room is open, with its id.</summary>
    Hosted = 3,
    /// <summary>Server to guest: in the room, the host now sees this connection.</summary>
    Joined = 4,
    /// <summary>Server to game: refused, with a reason in French; the server closes right after.</summary>
    Refused = 5,
    /// <summary>Host to server: what the list of open games shows about this room.</summary>
    Announce = 6,
    /// <summary>Host to server: a game message for one guest.</summary>
    ToPeer = 10,
    /// <summary>Host to server: close this guest's connection once what was sent to it is delivered.</summary>
    Kick = 11,
    /// <summary>Server to host: a game message from one guest.</summary>
    FromPeer = 12,
    /// <summary>Server to host: a guest entered the room.</summary>
    PeerJoined = 13,
    /// <summary>Server to host: a guest left the room.</summary>
    PeerLeft = 14,
    /// <summary>Guest to server and back: a game message to or from the host.</summary>
    Data = 20,
}

/// <summary>What a game must match to share a room: the same checks as the lobby's <see cref="Lobby.SessionIdentity"/>.</summary>
public sealed record RelayIdentity(int ProtocolVersion, string ContentFingerprint, string SimBuild)
{
    public static RelayIdentity Of(Sim.Content.GameContent content) =>
        new(Protocol.MessageCodec.ProtocolVersion, Net.ContentFingerprint.Compute(content), Net.SimBuild.Current);

    /// <summary>The refusal, in French for the player, when a game with <paramref name="other"/> wants to play with this room's host.</summary>
    public string? Mismatch(RelayIdentity other) =>
        new Lobby.SessionIdentity(ProtocolVersion, ContentFingerprint, SimBuild).Mismatch(other.ProtocolVersion, other.ContentFingerprint, other.SimBuild);
}

/// <summary>How the humans of an open game play, as the list shows it.</summary>
public enum RoomMode : byte { FreeForAll = 0, TogetherVsAi = 1, Teams = 2 }

/// <summary>What the host tells the list of open games. <see cref="Open"/> false (match started) takes the room off the list.</summary>
public sealed record RoomAnnouncement(string HostName, int Taken, int Capacity, RoomMode Mode, string Map, int MaxAge, bool Open);

/// <summary>One open game of the server's list (GET /v1/rooms), as JSON. Never an address: only what the host typed and chose.</summary>
public sealed record RoomInfo(
    string Id, string HostName, int Taken, int Capacity, RoomMode Mode, string Map, int MaxAge,
    int ProtocolVersion, string SimBuild, string ContentFingerprint)
{
    public RelayIdentity Identity => new(ProtocolVersion, ContentFingerprint, SimBuild);
}

[JsonSerializable(typeof(RoomInfo[]))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
public sealed partial class RelayJson : JsonSerializerContext;

/// <summary>A decoded first message of a connection: <see cref="RelayOp.Host"/> or <see cref="RelayOp.Join"/>.</summary>
/// <param name="RoomId">Join: the room. Host: the room to take back (a drop, a resumed save), or empty for a new one.</param>
/// <param name="HostKey">Host only: proves the room is this host's when it takes it back.</param>
public sealed record RelayHello(RelayOp Op, int RelayVersion, RelayIdentity Identity, string RoomId, byte[] HostKey);

/// <summary>
/// Encoding of the relay's own messages, little endian. Every decode returns null on garbage: the server is on the
/// Internet and must not throw on what a stranger sends.
/// </summary>
public static class RelayProtocol
{
    /// <summary>Bump on any change of this encoding. A game of another version is refused with a clear message.</summary>
    public const int Version = 1;
    /// <summary>Path of the WebSocket on the server.</summary>
    public const string WebSocketPath = "/v1/relay";
    public const string RoomsPath = "/v1/rooms";
    /// <summary>
    /// Largest WebSocket message, header included. The game's own frames are at most 1 MB (FramedConnection.MaxFrameBytes);
    /// in practice history chunks are 64 KB and lockstep messages far less.
    /// </summary>
    public const int MaxMessageBytes = 1024 * 1024 + 16;
    public const int HostKeyBytes = 16;
    /// <summary>Room ids: never shown to the player, long enough that nobody finds a room that is not listed.</summary>
    public const int RoomIdLength = 16;
    private const string IdAlphabet = "abcdefghijkmnpqrstuvwxyz23456789";
    private const int MaxText = 255;

    public static string NewRoomId() => RoomIdFor(NewHostKey());

    /// <summary>
    /// A room's id is derived from its host's key: the id is public while the game is listed, the key never leaves the
    /// host, so nobody can open a room under an id that is not theirs, and a resumed save still gets its id back.
    /// </summary>
    public static string RoomIdFor(ReadOnlySpan<byte> hostKey)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(hostKey, hash);
        Span<char> id = stackalloc char[RoomIdLength];
        for (int i = 0; i < id.Length; i++) id[i] = IdAlphabet[hash[i] % IdAlphabet.Length];
        return new string(id);
    }

    public static bool IsValidRoomId(string id) => id.Length == RoomIdLength && id.AsSpan().IndexOfAnyExcept(IdAlphabet) < 0;

    public static byte[] NewHostKey() => RandomNumberGenerator.GetBytes(HostKeyBytes);

    public static byte[] EncodeHello(RelayHello h)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8);
        w.Write((byte)h.Op);
        w.Write((ushort)h.RelayVersion);
        w.Write(h.Identity.ProtocolVersion);
        WriteText(w, h.Identity.ContentFingerprint);
        WriteText(w, h.Identity.SimBuild);
        WriteText(w, h.RoomId);
        if (h.Op == RelayOp.Host) w.Write(h.HostKey);
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>
    /// Null for garbage. Only the op and the relay version are read when the version differs, so that a newer game
    /// still gets a readable refusal from an older server.
    /// </summary>
    public static RelayHello? TryDecodeHello(ReadOnlySpan<byte> data)
    {
        if (data.Length < 3 || (RelayOp)data[0] is not (RelayOp.Host or RelayOp.Join)) return null;
        var op = (RelayOp)data[0];
        int version = BinaryPrimitives.ReadUInt16LittleEndian(data[1..]);
        var empty = new RelayIdentity(0, "", "");
        if (version != Version) return new RelayHello(op, version, empty, "", []);
        var r = new SpanReader(data[3..]);
        if (!r.Int32(out int protocol) || !r.Text(out var fingerprint) || !r.Text(out var build) || !r.Text(out var room)) return null;
        byte[] key = [];
        if (op == RelayOp.Host && !r.Bytes(HostKeyBytes, out key)) return null;
        if (!r.AtEnd) return null;
        return new RelayHello(op, version, new RelayIdentity(protocol, fingerprint, build), room, key);
    }

    public static byte[] EncodeAnnouncement(RoomAnnouncement a)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8);
        w.Write((byte)RelayOp.Announce);
        WriteText(w, Protocol.MessageLimits.TrimText(a.HostName, Protocol.MessageLimits.MaxNameLength));
        w.Write((byte)Math.Clamp(a.Taken, 0, 255));
        w.Write((byte)Math.Clamp(a.Capacity, 0, 255));
        w.Write((byte)a.Mode);
        WriteText(w, Protocol.MessageLimits.TrimText(a.Map, 24));
        w.Write((byte)Math.Clamp(a.MaxAge, 0, 255));
        w.Write(a.Open);
        w.Flush();
        return ms.ToArray();
    }

    public static RoomAnnouncement? TryDecodeAnnouncement(ReadOnlySpan<byte> data)
    {
        if (data.Length < 1 || (RelayOp)data[0] != RelayOp.Announce) return null;
        var r = new SpanReader(data[1..]);
        if (!r.Text(out var name) || !r.Byte(out byte taken) || !r.Byte(out byte capacity) || !r.Byte(out byte mode)
            || !r.Text(out var map) || !r.Byte(out byte age) || !r.Byte(out byte open) || !r.AtEnd) return null;
        if (!Enum.IsDefined((RoomMode)mode) || open > 1) return null;
        return new RoomAnnouncement(name, taken, capacity, (RoomMode)mode, map, age, open == 1);
    }

    /// <summary>A message made of an op, an optional int32 and a payload (Hosted, Refused, ToPeer, FromPeer, Kick, PeerJoined, PeerLeft, Data).</summary>
    public static byte[] Frame(RelayOp op, int? peer, ReadOnlySpan<byte> payload)
    {
        int header = 1 + (peer.HasValue ? 4 : 0);
        var data = new byte[header + payload.Length];
        data[0] = (byte)op;
        if (peer is int p) BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(1), p);
        payload.CopyTo(data.AsSpan(header));
        return data;
    }

    public static byte[] TextFrame(RelayOp op, string text) =>
        Frame(op, null, Encoding.UTF8.GetBytes(Protocol.MessageLimits.TrimText(text, Protocol.MessageLimits.MaxReasonLength)));

    public static string ReadText(ReadOnlySpan<byte> payload) =>
        Protocol.MessageLimits.TrimText(Encoding.UTF8.GetString(payload[..Math.Min(payload.Length, 4 * Protocol.MessageLimits.MaxReasonLength)]), Protocol.MessageLimits.MaxReasonLength);

    /// <summary>Reads the peer of a message carrying one, or -1 when it is too short.</summary>
    public static int Peer(ReadOnlySpan<byte> data) => data.Length >= 5 ? BinaryPrimitives.ReadInt32LittleEndian(data[1..]) : -1;

    private static void WriteText(BinaryWriter w, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > MaxText) throw new ArgumentException("Text too long for the relay protocol.");
        w.Write((byte)bytes.Length);
        w.Write(bytes);
    }

    private ref struct SpanReader(ReadOnlySpan<byte> data)
    {
        private ReadOnlySpan<byte> _rest = data;
        public readonly bool AtEnd => _rest.IsEmpty;

        public bool Byte(out byte value)
        {
            value = 0;
            if (_rest.IsEmpty) return false;
            value = _rest[0];
            _rest = _rest[1..];
            return true;
        }

        public bool Int32(out int value)
        {
            value = 0;
            if (_rest.Length < 4) return false;
            value = BinaryPrimitives.ReadInt32LittleEndian(_rest);
            _rest = _rest[4..];
            return true;
        }

        public bool Bytes(int count, out byte[] value)
        {
            value = [];
            if (_rest.Length < count) return false;
            value = _rest[..count].ToArray();
            _rest = _rest[count..];
            return true;
        }

        public bool Text(out string value)
        {
            value = "";
            if (!Byte(out byte length) || _rest.Length < length) return false;
            try { value = new UTF8Encoding(false, true).GetString(_rest[..length]); }
            catch (ArgumentException) { return false; }
            _rest = _rest[length..];
            return true;
        }
    }
}
