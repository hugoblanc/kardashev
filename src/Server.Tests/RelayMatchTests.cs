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

        var config = new LockstepConfig { AdaptiveDelay = false, InputDelay = 2, HoldAbsentSeats = true };
        var peers = new[] { hostResult }.Concat(guests.Select(g => g.Lobby.Result!))
            .Select(r => (Sim: Simulation.Create(r.Match.Setup, content), Session: LockstepSession.FromLobby(r, [new BasicBot(r.LocalSeat)], config)))
            .ToList();
        Run(peers, 300);

        // Guest 2 loses its link and comes back through the server, with its seat token, like the game does.
        ulong token = peers[2].Session.TokenOf(2)!.Value;
        guests[1].Transport.Dispose();
        Wait(() => { peers[0].Session.TryAdvance(peers[0].Sim); return peers[0].Session.AbsentSeats.ContainsKey(2); });
        using var again = await RelayClientTransport.JoinAsync(server.WebSocket, identity, hostTransport.RoomId, TimeSpan.FromSeconds(5));
        var rejoin = ClientLobby.Rejoin(again, content, 2, token);
        Wait(() => { peers[0].Session.Poll(); peers[1].Session.Poll(); rejoin.Poll(); return rejoin.State == ClientLobbyState.Started; });
        var sim = Simulation.Create(hostResult.Match.Setup, content);
        var bots = new List<IBot> { new BasicBot(2) };
        rejoin.Result!.Resume!.Rebuild(sim, bots);
        peers[2] = (sim, LockstepSession.FromLobby(rejoin.Result, bots, config));
        Run(peers, 700);

        Assert.All(peers, p => Assert.Equal(peers[0].Sim.ComputeHash(), p.Sim.ComputeHash()));
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        guests[0].Transport.Dispose();
    }

    private static void Run(List<(Simulation Sim, LockstepSession Session)> peers, int end) => Wait(() =>
    {
        foreach (var p in peers)
            while (p.Sim.Tick < end && p.Session.TryAdvance(p.Sim)) { }
        foreach (var p in peers) p.Session.Poll();
        return peers.All(p => p.Sim.Tick == end && p.Session.IsHashConfirmed(end));
    }, 30);
}
