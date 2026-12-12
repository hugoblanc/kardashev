using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Tests;

/// <summary>Each guest chooses its nation in the lobby, like the host, and the match every machine receives carries it.</summary>
public class LobbyNationTests
{
    [Fact]
    public void Host_and_two_guests_play_three_different_nations()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content);
        var first = new ClientLobby(net.Connect(), content, "Ada");
        var second = new ClientLobby(net.Connect(), content, "Bob");
        // Chosen before the connection: sent right after the hello.
        first.SetNation("france");
        void Poll() { host.Poll(); first.Poll(); second.Poll(); }

        NetHarness.Pump(net, () => { Poll(); return host.Guests.Count == 2 && host.Guests.Any(g => g.Nation == "france"); });
        // Changed while waiting: the host keeps the last choice.
        second.SetNation("japan");
        NetHarness.Pump(net, () => { Poll(); return host.Guests.Any(g => g.Nation == "japan"); });
        second.SetNation("india");
        NetHarness.Pump(net, () => { Poll(); return host.Guests.Any(g => g.Nation == "india"); });

        var guests = host.Guests.OrderBy(g => g.Seat).ToList();
        Assert.Equal(["france", "india"], guests.Select(g => g.Nation));
        var setup = new MatchSetup
        {
            Seed = 3, MapSize = MapSizes.MinFor(3),
            Players = [new PlayerSetup("usa", 0), new PlayerSetup(guests[0].Nation!, 1), new PlayerSetup(guests[1].Nation!, 2)],
        };
        var match = new NetMatch { Setup = setup, Slots = [new PlayerSlot(0, false), new PlayerSlot(1, false), new PlayerSlot(2, false)], SeatCount = 3 };
        var results = new List<LobbyResult> { host.Start(match) };
        NetHarness.Pump(net, () => { first.Poll(); second.Poll(); return first.State == ClientLobbyState.Started && second.State == ClientLobbyState.Started; });
        results.Add(first.Result!);
        results.Add(second.Result!);

        foreach (var r in results) Assert.Equal(["usa", "france", "india"], r.Match.Setup.Players.Select(p => p.Nation));
        Assert.Equal("france", first.Result!.Match.Setup.Players[first.Result.LocalSeat].Nation);
        Assert.Equal("india", second.Result!.Match.Setup.Players[second.Result.LocalSeat].Nation);
        var peers = results.Select(r => new Peer(Simulation.Create(r.Match.Setup, content),
            LockstepSession.FromLobby(r, r.Match.PlayersOf(r.LocalSeat).Select(p => (IBot)new BasicBot(p)).ToList(), new LockstepConfig { ClockMs = () => net.NowMs }),
            r.Transport)).ToList();
        NetHarness.RunUntil(net, peers, 200);
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        Assert.All(peers, p => Assert.Equal(["usa", "france", "india"], Enumerable.Range(0, 3).Select(i => p.Sim.Players[i].Nation)));
    }

    [Fact]
    public void A_guest_moved_up_a_seat_keeps_its_nation()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content);
        var leavingLink = net.Connect();
        var leaving = new ClientLobby(leavingLink, content, "Ada");
        leaving.SetNation("france");
        NetHarness.Pump(net, () => { host.Poll(); leaving.Poll(); return host.Guests.Count == 1 && host.Guests[0].Nation == "france"; });
        var staying = new ClientLobby(net.Connect(), content, "Bob");
        staying.SetNation("brazil");
        NetHarness.Pump(net, () => { host.Poll(); staying.Poll(); return host.Guests.Count == 2 && host.Guests.Any(g => g.Nation == "brazil"); });
        Assert.Equal(2, host.Guests.Single(g => g.Name == "Bob").Seat);

        leavingLink.Disconnect(Peers.Host);
        NetHarness.Pump(net, () => { host.Poll(); staying.Poll(); return host.Guests.Count == 1; });
        Assert.Equal(new LobbyGuest(host.Guests[0].Peer, 1, "Bob", "brazil"), host.Guests[0]);
    }

    [Fact]
    public void An_unknown_or_empty_nation_leaves_the_choice_to_the_host()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content);
        var guest = new ClientLobby(net.Connect(), content, "Eve");
        guest.SetNation("brazil");
        void Poll() { host.Poll(); guest.Poll(); }
        NetHarness.Pump(net, () => { Poll(); return host.Guests.Count == 1 && host.Guests[0].Nation == "brazil"; });

        guest.SetNation("atlantis");
        NetHarness.Pump(net, () => { Poll(); return host.Guests[0].Nation == null; });
        guest.SetNation("brazil");
        NetHarness.Pump(net, () => { Poll(); return host.Guests[0].Nation == "brazil"; });
        guest.SetNation(null);
        NetHarness.Pump(net, () => { Poll(); return host.Guests[0].Nation == null; });
    }

    [Fact]
    public void Lobby_choice_round_trips_and_is_ignored_before_hello()
    {
        Assert.Equal(new LobbyChoiceMessage("south_korea"), MessageCodec.TryDecode(MessageCodec.Encode(new LobbyChoiceMessage("south_korea"))));

        // A peer that has not said hello has no seat whose nation could change.
        var net = new InMemoryNetwork();
        var host = new HostLobby(net.CreateHost(), GameContent.CreateDefault());
        var raw = net.Connect();
        raw.Send(Peers.Host, MessageCodec.Encode(new LobbyChoiceMessage("china")));
        NetHarness.Pump(net, () => { host.Poll(); return false; }, maxMs: 500, throwOnTimeout: false);
        Assert.Empty(host.Guests);
    }
}
