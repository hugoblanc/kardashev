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
}
