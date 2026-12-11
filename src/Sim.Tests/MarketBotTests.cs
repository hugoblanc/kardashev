using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots at the market (MarketModule): from the Normal level, one lot at a time to fill a shortage out of a surplus, at
/// the player's prices; never below Normal.
/// </summary>
public class MarketBotTests
{
    private static Simulation Rich(int food, int materials, int credits)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7 });
        sim.Place(0, "business");
        var p = sim.Players[0];
        p.Food = Fix.FromInt(food);
        p.Materials = Fix.FromInt(materials);
        p.Credits = Fix.FromInt(credits);
        return sim;
    }

    /// <summary>The trades the bot sends over <paramref name="seconds"/> of play, its commands applied.</summary>
    private static List<Command> Trades(Simulation sim, BotDifficulty level, int seconds)
    {
        var bot = new SkirmishBot(0, level, 7) { Peaceful = true };
        var trades = new List<Command>();
        for (int t = 0; t < seconds * Simulation.TicksPerSecond; t++)
        {
            var commands = bot.Think(sim).ToList();
            trades.AddRange(commands.Where(c => c.Type == CommandType.Trade));
            sim.Step(commands);
        }
        return trades;
    }

    [Theory]
    [InlineData(BotDifficulty.Normal)]
    [InlineData(BotDifficulty.Hard)]
    [InlineData(BotDifficulty.Extreme)]
    public void From_normal_a_bot_short_of_materials_buys_them_with_its_spare_credits(BotDifficulty level)
    {
        var sim = Rich(food: 2000, materials: 0, credits: 5000);
        var trades = Trades(sim, level, 2);
        var first = Assert.Single(trades);
        Assert.Equal((int)ResourceKind.Materials, first.DefIndex);
        Assert.Equal(1, first.TargetId);
        Assert.Equal(sim.Content.Market.BasePrice + sim.Content.Market.PriceStep, sim.Players[0].MarketPrice(sim.Content.Market, ResourceKind.Materials));
    }

    [Theory]
    [InlineData(BotDifficulty.VeryEasy)]
    [InlineData(BotDifficulty.Easy)]
    public void Below_normal_a_bot_never_trades(BotDifficulty level)
    {
        var sim = Rich(food: 0, materials: 0, credits: 5000);
        Assert.Empty(Trades(sim, level, 60));
    }

    [Fact]
    public void A_bot_short_of_credits_sells_its_largest_surplus()
    {
        var sim = Rich(food: 4000, materials: 2500, credits: 0);
        var first = Trades(sim, BotDifficulty.Normal, 2).First();
        Assert.Equal((int)ResourceKind.Food, first.DefIndex);
        Assert.Equal(-1, first.TargetId);
    }

    [Fact]
    public void A_bot_trades_one_lot_per_interval_and_stops_before_the_prices_run_away()
    {
        var sim = Rich(food: 2000, materials: 0, credits: 100_000);
        var profile = DifficultyProfile.For(BotDifficulty.Hard);
        // A bot that spends nothing would buy Materials forever: the interval and the price ceiling bound it.
        var trades = Trades(sim, BotDifficulty.Hard, 10 * 60);
        Assert.True(trades.Count <= 10 * 60 / profile.MarketIntervalSeconds + 1, $"{trades.Count} trades");
        Assert.All(trades, t => Assert.Equal(1, System.Math.Abs(t.TargetId)));
        var rules = sim.Content.Market;
        Assert.True(sim.Players[0].MarketPrice(rules, ResourceKind.Materials) * 100 <= rules.BasePrice * MarketModule.PricePercent + 100 * rules.PriceStep);
    }

    [Fact]
    public void Without_a_centre_d_affaires_a_bot_never_trades()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7 });
        sim.Players[0].Credits = Fix.FromInt(5000);
        sim.Players[0].Materials = Fix.Zero;
        Assert.Empty(Trades(sim, BotDifficulty.Hard, 2));
    }
}
