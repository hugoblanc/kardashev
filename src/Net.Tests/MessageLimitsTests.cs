using System.Buffers.Binary;
using System.Net.Sockets;
using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Net.Tests;

/// <summary>A peer beyond the protocol's bounds is cut with a reason; honest play never reaches them.</summary>
public class MessageLimitsTests
{
    private const int OneMinute = 60 * Simulation.TicksPerSecond;

    private static int[] Ids(int count, int first = 1) => Enumerable.Range(first, count).ToArray();

    public static TheoryData<string, Command[]> HostileInputs => new()
    {
        { "Trop d'ordres", Enumerable.Range(0, MessageLimits.MaxCommandsPerPlayer + 1).Select(_ => Command.Stop(2, [1])).ToArray() },
        { "trop lourds", Enumerable.Range(0, 3).Select(_ => Command.Stop(2, Ids(MessageLimits.MaxUnitsPerCommand))).ToArray() },
        { "unités", [Command.Stop(2, Ids(MessageLimits.MaxUnitsPerCommand + 1))] },
        { "inconnu", [new Command { Type = (CommandType)200, Player = 2 }] },
        { "pas à ce siège", [Command.Stop(0, [1])] },
        { "hors de toute carte", [Command.Move(2, [1], new FixVec2(Fix.FromInt(1_000_000), Fix.One))] },
        { "hors de toute carte", [Command.Move(2, [1], new FixVec2(Fix.FromRaw(long.MinValue), Fix.One))] },
        { "invalide", [Command.Stop(2, [-5])] },
    };

    [Theory]
    [MemberData(nameof(HostileInputs))]
    public void A_seat_sending_inputs_beyond_the_bounds_is_cut_and_told_why(string reason, Command[] commands)
    {
        var (net, peers) = ThreeSeats();
        var payload = Command.Serialize(commands);

        peers[2].Transport.Send(Peers.Host, MessageCodec.Encode(new InputMessage(2, peers[2].Session.Tick + 5, payload)));

        AssertCut(net, peers, seat: 2, reason);
    }

    [Fact]
    public void A_frame_too_big_is_cut_before_decoding()
    {
        var (net, peers) = ThreeSeats();
        var huge = new byte[MessageLimits.MaxMessageBytes + 1];
        huge[0] = (byte)MessageType.Input;
        huge[1] = 2;

        peers[2].Transport.Send(Peers.Host, huge);

        AssertCut(net, peers, seat: 2, "trop grand");
    }

    [Fact]
    public void An_announced_command_count_beyond_the_bounds_is_cut_without_decoding()
    {
        var (net, peers) = ThreeSeats();

        peers[2].Transport.Send(Peers.Host, MessageCodec.Encode(new InputMessage(2, peers[2].Session.Tick + 5, [0xFF, 0xFF])));

        AssertCut(net, peers, seat: 2, "Trop d'ordres");
    }

    [Fact]
    public void An_input_for_a_tick_already_played_is_dropped_unread()
    {
        var (net, peers) = ThreeSeats();
        // Would be cut if it were decoded (another seat's player): proof that it is not.
        var stale = MessageCodec.Encode(new InputMessage(2, 1, Command.Serialize([Command.Stop(0, [1])])));

        for (int i = 0; i < 100; i++) peers[2].Transport.Send(Peers.Host, stale);
        NetHarness.RunUntil(net, peers, 200);

        Assert.All(peers, p => Assert.Null(p.Session.DisconnectReason));
    }

    [Fact]
    public void A_hash_for_a_negative_tick_is_cut()
    {
        var (net, peers) = ThreeSeats();

        peers[2].Transport.Send(Peers.Host, MessageCodec.Encode(new HashMessage(2, -7, 1)));

        AssertCut(net, peers, seat: 2, "tick impossible");
    }

    [Fact]
    public void A_client_leaves_a_host_that_relays_inputs_beyond_the_bounds()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2));
        NetHarness.RunUntil(net, peers, 100);
        var flood = Command.Serialize(Enumerable.Range(0, MessageLimits.MaxCommandsPerPlayer + 1).Select(_ => Command.Stop(0, [1])).ToList());

        peers[0].Transport.Send(1, MessageCodec.Encode(new InputMessage(0, peers[0].Session.Tick + 5, flood)));
        NetHarness.Pump(net, () => peers[1].Session.HostLost, [peers[1]]);

        Assert.Contains("Trop d'ordres", peers[1].Session.DisconnectReason);
    }

    [Fact]
    public void A_local_flood_waits_for_the_next_ticks_instead_of_getting_its_seat_cut()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2));
        NetHarness.RunUntil(net, peers, 100);
        var executed = new List<int>();
        peers[0].Session.TickExecuted += t => executed.Add(t.Commands.Count(c => c.Player == 1 && c.Type == CommandType.SetDecree));

        for (int i = 0; i < 2 * MessageLimits.MaxCommandsPerPlayer + 10; i++) peers[1].Session.SubmitLocal(Command.SetDecree(1, 0, 0));
        // Last in line: it must still get through, after the flood.
        peers[1].Session.SubmitLocal(Command.Resign(1));
        NetHarness.Pump(net, () =>
        {
            foreach (var p in peers) p.Session.Update(p.Sim, NetHarness.FrameMs / 1000.0);
            return peers.All(p => p.Sim.IsOver);
        }, maxMs: 30_000);

        Assert.All(peers, p => Assert.Null(p.Session.DisconnectReason));
        Assert.Equal(2 * MessageLimits.MaxCommandsPerPlayer + 10, executed.Sum());
        Assert.Equal(MessageLimits.MaxCommandsPerPlayer, executed.Max());
        Assert.All(peers, p => Assert.True(p.Sim.Players[1].Defeated));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
    }

    [Fact]
    public void Local_orders_that_can_never_be_sent_are_dropped_and_positions_clamped()
    {
        var pending = new List<Command>
        {
            // One point over the simulation's budget on its own: never executed, so never sent.
            Command.Stop(0, Ids(Simulation.CommandBudgetPerTick)),
            new() { Type = (CommandType)200, Player = 0 },
            Command.Stop(1, [1]),
            Command.Move(0, [1], new FixVec2(Fix.FromInt(-1_000_000), Fix.FromInt(10))),
        };

        var sent = MessageLimits.TakeSendable(pending, [0]);

        Assert.Empty(pending);
        var move = Assert.Single(sent);
        Assert.Equal(new FixVec2(Fix.FromInt(-MessageLimits.MaxCoordinate), Fix.FromInt(10)), move.TargetPos);
    }

    [Fact]
    public void Local_heavy_orders_wait_at_the_simulation_budget_so_none_is_lost()
    {
        // Three orders of half the simulation's budget each: the third would be ignored by the simulation, so it waits.
        int units = Simulation.CommandBudgetPerTick / 2 - 1;
        var pending = Enumerable.Range(0, 3).Select(i => Command.Stop(0, Ids(units, 1 + units * i))).ToList();

        var first = MessageLimits.TakeSendable(pending, [0]);
        var second = MessageLimits.TakeSendable(pending, [0]);

        Assert.Equal(2, first.Count);
        Assert.Equal(1 + 2 * units, Assert.Single(second).Units[0]);
        Assert.Empty(pending);
    }

    [Fact]
    public void Each_player_of_a_seat_has_its_own_bounds()
    {
        var withinEach = Enumerable.Range(0, MessageLimits.MaxCommandsPerPlayer).SelectMany(_ => new[] { Command.Stop(0, [1]), Command.Stop(3, [1]) }).ToList();
        var oneOver = withinEach.Append(Command.Stop(3, [1])).ToList();

        Assert.Null(MessageLimits.CheckCommands(withinEach, [0, 3]));
        Assert.Contains("joueur 3", MessageLimits.CheckCommands(oneOver, [0, 3]));
    }

    [Fact]
    public void The_bounds_leave_room_for_honest_play()
    {
        // Whatever exceeds the simulation's budget is never executed: cutting above it costs an honest player nothing.
        Assert.True(MessageLimits.MaxCommandsPerPlayer >= Simulation.CommandBudgetPerTick);
        Assert.True(MessageLimits.MaxUnitsPerCommand >= Simulation.CommandBudgetPerTick - 1);
        Assert.True(MessageLimits.MaxPointsPerPlayer >= Simulation.CommandBudgetPerTick);
        Assert.True(MessageLimits.MaxCoordinate > MapSizes.Huge);

        // The heaviest input that passes the checks, for the most players one seat can hold.
        var perPlayer = new List<Command>();
        for (int player = 0; player < MatchSetup.MaxPlayers; player++)
        {
            int units = MessageLimits.MaxPointsPerPlayer - MessageLimits.MaxCommandsPerPlayer;
            perPlayer.Add(Command.Stop(player, Ids(units)));
            perPlayer.AddRange(Enumerable.Range(0, MessageLimits.MaxCommandsPerPlayer - 1).Select(_ => Command.Resign(player)));
        }
        Assert.Null(MessageLimits.CheckCommands(perPlayer, Enumerable.Range(0, MatchSetup.MaxPlayers).ToList()));
        var message = MessageCodec.Encode(new InputMessage(0, int.MaxValue, Command.Serialize(perPlayer)));
        Assert.True(message.Length <= MessageLimits.MaxMessageBytes, $"{message.Length} bytes");
    }

    [Fact]
    public void Hard_bots_play_several_minutes_without_any_cut()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var match = NetHarness.Match(seats: 2, players: 4);
        var peers = NetHarness.Connect(net, match, bot: p => BotFactory.CreateBot(BotLevel.Hard, p, seed: (ulong)p + 1));

        NetHarness.RunUntil(net, peers, 6 * OneMinute);

        Assert.All(peers, p => Assert.Null(p.Session.DisconnectReason));
        Assert.All(peers, p => Assert.False(p.Session.HostLost));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
    }

    [Fact]
    public void Host_lobby_refuses_a_frame_too_big_and_trims_long_names()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content);
        var named = new ClientLobby(net.Connect(), content, new string('x', 500));
        var flooder = net.Connect();
        flooder.Send(Peers.Host, new byte[MessageLimits.MaxMessageBytes + 1]);
        RejectMessage? told = null;

        NetHarness.Pump(net, () =>
        {
            host.Poll();
            named.Poll();
            while (flooder.TryReceive(out var e))
                if (e.Kind == TransportEventKind.Data && MessageCodec.TryDecode(e.Data) is RejectMessage r) told = r;
            return told != null && host.Guests.Count == 1;
        });

        Assert.Contains("trop grand", told!.Reason);
        Assert.Equal(MessageLimits.MaxNameLength, host.Guests[0].Name.Length);
    }

    [Fact]
    public void Over_tcp_a_message_too_big_cuts_the_client_with_a_reason()
    {
        var content = GameContent.CreateDefault();
        using var hostTransport = TcpHostTransport.Listen(0);
        using var clientTransport = TcpClientTransport.Connect("localhost", hostTransport.Port, TimeSpan.FromSeconds(5));
        var host = new HostLobby(hostTransport, content);
        var client = new ClientLobby(clientTransport, content, "tcp");
        Wait(() => { host.Poll(); client.Poll(); return host.Guests.Count == 1; });
        var hostResult = host.Start(NetHarness.Match(seats: 2, players: 2));
        Wait(() => { client.Poll(); return client.State == ClientLobbyState.Started; });
        var hostSession = LockstepSession.FromLobby(hostResult);
        var clientSession = LockstepSession.FromLobby(client.Result!);

        var big = new byte[MessageLimits.MaxMessageBytes * 2];
        big[0] = (byte)MessageType.Input;
        big[1] = 1;
        clientTransport.Send(Peers.Host, big);
        Wait(() => { hostSession.Poll(); clientSession.Poll(); return clientSession.HostLost; });

        Assert.Contains("trop grand", hostSession.DisconnectReason);
        Assert.Contains("trop grand", clientSession.DisconnectReason);
    }

    [Fact]
    public void Over_tcp_a_length_prefix_beyond_the_frame_bound_closes_the_connection_unread()
    {
        using var hostTransport = TcpHostTransport.Listen(0);
        using var raw = new TcpClient("localhost", hostTransport.Port);
        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, int.MaxValue);
        raw.GetStream().Write(header);

        var events = Drain(hostTransport);

        Assert.Equal([TransportEventKind.Connected, TransportEventKind.Disconnected], events.Select(e => e.Kind));
    }

    [Fact]
    public void Over_tcp_a_peer_sending_faster_than_the_game_reads_is_cut()
    {
        using var hostTransport = TcpHostTransport.Listen(0);
        using var raw = new TcpClient("localhost", hostTransport.Port);
        var frame = new byte[4 + MessageLimits.MaxMessageBytes];
        BinaryPrimitives.WriteInt32LittleEndian(frame, MessageLimits.MaxMessageBytes);
        try
        {
            // Nobody polls the host meanwhile: what it receives piles up in its queue.
            for (int i = 0; i < 400; i++) raw.GetStream().Write(frame);
        }
        catch (IOException) { }

        var events = Drain(hostTransport);

        Assert.Equal(TransportEventKind.Disconnected, events[^1].Kind);
        Assert.InRange(events.Sum(e => (long)e.Data.Length), 1, 4L * 1024 * 1024);
    }

    private static (InMemoryNetwork, List<Peer>) ThreeSeats()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 3, players: 3));
        NetHarness.RunUntil(net, peers, 100);
        return (net, peers);
    }

    /// <summary>The host cuts the seat and says why, the seat learns why, the others play on without it and agree.</summary>
    private static void AssertCut(InMemoryNetwork net, List<Peer> peers, int seat, string? reason = null)
    {
        var cut = peers[seat];
        var others = peers.Where(p => p != cut).ToList();
        NetHarness.RunUntil(net, others, OneMinute);
        NetHarness.Pump(net, () => cut.Session.HostLost, [cut]);

        Assert.StartsWith($"Siège {seat} déconnecté", peers[0].Session.DisconnectReason);
        Assert.Contains(reason ?? "", peers[0].Session.DisconnectReason);
        Assert.NotNull(cut.Session.DisconnectReason);
        Assert.Contains(reason ?? "", cut.Session.DisconnectReason);
        Assert.All(others, p => Assert.True(p.Sim.Players[seat].Defeated));
        Assert.Single(others.Select(p => p.Sim.ComputeHash()).Distinct());
        Assert.All(others, p => Assert.Null(p.Session.Desync));
    }

    private static List<TransportEvent> Drain(ITransport transport)
    {
        var events = new List<TransportEvent>();
        Wait(() =>
        {
            while (transport.TryReceive(out var e)) events.Add(e);
            return events.Count > 0 && events[^1].Kind == TransportEventKind.Disconnected;
        });
        return events;
    }

    private static void Wait(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!done())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException();
            Thread.Sleep(5);
        }
    }
}
