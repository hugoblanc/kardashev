using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Protocol;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Tests;

public class LobbyAndReplayTests
{
    [Fact]
    public void Host_refuses_a_client_with_different_content()
    {
        var net = new InMemoryNetwork(new NetworkConditions(10));
        var host = new HostLobby(net.CreateHost(), GameContent.CreateDefault());
        var client = new ClientLobby(net.Connect(), NetHarness.AlteredContent(), "modded");

        NetHarness.Pump(net, () => { host.Poll(); client.Poll(); return client.State == ClientLobbyState.Rejected; });

        Assert.Empty(host.Guests);
        Assert.Contains("Contenu du jeu différent", client.RejectReason);
        Assert.Contains("modded", host.LastRejection);
    }

    [Fact]
    public void Host_refuses_another_protocol_version()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var host = new HostLobby(net.CreateHost(), content);
        var client = new ClientLobby(net.Connect(), content, "old", protocolVersion: MessageCodec.ProtocolVersion + 1);

        NetHarness.Pump(net, () => { host.Poll(); client.Poll(); return client.State == ClientLobbyState.Rejected; });

        Assert.Contains("Version du protocole", client.RejectReason);
    }

    [Fact]
    public void Content_fingerprint_is_stable_and_sensitive()
    {
        Assert.Equal(ContentFingerprint.Compute(GameContent.CreateDefault()), ContentFingerprint.Compute(GameContent.CreateDefault()));
        Assert.NotEqual(ContentFingerprint.Compute(GameContent.CreateDefault()), ContentFingerprint.Compute(NetHarness.AlteredContent()));
        Assert.Contains("GatherRate", ContentFingerprint.Describe(GameContent.CreateDefault()));
    }

    /// <summary>
    /// Lot 1 of plan-technique-age4.md: the Exotic matter added to every price and the maps' "Where" text keep the
    /// fingerprint of content that does not use them, so the saves and replays of ages 1 to 3 stay readable; a price in
    /// Exotic matter is fingerprinted as soon as one exists.
    /// </summary>
    [Fact]
    public void Content_fingerprint_skips_what_the_older_content_does_not_use()
    {
        string text = ContentFingerprint.Describe(GameContent.CreateDefault());
        Assert.DoesNotContain("Where=", text);
        Assert.DoesNotContain("ExoticMatter=0;", text);
        Assert.Contains("Flux=0;", text);

        var content = GameContent.CreateDefault();
        var worker = content.Units["worker"];
        typeof(UnitDef).GetProperty(nameof(UnitDef.Cost))!.SetValue(worker, worker.Cost with { ExoticMatter = 5 });
        Assert.Contains("ExoticMatter=5;", ContentFingerprint.Describe(content));
        Assert.NotEqual(ContentFingerprint.Compute(GameContent.CreateDefault()), ContentFingerprint.Compute(content));
    }

    /// <summary>
    /// What leaves the content fingerprint must never be read by the simulation: only the display texts listed here, each
    /// checked by a reviewer. A property added to the list is a protocol decision, not a convenience.
    /// </summary>
    [Fact]
    public void Only_listed_display_texts_leave_the_content_fingerprint()
    {
        var marked = typeof(GameContent).Assembly.GetTypes()
            .SelectMany(t => t.GetProperties())
            .Where(p => p.IsDefined(typeof(NotInFingerprintAttribute), false))
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}").Order().ToList();
        Assert.Equal(["TheatreDef.Where"], marked);
    }

    [Fact]
    public void Clients_receive_the_match_and_their_seat()
    {
        var net = new InMemoryNetwork(new NetworkConditions(30, 20));
        var match = NetHarness.Match(seats: 3, players: 4);
        var peers = NetHarness.Connect(net, match);

        Assert.Equal([0, 1, 2], peers.Select(p => p.Session.LocalSeat));
        Assert.All(peers, p => Assert.Equal(match.Setup.Seed, p.Sim.Setup.Seed));
        Assert.Equal([0, 3], peers[0].Session.LocalPlayers.Order());
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
    }

    [Fact]
    public void A_late_client_is_refused_once_the_match_started()
    {
        var net = new InMemoryNetwork();
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2));
        var late = new ClientLobby(net.Connect(), GameContent.CreateDefault(), "late");

        NetHarness.Pump(net, () => { late.Poll(); return late.State == ClientLobbyState.Rejected; }, peers);

        Assert.Contains("déjà commencé", late.RejectReason);
    }

    [Fact]
    public void Replay_of_a_network_match_reaches_the_same_hash()
    {
        var net = new InMemoryNetwork(new NetworkConditions(40, 30));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 3));
        var content = GameContent.CreateDefault();
        var recorder = ReplayRecorder.Attach(peers[1].Session, content);
        NetHarness.RunUntil(net, peers, 2 * 60 * Simulation.TicksPerSecond + 7);

        var path = Path.Combine(Path.GetTempPath(), $"kd-replay-{Guid.NewGuid():N}.kdr");
        try
        {
            recorder.Finish(peers[1].Sim).Save(path);
            var loaded = Replay.Load(path);
            var check = ReplayPlayer.Verify(loaded, content);

            Assert.True(check.Ok, check.Message);
            Assert.Equal(peers[0].Sim.ComputeHash(), check.FinalHash);
            Assert.Equal(peers[1].Sim.Tick, check.FinalTick);
            Assert.True(loaded.Checkpoints.Count >= 120);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_tampered_replay_reports_the_first_bad_checkpoint()
    {
        var match = NetMatch.Local(new MatchSetup { Seed = 3 }, 0, 1);
        var sim = Simulation.Create(match.Setup);
        var session = LockstepSession.Offline(match, [new BasicBot(0), new BasicBot(1)]);
        var content = GameContent.CreateDefault();
        var recorder = ReplayRecorder.Attach(session, content);
        while (sim.Tick < 1200) session.TryAdvance(sim);
        var replay = recorder.Finish(sim);
        // The first orders (workers sent to gather) always change the state; a later frame may repeat an order already given.
        var removed = replay.Frames[0];
        replay.Frames.Remove(removed);

        var check = ReplayPlayer.Verify(replay, content);

        Assert.False(check.Ok);
        Assert.NotNull(check.FirstBadCheckpoint);
        Assert.InRange(check.FirstBadCheckpoint!.Value, removed.Tick + 1, removed.Tick + match.HashInterval);
        Assert.False(ReplayPlayer.Verify(replay, NetHarness.AlteredContent()).Ok);
    }

    [Fact]
    public void Match_setup_survives_the_wire_with_teams_and_options()
    {
        var setup = new MatchSetup
        {
            Seed = 77, MapSize = MapSizes.Medium, MapType = MapType.Highlands, StartingResources = ResourceLevel.High,
            PlanetaryVictory = false,
            Players = [new("usa", 0), new("china", 1, GatherBonusPercent: 20), new("china", 0), new("usa", 1)],
        };
        using var stream = new MemoryStream();
        MessageCodec.WriteSetup(new BinaryWriter(stream), setup);
        stream.Position = 0;
        var back = MessageCodec.ReadSetup(new BinaryReader(stream));
        Assert.Equal(setup with { Players = [] }, back with { Players = [] });
        Assert.Equal(setup.Players, back.Players);

        // A setup no match could be played from is refused at the wire.
        stream.SetLength(0);
        MessageCodec.WriteSetup(new BinaryWriter(stream), setup with { Players = [new("usa", -1), new("china", 0)] });
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => MessageCodec.ReadSetup(new BinaryReader(stream)));

        // Nor a gathering bonus above the cap.
        stream.SetLength(0);
        MessageCodec.WriteSetup(new BinaryWriter(stream), setup with { Players = [new("usa", 0, GatherBonusPercent: 101), new("china", 1)] });
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => MessageCodec.ReadSetup(new BinaryReader(stream)));
        Assert.Throws<System.ArgumentException>(() => Simulation.Create(setup with { Players = [new("usa", 0, GatherBonusPercent: -5), new("china", 1)] }));
    }

    [Fact]
    public void A_replay_written_before_the_gathering_bonus_still_reads()
    {
        // Format 6 as it was written before 2026-12-11: the seats have a nation and a team, no bonus byte.
        using var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write(0x5052444Bu);
        w.Write(6);
        w.Write("empreinte");
        w.Write(5UL); w.Write(MapSizes.Small); w.Write((byte)MapType.Continent); w.Write((byte)ResourceLevel.Standard); w.Write(true); w.Write((byte)1);
        w.Write((byte)2); w.Write("usa"); w.Write(0); w.Write("china"); w.Write(1);
        w.Write(Kardashev.Sim.Scenarios.ScenarioCatalog.Default);
        w.Write(0); w.Write(0UL); w.Write(0); w.Write(0);
        stream.Position = 0;
        var replay = Replay.Read(stream);
        Assert.Equal([new PlayerSetup("usa", 0), new PlayerSetup("china", 1)], replay.Setup.Players);
        Assert.Equal(5UL, replay.Setup.Seed);
    }
}
