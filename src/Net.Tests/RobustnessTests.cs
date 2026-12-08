using System.Buffers.Binary;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Tests;

/// <summary>Buggy or hostile peers, silent peers, end of match.</summary>
public class RobustnessTests
{
    private const int OneMinute = 60 * Simulation.TicksPerSecond;

    [Fact]
    public void Garbage_and_forged_messages_neither_crash_nor_desync_the_match()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 3, players: 3));
        NetHarness.RunUntil(net, peers, 100);
        var attacker = peers[1].Transport;

        var hugeInput = new byte[10];
        hugeInput[0] = (byte)MessageType.Input;
        hugeInput[1] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(hugeInput.AsSpan(6), int.MaxValue);
        attacker.Send(Peers.Host, hugeInput);
        attacker.Send(Peers.Host, [0xFF, 1, 2, 3]);
        attacker.Send(Peers.Host, [(byte)MessageType.Hello, 1, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0x07]);
        // Another seat's identity, then a tick far in the future, then a hash flood.
        attacker.Send(Peers.Host, MessageCodec.Encode(new InputMessage(0, 120, Command.Serialize([Command.Resign(0)]))));
        attacker.Send(Peers.Host, MessageCodec.Encode(new InputMessage(1, 1_000_000, Command.Serialize([Command.Resign(1)]))));
        for (int t = 0; t < 1000; t++) attacker.Send(Peers.Host, MessageCodec.Encode(new HashMessage(1, 5_000_000 + t, 1)));

        NetHarness.RunUntil(net, peers, OneMinute);

        Assert.All(peers, p => Assert.False(p.Sim.Players[0].Defeated));
        Assert.All(peers, p => Assert.False(p.Sim.Players[1].Defeated));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
    }

    [Fact]
    public void Decoding_never_allocates_what_a_length_prefix_claims()
    {
        var data = new byte[10];
        data[0] = (byte)MessageType.Input;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(6), int.MaxValue);
        Assert.Null(MessageCodec.TryDecode(data));
        Assert.Null(MessageCodec.TryDecode([(byte)MessageType.Reject, 0xFF, 0xFF, 0xFF, 0xFF, 0x07]));
        Assert.Null(MessageCodec.TryDecode([]));
    }

    [Fact]
    public void A_silent_client_is_dropped_and_resigns()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 3, players: 3));
        NetHarness.RunUntil(net, peers, OneMinute / 2);

        // Seat 2 freezes without closing its socket: no FIN, nothing, like a machine gone to sleep.
        var remaining = peers.Take(2).ToList();
        NetHarness.RunUntil(net, remaining, OneMinute);

        Assert.All(remaining, p => Assert.True(p.Sim.Players[2].Defeated));
        Assert.Equal(remaining[0].Sim.ComputeHash(), remaining[1].Sim.ComputeHash());
    }

    [Fact]
    public void A_client_notices_a_silent_host()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2));
        NetHarness.RunUntil(net, peers, 100);

        NetHarness.Pump(net, () => { peers[1].Session.Poll(); return peers[1].Session.HostLost; }, maxMs: 15_000);
    }

    [Fact]
    public void Every_machine_stops_on_the_victory_tick_even_when_running_ticks_in_batches()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 30));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2));
        NetHarness.RunUntil(net, peers, 100);
        var loser = peers[1];
        loser.Session.SubmitLocal(Command.Resign(1));

        NetHarness.Pump(net, () =>
        {
            foreach (var p in peers) p.Session.Update(p.Sim, 0.4, maxTicks: 8);
            return peers.All(p => p.Sim.IsOver);
        }, maxMs: 30_000);
        foreach (var p in peers) p.Session.ShareHash(p.Sim);
        NetHarness.Pump(net, () => peers.All(p => p.Session.IsHashConfirmed(p.Sim.Tick)), peers);

        Assert.Equal(peers[0].Sim.Tick, peers[1].Sim.Tick);
        Assert.Equal(0, peers[0].Sim.WinningTeam);
        Assert.False(peers[0].Session.TryAdvance(peers[0].Sim));
    }

    [Fact]
    public void Host_refuses_another_build_of_the_simulation()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content);
        var client = new ClientLobby(net.Connect(), content, "old", simBuild: "0.9+abc");

        NetHarness.Pump(net, () => { host.Poll(); client.Poll(); return client.State == ClientLobbyState.Rejected; });

        Assert.Contains("Version du jeu différente", client.RejectReason);
    }

    [Fact]
    public void Host_refuses_guests_beyond_its_seats()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content, maxGuests: 1);
        var first = new ClientLobby(net.Connect(), content, "a");
        var second = new ClientLobby(net.Connect(), content, "b");

        NetHarness.Pump(net, () => { host.Poll(); first.Poll(); second.Poll(); return second.State == ClientLobbyState.Rejected; });

        Assert.Single(host.Guests);
        Assert.Contains("complète", second.RejectReason);
    }

    [Fact]
    public void Fingerprint_sees_boolean_rules()
    {
        var content = GameContent.CreateDefault();
        typeof(UnitDef).GetProperty(nameof(UnitDef.CanGather))!.SetValue(content.Units["worker"], false);

        Assert.NotEqual(ContentFingerprint.Compute(GameContent.CreateDefault()), ContentFingerprint.Compute(content));
    }

    [Fact]
    public void Start_message_round_trips_every_match_field()
    {
        var match = NetHarness.Match(seats: 2, players: 3, seed: ulong.MaxValue - 5) with { HashInterval = 7, TickLimit = 1234 };
        match = match with { Setup = match.Setup with { MapSize = 128 } };

        var decoded = (StartMessage)MessageCodec.TryDecode(MessageCodec.Encode(new StartMessage(1, match, 42)))!;

        Assert.Equal(1, decoded.Seat);
        Assert.Equal(match.Setup.Seed, decoded.Match.Setup.Seed);
        Assert.Equal(match.Setup.MapSize, decoded.Match.Setup.MapSize);
        Assert.Equal(match.Setup.Players, decoded.Match.Setup.Players);
        Assert.Equal(match.Slots, decoded.Match.Slots);
        Assert.Equal((match.SeatCount, match.HashInterval, match.TickLimit), (decoded.Match.SeatCount, decoded.Match.HashInterval, decoded.Match.TickLimit));
    }
}
