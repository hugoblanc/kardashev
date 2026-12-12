namespace Kardashev.Net.Protocol;

public enum MessageType : byte
{
    Hello = 1,
    Reject = 2,
    Start = 3,
    Input = 4,
    Hash = 5,
    SeatLeft = 6,
    Ping = 7,
    Pong = 8,
    Rejoin = 9,
    Resume = 10,
    Chunk = 11,
    LobbyInfo = 12,
    Dump = 13,
    LobbyChoice = 14,
}

public abstract record NetMessage;

/// <summary>Client to host, first message on a new connection. <see cref="SimBuild"/> identifies the simulation code.</summary>
public sealed record HelloMessage(int ProtocolVersion, string ContentFingerprint, string SimBuild, string Name) : NetMessage;

/// <summary>Host to client: refused, with a reason shown to the player.</summary>
public sealed record RejectMessage(string Reason) : NetMessage;

/// <summary>
/// Host to client: the match and the seat of the receiver. Tick 0 starts on receipt.
/// <see cref="Token"/> is the seat's secret: presenting it later lets the same player take the seat back after a drop.
/// </summary>
public sealed record StartMessage(int Seat, NetMatch Match, ulong Token) : NetMessage;

/// <summary>Commands of one seat for one tick, possibly empty. <see cref="Commands"/> is Command.Serialize output.</summary>
public sealed record InputMessage(int Seat, int Tick, byte[] Commands) : NetMessage;

/// <summary>State hash of a seat after <see cref="Tick"/> ticks.</summary>
public sealed record HashMessage(int Seat, int Tick, ulong Hash) : NetMessage;

/// <summary>Host to all: the seat is gone. Its players resign at FromTick and send nothing after.</summary>
public sealed record SeatLeftMessage(int Seat, int FromTick) : NetMessage;

public sealed record PingMessage(long SentMs) : NetMessage;

public sealed record PongMessage(long SentMs) : NetMessage;

/// <summary>Client to host, first message of a reconnection: the same checks as <see cref="HelloMessage"/>, plus the seat and its token.</summary>
public sealed record RejoinMessage(int ProtocolVersion, string ContentFingerprint, string SimBuild, int Seat, ulong Token) : NetMessage;

/// <summary>
/// Host to client: the match goes on from a tick other than 0 (a reconnection, or a match resumed from a save).
/// <see cref="HistoryBytes"/> bytes of compressed <see cref="Lockstep.ResumeData"/> follow in <see cref="ChunkMessage"/>s.
/// </summary>
public sealed record ResumeMessage(int Seat, NetMatch Match, ulong Token, int HistoryBytes) : NetMessage;

/// <summary>A piece of a large payload that would not fit in one message (history, state dump).</summary>
public sealed record ChunkMessage(byte[] Data) : NetMessage;

/// <summary>Host to the guests waiting in the lobby: who is there and what will be played, as text for the screen.</summary>
public sealed record LobbyInfoMessage(string Text) : NetMessage;

/// <summary>
/// Guest to host while waiting in the lobby, after its hello and again at each change: the nation it wants to play.
/// Empty: the host gives it one. The host keeps only a nation of its content.
/// </summary>
public sealed record LobbyChoiceMessage(string Nation) : NetMessage;

/// <summary>
/// After a desync, a seat's text dump of its state at <see cref="Tick"/>, sent in <see cref="TotalBytes"/> bytes of
/// following chunks, so that every machine holds both sides for the diff.
/// </summary>
public sealed record DumpMessage(int Seat, int Tick, int TotalBytes) : NetMessage;
