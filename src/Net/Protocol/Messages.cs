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
}

public abstract record NetMessage;

/// <summary>Client to host, first message on a new connection. <see cref="SimBuild"/> identifies the simulation code.</summary>
public sealed record HelloMessage(int ProtocolVersion, string ContentFingerprint, string SimBuild, string Name) : NetMessage;

/// <summary>Host to client: refused, with a reason shown to the player.</summary>
public sealed record RejectMessage(string Reason) : NetMessage;

/// <summary>Host to client: the match and the seat of the receiver. Tick 0 starts on receipt.</summary>
public sealed record StartMessage(int Seat, NetMatch Match) : NetMessage;

/// <summary>Commands of one seat for one tick, possibly empty. <see cref="Commands"/> is Command.Serialize output.</summary>
public sealed record InputMessage(int Seat, int Tick, byte[] Commands) : NetMessage;

/// <summary>State hash of a seat after <see cref="Tick"/> ticks.</summary>
public sealed record HashMessage(int Seat, int Tick, ulong Hash) : NetMessage;

/// <summary>Host to all: the seat is gone. Its players resign at FromTick and send nothing after.</summary>
public sealed record SeatLeftMessage(int Seat, int FromTick) : NetMessage;

public sealed record PingMessage(long SentMs) : NetMessage;

public sealed record PongMessage(long SentMs) : NetMessage;
