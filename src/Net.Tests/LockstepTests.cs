using Kardashev.Bots;
using Kardashev.Net.Diagnostics;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Net.Tests;

public class LockstepTests
{
    private const int OneMinute = 60 * Simulation.TicksPerSecond;

    [Theory]
    [InlineData(3, 4, 60, 40, false, 3)]
    [InlineData(2, 2, 30, 80, true, 2)]
    public void Machines_linked_by_a_laggy_network_stay_in_sync(int seats, int players, int latencyMs, int jitterMs, bool reorder, int minutes)
    {
        var net = new InMemoryNetwork(new NetworkConditions(latencyMs, jitterMs, reorder), seed: 3);
        var peers = NetHarness.Connect(net, NetHarness.Match(seats, players));
        int end = minutes * OneMinute;

        NetHarness.RunUntil(net, peers, end);
        NetHarness.Pump(net, () => peers.All(p => p.Session.IsHashConfirmed(end)), peers);

        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
        Assert.All(peers[0].Sim.Players, p => Assert.True(p.TotalGathered > Fix.FromInt(500), $"player {p.Index} did nothing"));
        // Round trips of 2 x (latency + jitter) need more than the minimal delay.
        Assert.All(peers, p => Assert.True(p.Session.InputDelay > 2, $"delay {p.Session.InputDelay}"));
    }

    [Fact]
    public void Bots_on_the_host_play_through_the_session()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var match = NetHarness.Match(seats: 2, players: 3);
        var peers = NetHarness.Connect(net, match);
        int botCommandsSeenByClient = 0;
        peers[1].Session.TickExecuted += t => botCommandsSeenByClient += t.Commands.Count(c => c.Player == 2);

        NetHarness.RunUntil(net, peers, OneMinute);

        Assert.True(match.Slots[2] is { Seat: 0, IsBot: true });
        Assert.True(botCommandsSeenByClient > 0);
        Assert.Equal(peers[0].Sim.ComputeHash(), peers[1].Sim.ComputeHash());
    }

    [Fact]
    public void Offline_session_runs_orders_on_the_next_tick()
    {
        var match = NetMatch.Local(new MatchSetup { Seed = 5 }, botPlayers: 1);
        var sim = Simulation.Create(match.Setup);
        var session = LockstepSession.Offline(match, [new BasicBot(1)]);
        var executed = new List<ExecutedTick>();
        session.TickExecuted += executed.Add;

        for (int i = 0; i < 100; i++) Assert.True(session.TryAdvance(sim));
        var worker = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Unit);
        var order = Command.Move(0, [worker.Id], FixVec2.FromInts(10, 10));
        session.SubmitLocal(order);
        Assert.True(session.TryAdvance(sim));

        Assert.Equal(0, session.InputDelay);
        Assert.Contains(executed[^1].Commands, c => c.Type == CommandType.Move && c.Units.SequenceEqual(order.Units));
        Assert.Equal(100, executed[^1].Tick);
        Assert.Equal(OrderKind.Move, worker.Order);
        Assert.Contains(executed, t => t.Commands.Any(c => c.Player == 1));
    }

    [Fact]
    public void Commands_run_in_canonical_order_whatever_the_arrival_order()
    {
        var net = new InMemoryNetwork(new NetworkConditions(5, 60, Reorder: true), seed: 11);
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 3, players: 3),
            _ => new LockstepConfig { AdaptiveDelay = false, InputDelay = 4 });
        var logs = peers.Select(_ => new List<string>()).ToList();
        for (int i = 0; i < peers.Count; i++)
        {
            var log = logs[i];
            peers[i].Session.TickExecuted += t => log.Add($"{t.Tick}:{string.Join("|", t.Commands)}");
        }

        NetHarness.RunUntil(net, peers, OneMinute);

        Assert.Equal(logs[0], logs[1]);
        Assert.Equal(logs[0], logs[2]);
        Assert.All(logs[0], line => Assert.True(IsSortedByPlayer(line), line));
    }

    [Fact]
    public void A_provoked_desync_is_detected_and_the_dumps_show_where()
    {
        var net = new InMemoryNetwork(new NetworkConditions(15, 5));
        var match = NetHarness.Match(seats: 2, players: 2);
        var config = new LockstepConfig { KeepDumps = true, ClockMs = () => net.NowMs };
        var hostTransport = net.CreateHost();
        var clientTransport = net.Connect();
        var host = new Peer(Simulation.Create(match.Setup), new LockstepSession(match, 0, hostTransport, new Dictionary<int, int> { [1] = 1 }, [new BasicBot(0)], config), hostTransport);
        // The client computes differently, as a float-dependent rule would on another CPU.
        var client = new Peer(Simulation.Create(match.Setup, NetHarness.AlteredContent()), new LockstepSession(match, 1, clientTransport, new Dictionary<int, int> { [Peers.Host] = 0 }, [new BasicBot(1)], config), clientTransport);
        var peers = new[] { host, client };
        DesyncReport? raised = null;
        host.Session.Desynced += r => raised = r;

        NetHarness.Pump(net, () =>
        {
            foreach (var p in peers) p.Session.Update(p.Sim, NetHarness.FrameMs / 1000.0);
            return host.Session.Desync != null && client.Session.Desync != null;
        }, maxMs: 120_000);

        var report = host.Session.Desync!;
        Assert.Same(report, raised);
        Assert.Equal(report.Tick, client.Session.Desync!.Tick);
        Assert.Equal(0, report.Tick % match.HashInterval);
        Assert.True(report.LastAgreedTick < report.Tick);
        Assert.Contains($"tick {report.Tick}", report.ToString());

        var diff = StateDump.Diff(host.Session.DumpAt(report.Tick)!, client.Session.DumpAt(report.Tick)!);
        Assert.Contains(diff, d => d.Contains("A: player") || d.Contains("A: entity"));
        if (report.LastAgreedTick >= 0 && host.Session.DumpAt(report.LastAgreedTick) is string before)
            Assert.Empty(StateDump.Diff(before, client.Session.DumpAt(report.LastAgreedTick)!));
    }

    [Fact]
    public void A_client_that_leaves_resigns_and_the_others_carry_on()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 3, players: 3));
        NetHarness.RunUntil(net, peers, OneMinute / 2);

        peers[2].Transport.Dispose();
        var remaining = peers.Take(2).ToList();
        NetHarness.RunUntil(net, remaining, OneMinute);

        Assert.All(remaining, p => Assert.True(p.Sim.Players[2].Defeated));
        Assert.All(remaining, p => Assert.False(p.Sim.Players[0].Defeated));
        Assert.Equal(remaining[0].Sim.ComputeHash(), remaining[1].Sim.ComputeHash());
        Assert.All(remaining, p => Assert.Null(p.Session.Desync));
    }

    [Fact]
    public void A_client_waits_and_reports_who_it_waits_for()
    {
        var net = new InMemoryNetwork(new NetworkConditions(200));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2), _ => new LockstepConfig { AdaptiveDelay = false, InputDelay = 2 });
        var client = peers[1];

        while (client.Session.TryAdvance(client.Sim)) { }

        Assert.True(client.Session.IsWaiting);
        Assert.Equal([0], client.Session.WaitingForSeats);
    }

    [Fact]
    public void A_lagging_machine_catches_up()
    {
        var net = new InMemoryNetwork(new NetworkConditions(10));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2), _ => new LockstepConfig { AdaptiveDelay = false, InputDelay = 6 });
        NetHarness.RunUntil(net, peers, 200);

        // The client freezes for one second (a hitch, a window drag) while the host keeps going.
        for (int i = 0; i < 100; i++) { net.Advance(NetHarness.FrameMs); peers[0].Session.Update(peers[0].Sim, NetHarness.FrameMs / 1000.0); }
        int gapAfterFreeze = peers[0].Sim.Tick - peers[1].Sim.Tick;
        for (int i = 0; i < 300; i++)
            foreach (var p in peers) { net.Advance(NetHarness.FrameMs / 2); p.Session.Update(p.Sim, NetHarness.FrameMs / 2000.0); }

        Assert.True(gapAfterFreeze >= 5, $"gap {gapAfterFreeze}");
        Assert.True(System.Math.Abs(peers[0].Sim.Tick - peers[1].Sim.Tick) <= 3, $"{peers[0].Sim.Tick} vs {peers[1].Sim.Tick}");
    }

    [Fact]
    public void Submitting_for_a_remote_player_is_refused()
    {
        var session = LockstepSession.Offline(NetHarness.Match(seats: 1, players: 2));
        var remote = new LockstepSession(NetHarness.Match(2, 2), 1, new InMemoryNetwork().CreateHost(), null);

        session.SubmitLocal(Command.Resign(1));
        Assert.Throws<ArgumentException>(() => remote.SubmitLocal(Command.Resign(0)));
    }

    private static bool IsSortedByPlayer(string line)
    {
        var players = line[(line.IndexOf(':') + 1)..].Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(c => int.Parse(c.Split(' ')[1][1..])).ToList();
        return players.SequenceEqual(players.Order());
    }
}
