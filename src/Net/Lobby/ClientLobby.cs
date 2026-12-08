using System.Collections.Generic;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Lobby;

public enum ClientLobbyState { Connecting, WaitingForStart, Started, Rejected, Lost }

/// <summary>
/// Client side of the handshake: says hello with its protocol version and content fingerprint,
/// then waits for the host's match or refusal.
/// </summary>
public sealed class ClientLobby
{
    private readonly ITransport _transport;
    private readonly HelloMessage _hello;

    public ClientLobby(ITransport transport, GameContent content, string name,
                       int protocolVersion = MessageCodec.ProtocolVersion, string? simBuild = null)
    {
        _transport = transport;
        _hello = new HelloMessage(protocolVersion, ContentFingerprint.Compute(content), simBuild ?? SimBuild.Current, name);
    }

    public ClientLobbyState State { get; private set; } = ClientLobbyState.Connecting;
    /// <summary>Why the host refused us, in French for the player.</summary>
    public string? RejectReason { get; private set; }
    public LobbyResult? Result { get; private set; }

    public void Poll()
    {
        // Stops right after Start: what follows belongs to the lockstep session.
        while (State is ClientLobbyState.Connecting or ClientLobbyState.WaitingForStart && _transport.TryReceive(out var e))
        {
            switch (e.Kind)
            {
                case TransportEventKind.Connected:
                    _transport.Send(Peers.Host, MessageCodec.Encode(_hello));
                    State = ClientLobbyState.WaitingForStart;
                    break;
                case TransportEventKind.Disconnected:
                    State = ClientLobbyState.Lost;
                    break;
                case TransportEventKind.Data when e.Data.Length > MessageLimits.MaxMessageBytes:
                    RefuseMatch($"L'hôte a envoyé un message trop grand ({e.Data.Length} octets).");
                    break;
                case TransportEventKind.Data:
                    var message = MessageCodec.TryDecode(e.Data);
                    // A start we cannot read (buggy or hostile host: same-build peers agree on every field) must end the wait, not hang it.
                    if (message == null && e.Data.Length > 0 && e.Data[0] == (byte)MessageType.Start) RefuseMatch();
                    else OnMessage(message);
                    break;
            }
        }
    }

    private void OnMessage(NetMessage? message)
    {
        switch (message)
        {
            case RejectMessage m:
                RejectReason = MessageLimits.TrimText(m.Reason, MessageLimits.MaxReasonLength);
                State = ClientLobbyState.Rejected;
                break;
            case StartMessage m when !IsValid(m):
                RefuseMatch();
                break;
            case StartMessage m:
                Result = new LobbyResult(m.Match, m.Seat, _transport, new Dictionary<int, int> { [Peers.Host] = 0 });
                State = ClientLobbyState.Started;
                break;
        }
    }

    private void RefuseMatch(string reason = "L'hôte a envoyé une partie invalide.")
    {
        RejectReason = reason;
        State = ClientLobbyState.Rejected;
        // The host already started and waits for this seat: leaving lets it drop the seat instead of hanging.
        _transport.Disconnect(Peers.Host);
    }

    private static bool IsValid(StartMessage m)
    {
        try { m.Match.Validate(); }
        catch (System.ArgumentException) { return false; }
        return m.Seat > 0 && m.Seat < m.Match.SeatCount;
    }
}
