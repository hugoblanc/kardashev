using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

public class SkirmishBotTests(ITestOutputHelper output)
{
    private static Simulation Play(ulong seed, BotDifficulty a, BotDifficulty b, int maxMinutes) =>
        Play(seed, new SkirmishBot(0, a, seed), new SkirmishBot(1, b, seed), maxMinutes);

    private static Simulation Play(ulong seed, IBot first, IBot second, int maxMinutes)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed });
        var bots = new[] { first, second };
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < maxMinutes * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
        }
        return sim;
    }

    [Fact]
    public void Normal_against_normal_ends_within_45_minutes()
    {
        var sim = Play(1, BotDifficulty.Normal, BotDifficulty.Normal, 45);
        output.WriteLine($"winner team {sim.WinningTeam} after {sim.Tick / Simulation.TicksPerSecond / 60} min");
        Assert.True(sim.IsOver, "the match must end before 45 minutes");
        Assert.True(sim.WinningTeam >= 0);
    }

    [Fact]
    public void Hard_beats_easy()
    {
        var sim = Play(2, BotDifficulty.Easy, BotDifficulty.Hard, 45);
        Assert.Equal(1, sim.WinningTeam);
    }

    [Fact]
    public void Same_seed_gives_the_same_match()
    {
        var a = Play(5, BotDifficulty.Hard, BotDifficulty.Normal, 6);
        var b = Play(5, BotDifficulty.Hard, BotDifficulty.Normal, 6);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
    }

    [Fact]
    public void Easy_waits_until_minute_12_and_sends_small_spaced_waves()
    {
        var easy = new SkirmishBot(0, BotDifficulty.Easy, 3);
        Play(3, easy, new SkirmishBot(1, BotDifficulty.Easy, 3), 30);
        output.WriteLine(string.Join(", ", easy.Waves));
        Assert.NotEmpty(easy.Waves);
        Assert.True(easy.Waves[0].Second >= 12 * 60);
        foreach (var w in easy.Waves)
            Assert.True(w.Pop <= easy.Profile.MaxWavePop + (w.Second / 60 - easy.Profile.FirstAttackMinute) + 2, $"wave of {w.Pop} pop at {w.Second}s");
        for (int i = 1; i < easy.Waves.Count; i++) Assert.True(easy.Waves[i].Second - easy.Waves[i - 1].Second >= easy.Profile.WaveIntervalSeconds);
    }

    [Fact]
    public void Factory_gives_each_level_with_its_stance()
    {
        var bot = BotFactory.CreateBot(BotLevel.Hard, 1, BotProfile.Virtuous);
        var hard = Assert.IsType<SkirmishBot>(bot);
        Assert.Equal(1, hard.Player);
        Assert.Equal(BotDifficulty.Hard, hard.Profile.Level);
        Assert.Equal(BotProfile.Virtuous, hard.Stance);
        Assert.IsType<BasicBot>(BotFactory.CreateBot(BotLevel.Basic, 0));
    }

    [Fact]
    public void Stance_bots_run_the_age_1_systems()
    {
        var sim = Play(4, new SkirmishBot(0, BotDifficulty.Normal, 4, BotProfile.Virtuous),
                          new SkirmishBot(1, BotDifficulty.Normal, 4, BotProfile.Predator), 12);
        int tax = sim.Content.Decrees.IndexOf("tax");
        Assert.NotEqual(sim.Players[0].DecreeOption(tax), sim.Players[1].DecreeOption(tax));
    }
}
