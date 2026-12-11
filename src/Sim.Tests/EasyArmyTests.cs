using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Easy calmed down after Hugo's 2026-12-11 match (42 Easy units at minute 10 against his 13): its army grows at a ramp
/// and stops lower; the other levels keep theirs.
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
        foreach (var level in new[] { BotDifficulty.VeryEasy, BotDifficulty.Normal, BotDifficulty.Hard, BotDifficulty.Extreme })
        {
            var p = DifficultyProfile.For(level);
            Assert.Equal(p.MaxArmyPop, p.ArmyCeiling(5));
        }
    }

    [Fact]
    public void An_easy_bot_left_in_peace_keeps_to_its_ramp()
    {
        const ulong seed = 3;
        var sim = Simulation.Create(new MatchSetup { Seed = seed, Players = [new("usa", 0), new("china", 1)] });
        var bots = new IBot[] { new SkirmishBot(0, BotDifficulty.Easy, seed) { Peaceful = true }, new SkirmishBot(1, BotDifficulty.Easy, seed) { Peaceful = true } };
        var profile = DifficultyProfile.For(BotDifficulty.Easy);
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
        // The ramp slows the army, it does not stop it: at minute 12 the Easy bot has a real army.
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
