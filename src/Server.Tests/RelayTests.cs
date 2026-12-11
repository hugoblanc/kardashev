using System.Net;
using System.Net.WebSockets;
using Kardashev.Net.Relay;
using Kardashev.Net.Transport;
using static Kardashev.Server.Tests.RelayFixture;

namespace Kardashev.Server.Tests;

public class RelayTests
{
    private static readonly RoomAnnouncement Open = new("Hugo", 1, 2, RoomMode.FreeForAll, "continent", 2, true);

    [Fact]
    public async Task A_guest_joins_a_listed_room_and_messages_flow_both_ways()
    {
        await using var server = await StartAsync();
        using var host = await server.HostAsync();
        Assert.True(RelayProtocol.IsValidRoomId(host.RoomId));
        host.Announce(Open);
        RoomInfo? listed = null;
        Wait(() => (listed = server.Address.ListRoomsAsync().Result.SingleOrDefault()) != null);
        Assert.Equal(host.RoomId, listed!.Id);
        Assert.Equal("Hugo", listed.HostName);
        Assert.Equal(Identity, listed.Identity);

        using var guest = await server.JoinAsync(listed.Id);
        Assert.Equal(TransportEventKind.Connected, Next(guest, TransportEventKind.Connected).Kind);
        int peer = Next(host, TransportEventKind.Connected).Peer;
        Assert.Equal(1, peer);

        guest.Send(Peers.Host, [1, 2, 3]);
        var fromGuest = Next(host, TransportEventKind.Data);
        Assert.Equal(peer, fromGuest.Peer);
        Assert.Equal(new byte[] { 1, 2, 3 }, fromGuest.Data);
        host.Send(peer, [9, 8]);
        Assert.Equal(new byte[] { 9, 8 }, Next(guest, TransportEventKind.Data).Data);
    }

    [Fact]
    public async Task Messages_never_leave_their_room()
    {
        await using var server = await StartAsync();
        using var hostA = await server.HostAsync();
        using var hostB = await server.HostAsync();
        using var guestA = await server.JoinAsync(hostA.RoomId);
        using var guestB = await server.JoinAsync(hostB.RoomId);
        int peerA = Next(hostA, TransportEventKind.Connected).Peer;
        int peerB = Next(hostB, TransportEventKind.Connected).Peer;
        Assert.Equal(1, peerA);
        Assert.Equal(1, peerB); // Same number in two rooms: a peer is only an index in its own room.

        guestA.Send(Peers.Host, [42]);
        hostA.Send(peerA, [43]);
        Assert.Equal(new byte[] { 42 }, Next(hostA, TransportEventKind.Data).Data);
        Assert.Equal(new byte[] { 43 }, Next(guestA, TransportEventKind.Data).Data);
        Thread.Sleep(200);
        Assert.False(hostB.TryReceive(out _));
        Assert.False(guestB.TryReceive(out var e) && e.Kind == TransportEventKind.Data);
    }

    [Fact]
    public async Task A_host_cannot_reach_a_peer_number_that_is_not_in_its_room()
    {
        await using var server = await StartAsync();
        using var hostA = await server.HostAsync();
        using var hostB = await server.HostAsync();
        using var guestB = await server.JoinAsync(hostB.RoomId);
        Next(hostB, TransportEventKind.Connected);
        // Forged by hand: host A addresses peer 1, which exists only in room B.
        using var raw = await server.RawAsync();
        await raw.SendAsync(RelayProtocol.EncodeHello(new RelayHello(RelayOp.Host, RelayProtocol.Version, Identity, "", RelayProtocol.NewHostKey())), WebSocketMessageType.Binary, true, default);
        Assert.Equal((byte)RelayOp.Hosted, (await ReceiveRaw(raw))![0]);
        await raw.SendAsync(RelayProtocol.Frame(RelayOp.ToPeer, 1, [7]), WebSocketMessageType.Binary, true, default);
        await raw.SendAsync(RelayProtocol.Frame(RelayOp.Kick, 1, []), WebSocketMessageType.Binary, true, default);
        Thread.Sleep(300);
        Assert.False(guestB.TryReceive(out var e) && e.Kind != TransportEventKind.Connected);
    }

    [Fact]
    public async Task Another_version_of_the_game_is_refused_with_the_reason()
    {
        await using var server = await StartAsync();
        using var host = await server.HostAsync();
        var other = Identity with { ContentFingerprint = new string('b', 64) };
        var e = await Assert.ThrowsAsync<RelayRefusedException>(() => server.JoinAsync(host.RoomId, other));
        Assert.Contains("Contenu du jeu différent", e.Message);
        var build = Identity with { SimBuild = "autre" };
        Assert.Contains("Version du jeu différente", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.JoinAsync(host.RoomId, build))).Message);
    }

    [Fact]
    public async Task Another_version_of_the_relay_protocol_is_refused_with_the_reason()
    {
        await using var server = await StartAsync();
        using var raw = await server.RawAsync();
        await raw.SendAsync(new byte[] { (byte)RelayOp.Join, 99, 0 }, WebSocketMessageType.Binary, true, default);
        var answer = await ReceiveRaw(raw);
        Assert.Equal((byte)RelayOp.Refused, answer![0]);
        Assert.Contains("serveur 1, jeu 99", RelayProtocol.ReadText(answer.AsSpan(1)));
    }

    [Fact]
    public async Task Unknown_rooms_and_full_rooms_are_refused()
    {
        await using var server = await StartAsync(o => o.MaxPlayersPerRoom = 2);
        Assert.Contains("n'existe plus", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.JoinAsync(RelayProtocol.NewRoomId()))).Message);
        using var host = await server.HostAsync();
        using var first = await server.JoinAsync(host.RoomId);
        Assert.Contains("complète", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.JoinAsync(host.RoomId))).Message);
    }

    [Fact]
    public async Task The_server_refuses_rooms_beyond_its_limit()
    {
        await using var server = await StartAsync(o => o.MaxRooms = 2);
        using var a = await server.HostAsync();
        using var b = await server.HostAsync();
        Assert.Contains("plein", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.HostAsync())).Message);
    }

    [Fact]
    public async Task Connections_beyond_the_limit_of_one_address_are_refused()
    {
        await using var server = await StartAsync(o => o.MaxConnectionsPerAddress = 2);
        using var a = await server.RawAsync();
        using var b = await server.RawAsync();
        await Assert.ThrowsAnyAsync<WebSocketException>(() => server.RawAsync());
    }

    [Fact]
    public async Task A_message_too_big_cuts_the_connection()
    {
        await using var server = await StartAsync();
        using var host = await server.HostAsync();
        using var guest = await server.JoinAsync(host.RoomId);
        Next(host, TransportEventKind.Connected);
        guest.Send(Peers.Host, new byte[RelayProtocol.MaxMessageBytes + 1]);
        Next(guest, TransportEventKind.Disconnected);
        Next(host, TransportEventKind.Disconnected);
    }

    [Fact]
    public async Task A_connection_that_never_says_hello_is_closed()
    {
        await using var server = await StartAsync(o => o.HelloTimeoutSeconds = 1);
        using var raw = await server.RawAsync();
        Assert.Null(await ReceiveRaw(raw, 5));
        Wait(() => server.Hub.Counts.Connections == 0);
    }

    [Fact]
    public async Task Garbage_as_hello_closes_the_connection()
    {
        await using var server = await StartAsync();
        using var raw = await server.RawAsync();
        // A host hello of the right version, cut short.
        await raw.SendAsync(new byte[] { 1, RelayProtocol.Version, 0, 7, 0 }, WebSocketMessageType.Binary, true, default);
        Assert.Null(await ReceiveRaw(raw, 5));
        Wait(() => server.Hub.Counts.Connections == 0);
    }

    [Fact]
    public async Task The_list_shows_only_open_games_with_room_and_bounded()
    {
        await using var server = await StartAsync(o => { o.MaxListedRooms = 2; o.MaxRoomsPerAddress = 10; });
        using var started = await server.HostAsync();
        started.Announce(Open with { Open = false });
        using var full = await server.HostAsync();
        full.Announce(Open with { Taken = 2, Capacity = 2 });
        using var silent = await server.HostAsync(); // Never announced: not listed.
        var open = new List<RelayHostTransport>();
        for (int i = 0; i < 3; i++)
        {
            var h = await server.HostAsync();
            h.Announce(Open with { HostName = $"Hôte {i}‮\n" });
            open.Add(h);
        }
        Wait(() => server.Hub.List().Length == 2);
        var list = await server.Address.ListRoomsAsync();
        Assert.Equal(2, list.Length);
        Assert.All(list, r => Assert.Contains(r.Id, open.Select(h => h.RoomId)));
        Assert.All(list, r => Assert.Matches("^Hôte [0-9]$", r.HostName));
        foreach (var h in open) h.Dispose();
    }

    [Fact]
    public async Task The_list_never_shows_an_address()
    {
        await using var server = await StartAsync();
        using var host = await server.HostAsync();
        host.Announce(Open);
        Wait(() => server.Hub.List().Length == 1);
        using var http = new HttpClient();
        string json = await http.GetStringAsync(new Uri(server.Address.Http, RelayProtocol.RoomsPath));
        Assert.DoesNotContain("127.0.0.1", json);
        Assert.DoesNotContain("::1", json);
        Assert.DoesNotContain("key", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refreshing_the_list_too_often_is_refused()
    {
        await using var server = await StartAsync(o => o.ListRequestsPerMinute = 6);
        using var http = new HttpClient();
        var codes = new List<HttpStatusCode>();
        for (int i = 0; i < 8; i++) codes.Add((await http.GetAsync(new Uri(server.Address.Http, RelayProtocol.RoomsPath))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, codes[0]);
        Assert.Contains(HttpStatusCode.TooManyRequests, codes);
    }

    [Fact]
    public async Task A_room_leaves_the_list_when_its_host_leaves()
    {
        await using var server = await StartAsync();
        var host = await server.HostAsync();
        host.Announce(Open);
        Wait(() => server.Hub.List().Length == 1);
        host.Dispose();
        Wait(() => server.Hub.List().Length == 0);
    }

    [Fact]
    public async Task A_kicked_guest_is_closed_after_what_was_sent_to_it()
    {
        await using var server = await StartAsync();
        using var host = await server.HostAsync();
        using var guest = await server.JoinAsync(host.RoomId);
        int peer = Next(host, TransportEventKind.Connected).Peer;
        host.Send(peer, [5]);
        host.Disconnect(peer);
        Assert.Equal(new byte[] { 5 }, Next(guest, TransportEventKind.Data).Data);
        Next(guest, TransportEventKind.Disconnected);
        Assert.Equal(peer, Next(host, TransportEventKind.Disconnected).Peer);
    }

    [Fact]
    public async Task A_host_that_drops_takes_its_room_back_and_its_guest_rejoins()
    {
        await using var server = await StartAsync();
        var key = RelayProtocol.NewHostKey();
        var host = await server.HostAsync(key: key);
        string room = host.RoomId;
        using var guest = await server.JoinAsync(room);
        Next(host, TransportEventKind.Connected);
        host.Dispose();
        Next(guest, TransportEventKind.Disconnected);
        Assert.Contains("déconnecté", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.JoinAsync(room))).Message);
        // Its id is public (it was listed) but derived from its key: nobody else can take it.
        Assert.Contains("invalide", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.HostAsync(room: room))).Message);

        using var back = await server.HostAsync(room: room, key: key);
        Assert.Equal(room, back.RoomId);
        using var again = await server.JoinAsync(room);
        Assert.Equal(2, Next(back, TransportEventKind.Connected).Peer);
        again.Send(Peers.Host, [1]);
        Assert.Equal(new byte[] { 1 }, Next(back, TransportEventKind.Data).Data);
    }

    [Fact]
    public async Task A_resumed_save_gets_its_room_id_back_after_the_room_was_closed()
    {
        await using var server = await StartAsync();
        var key = RelayProtocol.NewHostKey();
        var first = await server.HostAsync(key: key);
        string room = first.RoomId;
        Assert.Equal(RelayProtocol.RoomIdFor(key), room);
        first.Dispose();
        Wait(() => server.Hub.Counts.Rooms == 0);
        using var host = await server.HostAsync(room: room, key: key);
        Assert.Equal(room, host.RoomId);
        Assert.Contains("invalide", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.HostAsync(room: "ABC"))).Message);
    }

    [Fact]
    public async Task Nobody_can_open_a_room_under_an_id_that_is_not_derived_from_their_key()
    {
        await using var server = await StartAsync();
        var key = RelayProtocol.NewHostKey();
        string room = RelayProtocol.RoomIdFor(key);
        // The room was listed then closed: a stranger knows its id but not its key.
        Assert.Contains("invalide", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.HostAsync(room: room))).Message);
        Assert.Contains("invalide", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.HostAsync(room: RelayProtocol.NewRoomId()))).Message);
        Assert.Equal(0, server.Hub.Counts.Rooms);
        using var owner = await server.HostAsync(room: room, key: key);
        Assert.Equal(room, owner.RoomId);
    }

    [Fact]
    public async Task One_address_opens_a_few_rooms_and_cannot_fill_the_server_by_hosting_and_leaving()
    {
        await using var server = await StartAsync(o => { o.MaxRoomsPerAddress = 2; o.MaxRooms = 10; });
        // Hosts that leave before any guest came leave nothing behind.
        for (int i = 0; i < 20; i++)
        {
            var h = await server.HostAsync();
            h.Dispose();
            Wait(() => server.Hub.Counts.Rooms == 0);
        }
        using var a = await server.HostAsync();
        using var b = await server.HostAsync();
        Assert.Contains("Trop de parties", (await Assert.ThrowsAsync<RelayRefusedException>(() => server.HostAsync())).Message);
        // A room whose host dropped after a guest came is kept for it, and still counts.
        using var guest = await server.JoinAsync(a.RoomId);
        Next(a, TransportEventKind.Connected);
        server.Hub.Abort(a.RoomId);
        Wait(() => !server.Hub.HasHost(a.RoomId));
        Assert.Equal(2, server.Hub.Counts.Rooms);
    }

    [Fact]
    public async Task Limits_count_the_forwarded_address_only_behind_a_trusted_proxy()
    {
        var open = new List<ClientWebSocket>(); // Kept referenced: a collected socket would close and free its slot.
        async Task<bool> Connects(RelayFixture server, string forwardedFor)
        {
            var ws = new ClientWebSocket();
            open.Add(ws);
            ws.Options.SetRequestHeader("X-Forwarded-For", forwardedFor);
            try { await ws.ConnectAsync(server.WebSocket, CancellationToken.None); return true; }
            catch (WebSocketException) { return false; }
        }

        await using (var trusted = await StartAsync(o => { o.MaxConnectionsPerAddress = 1; o.TrustedProxies = "127.0.0.1/32,::1/128"; }))
        {
            Assert.True(await Connects(trusted, "203.0.113.1"));
            Assert.True(await Connects(trusted, "203.0.113.2"));
            Assert.False(await Connects(trusted, "203.0.113.1"));
            // Only the last entry, the one the proxy added, is believed.
            Assert.False(await Connects(trusted, "198.51.100.7, 203.0.113.2"));
            // One IPv6 home is one /64.
            Assert.True(await Connects(trusted, "2001:db8:1:2::1"));
            Assert.False(await Connects(trusted, "2001:db8:1:2:ffff::9"));
            foreach (var ws in open) ws.Abort();
        }
        await using var untrusted = await StartAsync(o => o.MaxConnectionsPerAddress = 1);
        Assert.True(await Connects(untrusted, "203.0.113.1"));
        Assert.False(await Connects(untrusted, "203.0.113.2"));
        foreach (var ws in open) ws.Abort();
    }

    [Fact]
    public async Task The_list_cleans_what_a_stranger_put_in_its_version()
    {
        await using var server = await StartAsync();
        var odd = new RelayIdentity(7, new string('f', 200) + "\u202e", "b\u200fuild\n\u2066" + new string('x', 100));
        using var host = await server.HostAsync(odd);
        host.Announce(Open with { HostName = "\u202aHugo\u061c" });
        Wait(() => server.Hub.List().Length == 1);
        var room = (await server.Address.ListRoomsAsync()).Single();
        Assert.Equal("Hugo", room.HostName);
        Assert.Equal(new string('f', 64), room.ContentFingerprint);
        Assert.Equal("build" + new string('x', 59), room.SimBuild);
    }

    [Fact]
    public async Task The_host_transport_reconnects_by_itself_when_its_link_breaks()
    {
        await using var server = await StartAsync();
        using var host = await server.HostAsync();
        using var guest = await server.JoinAsync(host.RoomId);
        Next(host, TransportEventKind.Connected);
        // The server cuts the host, as a proxy restart or a dead wifi would.
        server.Hub.Abort(host.RoomId);
        Next(host, TransportEventKind.Disconnected);
        Next(guest, TransportEventKind.Disconnected);
        Wait(() => host.Online && server.Hub.HasHost(host.RoomId), 15);
        using var again = await server.JoinAsync(host.RoomId);
        Next(host, TransportEventKind.Connected);
    }

    [Fact]
    public async Task Rooms_whose_host_does_not_come_back_are_closed_and_quiet_ones_stay()
    {
        var time = new ManualTime();
        await using var server = await StartAsync(o => o.HostGraceSeconds = 60, time);
        var gone = await server.HostAsync();
        using var guest = await server.JoinAsync(gone.RoomId);
        Next(gone, TransportEventKind.Connected);
        using var quiet = await server.HostAsync();
        gone.Dispose();
        Wait(() => !server.Hub.HasHost(gone.RoomId));
        time.Advance(TimeSpan.FromSeconds(59));
        server.Hub.Sweep();
        Assert.Equal(2, server.Hub.Counts.Rooms);
        time.Advance(TimeSpan.FromSeconds(2));
        server.Hub.Sweep();
        Assert.Equal(1, server.Hub.Counts.Rooms);
        // A lobby that waits for hours, its host connected, is not closed.
        time.Advance(TimeSpan.FromHours(3));
        server.Hub.Sweep();
        Assert.True(server.Hub.HasHost(quiet.RoomId));
    }

    [Fact]
    public async Task A_flooding_guest_is_slowed_down_not_cut()
    {
        await using var server = await StartAsync(o => { o.GuestBytesPerSecond = 100_000; o.GuestBurstBytes = 100_000; });
        using var host = await server.HostAsync();
        using var guest = await server.JoinAsync(host.RoomId);
        Next(host, TransportEventKind.Connected);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 30; i++) guest.Send(Peers.Host, new byte[10_000]);
        int received = 0;
        Wait(() => { while (host.TryReceive(out var e)) if (e.Kind == TransportEventKind.Data) received++; return received == 30; }, 20);
        // 300 KB at 100 KB/s after a 100 KB burst: about 2 s.
        Assert.True(sw.Elapsed > TimeSpan.FromSeconds(1.5), $"{sw.Elapsed.TotalSeconds:0.0} s");
    }

    [Fact]
    public async Task Health_answers_without_game_data()
    {
        await using var server = await StartAsync();
        using var http = new HttpClient();
        string text = await http.GetStringAsync(new Uri(server.Address.Http, "/health"));
        Assert.Equal("ok\n", text);
    }
}
