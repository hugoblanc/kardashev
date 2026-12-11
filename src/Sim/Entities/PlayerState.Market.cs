using Kardashev.Sim.Content;

namespace Kardashev.Sim.Entities;

/// <summary>The player's own market prices (Simulation.Market.cs), one per good of <see cref="MarketRules.Goods"/>.</summary>
public sealed partial class PlayerState
{
    /// <summary>Price of a lot before the commission, in Credits, at the index of the good in <see cref="MarketRules.Goods"/>.</summary>
    internal int[] MarketPrices = [];

    internal void InitMarket(MarketRules market)
    {
        MarketPrices = new int[market.Goods.Length];
        System.Array.Fill(MarketPrices, market.BasePrice);
    }

    /// <summary>Price of a lot of a good before the commission, or 0 for a stock the market does not trade.</summary>
    public int MarketPrice(MarketRules market, ResourceKind kind) =>
        market.GoodIndex(kind) is >= 0 and var i ? MarketPrices[i] : 0;
}
