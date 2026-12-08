using System.Buffers.Binary;
using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Tests;

/// <summary>MatchSetup.MaxAge on the wire, in replays and in saves (plan-technique-age2.md, lot 2).</summary>
public class MaxAgeFormatTests
{
    private const int UnplayableAge = MatchSetup.MaxSupportedAge + 1;

    private static byte[] Bytes(Action<Stream> write)
    {
        using var ms = new MemoryStream();
        write(ms);
        return ms.ToArray();
    }

    /// <summary>A short bot match recorded as a replay, the way the client records a solo match.</summary>
    private static (Simulation Sim, Replay Replay) Recorded(MatchSetup setup, int ticks = 600)
    {
        var content = GameContent.CreateDefault();
        var sim = Simulation.Create(setup, content);
        IBot[] bots = [new BasicBot(0), new BasicBot(1)];
        var recorder = new ReplayRecorder(setup, content);
        var commands = new List<Command>();
        for (int i = 0; i < ticks; i++)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            recorder.Record(sim.Tick, commands);
            sim.Step(commands);
        }
        return (sim, recorder.Snapshot(sim));
    }

    /// <summary>The second int of a replay or a save is its format version (after the magic number).</summary>
    private static byte[] WithVersion(byte[] file, int version)
    {
        var copy = (byte[])file.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(4), version);
        return copy;
    }

    [Fact]
    public void Max_age_survives_the_wire_and_the_start_message()
    {
        var setup = new MatchSetup { Seed = 5, MaxAge = MatchSetup.MaxSupportedAge };
        var wire = Bytes(s => MessageCodec.WriteSetup(new BinaryWriter(s), setup));
        var back = MessageCodec.ReadSetup(new BinaryReader(new MemoryStream(wire)));
        Assert.Equal(setup.MaxAge, back.MaxAge);

        var match = NetHarness.Match(seats: 2, players: 2);
        match = match with { Setup = match.Setup with { MaxAge = MatchSetup.MaxSupportedAge } };
        var decoded = (StartMessage)MessageCodec.TryDecode(MessageCodec.Encode(new StartMessage(1, match, 42)))!;
        Assert.Equal(MatchSetup.MaxSupportedAge, decoded.Match.Setup.MaxAge);
    }

    [Fact]
    public void A_start_message_with_an_age_this_build_cannot_play_ends_the_wait_with_a_reason()
    {
        var net = new InMemoryNetwork();
        var content = GameContent.CreateDefault();
        var hostTransport = net.CreateHost();
        var host = new HostLobby(hostTransport, content);
        var client = new ClientLobby(net.Connect(), content, "invité");
        NetHarness.Pump(net, () => { host.Poll(); client.Poll(); return host.Guests.Count == 1; });

        // HostLobby.Start validates its match: a forged message stands for a newer or hostile host.
        var match = NetHarness.Match(seats: 2, players: 2);
        match = match with { Setup = match.Setup with { MaxAge = UnplayableAge } };
        hostTransport.Send(host.Guests[0].Peer, MessageCodec.Encode(new StartMessage(1, match, 42)));
        NetHarness.Pump(net, () => { client.Poll(); return client.State != ClientLobbyState.WaitingForStart; });

        Assert.Equal(ClientLobbyState.Rejected, client.State);
        Assert.Contains("partie invalide", client.RejectReason);
        // The client leaves, so the host learns that this seat is gone instead of waiting for it.
        NetHarness.Pump(net, () => hostTransport.TryReceive(out var e) && e.Kind == TransportEventKind.Disconnected);
    }

    [Fact]
    public void A_replay_keeps_its_max_age_and_one_from_an_older_format_is_refused()
    {
        var (sim, replay) = Recorded(new MatchSetup { Seed = 3 });
        var file = Bytes(replay.Write);

        var back = Replay.Read(new MemoryStream(file));
        Assert.Equal(MatchSetup.FirstAge, back.Setup.MaxAge);
        Assert.True(ReplayPlayer.Verify(back, GameContent.CreateDefault()).Ok);
        Assert.Equal(sim.ComputeHash(), back.FinalHash);

        // Format 5 had no MaxAge in its setup: reading it as 6 would shift every field.
        var old = Assert.Throws<InvalidDataException>(() => Replay.Read(new MemoryStream(WithVersion(file, 5))));
        Assert.Contains("format 5", old.Message);
    }

    [Fact]
    public void A_replay_of_an_age_this_build_cannot_play_is_refused()
    {
        var (_, replay) = Recorded(new MatchSetup { Seed = 3 }, ticks: 60);
        // The setup record is not validated on its own: this is what a newer build would write.
        var future = new Replay { ContentFingerprint = replay.ContentFingerprint, Setup = replay.Setup with { MaxAge = UnplayableAge } };
        var e = Assert.Throws<InvalidDataException>(() => Replay.Read(new MemoryStream(Bytes(future.Write))));
        Assert.Contains("Max age", e.Message);
    }

    [Fact]
    public void A_save_resumes_with_its_max_age_and_older_or_unplayable_saves_are_refused_in_french()
    {
        var (sim, replay) = Recorded(new MatchSetup { Seed = 8 }, ticks: 1200);
        var file = Bytes(new SaveGame { Replay = replay, Options = { ["levels"] = "human,Easy" } }.Write);

        var save = SaveGame.Read(new MemoryStream(file));
        Assert.Equal(MatchSetup.FirstAge, save.Replay.Setup.MaxAge);
        var resumed = save.Restore(GameContent.CreateDefault());
        Assert.Equal(sim.Tick, resumed.Tick);
        Assert.Equal(sim.ComputeHash(), resumed.ComputeHash());
        Assert.Equal(MatchSetup.FirstAge, resumed.Setup.MaxAge);

        var old = Assert.Throws<InvalidDataException>(() => SaveGame.Read(new MemoryStream(WithVersion(file, 1))));
        Assert.Equal("Format de sauvegarde 1 non pris en charge (attendu : 2).", old.Message);

        var future = new SaveGame { Replay = new Replay { ContentFingerprint = replay.ContentFingerprint, Setup = replay.Setup with { MaxAge = UnplayableAge } } };
        var unplayable = Assert.Throws<InvalidDataException>(() => SaveGame.Read(new MemoryStream(Bytes(future.Write))));
        Assert.Contains("Sauvegarde", unplayable.Message);
        Assert.Contains("Max age", unplayable.InnerException?.Message);
    }
}
