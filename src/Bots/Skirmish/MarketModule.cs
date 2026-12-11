using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The market of the Centre d'affaires (Simulation.Market.cs), from the Normal level on: one lot at a time, at most every
/// <see cref="DifficultyProfile.MarketIntervalSeconds"/>, only to fill a shortage out of a surplus, and only near the base
/// price, so a bot never pays the high prices of a panic nor sells at a loss. It runs after the modules that reserve
/// (construction, systems), so what it spends was not promised elsewhere. Prices and commission are the player's.
/// </summary>
internal sealed class MarketModule
{
    /// <summary>Under this much Food or Materials beyond what is reserved, the stock is short.</summary>
    public const int LowStock = 150;
    /// <summary>Credits kept beyond what is reserved: a purchase never empties them.</summary>
    public const int CreditsFloor = 400;
    /// <summary>Under this many Credits beyond what is reserved, they are short.</summary>
    public const int LowCredits = 100;
    /// <summary>A good is sold only above this much beyond what is reserved.</summary>
    public const int Surplus = 1500;
    /// <summary>Buys at most at this share of the base price (before the commission), sells at least at the inverse share.</summary>
    public const int PricePercent = 140;

    private int _nextTick;

    /// <summary>Lots traded since the start, for match summaries (Headless).</summary>
    public int Bought { get; private set; }
    public int Sold { get; private set; }

    public void Think(BotContext c)
    {
        int interval = c.Profile.MarketIntervalSeconds;
        if (interval <= 0 || c.Sim.Tick < _nextTick) return;
        var market = c.Sim.MarketBuilding(c.Player);
        if (market == null) return;
        if (Decide(c) is not { } trade) return;
        c.Issue(Command.Trade(c.Player, market.Id, trade.Good, trade.Buy ? 1 : -1));
        if (trade.Buy) Bought++; else Sold++;
        _nextTick = c.Sim.Tick + interval * Kardashev.Sim.Simulation.TicksPerSecond;
    }

    /// <summary>The one lot worth trading now, or null.</summary>
    public static (ResourceKind Good, bool Buy)? Decide(BotContext c)
    {
        var rules = c.Sim.Content.Market;
        int credits = Spare(c, ResourceKind.Credits);
        // Buy the shorter of the two goods, while the Credits pile up.
        ResourceKind? shortest = null;
        int shortestSpare = LowStock;
        foreach (var good in rules.Goods)
        {
            int spare = Spare(c, good);
            if (spare < shortestSpare) { shortestSpare = spare; shortest = good; }
        }
        if (shortest is { } want && Price(c, want) * 100 <= rules.BasePrice * PricePercent
            && credits >= c.Sim.MarketBuyCost(c.Player, want) + CreditsFloor)
            return (want, true);
        // Sell the larger surplus, while the Credits are short.
        if (credits >= LowCredits) return null;
        ResourceKind? largest = null;
        int largestSpare = Surplus;
        foreach (var good in rules.Goods)
        {
            int spare = Spare(c, good);
            if (spare >= largestSpare) { largestSpare = spare; largest = good; }
        }
        if (largest is { } sell && Price(c, sell) * PricePercent >= rules.BasePrice * 100) return (sell, false);
        return null;
    }

    private static int Price(BotContext c, ResourceKind good) => c.Me.MarketPrice(c.Sim.Content.Market, good);

    private static int Spare(BotContext c, ResourceKind kind) => (c.Me.Get(kind) - Fix.FromInt(c.Reserved[kind])).ToIntFloor();
}
