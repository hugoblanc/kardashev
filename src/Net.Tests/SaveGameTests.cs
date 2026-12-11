using System.Collections.Generic;
using System.IO;
using Kardashev.Bots;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Tests;

public class SaveGameTests
{
    private static IBot[] Bots(ulong seed) =>
        [BotFactory.CreateBot(BotLevel.Normal, 0, BotProfile.Virtuous, seed), BotFactory.CreateBot(BotLevel.Hard, 1, BotProfile.Predator, seed)];

    /// <summary>Plays bots like the client driver does (think, then step), recording every tick.</summary>
    private static void Play(Simulation sim, IBot[] bots, int ticks, ReplayRecorder? recorder = null)
    {
        var commands = new List<Command>();
        for (int i = 0; i < ticks && !sim.IsOver; i++)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            recorder?.Record(sim.Tick, commands);
            sim.Step(commands);
        }
    }

    private static SaveGame RoundTrip(SaveGame save)
    {
        using var ms = new MemoryStream();
        save.Write(ms);
        ms.Position = 0;
        return SaveGame.Read(ms);
    }

    [Theory]
    [InlineData("debut", 3)]
    [InlineData("militaire", 2)]
    public void Reloaded_match_has_the_same_state_and_goes_on_identically(string scenario, int minutes)
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 4, Scenario = scenario };
        var sim = Simulation.Create(setup, content);
        var bots = Bots(4);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, bots, minutes * 60 * Simulation.TicksPerSecond, recorder);

        var save = RoundTrip(new SaveGame { Replay = recorder.Snapshot(sim), Options = { ["level"] = "normal" } });
        Assert.Equal("normal", save.Options["level"]);
        Assert.Equal(scenario, save.Replay.Setup.Scenario);
        var freshBots = Bots(4);
        var reloaded = save.Restore(content, freshBots);
        Assert.Equal(sim.Tick, reloaded.Tick);
        Assert.Equal(sim.ComputeHash(), reloaded.ComputeHash());

        // The bots thought again through the replay: they go on exactly as the original ones.
        Play(sim, bots, 60 * Simulation.TicksPerSecond);
        Play(reloaded, freshBots, 60 * Simulation.TicksPerSecond);
        Assert.Equal(sim.ComputeHash(), reloaded.ComputeHash());
    }

    [Fact]
    public void A_second_save_after_a_reload_keeps_the_whole_history()
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 9 };
        var sim = Simulation.Create(setup, content);
        var bots = Bots(9);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, bots, 1200, recorder);
        var first = RoundTrip(new SaveGame { Replay = recorder.Snapshot(sim) });

        var freshBots = Bots(9);
        var reloaded = first.Restore(content, freshBots);
        var next = new ReplayRecorder(first.Replay);
        Play(reloaded, freshBots, 1200, next);
        Play(sim, bots, 1200);

        var second = RoundTrip(new SaveGame { Replay = next.Snapshot(reloaded) });
        Assert.Equal(sim.ComputeHash(), second.Restore(content, Bots(9)).ComputeHash());
    }

    [Fact]
    public void A_save_from_other_content_or_a_tampered_log_is_refused()
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 2 };
        var sim = Simulation.Create(setup, content);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, Bots(2), 600, recorder);
        var save = new SaveGame { Replay = recorder.Snapshot(sim) };

        var other = Assert.Throws<InvalidDataException>(() => save.Restore(NetHarness.AlteredContent()));
        Assert.Contains("autre version", other.Message);

        save.Replay.FinalHash ^= 1;
        var tampered = Assert.Throws<InvalidDataException>(() => save.Restore(content));
        Assert.Contains("différent", tampered.Message);
    }

    [Fact]
    public void Garbage_is_not_a_save()
    {
        using var ms = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);
        Assert.Throws<InvalidDataException>(() => SaveGame.Read(ms));
    }

    [Fact]
    public void A_finished_match_saved_as_its_replay_replays_to_the_end_without_its_bots()
    {
        // The client's replay of a whole match (user://replays, read by --inspect): the bots' orders are in the log.
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 5 };
        var sim = Simulation.Create(setup, content);
        var bots = Bots(5);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, bots, 900, recorder);
        var resign = new List<Command> { Command.Resign(1) };
        recorder.Record(sim.Tick, resign);
        sim.Step(resign);
        Assert.True(sim.IsOver);

        var reloaded = RoundTrip(new SaveGame { Replay = recorder.Snapshot(sim) }).Restore(content);
        Assert.True(reloaded.IsOver);
        Assert.Equal(sim.Tick, reloaded.Tick);
        Assert.Equal(sim.ComputeHash(), reloaded.ComputeHash());
    }

    /// <summary>A save with a snapshot of its state starts there: nothing is replayed, and the match goes on bit for bit.</summary>
    [Theory]
    [InlineData("debut", 3, 1)]
    [InlineData("galaxie", 2, 4)]
    public void A_save_resumes_from_its_snapshot_and_goes_on_identically(string scenario, int minutes, int maxAge)
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 4, Scenario = scenario, MaxAge = maxAge };
        var sim = Simulation.Create(setup, content);
        var bots = Bots(4);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, bots, minutes * 60 * Simulation.TicksPerSecond, recorder);

        var save = RoundTrip(new SaveGame { Replay = recorder.Snapshot(sim), Snapshots = [StateSnapshot.Take(sim)], ClientState = [1, 2, 3] });
        Assert.Equal([1, 2, 3], save.ClientState);
        int replayed = 0;
        var reloaded = save.Restore(content, afterStep: (_, _) => replayed++);
        Assert.Equal((sim.Tick, 0, (string?)null), (save.ResumedFromTick, replayed, save.SnapshotRefused));
        Assert.Equal(sim.ComputeHash(), reloaded.ComputeHash());

        // The orders of the original's bots, for both: the reloaded match steps exactly like the saved one.
        for (int i = 0; i < 60 * Simulation.TicksPerSecond && !sim.IsOver; i++)
        {
            var commands = new List<Command>();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            reloaded.Step(Command.Deserialize(Command.Serialize(commands)));
            Assert.Equal(sim.ComputeHash(), reloaded.ComputeHash());
        }
    }

    /// <summary>
    /// A snapshot that cannot be used (another build of the game, damaged, another state) is skipped with the reason, and the
    /// save loads anyway by replaying all its orders; an earlier snapshot is used before falling back to tick 0.
    /// </summary>
    [Fact]
    public void An_unusable_snapshot_falls_back_to_the_orders()
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 8 };
        var sim = Simulation.Create(setup, content);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, Bots(8), 600, recorder);
        var early = StateSnapshot.Take(sim);
        Play(sim, Bots(8), 600, recorder);
        var good = StateSnapshot.Take(sim);
        var replay = recorder.Snapshot(sim);

        var cases = new (StateSnapshot Bad, string Why)[]
        {
            (good with { Build = "v1999.01.01-0000000" }, "autre version"),
            (good with { Compressed = [.. good.Compressed[..^7], 1, 2, 3, 4, 5, 6, 7] }, "illisible"),
            (good with { Hash = good.Hash ^ 1 }, "différent"),
        };
        foreach (var (bad, why) in cases)
        {
            var alone = RoundTrip(new SaveGame { Replay = replay, Snapshots = [bad] });
            Assert.Equal(sim.ComputeHash(), alone.Restore(content).ComputeHash());
            Assert.Equal(0, alone.ResumedFromTick);
            Assert.Contains(why, alone.SnapshotRefused);

            var withEarlier = RoundTrip(new SaveGame { Replay = replay, Snapshots = [early, bad] });
            Assert.Equal(sim.ComputeHash(), withEarlier.Restore(content).ComputeHash());
            Assert.Equal(early.Tick, withEarlier.ResumedFromTick);
        }
        Assert.Equal(good.Tick, RoundTrip(new SaveGame { Replay = replay, Snapshots = [early, good] }).Begin(content).Tick);
    }

    /// <summary>Decision of the snapshots' lot: a save of format 2 (before them) still loads, by replaying its orders.</summary>
    [Fact]
    public void A_save_from_before_the_snapshots_still_loads()
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 6 };
        var sim = Simulation.Create(setup, content);
        var recorder = new ReplayRecorder(setup, content);
        Play(sim, Bots(6), 900, recorder);
        using var ms = new MemoryStream();
        new SaveGame { Replay = recorder.Snapshot(sim) }.Write(ms);
        // Format 2: version 2 in the header, and nothing after the replay (no snapshot count, no client state).
        byte[] bytes = ms.ToArray()[..^5];
        System.BitConverter.GetBytes(2).CopyTo(bytes, 4);

        var old = SaveGame.Read(new MemoryStream(bytes));
        Assert.Empty(old.Snapshots);
        Assert.Equal(sim.ComputeHash(), old.Restore(content).ComputeHash());
        Assert.Equal(0, old.ResumedFromTick);
    }

    [Fact]
    public void A_save_with_a_bad_snapshot_or_client_state_header_is_refused()
    {
        var content = GameContent.CreateDefault();
        var sim = Simulation.Create(new MatchSetup { Seed = 6 }, content);
        var recorder = new ReplayRecorder(sim.Setup, content);
        Play(sim, Bots(6), 60, recorder);
        using var ms = new MemoryStream();
        new SaveGame { Replay = recorder.Snapshot(sim), Snapshots = [StateSnapshot.Take(sim)], ClientState = [9] }.Write(ms);
        byte[] good = ms.ToArray();
        // Every cut of the tail (snapshot, client state) is a damaged file, never another exception.
        for (int cut = 1; cut < 200; cut += 7)
            Assert.Throws<InvalidDataException>(() => SaveGame.Read(new MemoryStream(good[..^cut])));
        // A snapshot claiming a tick after the save's last one.
        var late = new SaveGame { Replay = recorder.Snapshot(sim), Snapshots = [StateSnapshot.Take(sim) with { Tick = sim.Tick + 1 }] };
        using var lateBytes = new MemoryStream();
        late.Write(lateBytes);
        lateBytes.Position = 0;
        Assert.Throws<InvalidDataException>(() => SaveGame.Read(lateBytes));
    }
}
