using System.IO;
using Kardashev.Bots;
using Kardashev.Net.Diagnostics;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Net.Tests;

/// <summary>
/// Players who drop and come back: the host holds the seat and the match waits, the player takes the seat back
/// with its token and replays the history, or bots take it over, or it is dropped. Also desync dumps and a
/// network match resumed from a save.
/// </summary>
public class ReconnectionTests
{
    private const int OneMinute = 60 * Simulation.TicksPerSecond;
    private static readonly LockstepConfig Holding = new() { HoldAbsentSeats = true };

    private static List<Peer> Start(InMemoryNetwork net, int seats, int players, bool keepDumps = false) =>
        NetHarness.Connect(net, NetHarness.Match(seats, players), _ => Holding with { KeepDumps = keepDumps });

    /// <summary>Cuts the client of <paramref name="seat"/> like a wifi drop, until the host notices and holds its seat.</summary>
    private static void DropUntilAbsent(InMemoryNetwork net, List<Peer> peers, int seat)
    {
        net.Blackhole(peers[seat].Transport);
        var remaining = peers.Where((_, i) => i != seat).ToList();
        NetHarness.Pump(net, () =>
        {
            foreach (var p in remaining) p.Session.Update(p.Sim, NetHarness.FrameMs / 1000.0);
            return peers[0].Session.AbsentSeats.ContainsKey(seat);
        }, maxMs: 20_000);
    }

    [Fact]
    public void A_dropped_client_takes_its_seat_back_and_the_match_goes_on_in_sync()
    {
        var net = new InMemoryNetwork(new NetworkConditions(30, 20), seed: 5);
        var peers = Start(net, seats: 2, players: 3);
        NetHarness.RunUntil(net, peers, OneMinute / 2);

        DropUntilAbsent(net, peers, seat: 1);
        int frozen = peers[0].Sim.Tick;
        NetHarness.Pump(net, () => { peers[0].Session.Update(peers[0].Sim, 0.01); return false; }, maxMs: 5000, throwOnTimeout: false);
        Assert.Equal(frozen, peers[0].Sim.Tick);
        Assert.True(peers[0].Session.IsWaiting);

        var back = NetHarness.Rejoin(net, [peers[0]], 1, peers[1].Session.TokenOf(1)!.Value, Holding);
        Assert.Equal(frozen, back.Sim.Tick);
        Assert.Equal(peers[0].Sim.ComputeHash(), back.Sim.ComputeHash());
        var now = new List<Peer> { peers[0], back };
        NetHarness.RunUntil(net, now, 2 * OneMinute);
        NetHarness.Pump(net, () => now.All(p => p.Session.IsHashConfirmed(2 * OneMinute)), now);

        Assert.Empty(peers[0].Session.AbsentSeats);
        Assert.All(now, p => Assert.Null(p.Session.Desync));
        Assert.Equal(peers[0].Sim.ComputeHash(), back.Sim.ComputeHash());
        Assert.False(back.Sim.Players[1].Defeated);
    }

    [Fact]
    public void A_client_survives_several_drops_in_a_row()
    {
        var net = new InMemoryNetwork(new NetworkConditions(40, 60), seed: 9);
        var peers = Start(net, seats: 2, players: 2);
        var client = peers[1];
        for (int round = 1; round <= 3; round++)
        {
            NetHarness.RunUntil(net, [peers[0], client], round * OneMinute / 2);
            DropUntilAbsent(net, [peers[0], client], seat: 1);
            client = NetHarness.Rejoin(net, [peers[0]], 1, client.Session.TokenOf(1)!.Value, Holding);
        }
        var now = new List<Peer> { peers[0], client };
        NetHarness.RunUntil(net, now, 2 * OneMinute);
        NetHarness.Pump(net, () => now.All(p => p.Session.IsHashConfirmed(2 * OneMinute)), now);

        Assert.All(now, p => Assert.Null(p.Session.Desync));
        Assert.Equal(peers[0].Sim.ComputeHash(), client.Sim.ComputeHash());
    }

    [Fact]
    public void Bots_play_an_absent_seat_until_its_player_comes_back()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = Start(net, seats: 3, players: 3);
        NetHarness.RunUntil(net, peers, OneMinute / 2);
        DropUntilAbsent(net, peers, seat: 2);
        var remaining = peers.Take(2).ToList();
        var gathered = peers[0].Sim.Players[2].TotalGathered;

        peers[0].Session.ReplaceWithBots(2, [new BasicBot(2)]);
        NetHarness.RunUntil(net, remaining, OneMinute + OneMinute / 2);

        Assert.Empty(peers[0].Session.AbsentSeats);
        Assert.Contains(2, peers[0].Session.BotPlayedSeats);
        Assert.True(peers[0].Sim.Players[2].TotalGathered > gathered + Fix.FromInt(100), "the bots did not play the seat");
        Assert.Equal(peers[0].Sim.ComputeHash(), peers[1].Sim.ComputeHash());

        var back = NetHarness.Rejoin(net, remaining, 2, peers[2].Session.TokenOf(2)!.Value, Holding);
        var now = new List<Peer> { peers[0], peers[1], back };
        NetHarness.RunUntil(net, now, 2 * OneMinute + OneMinute / 2);
        NetHarness.Pump(net, () => now.All(p => p.Session.IsHashConfirmed(2 * OneMinute + OneMinute / 2)), now);

        Assert.Empty(peers[0].Session.BotPlayedSeats);
        Assert.Single(now.Select(p => p.Sim.ComputeHash()).Distinct());
        Assert.All(now, p => Assert.Null(p.Session.Desync));
    }

    [Fact]
    public void Dropping_an_absent_seat_makes_its_players_resign_everywhere()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var peers = Start(net, seats: 3, players: 3);
        NetHarness.RunUntil(net, peers, OneMinute / 2);
        DropUntilAbsent(net, peers, seat: 2);

        peers[0].Session.DropSeat(2);
        var remaining = peers.Take(2).ToList();
        NetHarness.RunUntil(net, remaining, OneMinute);

        Assert.All(remaining, p => Assert.True(p.Sim.Players[2].Defeated));
        Assert.Equal(remaining[0].Sim.ComputeHash(), remaining[1].Sim.ComputeHash());
        var refused = ClientLobby.Rejoin(net.Connect(), GameContent.CreateDefault(), 2, peers[2].Session.TokenOf(2)!.Value);
        NetHarness.Pump(net, () => { refused.Poll(); return refused.State == ClientLobbyState.Rejected; }, remaining);
        Assert.Contains("libérée", refused.RejectReason);
    }

    [Fact]
    public void A_rejoin_with_another_seats_token_or_a_wrong_token_is_refused()
    {
        var net = new InMemoryNetwork(new NetworkConditions(10));
        var peers = Start(net, seats: 3, players: 3);
        NetHarness.RunUntil(net, peers, 100);
        var content = GameContent.CreateDefault();

        var guess = ClientLobby.Rejoin(net.Connect(), content, 1, 12345);
        var stolen = ClientLobby.Rejoin(net.Connect(), content, 1, peers[2].Session.TokenOf(2)!.Value);
        NetHarness.Pump(net, () => { guess.Poll(); stolen.Poll(); return guess.State == ClientLobbyState.Rejected && stolen.State == ClientLobbyState.Rejected; }, peers);

        Assert.Contains("pas le vôtre", guess.RejectReason);
        Assert.Contains("pas le vôtre", stolen.RejectReason);
        Assert.Null(peers[1].Session.TokenOf(2));
        NetHarness.RunUntil(net, peers, 400);
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
    }

    [Fact]
    public void A_connection_that_never_identifies_itself_is_closed()
    {
        var net = new InMemoryNetwork();
        var peers = Start(net, seats: 2, players: 2);
        var silent = net.Connect();
        bool closed = false;

        NetHarness.Pump(net, () =>
        {
            while (silent.TryReceive(out var e)) closed |= e.Kind == TransportEventKind.Disconnected;
            return closed;
        }, peers, maxMs: 15_000);
        Assert.True(closed);
    }

    [Fact]
    public void A_silent_connection_in_the_lobby_is_closed_and_a_real_guest_still_gets_in()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var lobby = new HostLobby(net.CreateHost(), content, clockMs: () => net.NowMs);
        var silent = net.Connect();
        bool closed = false;
        for (int i = 0; i < 120 && !closed; i++)
        {
            net.Advance(100);
            lobby.Poll();
            while (silent.TryReceive(out var e)) closed |= e.Kind == TransportEventKind.Disconnected;
        }
        Assert.True(closed);
        Assert.True(net.NowMs > HostLobby.HelloTimeoutMs);

        var guest = new ClientLobby(net.Connect(), content, "Ami");
        for (int i = 0; i < 50 && lobby.Guests.Count == 0; i++) { net.Advance(20); lobby.Poll(); guest.Poll(); }
        Assert.Single(lobby.Guests);
    }

    [Fact]
    public void A_reconnection_while_the_host_still_believes_the_old_link_alive_replaces_it()
    {
        var net = new InMemoryNetwork(new NetworkConditions(20));
        var peers = Start(net, seats: 2, players: 2);
        NetHarness.RunUntil(net, peers, OneMinute / 4);
        net.Blackhole(peers[1].Transport);

        // Right away, before the host's timeout: the client noticed first (or restarted the game).
        var back = NetHarness.Rejoin(net, [peers[0]], 1, peers[1].Session.TokenOf(1)!.Value, Holding);
        var now = new List<Peer> { peers[0], back };
        NetHarness.RunUntil(net, now, OneMinute);

        Assert.Empty(peers[0].Session.AbsentSeats);
        Assert.Equal(peers[0].Sim.ComputeHash(), back.Sim.ComputeHash());
    }

    [Fact]
    public void After_a_desync_each_machine_holds_both_state_dumps()
    {
        var net = new InMemoryNetwork(new NetworkConditions(10));
        var peers = Start(net, seats: 2, players: 2, keepDumps: true);
        // A bug only one machine has: its workers gather twice as fast.
        peers[1] = peers[1] with { Sim = Simulation.Create(peers[1].Sim.Setup, NetHarness.AlteredContent()) };
        NetHarness.Pump(net, () =>
        {
            foreach (var p in peers) p.Session.Update(p.Sim, NetHarness.FrameMs / 1000.0);
            return peers.All(p => p.Session.RemoteDumps.Count == 1);
        }, maxMs: 120_000);

        int tick = peers[0].Session.Desync!.Tick;
        Assert.Equal(tick, peers[1].Session.Desync!.Tick);
        var (remoteTick, remote) = peers[0].Session.RemoteDumps[1];
        Assert.Equal(tick, remoteTick);
        Assert.NotEmpty(StateDump.Diff(peers[0].Session.DumpAt(tick)!, remote));
        Assert.Equal(peers[0].Session.DumpAt(tick), peers[1].Session.RemoteDumps[0].Text);
    }

    [Fact]
    public void A_saved_network_match_resumes_with_the_same_players_in_sync()
    {
        var content = GameContent.CreateDefault();
        var first = new InMemoryNetwork(new NetworkConditions(20, 10));
        var match = NetHarness.Match(seats: 2, players: 3);
        var peers = NetHarness.Connect(first, match, _ => Holding);
        var recorder = new ReplayRecorder(match.Setup, content);
        peers[1].Session.TickExecuted += recorder.Record;
        NetHarness.RunUntil(first, peers, OneMinute);
        // The client's own copy of the match: any machine's autosave can be resumed.
        var save = new SaveGame { Replay = recorder.Snapshot(peers[1].Sim), Snapshots = [StateSnapshot.Take(peers[1].Sim)] };
        var bytes = new MemoryStream();
        save.Write(bytes);
        bytes.Position = 0;
        var loaded = SaveGame.Read(bytes);

        var net = new InMemoryNetwork(new NetworkConditions(20, 10));
        var host = new HostLobby(net.CreateHost(), content);
        var guest = new ClientLobby(net.Connect(), content, "ami");
        NetHarness.Pump(net, () => { host.Poll(); guest.Poll(); return host.Guests.Count == 1; });
        var hostSim = loaded.Restore(content);
        Assert.Equal(OneMinute, loaded.ResumedFromTick);
        var resume = new ResumeData
        {
            Tick = loaded.Replay.FinalTick, NextSendTick = loaded.Replay.FinalTick, Frames = loaded.Replay.Frames,
            Checkpoint = (loaded.Replay.FinalTick, loaded.Replay.FinalHash), State = loaded.Snapshots[^1],
        };
        var hostResult = host.Start(match, resume);
        NetHarness.Pump(net, () => { guest.Poll(); return guest.State == ClientLobbyState.Started; });
        var hostBots = match.PlayersOf(0).Select(p => (IBot)new BasicBot(p)).ToList();
        var resumed = new List<Peer>
        {
            new(hostSim, LockstepSession.FromLobby(hostResult, hostBots, Holding with { ClockMs = () => net.NowMs }), hostResult.Transport),
            NetHarness.Resume(net, guest.Result!, content, Holding),
        };

        Assert.Equal(OneMinute, resumed[1].Sim.Tick);
        NetHarness.RunUntil(net, resumed, 2 * OneMinute);
        NetHarness.Pump(net, () => resumed.All(p => p.Session.IsHashConfirmed(2 * OneMinute)), resumed);
        Assert.Equal(resumed[0].Sim.ComputeHash(), resumed[1].Sim.ComputeHash());
        Assert.All(resumed, p => Assert.Null(p.Session.Desync));
    }

    [Fact]
    public void Resume_data_refuses_garbage_and_decompression_bombs()
    {
        Assert.Throws<InvalidDataException>(() => ResumeData.Decode([1, 2, 3], 2));
        var bomb = new MemoryStream();
        using (var gz = new System.IO.Compression.GZipStream(bomb, System.IO.Compression.CompressionLevel.SmallestSize, leaveOpen: true))
        {
            var zeros = new byte[1024 * 1024];
            for (int i = 0; i < 80; i++) gz.Write(zeros);
        }
        Assert.True(bomb.Length < 1024 * 1024);
        Assert.Throws<InvalidDataException>(() => ResumeData.Decode(bomb.ToArray(), 2));

        var valid = new ResumeData { Tick = 10, NextSendTick = 12, Frames = [new ReplayFrame(3, [0, 0])], Pending = [new PendingInput(1, 11, [0, 0])], Left = [(1, 5)] };
        var back = ResumeData.Decode(valid.Encode(), 2);
        Assert.Equal((10, 12, 1, 1, 1), (back.Tick, back.NextSendTick, back.Frames.Count, back.Pending.Count, back.Left.Count));
        Assert.Null(back.State);
        Assert.Throws<InvalidDataException>(() => ResumeData.Decode(valid.Encode(), 1));

        // A snapshot from after the resume tick is refused before anything is loaded.
        var late = valid with { State = new StateSnapshot(11, 0, SimBuild.Current, [1, 2, 3]) };
        Assert.Throws<InvalidDataException>(() => ResumeData.Decode(late.Encode(), 2));
        var withState = ResumeData.Decode((valid with { State = new StateSnapshot(10, 5, SimBuild.Current, [1, 2, 3]) }).Encode(), 2);
        Assert.Equal((10, 5UL, 3), (withState.State!.Tick, withState.State.Hash, withState.State.Compressed.Length));
    }

    [Fact]
    public void Resume_message_round_trips_and_a_client_refuses_a_resume_for_another_seat()
    {
        var match = NetHarness.Match(seats: 3, players: 3);
        var m = (ResumeMessage)MessageCodec.TryDecode(MessageCodec.Encode(new ResumeMessage(2, match, 99, 1234)))!;
        Assert.Equal((2, 99UL, 1234, 3), (m.Seat, m.Token, m.HistoryBytes, m.Match.SeatCount));

        var net = new InMemoryNetwork();
        var hostTransport = net.CreateHost();
        var client = ClientLobby.Rejoin(net.Connect(), GameContent.CreateDefault(), 1, 7);
        NetHarness.Pump(net, () => { client.Poll(); return client.State == ClientLobbyState.WaitingForStart; });
        hostTransport.Send(1, MessageCodec.Encode(new ResumeMessage(2, match, 7, 10)));
        NetHarness.Pump(net, () => { client.Poll(); return client.State == ClientLobbyState.Rejected; });
    }
}
