using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

public class SkirmishBotTests(ITestOutputHelper output)
{
    private static Simulation Play(ulong seed, BotDifficulty a, BotDifficulty b, int maxMinutes)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed });
        var bots = new IBot[] { new SkirmishBot(0, a, seed), new SkirmishBot(1, b, seed) };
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
}
