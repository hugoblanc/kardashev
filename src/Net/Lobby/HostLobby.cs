using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Lobby;

/// <summary>What a lobby hands to <see cref="Lockstep.LockstepSession.FromLobby"/>.</summary>
public sealed record LobbyResult(NetMatch Match, int LocalSeat, ITransport Transport, IReadOnlyDictionary<int, int> SeatByPeer);

/// <summary>A client accepted by the host, seated in order of arrival.</summary>
public sealed record LobbyGuest(int Peer, int Seat, string Name);

/// <summary>
/// Host side of the handshake: checks each client's protocol version and content fingerprint,
/// seats the accepted ones, then sends everyone the match.
/// </summary>
public sealed class HostLobby
{
    private readonly ITransport _transport;
    private readonly string _fingerprint;
    private readonly int _protocolVersion;
    private readonly string _simBuild;
    private readonly int _maxGuests;
    private readonly List<LobbyGuest> _guests = new();
    private readonly HashSet<int> _connected = new();
    private bool _started;

    public HostLobby(ITransport transport, GameContent content, int maxGuests = 15,
                     int protocolVersion = MessageCodec.ProtocolVersion, string? simBuild = null)
    {
        _transport = transport;
        _fingerprint = ContentFingerprint.Compute(content);
        _maxGuests = maxGuests;
        _protocolVersion = protocolVersion;
        _simBuild = simBuild ?? SimBuild.Current;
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
                case TransportEventKind.Connected: _connected.Add(e.Peer); break;
                case TransportEventKind.Disconnected: OnLeft(e.Peer); break;
                case TransportEventKind.Data when e.Data.Length > MessageLimits.MaxMessageBytes: Refuse(e.Peer, $"pair {e.Peer}", MessageLimits.TooLarge(e.Data.Length)); break;
                case TransportEventKind.Data when MessageCodec.TryDecode(e.Data) is HelloMessage hello: OnHello(e.Peer, hello); break;
            }
        }
    }

    /// <summary>
    /// Sends the match to every guest. The match must have one seat per guest plus the host.
    /// The host starts its session right after; each client starts on receipt.
    /// </summary>
    public LobbyResult Start(NetMatch match)
    {
        match.Validate();
        if (match.SeatCount != _guests.Count + 1)
            throw new InvalidOperationException($"Match has {match.SeatCount} seats but {_guests.Count} guests are seated.");
        _started = true;
        foreach (var g in _guests) _transport.Send(g.Peer, MessageCodec.Encode(new StartMessage(g.Seat, match)));
        // Connected but never said hello: the session would not know them, close them now.
        foreach (int peer in _connected.Where(p => _guests.All(g => g.Peer != p)).ToList()) _transport.Disconnect(peer);
        return new LobbyResult(match, 0, _transport, _guests.ToDictionary(g => g.Peer, g => g.Seat));
    }

    private void OnHello(int peer, HelloMessage hello)
    {
        if (!_connected.Contains(peer) || _guests.Any(g => g.Peer == peer)) return;
        string? reason =
            hello.ProtocolVersion != _protocolVersion ? $"Version du protocole différente (hôte {_protocolVersion}, vous {hello.ProtocolVersion}). Mettez le jeu à jour."
            : hello.SimBuild != _simBuild ? $"Version du jeu différente (hôte {_simBuild}, vous {hello.SimBuild}). Les deux joueurs doivent avoir la même version du jeu."
            : hello.ContentFingerprint != _fingerprint ? $"Contenu du jeu différent (hôte {_fingerprint[..12]}, vous {Short(hello.ContentFingerprint)}). Les deux joueurs doivent avoir la même version du jeu."
            : _guests.Count >= _maxGuests ? "La partie est complète."
            : null;
        string name = MessageLimits.TrimText(hello.Name, MessageLimits.MaxNameLength);
        if (reason != null) Refuse(peer, name, reason);
        else _guests.Add(new LobbyGuest(peer, NextFreeSeat(), name));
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
        _guests.RemoveAll(g => g.Peer == peer);
    }

    private int NextFreeSeat()
    {
        int seat = 1;
        while (_guests.Any(g => g.Seat == seat)) seat++;
        return seat;
    }

    private static string Short(string s) => s.Length > 12 ? s[..12] : s;
}
