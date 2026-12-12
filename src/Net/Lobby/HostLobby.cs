using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Lobby;

/// <summary>What a client must match to play with this host: checked at hello and again at every reconnection.</summary>
public sealed record SessionIdentity(int ProtocolVersion, string ContentFingerprint, string SimBuild)
{
    /// <summary>The refusal for a peer announcing these values, in French for the player, or null when they match.</summary>
    public string? Mismatch(int protocolVersion, string fingerprint, string simBuild) =>
        protocolVersion != ProtocolVersion ? $"Version du protocole différente (hôte {ProtocolVersion}, vous {protocolVersion}). Les deux joueurs doivent avoir la même version du jeu."
        : simBuild != SimBuild ? $"Version du jeu différente : version {SimBuild} de l'hôte, vous avez {MessageLimits.TrimText(simBuild, 64)}. Les deux joueurs doivent avoir la même version du jeu (le menu propose la mise à jour quand il y en a une)."
        : fingerprint != ContentFingerprint ? $"Contenu du jeu différent (hôte {Short(ContentFingerprint)}, vous {Short(fingerprint)}). Les deux joueurs doivent avoir la même version du jeu."
        : null;

    private static string Short(string s) => s.Length > 12 ? s[..12] : s;
}

/// <summary>What a lobby hands to <see cref="Lockstep.LockstepSession.FromLobby"/>.</summary>
public sealed record LobbyResult(NetMatch Match, int LocalSeat, ITransport Transport, IReadOnlyDictionary<int, int> SeatByPeer)
{
    /// <summary>Secret of each seat for reconnections. The host holds every seat's; a client only its own.</summary>
    public IReadOnlyDictionary<int, ulong> Tokens { get; init; } = new Dictionary<int, ulong>();
    /// <summary>The match starts at <see cref="ResumeData.Tick"/> instead of 0: rebuild the state from its history first.</summary>
    public ResumeData? Resume { get; init; }
    /// <summary>Host only: what a reconnecting client must match.</summary>
    public SessionIdentity? Identity { get; init; }
    /// <summary>Player names by seat, as the host knows them (the host's own name is not included).</summary>
    public IReadOnlyDictionary<int, string> Names { get; init; } = new Dictionary<int, string>();
}

/// <summary>A client accepted by the host, seated in order of arrival, with the nation it chose (null: the host gives it one).</summary>
public sealed record LobbyGuest(int Peer, int Seat, string Name, string? Nation = null);

/// <summary>
/// Host side of the handshake: checks each client's protocol version and content fingerprint,
/// seats the accepted ones, then sends everyone the match.
/// </summary>
public sealed class HostLobby
{
    private readonly ITransport _transport;
    private readonly SessionIdentity _identity;
    private readonly int _maxGuests;
    private readonly GameContent _content;
    private readonly List<LobbyGuest> _guests = new();
    /// <summary>Connected peers and when they connected, in milliseconds of <see cref="_clockMs"/>.</summary>
    private readonly Dictionary<int, long> _connected = new();
    private readonly Func<long> _clockMs;
    /// <summary>A connection that has not said hello by then is closed: silent sockets cannot fill the host.</summary>
    public const int HelloTimeoutMs = 10_000;
    private bool _started;
    private string? _info;

    public HostLobby(ITransport transport, GameContent content, int maxGuests = 15,
                     int protocolVersion = MessageCodec.ProtocolVersion, string? simBuild = null, Func<long>? clockMs = null)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        _clockMs = clockMs ?? (() => watch.ElapsedMilliseconds);
        _transport = transport;
        _identity = new SessionIdentity(protocolVersion, ContentFingerprint.Compute(content), simBuild ?? SimBuild.Current);
        _maxGuests = maxGuests;
        _content = content;
    }

    public IReadOnlyList<LobbyGuest> Guests => _guests;
    /// <summary>Last refusal, for the host's UI and logs.</summary>
    public string? LastRejection { get; private set; }

    public void Poll()
    {
        while (!_started && _transport.TryReceive(out var e))
        {
            switch (e.Kind)
            {
                case TransportEventKind.Connected: _connected[e.Peer] = _clockMs(); break;
                case TransportEventKind.Disconnected: OnLeft(e.Peer); break;
                case TransportEventKind.Data when e.Data.Length > MessageLimits.MaxMessageBytes: Refuse(e.Peer, $"pair {e.Peer}", MessageLimits.TooLarge(e.Data.Length)); break;
                case TransportEventKind.Data:
                    switch (MessageCodec.TryDecode(e.Data))
                    {
                        case HelloMessage hello: OnHello(e.Peer, hello); break;
                        case LobbyChoiceMessage choice: OnChoice(e.Peer, choice); break;
                        case RejoinMessage: Refuse(e.Peer, $"pair {e.Peer}", "Aucune partie en cours à rejoindre : l'hôte est encore dans le salon. Choisissez « Rejoindre une partie »."); break;
                    }
                    break;
            }
        }
        if (!_started) CloseSilentPeers();
    }

    private void CloseSilentPeers()
    {
        long now = _clockMs();
        foreach (var (peer, since) in _connected.ToList())
        {
            if (now - since <= HelloTimeoutMs || _guests.Any(g => g.Peer == peer)) continue;
            _connected.Remove(peer);
            _transport.Disconnect(peer);
        }
    }

    /// <summary>Text shown to every guest while they wait (players, map, rules). Sent now and to each newcomer.</summary>
    public void SetInfo(string text)
    {
        _info = MessageLimits.TrimText(text, MessageLimits.MaxInfoLength);
        foreach (var g in _guests) _transport.Send(g.Peer, MessageCodec.Encode(new LobbyInfoMessage(_info)));
    }

    /// <summary>
    /// Sends the match to every guest. The match must have one seat per guest plus the host.
    /// The host starts its session right after; each client starts on receipt.
    /// With <paramref name="resume"/>, the match goes on from a saved tick: every guest gets the history first.
    /// </summary>
    public LobbyResult Start(NetMatch match, ResumeData? resume = null)
    {
        match.Validate();
        if (match.SeatCount != _guests.Count + 1)
            throw new InvalidOperationException($"Match has {match.SeatCount} seats but {_guests.Count} guests are seated.");
        byte[]? history = resume?.Encode();
        if (history != null && history.Length > ResumeData.MaxBytes) throw new InvalidOperationException("History too large to send.");
        _started = true;
        var tokens = new Dictionary<int, ulong>();
        for (int seat = 1; seat < match.SeatCount; seat++) tokens[seat] = NewToken();
        foreach (var g in _guests)
        {
            if (history == null)
            {
                _transport.Send(g.Peer, MessageCodec.Encode(new StartMessage(g.Seat, match, tokens[g.Seat])));
                continue;
            }
            _transport.Send(g.Peer, MessageCodec.Encode(new ResumeMessage(g.Seat, match, tokens[g.Seat], history.Length)));
            foreach (var chunk in Chunks.Encode(history)) _transport.Send(g.Peer, chunk);
        }
        // Connected but never said hello: the session would not know them, close them now.
        foreach (int peer in _connected.Keys.Where(p => _guests.All(g => g.Peer != p)).ToList()) _transport.Disconnect(peer);
        return new LobbyResult(match, 0, _transport, _guests.ToDictionary(g => g.Peer, g => g.Seat))
        {
            Tokens = tokens, Resume = resume, Identity = _identity,
            Names = _guests.ToDictionary(g => g.Seat, g => g.Name),
        };
    }

    /// <summary>A random seat secret. Never 0, which a forged message would try first.</summary>
    internal static ulong NewToken()
    {
        ulong token;
        do token = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)); while (token == 0);
        return token;
    }

    private void OnHello(int peer, HelloMessage hello)
    {
        if (!_connected.ContainsKey(peer) || _guests.Any(g => g.Peer == peer)) return;
        string? reason = _identity.Mismatch(hello.ProtocolVersion, hello.ContentFingerprint, hello.SimBuild)
            ?? (_guests.Count >= _maxGuests ? "La partie est complète." : null);
        string name = MessageLimits.TrimText(hello.Name, MessageLimits.MaxNameLength);
        if (reason != null) { Refuse(peer, name, reason); return; }
        _guests.Add(new LobbyGuest(peer, NextFreeSeat(), name));
        if (_info != null) _transport.Send(peer, MessageCodec.Encode(new LobbyInfoMessage(_info)));
    }

    /// <summary>A seated guest's nation: one of the content, or none (an unknown key is a buggy or newer peer: the host chooses).</summary>
    private void OnChoice(int peer, LobbyChoiceMessage choice)
    {
        int i = _guests.FindIndex(g => g.Peer == peer);
        if (i < 0) return;
        _guests[i] = _guests[i] with { Nation = _content.Nations.Contains(choice.Nation) ? choice.Nation : null };
    }

    private void Refuse(int peer, string name, string reason)
    {
        LastRejection = $"{name}: {reason}";
        _transport.Send(peer, MessageCodec.Encode(new RejectMessage(reason)));
        _transport.Disconnect(peer);
    }

    private void OnLeft(int peer)
    {
        _connected.Remove(peer);
        // Seats stay 1..n in order of arrival, so a match built from the guest count always fits.
        if (_guests.RemoveAll(g => g.Peer == peer) > 0)
            for (int i = 0; i < _guests.Count; i++) _guests[i] = _guests[i] with { Seat = i + 1 };
    }

    private int NextFreeSeat()
    {
        int seat = 1;
        while (_guests.Any(g => g.Seat == seat)) seat++;
        return seat;
    }
}
