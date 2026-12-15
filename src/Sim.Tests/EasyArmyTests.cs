using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Easy calmed down after Hugo's 2026-12-11 match (42 Easy units at minute 10 against his 13): its army grows at a ramp
/// and stops lower. Normal got a ramp of its own after his 2026-12-14 match (decision 123), without a ceiling; the other
/// levels keep theirs.
/// </summary>
public class EasyArmyTests
{
    [Fact]
    public void Easy_army_ceiling_ramps_with_the_minutes_and_the_other_levels_have_none()
    {
        var easy = DifficultyProfile.For(BotDifficulty.Easy);
        Assert.Equal(0, easy.ArmyCeiling(3));
        Assert.Equal(28, easy.ArmyCeiling(10));
        Assert.Equal(easy.MaxArmyPop, easy.ArmyCeiling(30));
        Assert.True(easy.MaxArmyPop < 70);
        foreach (var level in new[] { BotDifficulty.VeryEasy, BotDifficulty.Hard, BotDifficulty.Extreme })
        {
            var p = DifficultyProfile.For(level);
            Assert.Equal(p.MaxArmyPop, p.ArmyCeiling(5));
        }
    }

    [Fact]
    public void Normal_army_ramps_slower_than_easy_at_first_then_above_it_without_its_ceiling()
    {
        // Decision 123: Hugo's match of 14 December, 8 Normal units against his 1 at 5:00 and 79 against 13 at 13:00.
        var easy = DifficultyProfile.For(BotDifficulty.Easy);
        var normal = DifficultyProfile.For(BotDifficulty.Normal);
        Assert.Equal(0, normal.ArmyCeiling(4));
        Assert.True(normal.ArmyCeiling(5) <= 6, $"Normal à 5 min : {normal.ArmyCeiling(5)}");
        for (int minute = 9; minute <= 30; minute++)
            Assert.True(normal.ArmyCeiling(minute) >= easy.ArmyCeiling(minute), $"minute {minute}");
        Assert.True(normal.ArmyCeiling(20) > easy.MaxArmyPop);
        Assert.True(normal.EarliestAttackMinute >= 7);
    }

    [Theory]
    [InlineData(BotDifficulty.Easy)]
    [InlineData(BotDifficulty.Normal)]
    public void A_bot_left_in_peace_keeps_to_its_ramp(BotDifficulty level)
    {
        const ulong seed = 3;
        var sim = Simulation.Create(new MatchSetup { Seed = seed, Players = [new("usa", 0), new("china", 1)] });
        var bots = new IBot[] { new SkirmishBot(0, level, seed) { Peaceful = true }, new SkirmishBot(1, level, seed) { Peaceful = true } };
        var profile = DifficultyProfile.For(level);
        var commands = new List<Command>();
        int peak = 0;
        for (int t = 1; t <= 12 * 60 * Simulation.TicksPerSecond; t++)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            if (t % (60 * Simulation.TicksPerSecond) != 0) continue;
            int minute = t / (60 * Simulation.TicksPerSecond);
            int pop = ArmyPop(sim, 0);
            // Queued units count against the ramp, but two buildings may each queue one in the same decision: a little slack.
            Assert.True(pop <= profile.ArmyCeiling(minute) + 4, $"minute {minute} : armée {pop} pour un plafond de {profile.ArmyCeiling(minute)}");
            peak = System.Math.Max(peak, pop);
        }
        // The ramp slows the army, it does not stop it: at minute 12 the bot has a real army.
        Assert.True(peak >= profile.ArmyCeiling(12) / 2, $"armée à 12 min : {peak}");
    }

    private static int ArmyPop(Simulation sim, int player)
    {
        int pop = 0;
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && !sim.UnitDef(e).CanGather) pop += sim.UnitDef(e).Pop;
        return pop;
    }
}
