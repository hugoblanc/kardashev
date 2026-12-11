using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Sim.Tests;

/// <summary>Five AI levels since 2026-12-11: Très facile (the Easy of before), Facile (new), Normale, Difficile, Extrême (new).</summary>
public class BotLevelTests
{
    [Fact]
    public void The_old_level_numbers_never_move()
    {
        // A level is stored by name, but an older build or a number in a file must still mean the same level.
        Assert.Equal(0, (int)BotLevel.Easy);
        Assert.Equal(1, (int)BotLevel.Normal);
        Assert.Equal(2, (int)BotLevel.Hard);
        Assert.Equal(3, (int)BotLevel.Basic);
        Assert.Equal([BotLevel.VeryEasy, BotLevel.Easy, BotLevel.Normal, BotLevel.Hard, BotLevel.Extreme], BotLevels.Skirmish);
    }

    [Theory]
    [InlineData("veryeasy", BotLevel.VeryEasy)]
    [InlineData("Très facile", BotLevel.VeryEasy)]
    [InlineData("tres-facile", BotLevel.VeryEasy)]
    [InlineData("easy", BotLevel.Easy)]
    [InlineData("facile", BotLevel.Easy)]
    [InlineData("Normale", BotLevel.Normal)]
    [InlineData("difficile", BotLevel.Hard)]
    [InlineData("HARD", BotLevel.Hard)]
    [InlineData("extrême", BotLevel.Extreme)]
    [InlineData("basic", BotLevel.Basic)]
    public void Levels_parse_from_english_and_french_names(string text, BotLevel expected)
    {
        Assert.True(BotLevels.TryParse(text, out var level));
        Assert.Equal(expected, level);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("impossible")]
    public void Numbers_and_unknown_names_are_refused(string text) => Assert.False(BotLevels.TryParse(text, out _));

    [Fact]
    public void Each_level_gives_its_own_bot_and_only_extreme_has_a_bonus_named_in_its_tooltip()
    {
        foreach (var level in BotLevels.Skirmish)
        {
            var bot = Assert.IsType<SkirmishBot>(BotFactory.CreateBot(level, 0));
            Assert.Equal(level.ToString(), bot.Profile.Level.ToString());
            Assert.False(string.IsNullOrWhiteSpace(BotLevels.Description(level)));
            int bonus = BotLevels.GatherBonusPercent(level);
            Assert.Equal(level == BotLevel.Extreme ? BotLevels.ExtremeGatherBonus : 0, bonus);
            if (bonus > 0) Assert.Contains($"+{bonus} %", BotLevels.Description(level));
        }
    }

    [Fact]
    public void A_seat_gathering_bonus_adds_to_its_gathering_speed_only()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 1, Players = [new("usa", 0), new("usa", 1, GatherBonusPercent: 20)] });
        sim.Step([]);
        Assert.Equal(20, sim.Players[1].Modifier(Stat.GatherRate) - sim.Players[0].Modifier(Stat.GatherRate));
        Assert.Equal(sim.Players[0].Modifier(Stat.UnitProductionSpeed), sim.Players[1].Modifier(Stat.UnitProductionSpeed));
    }

    [Fact]
    public void A_bonus_seat_gathers_more_than_the_same_seat_without_it()
    {
        long Gathered(int bonus, ulong seed)
        {
            var sim = Simulation.Create(new MatchSetup { Seed = seed, Players = [new("usa", 0, GatherBonusPercent: bonus), new("usa", 1)] });
            var bots = new IBot[] { new SkirmishBot(0, BotDifficulty.Hard, seed) { Peaceful = true }, new SkirmishBot(1, BotDifficulty.Hard, seed) { Peaceful = true } };
            var commands = new List<Command>();
            for (int t = 0; t < 4 * 60 * Simulation.TicksPerSecond; t++)
            {
                commands.Clear();
                foreach (var bot in bots) commands.AddRange(bot.Think(sim));
                sim.Step(commands);
            }
            return sim.Players[0].TotalGathered.Raw;
        }
        // Workers spend part of their time walking: a +20 % gathering speed shows as clearly more, if not quite +20 %.
        // Summed over four maps: on one map alone the drawn strategy and the kit can hide most of it (seed 3: +3 %).
        long with = 0, without = 0;
        for (ulong seed = 1; seed <= 4; seed++) { with += Gathered(20, seed); without += Gathered(0, seed); }
        Assert.True(with * 100 >= without * 110);
    }
}
