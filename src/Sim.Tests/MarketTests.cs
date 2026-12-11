using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The market of the Centre de gouvernement and the gifts between allies (Simulation.Market.cs, element 9 of manques-genre.md).
/// Each trade is checked against a twin simulation that does not trade, so the Credits of the Centre de gouvernement
/// that tick do not blur the figures.
/// </summary>
public class MarketTests
{
    private static (Simulation Sim, Simulation Twin) WithMarket(int credits = 5000, int food = 0, int materials = 0)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var twin = Simulation.CreateSandbox(2, 64);
        foreach (var s in new[] { sim, twin })
        {
            var p = s.Players[0];
            p.Food = Fix.FromInt(food);
            p.Materials = Fix.FromInt(materials);
            p.Credits = Fix.FromInt(credits);
        }
        return (sim, twin);
    }

    private static void Step(Simulation sim, Simulation twin, params Command[] commands)
    {
        sim.Step(commands);
        twin.Step([]);
    }

    private static int Spent(Simulation sim, Simulation twin) => (twin.Players[0].Credits - sim.Players[0].Credits).ToIntRound();

    [Fact]
    public void Buying_a_lot_costs_the_price_plus_the_commission_and_raises_the_price()
    {
        var (sim, twin) = WithMarket();
        var rules = sim.Content.Market;
        var p = sim.Players[0];
        Assert.Equal(rules.BasePrice, p.MarketPrice(rules, ResourceKind.Materials));
        Step(sim, twin, Command.Trade(0, ResourceKind.Materials, 1));
        Assert.Equal(Fix.FromInt(rules.LotSize), p.Materials);
        Assert.Equal(rules.BasePrice * (100 + rules.CommissionPercent) / 100, Spent(sim, twin));
        Assert.Equal(rules.BasePrice + rules.PriceStep, p.MarketPrice(rules, ResourceKind.Materials));
        // Each good has its own price: the Food did not move.
        Assert.Equal(rules.BasePrice, p.MarketPrice(rules, ResourceKind.Food));
    }

    [Fact]
    public void Selling_a_lot_brings_the_price_minus_the_commission_and_lowers_the_price()
    {
        var (sim, twin) = WithMarket(credits: 0, food: 250);
        var rules = sim.Content.Market;
        var p = sim.Players[0];
        Step(sim, twin, Command.Trade(0, ResourceKind.Food, -2));
        Assert.Equal(Fix.FromInt(50), p.Food);
        // Two lots, the second at the price the first left.
        int expected = rules.SellGain(rules.BasePrice) + rules.SellGain(rules.BasePrice - rules.PriceStep);
        Assert.Equal(expected, -Spent(sim, twin));
        Assert.Equal(rules.BasePrice - 2 * rules.PriceStep, p.MarketPrice(rules, ResourceKind.Food));
    }

    [Fact]
    public void A_round_trip_always_loses_credits_so_the_market_never_feeds_itself()
    {
        var (sim, twin) = WithMarket(credits: 5000);
        var rules = sim.Content.Market;
        Step(sim, twin, Command.Trade(0, ResourceKind.Materials, 10));
        Step(sim, twin, Command.Trade(0, ResourceKind.Materials, -10));
        Assert.Equal(Fix.Zero, sim.Players[0].Materials);
        // The price is back where it started; the commission kept 60 % of a lot's price on every lot.
        Assert.Equal(rules.BasePrice, sim.Players[0].MarketPrice(rules, ResourceKind.Materials));
        int lost = Spent(sim, twin);
        Assert.True(lost >= 10 * rules.BasePrice * 2 * rules.CommissionPercent / 100, $"lost only {lost}");
    }

    [Fact]
    public void An_order_stops_at_the_first_lot_the_player_cannot_pay_and_at_the_cap()
    {
        var (sim, twin) = WithMarket(credits: 300);
        var rules = sim.Content.Market;
        Step(sim, twin, Command.Trade(0, ResourceKind.Food, 5));
        // 130 then 136: the third (143) is more than the 34 left.
        Assert.Equal(Fix.FromInt(2 * rules.LotSize), sim.Players[0].Food);

        var (rich, richTwin) = WithMarket(credits: 100_000);
        Step(rich, richTwin, Command.Trade(0, ResourceKind.Food, 1000));
        Assert.Equal(Fix.FromInt(rules.MaxLotsPerOrder * rules.LotSize), rich.Players[0].Food);
        Step(rich, richTwin, Command.Trade(0, ResourceKind.Food, int.MinValue));
        Assert.Equal(Fix.Zero, rich.Players[0].Food);
    }

    [Fact]
    public void Prices_stay_within_their_bounds()
    {
        var (sim, twin) = WithMarket(credits: 1_000_000, food: 1_000_000);
        var rules = sim.Content.Market;
        for (int i = 0; i < 20; i++) Step(sim, twin, Command.Trade(0, ResourceKind.Materials, 10));
        Assert.Equal(rules.MaxPrice, sim.Players[0].MarketPrice(rules, ResourceKind.Materials));
        for (int i = 0; i < 20; i++) Step(sim, twin, Command.Trade(0, ResourceKind.Food, -10));
        Assert.Equal(rules.MinPrice, sim.Players[0].MarketPrice(rules, ResourceKind.Food));
    }

    [Fact]
    public void Prices_drift_back_to_their_base_by_one_credit_per_period()
    {
        var (sim, twin) = WithMarket(credits: 5000, food: 1000);
        var rules = sim.Content.Market;
        Step(sim, twin, Command.Trade(0, ResourceKind.Materials, 4), Command.Trade(0, ResourceKind.Food, -4));
        var p = sim.Players[0];
        Assert.Equal(rules.BasePrice + 4 * rules.PriceStep, p.MarketPrice(rules, ResourceKind.Materials));
        sim.Run(5 * rules.RecoveryTicks);
        Assert.Equal(rules.BasePrice + 4 * rules.PriceStep - 5, p.MarketPrice(rules, ResourceKind.Materials));
        Assert.Equal(rules.BasePrice - 4 * rules.PriceStep + 5, p.MarketPrice(rules, ResourceKind.Food));
        sim.Run(30 * rules.RecoveryTicks);
        Assert.Equal(rules.BasePrice, p.MarketPrice(rules, ResourceKind.Materials));
        Assert.Equal(rules.BasePrice, p.MarketPrice(rules, ResourceKind.Food));
    }

    [Fact]
    public void Each_player_has_his_own_prices()
    {
        var (sim, twin) = WithMarket();
        var rules = sim.Content.Market;
        sim.Players[1].Credits = Fix.FromInt(5000);
        Step(sim, twin, Command.Trade(1, ResourceKind.Materials, 10));
        Assert.Equal(rules.BasePrice + 10 * rules.PriceStep, sim.Players[1].MarketPrice(rules, ResourceKind.Materials));
        Assert.Equal(rules.BasePrice, sim.Players[0].MarketPrice(rules, ResourceKind.Materials));
    }

    [Fact]
    public void The_market_needs_a_complete_centre_de_gouvernement_and_trades_only_food_and_materials()
    {
        var (sim, twin) = WithMarket();
        var p = sim.Players[0];
        Step(sim, twin,
            Command.Trade(0, ResourceKind.Credits, 1),
            Command.Trade(0, ResourceKind.Compute, 1),
            Command.Trade(0, ResourceKind.Materials, 0),
            new Command { Type = CommandType.Trade, Player = 0, DefIndex = 99, TargetId = 1 });
        Assert.Equal(0, Spent(sim, twin));
        Assert.Equal(Fix.Zero, p.Materials);
        Assert.Null(sim.TradeBlocker(0, ResourceKind.Food, buy: true));
        Assert.Contains("Nourriture", sim.TradeBlocker(0, ResourceKind.Food, buy: false));

        // Without its Centre de gouvernement (a site again, here), the market is closed.
        sim.Hq(0).IsComplete = false;
        twin.Hq(0).IsComplete = false;
        Step(sim, twin, Command.Trade(0, ResourceKind.Materials, 1));
        Assert.Equal(Fix.Zero, p.Materials);
        Assert.Contains("Centre de gouvernement", sim.TradeBlocker(0, ResourceKind.Food, buy: true));
    }

    // Gifts -----------------------------------------------------------------------------------------------------------

    /// <summary>Two against two: players 0 and 2 against 1 and 3.</summary>
    private static Simulation Teams() => Simulation.Create(new MatchSetup
    {
        Seed = 3, Players = [new("usa", 0), new("china", 1), new("china", 0), new("usa", 1)],
    });

    [Fact]
    public void A_gift_moves_a_stock_to_an_ally_whole_and_tells_both()
    {
        var sim = Teams();
        var giver = sim.Players[0];
        var ally = sim.Players[2];
        var food = giver.Food;
        var allyFood = ally.Food;
        var events = sim.RunCollect(1, Command.Donate(0, 2, ResourceKind.Food, 120));
        Assert.Equal(food - Fix.FromInt(120), giver.Food);
        Assert.Equal(allyFood + Fix.FromInt(120), ally.Food);
        var gift = Assert.Single(events, e => e.Type == SimEventType.Donated);
        Assert.Equal((0, 2), (gift.A, gift.B));
        Assert.Equal((ResourceKind.Food, 120), Simulation.DonationOf(gift));
    }

    [Fact]
    public void A_gift_is_at_most_what_the_giver_holds()
    {
        var sim = Teams();
        sim.Players[0].Materials = Fix.FromRaw(Fix.FromInt(75).Raw + Fix.Ratio(1, 2).Raw);
        var before = sim.Players[2].Materials;
        sim.Run(1, Command.Donate(0, 2, ResourceKind.Materials, 10_000));
        Assert.Equal(before + Fix.FromInt(75), sim.Players[2].Materials);
        Assert.Equal(Fix.Ratio(1, 2), sim.Players[0].Materials);
    }

    [Fact]
    public void A_gift_carries_only_the_stocks_of_age_1_and_at_most_the_cap()
    {
        var sim = Teams();
        var giver = sim.Players[0];
        giver.Credits = Fix.FromInt(50_000);
        giver.AddResource(ResourceKind.Compute, Fix.FromInt(500));
        var compute = sim.Players[2].Get(ResourceKind.Compute);
        var credits = sim.Players[2].Credits;
        sim.Run(1,
            new Command { Type = CommandType.Donate, Player = 0, TargetId = 2, DefIndex = (int)ResourceKind.Compute, TileX = 500 },
            new Command { Type = CommandType.Donate, Player = 0, TargetId = 2, DefIndex = (int)ResourceKind.Credits, TileX = short.MaxValue });
        Assert.Equal(compute, sim.Players[2].Get(ResourceKind.Compute));
        // The ally also earns one tick of income.
        int received = (sim.Players[2].Credits - credits).ToIntFloor();
        Assert.InRange(received, Simulation.MaxDonation, Simulation.MaxDonation + 10);
    }

    [Fact]
    public void No_gift_to_an_opponent_to_oneself_to_a_defeated_ally_nor_of_a_negative_amount()
    {
        var sim = Teams();
        var stocks = sim.Players.Select(p => p.Credits).ToArray();
        sim.Run(1,
            Command.Donate(0, 1, ResourceKind.Credits, 100),
            Command.Donate(0, 0, ResourceKind.Credits, 100),
            Command.Donate(0, 7, ResourceKind.Credits, 100),
            Command.Donate(0, -1, ResourceKind.Credits, 100),
            new Command { Type = CommandType.Donate, Player = 0, TargetId = 2, DefIndex = (int)ResourceKind.Credits, TileX = -100 },
            new Command { Type = CommandType.Donate, Player = 0, TargetId = 2, DefIndex = 42, TileX = 100 });
        var after = sim.Players.Select(p => p.Credits).ToArray();
        // Every player earned the same tick of income: the gaps between them did not move.
        for (int i = 1; i < after.Length; i++) Assert.Equal(stocks[i] - stocks[0], after[i] - after[0]);

        sim.Run(1, Command.Resign(2));
        var credits = sim.Players[0].Credits;
        var events = sim.RunCollect(1, Command.Donate(0, 2, ResourceKind.Credits, 100));
        Assert.DoesNotContain(events, e => e.Type == SimEventType.Donated);
        Assert.True(sim.Players[0].Credits >= credits);
    }

    [Fact]
    public void Market_prices_survive_a_snapshot()
    {
        var copy = Simulation.Create(new MatchSetup { Seed = 4 });
        var original = Simulation.Create(new MatchSetup { Seed = 4 });
        original.Players[0].Credits = Fix.FromInt(5000);
        original.Run(1, Command.Trade(0, ResourceKind.Materials, 3));
        copy.LoadState(original.SaveState());
        var rules = original.Content.Market;
        Assert.Equal(original.Players[0].MarketPrice(rules, ResourceKind.Materials), copy.Players[0].MarketPrice(rules, ResourceKind.Materials));
        Assert.Equal(rules.BasePrice + 3 * rules.PriceStep, copy.Players[0].MarketPrice(rules, ResourceKind.Materials));
        Assert.Equal(original.ComputeHash(), copy.ComputeHash());
    }
}
