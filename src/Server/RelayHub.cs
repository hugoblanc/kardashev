using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using Kardashev.Net.Relay;
using Microsoft.Extensions.Logging;

namespace Kardashev.Server;

/// <summary>
/// The rooms and who is in them. A room is a host and its guests: the host's messages go to one guest at a time, a
/// guest's only to its host, never to another room. The game's messages are relayed as they are, never read.
/// One lock for everything: the server serves friends, not thousands of games.
/// </summary>
internal sealed class RelayHub
{
    internal sealed class Room(string id)
    {
        public string Id { get; } = id;
        public required RelayIdentity Identity { get; set; }
        public required byte[] Key { get; init; }
        public RelayPeer? Host { get; set; }
        public Dictionary<int, RelayPeer> Guests { get; } = new();
        public int NextPeer { get; set; } = 1;
        public RoomAnnouncement? Announcement { get; set; }
        /// <summary>The address that opened it: rooms are counted per address.</summary>
        public required IPAddress Owner { get; init; }
        public DateTimeOffset Created { get; init; }
        public DateTimeOffset HostAwaySince { get; set; }
        /// <summary>A guest came: when the host drops, the room is kept for it to come back with them.</summary>
        public bool HadGuest { get; set; }
    }

    private readonly object _lock = new();
    private readonly Dictionary<string, Room> _rooms = new(StringComparer.Ordinal);
    private readonly Dictionary<IPAddress, int> _connections = new();
    private readonly Dictionary<IPAddress, QueueBudget> _addressBudgets = new();
    private readonly Dictionary<IPAddress, TokenBucket> _listBuckets = new();
    private readonly Dictionary<IPAddress, TokenBucket> _joinFailures = new();
    private readonly RelayOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<RelayHub> _log;
    private int _total;

    public RelayHub(RelayOptions options, TimeProvider time, ILogger<RelayHub> log)
    {
        _options = options;
        _time = time;
        _log = log;
        Budget = new QueueBudget(options.MaxQueuedBytesTotal);
    }

    public RelayOptions Options => _options;
    public TimeProvider Time => _time;
    public QueueBudget Budget { get; }

    public (int Rooms, int Connections) Counts { get { lock (_lock) return (_rooms.Count, _total); } }

    // Connections ---------------------------------------------------------------------------------

    /// <summary>Counts a new connection, or refuses it (server or address at its limit).</summary>
    public bool TryAdmit(IPAddress address)
    {
        lock (_lock)
        {
            int mine = _connections.GetValueOrDefault(address);
            if (_total >= _options.MaxConnections || mine >= _options.MaxConnectionsPerAddress) return false;
            _connections[address] = mine + 1;
            if (mine == 0) _addressBudgets[address] = new QueueBudget(_options.MaxQueuedBytesPerAddress);
            _total++;
            return true;
        }
    }

    /// <summary>What the connections of an admitted address may have waiting to be sent, together.</summary>
    public QueueBudget AddressBudget(IPAddress address)
    {
        lock (_lock) return _addressBudgets[address];
    }

    /// <summary>The connection is over: out of its room, and no longer counted.</summary>
    public void Release(RelayPeer peer)
    {
        lock (_lock)
        {
            LeaveRoom(peer);
            Uncount(peer.Address);
        }
        peer.ReleaseQueue();
    }

    /// <summary>A connection counted by <see cref="TryAdmit"/> that never became a WebSocket.</summary>
    public void ReleaseUnaccepted(IPAddress address)
    {
        lock (_lock) Uncount(address);
    }

    private void Uncount(IPAddress address)
    {
        int left = _connections.GetValueOrDefault(address) - 1;
        if (left <= 0) { _connections.Remove(address); _addressBudgets.Remove(address); }
        else _connections[address] = left;
        _total--;
    }

    public bool AllowList(IPAddress address)
    {
        lock (_lock)
        {
            if (!_listBuckets.TryGetValue(address, out var bucket))
                _listBuckets[address] = bucket = new TokenBucket(_options.ListRequestsPerMinute / 60.0, 5, _time);
            return bucket.TryTake();
        }
    }

    // Rooms ---------------------------------------------------------------------------------------

    /// <summary>
    /// A host opens a room, or takes its own back with its key (a drop, a resumed save). The room's id is derived from
    /// the key, so a hello naming another id is refused. Answers Hosted or Refused.
    /// </summary>
    public void Host(RelayPeer peer, RelayHello hello)
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            string id = RelayProtocol.RoomIdFor(hello.HostKey);
            if (hello.RoomId.Length > 0 && hello.RoomId != id) { peer.Refuse("Identifiant de partie invalide."); return; }
            if (_rooms.TryGetValue(id, out var room))
            {
                if (!CryptographicOperations.FixedTimeEquals(room.Key, hello.HostKey)) { peer.Refuse("Cette partie appartient à un autre hôte."); return; }
                // The same host again, its previous connection perhaps still believed alive: the new one wins,
                // and the guests reconnect to it as after any drop of the host.
                if (room.Host != null) { var old = room.Host; DropHost(room, now); old.Abort(); }
                room.Identity = hello.Identity;
                _log.LogInformation("partie reprise par son hôte ({Rooms} parties)", _rooms.Count);
            }
            else
            {
                if (_rooms.Count >= _options.MaxRooms)
                {
                    _log.LogWarning("serveur plein : {Rooms} parties", _rooms.Count);
                    peer.Refuse("Le serveur est plein : réessayez dans quelques minutes.");
                    return;
                }
                if (_rooms.Values.Count(r => r.Owner.Equals(peer.Address)) >= _options.MaxRoomsPerAddress)
                {
                    peer.Refuse("Trop de parties ouvertes depuis votre connexion : fermez-en une, ou patientez deux minutes.");
                    return;
                }
                room = new Room(id) { Identity = hello.Identity, Key = hello.HostKey, Owner = peer.Address, Created = now };
                _rooms[id] = room;
                _log.LogInformation("partie ouverte ({Rooms} parties, {Connections} connexions)", _rooms.Count, _total);
            }
            room.Host = peer;
            peer.Room = room;
            peer.PeerId = 0;
            peer.SetMaxQueued(_options.MaxQueuedBytesToHost);
            peer.Enqueue(RelayProtocol.TextFrame(RelayOp.Hosted, room.Id));
        }
    }

    /// <summary>A guest enters a room. Answers Joined (and tells the host) or Refused.</summary>
    public void Join(RelayPeer peer, RelayHello hello)
    {
        lock (_lock)
        {
            if (!_rooms.TryGetValue(hello.RoomId, out var room))
            {
                if (!_joinFailures.TryGetValue(peer.Address, out var failures))
                    _joinFailures[peer.Address] = failures = new TokenBucket(_options.FailedJoinsPerMinute / 60.0, _options.FailedJoinsPerMinute, _time);
                peer.Refuse(failures.TryTake() ? "Cette partie n'existe plus sur le serveur." : "Trop d'essais : patientez une minute.");
                return;
            }
            string? reason = room.Host == null ? "L'hôte de cette partie s'est déconnecté du serveur."
                : room.Identity.Mismatch(hello.Identity)
                ?? (room.Guests.Count + 1 >= _options.MaxPlayersPerRoom ? "La partie est complète." : null);
            if (reason != null) { peer.Refuse(reason); return; }
            int id = room.NextPeer++;
            room.Guests[id] = peer;
            room.HadGuest = true;
            peer.Room = room;
            peer.PeerId = id;
            peer.SetMaxQueued(_options.MaxQueuedBytesToGuest);
            // Joined is queued before the host can learn of the guest, so it is always the guest's first message.
            peer.Enqueue([(byte)RelayOp.Joined]);
            room.Host!.Enqueue(RelayProtocol.Frame(RelayOp.PeerJoined, id, []));
        }
    }

    /// <summary>A message from a host or a guest, after its hello.</summary>
    public void Relay(RelayPeer from, byte[] message)
    {
        if (message.Length == 0) return;
        lock (_lock)
        {
            var room = from.Room;
            if (room == null) return;
            if (from.PeerId == 0 ? room.Host != from : !room.Guests.TryGetValue(from.PeerId, out var self) || self != from) return;
            if (from.PeerId != 0)
            {
                if (message[0] == (byte)RelayOp.Data) room.Host?.Enqueue(RelayProtocol.Frame(RelayOp.FromPeer, from.PeerId, message.AsSpan(1)));
                return;
            }
            switch ((RelayOp)message[0])
            {
                case RelayOp.ToPeer when room.Guests.TryGetValue(RelayProtocol.Peer(message), out var guest):
                    guest.Enqueue(RelayProtocol.Frame(RelayOp.Data, null, message.AsSpan(5)));
                    break;
                case RelayOp.Kick when room.Guests.TryGetValue(RelayProtocol.Peer(message), out var kicked):
                    kicked.CloseAfterFlush();
                    break;
                case RelayOp.Announce:
                    room.Announcement = RelayProtocol.TryDecodeAnnouncement(message) is { } a ? Clean(a) : null;
                    break;
            }
        }
    }

    /// <summary>The games waiting for players: host present, not started, not full. Newest first, bounded.</summary>
    public RoomInfo[] List()
    {
        lock (_lock)
        {
            return _rooms.Values
                .Where(r => r.Host != null && r.Announcement is { Open: true } a && a.Taken < a.Capacity && r.Guests.Count + 1 < _options.MaxPlayersPerRoom)
                .OrderByDescending(r => r.Created)
                .Take(_options.MaxListedRooms)
                .Select(r => new RoomInfo(r.Id, r.Announcement!.HostName, r.Announcement.Taken, r.Announcement.Capacity, r.Announcement.Mode,
                    r.Announcement.Map, r.Announcement.MaxAge, r.Identity.ProtocolVersion, Printable(r.Identity.SimBuild, 64), Printable(r.Identity.ContentFingerprint, 64)))
                .ToArray();
        }
    }

    /// <summary>
    /// Closes the rooms whose host did not come back. A room whose host is connected stays, however quiet: a lobby can
    /// wait and a match can be paused, and the rooms of one address are bounded anyway. Called every few seconds.
    /// </summary>
    public void Sweep()
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            foreach (var room in _rooms.Values.ToList())
            {
                if (room.Host != null || now - room.HostAwaySince <= TimeSpan.FromSeconds(_options.HostGraceSeconds)) continue;
                _rooms.Remove(room.Id);
                _log.LogInformation("partie fermée : hôte parti ({Rooms} parties)", _rooms.Count);
            }
            foreach (var (address, bucket) in _listBuckets.ToList()) if (bucket.IsFull) _listBuckets.Remove(address);
            foreach (var (address, bucket) in _joinFailures.ToList()) if (bucket.IsFull) _joinFailures.Remove(address);
        }
    }

    /// <summary>Tests: whether the room exists with its host connected.</summary>
    internal bool HasHost(string roomId)
    {
        lock (_lock) return _rooms.TryGetValue(roomId, out var r) && r.Host != null;
    }

    /// <summary>Tests: cuts the host's connection, as a dead link would.</summary>
    internal void Abort(string roomId)
    {
        RelayPeer? host;
        lock (_lock) host = _rooms.TryGetValue(roomId, out var r) ? r.Host : null;
        host?.Abort();
    }

    // Helpers -------------------------------------------------------------------------------------

    private void LeaveRoom(RelayPeer peer)
    {
        var room = peer.Room;
        if (room == null) return;
        var now = _time.GetUtcNow();
        if (peer.PeerId == 0)
        {
            if (room.Host != peer) return;
            DropHost(room, now);
            if (!room.HadGuest)
            {
                _rooms.Remove(room.Id);
                _log.LogInformation("partie fermée : hôte parti avant tout invité ({Rooms} parties)", _rooms.Count);
            }
            return;
        }
        if (room.Guests.TryGetValue(peer.PeerId, out var g) && g == peer)
        {
            room.Guests.Remove(peer.PeerId);
            room.Host?.Enqueue(RelayProtocol.Frame(RelayOp.PeerLeft, peer.PeerId, []));
        }
    }

    /// <summary>
    /// The host is gone: its guests are closed too (they reconnect by themselves), and the room stays reserved for the
    /// host for <see cref="RelayOptions.HostGraceSeconds"/>, off the list.
    /// </summary>
    private static void DropHost(Room room, DateTimeOffset now)
    {
        room.Host = null;
        room.HostAwaySince = now;
        room.Announcement = null;
        foreach (var g in room.Guests.Values) g.CloseAfterFlush();
        room.Guests.Clear();
    }

    /// <summary>What the list shows comes from a stranger: printable text only, sane numbers.</summary>
    private RoomAnnouncement Clean(RoomAnnouncement a) => a with
    {
        HostName = Printable(a.HostName, 32) is { Length: > 0 } n ? n : "Joueur",
        Map = Printable(a.Map, 24),
        Capacity = Math.Clamp(a.Capacity, 1, 16),
        Taken = Math.Clamp(a.Taken, 0, 16),
        MaxAge = Math.Clamp(a.MaxAge, 1, 9),
    };

    /// <summary>Without control characters, surrogates or invisible format marks (bidi overrides, zero widths), and bounded.</summary>
    private static string Printable(string s, int max)
    {
        var kept = new string(s.Where(c => !char.IsControl(c) && !char.IsSurrogate(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format).ToArray()).Trim();
        return kept.Length > max ? kept[..max] : kept;
    }
}
