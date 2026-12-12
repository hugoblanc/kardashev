using System.Collections.Generic;
using System.IO;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Lobby;

public enum ClientLobbyState { Connecting, WaitingForStart, Started, Rejected, Lost }

/// <summary>
/// Client side of the handshake: says hello with its protocol version and content fingerprint,
/// then waits for the host's match or refusal. <see cref="Rejoin"/> takes a seat back after a drop instead.
/// </summary>
public sealed class ClientLobby
{
    private readonly ITransport _transport;
    private readonly NetMessage _hello;
    private readonly int? _rejoinSeat;
    private ResumeMessage? _resume;
    private ChunkReceiver? _history;
    private string? _nation;

    public ClientLobby(ITransport transport, GameContent content, string name,
                       int protocolVersion = MessageCodec.ProtocolVersion, string? simBuild = null)
    {
        _transport = transport;
        _hello = new HelloMessage(protocolVersion, ContentFingerprint.Compute(content), simBuild ?? SimBuild.Current, name);
    }

    private ClientLobby(ITransport transport, RejoinMessage rejoin)
    {
        _transport = transport;
        _hello = rejoin;
        _rejoinSeat = rejoin.Seat;
    }

    /// <summary>Asks the host for <paramref name="seat"/> back, proving it with the token the match started with.</summary>
    public static ClientLobby Rejoin(ITransport transport, GameContent content, int seat, ulong token) =>
        new(transport, new RejoinMessage(MessageCodec.ProtocolVersion, ContentFingerprint.Compute(content), SimBuild.Current, seat, token));

    public ClientLobbyState State { get; private set; } = ClientLobbyState.Connecting;
    /// <summary>Why the host refused us, in French for the player.</summary>
    public string? RejectReason { get; private set; }
    public LobbyResult? Result { get; private set; }
    /// <summary>The host's description of the match being prepared (players, map), shown while waiting.</summary>
    public string? HostInfo { get; private set; }
    /// <summary>Bytes of history received so far and expected, while a resumed match downloads; (0, 0) otherwise.</summary>
    public (long Received, int Total) HistoryProgress { get; private set; }

    /// <summary>The nation this guest wants to play, or null to let the host give one: sent once connected, and at each change.</summary>
    public void SetNation(string? nation)
    {
        if (_rejoinSeat != null || nation == _nation) return;
        _nation = nation;
        if (State == ClientLobbyState.WaitingForStart) SendNation();
    }

    private void SendNation() => _transport.Send(Peers.Host, MessageCodec.Encode(new LobbyChoiceMessage(_nation ?? "")));

    public void Poll()
    {
        // Stops right after Start: what follows belongs to the lockstep session.
        while (State is ClientLobbyState.Connecting or ClientLobbyState.WaitingForStart && _transport.TryReceive(out var e))
        {
            switch (e.Kind)
            {
                case TransportEventKind.Connected:
                    _transport.Send(Peers.Host, MessageCodec.Encode(_hello));
                    if (_nation != null) SendNation();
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
                    if (message == null && e.Data.Length > 0 && e.Data[0] is (byte)MessageType.Start or (byte)MessageType.Resume or (byte)MessageType.Chunk) RefuseMatch();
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
            case LobbyInfoMessage m:
                HostInfo = MessageLimits.TrimText(m.Text, MessageLimits.MaxInfoLength);
                break;
            case StartMessage m when _rejoinSeat != null || _resume != null || !IsValid(m.Match, m.Seat):
                RefuseMatch();
                break;
            case StartMessage m:
                Result = new LobbyResult(m.Match, m.Seat, _transport, new Dictionary<int, int> { [Peers.Host] = 0 })
                {
                    Tokens = new Dictionary<int, ulong> { [m.Seat] = m.Token },
                };
                State = ClientLobbyState.Started;
                break;
            case ResumeMessage m when _resume != null || !IsValid(m.Match, m.Seat) || (_rejoinSeat is int seat && seat != m.Seat) || m.HistoryBytes <= 0:
                RefuseMatch();
                break;
            case ResumeMessage m:
                _resume = m;
                try { _history = new ChunkReceiver(m.HistoryBytes, ResumeData.MaxBytes); }
                catch (InvalidDataException) { RefuseMatch(); break; }
                HistoryProgress = (0, m.HistoryBytes);
                break;
            case ChunkMessage m when _history != null:
                OnHistoryChunk(m.Data);
                break;
        }
    }

    private void OnHistoryChunk(byte[] data)
    {
        if (!_history!.Add(data)) { RefuseMatch(); return; }
        HistoryProgress = (HistoryProgress.Received + data.Length, HistoryProgress.Total);
        if (!_history.IsComplete) return;
        var m = _resume!;
        ResumeData resume;
        try { resume = ResumeData.Decode(_history.ToArray(), m.Match.SeatCount); }
        catch (InvalidDataException) { RefuseMatch("L'hôte a envoyé un historique de partie illisible."); return; }
        _history = null;
        Result = new LobbyResult(m.Match, m.Seat, _transport, new Dictionary<int, int> { [Peers.Host] = 0 })
        {
            Tokens = new Dictionary<int, ulong> { [m.Seat] = m.Token },
            Resume = resume,
        };
        State = ClientLobbyState.Started;
    }

    private void RefuseMatch(string reason = "L'hôte a envoyé une partie invalide.")
    {
        RejectReason = reason;
        State = ClientLobbyState.Rejected;
        // The host already started and waits for this seat: leaving lets it drop the seat instead of hanging.
        _transport.Disconnect(Peers.Host);
    }

    private static bool IsValid(NetMatch match, int seat)
    {
        try { match.Validate(); }
        catch (System.ArgumentException) { return false; }
        return seat > 0 && seat < match.SeatCount;
    }
}
