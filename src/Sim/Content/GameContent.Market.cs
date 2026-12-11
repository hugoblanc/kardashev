namespace Kardashev.Sim.Content;

/// <summary>
/// The market of age 1 (element 9 of manques-genre.md): the Centre d'affaires buys and sells Food and Materials for
/// Credits, by lots, Age of Empires style. Hugo ended a match with 13 709 Credits he could not spend, and a player short of
/// one stock had no way to turn another into it.
/// Each player has his own prices: what an ally or an enemy trades never moves them. A lot bought raises the price, a lot
/// sold lowers it, and the price drifts back to its base with time. A commission on both sides makes a round trip lose a
/// third of the lot: the market helps out of a shortage, it never replaces the gathering nor feeds itself.
/// </summary>
public sealed class MarketRules
{
    /// <summary>The building that holds the market: any complete one of the player's will do.</summary>
    public string BuildingKey { get; init; } = "business";
    /// <summary>The stocks bought and sold, for Credits.</summary>
    public ResourceKind[] Goods { get; init; } = [ResourceKind.Food, ResourceKind.Materials];
    /// <summary>Units of a stock in one lot.</summary>
    public int LotSize { get; init; } = 100;
    /// <summary>Price of a lot in Credits, before the commission, at the start and where it drifts back to.</summary>
    public int BasePrice { get; init; } = 100;
    /// <summary>Added to the price on a purchase, taken off on a sale: buy at 130, sell at 70 for a price of 100.</summary>
    public int CommissionPercent { get; init; } = 30;
    /// <summary>Change of the price per lot bought (up) or sold (down).</summary>
    public int PriceStep { get; init; } = 5;
    public int MinPrice { get; init; } = 30;
    public int MaxPrice { get; init; } = 400;
    /// <summary>Every this many ticks, each price moves one Credit back toward <see cref="BasePrice"/>.</summary>
    public int RecoveryTicks { get; init; } = 6 * GameContent.TicksPerSecond;
    /// <summary>Lots one order may carry (Shift + click: five).</summary>
    public int MaxLotsPerOrder { get; init; } = 10;

    /// <summary>Credits paid for one lot at <paramref name="price"/>, commission included.</summary>
    public int BuyCost(int price) => price * (100 + CommissionPercent) / 100;
    /// <summary>Credits received for one lot at <paramref name="price"/>, commission taken.</summary>
    public int SellGain(int price) => price * (100 - CommissionPercent) / 100;

    public int GoodIndex(ResourceKind kind) => System.Array.IndexOf(Goods, kind);
}

public sealed partial class GameContent
{
    public MarketRules Market { get; init; } = new();
}
