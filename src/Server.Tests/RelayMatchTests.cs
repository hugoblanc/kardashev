using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Relay;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using static Kardashev.Server.Tests.RelayFixture;

namespace Kardashev.Server.Tests;

/// <summary>The game's own lobby and lockstep, unchanged, through the server: only the transport differs from TCP.</summary>
public class RelayMatchTests
{
    private static NetMatch Match(int seats) => new()
    {
        Setup = new MatchSetup
        {
            Seed = 7,
            Players = Enumerable.Range(0, seats).Select(p => new PlayerSetup(p % 2 == 0 ? "usa" : "china", p)).ToList(),
        },
        Slots = Enumerable.Range(0, seats).Select(p => new PlayerSlot(p, false)).ToList(),
        SeatCount = seats,
    };

    [Fact]
    public async Task Three_machines_play_through_the_server_and_a_guest_reconnects_in_sync()
    {
        var content = GameContent.CreateDefault();
        var identity = RelayIdentity.Of(content);
        await using var server = await StartAsync();
        using var hostTransport = await RelayHostTransport.OpenAsync(server.WebSocket, identity);
        var lobby = new HostLobby(hostTransport, content);
        var guests = new List<(ITransport Transport, ClientLobby Lobby)>();
        for (int i = 1; i <= 2; i++)
        {
            var t = await RelayClientTransport.JoinAsync(server.WebSocket, identity, hostTransport.RoomId, TimeSpan.FromSeconds(5));
            guests.Add((t, new ClientLobby(t, content, $"invité {i}")));
        }
        Wait(() => { lobby.Poll(); guests.ForEach(g => g.Lobby.Poll()); return lobby.Guests.Count == 2; });
        var hostResult = lobby.Start(Match(3));
        Wait(() => { guests.ForEach(g => g.Lobby.Poll()); return guests.All(g => g.Lobby.State == ClientLobbyState.Started); });
        // Through the relay the second guest may reach the host first: index the guests by their seat, not their join order.
        guests = guests.OrderBy(g => g.Lobby.Result!.LocalSeat).ToList();

        var config = new LockstepConfig { AdaptiveDelay = false, InputDelay = 2, HoldAbsentSeats = true };
        var peers = new[] { hostResult }.Concat(guests.Select(g => g.Lobby.Result!))
            .Select(r => (Sim: Simulation.Create(r.Match.Setup, content), Session: LockstepSession.FromLobby(r, [new BasicBot(r.LocalSeat)], config)))
            .ToList();
        Run(peers, 300);

        // Guest 2 loses its link and comes back through the server, with its seat token, like the game does. Its seat is
        // the order in which the host heard the two hellos, which the relay does not fix: read it, never assume it.
        int seat = guests[1].Lobby.Result!.LocalSeat;
        ulong token = peers[2].Session.TokenOf(seat)!.Value;
        guests[1].Transport.Dispose();
        Wait(() => { peers[0].Session.TryAdvance(peers[0].Sim); return peers[0].Session.AbsentSeats.ContainsKey(seat); });
        using var again = await RelayClientTransport.JoinAsync(server.WebSocket, identity, hostTransport.RoomId, TimeSpan.FromSeconds(5));
        var rejoin = ClientLobby.Rejoin(again, content, seat, token);
        Wait(() => { peers[0].Session.Poll(); peers[1].Session.Poll(); rejoin.Poll(); return rejoin.State == ClientLobbyState.Started; });
        var sim = Simulation.Create(hostResult.Match.Setup, content);
        var bots = new List<IBot> { new BasicBot(seat) };
        rejoin.Result!.Resume!.Rebuild(sim, bots);
        peers[2] = (sim, LockstepSession.FromLobby(rejoin.Result, bots, config));
        Run(peers, 700);

        Assert.All(peers, p => Assert.Equal(peers[0].Sim.ComputeHash(), p.Sim.ComputeHash()));
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        guests[0].Transport.Dispose();
    }

    [Fact]
    public async Task When_the_host_loses_the_server_its_guest_comes_back_and_the_match_goes_on_in_sync()
    {
        var content = GameContent.CreateDefault();
        var identity = RelayIdentity.Of(content);
        await using var server = await StartAsync();
        using var hostTransport = await RelayHostTransport.OpenAsync(server.WebSocket, identity);
        var lobby = new HostLobby(hostTransport, content);
        var guestTransport = await RelayClientTransport.JoinAsync(server.WebSocket, identity, hostTransport.RoomId, TimeSpan.FromSeconds(5));
        var guestLobby = new ClientLobby(guestTransport, content, "invité");
        Wait(() => { lobby.Poll(); guestLobby.Poll(); return lobby.Guests.Count == 1; });
        var hostResult = lobby.Start(Match(2));
        Wait(() => { guestLobby.Poll(); return guestLobby.State == ClientLobbyState.Started; });
        var config = new LockstepConfig { AdaptiveDelay = false, InputDelay = 2, HoldAbsentSeats = true };
        var peers = new[] { hostResult, guestLobby.Result! }
            .Select(r => (Sim: Simulation.Create(r.Match.Setup, content), Session: LockstepSession.FromLobby(r, [new BasicBot(r.LocalSeat)], config)))
            .ToList();
        Run(peers, 300);

        // The server drops the host's link (proxy restart, host's wifi): the host transport takes its room back by
        // itself, and the guest, which lost its host, retries until the room accepts it again, as the game does.
        ulong token = peers[1].Session.TokenOf(1)!.Value;
        server.Hub.Abort(hostTransport.RoomId);
        Wait(() => { peers[1].Session.Poll(); return peers[1].Session.HostLost; });
        Wait(() => { peers[0].Session.TryAdvance(peers[0].Sim); return peers[0].Session.AbsentSeats.ContainsKey(1); });
        RelayClientTransport? again = null;
        Wait(() =>
        {
            peers[0].Session.Poll();
            try { again = RelayClientTransport.JoinAsync(server.WebSocket, identity, hostTransport.RoomId, TimeSpan.FromSeconds(2)).Result; }
            catch (AggregateException e) when (e.InnerException is RelayRefusedException) { Thread.Sleep(100); }
            return again != null;
        }, 20);
        var rejoin = ClientLobby.Rejoin(again!, content, 1, token);
        Wait(() => { peers[0].Session.Poll(); rejoin.Poll(); return rejoin.State == ClientLobbyState.Started; });
        var sim = Simulation.Create(hostResult.Match.Setup, content);
        var bots = new List<IBot> { new BasicBot(1) };
        rejoin.Result!.Resume!.Rebuild(sim, bots);
        peers[1] = (sim, LockstepSession.FromLobby(rejoin.Result, bots, config));
        Run(peers, 600);

        Assert.Equal(peers[0].Sim.ComputeHash(), peers[1].Sim.ComputeHash());
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        again!.Dispose();
        guestTransport.Dispose();
    }

    private static void Run(List<(Simulation Sim, LockstepSession Session)> peers, int end) => Wait(() =>
    {
        foreach (var p in peers)
            while (p.Sim.Tick < end && p.Session.TryAdvance(p.Sim)) { }
        foreach (var p in peers) p.Session.Poll();
        return peers.All(p => p.Sim.Tick == end && p.Session.IsHashConfirmed(end));
    }, 30);
}
