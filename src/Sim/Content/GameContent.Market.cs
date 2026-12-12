namespace Kardashev.Sim.Content;

/// <summary>
/// The market of age 1 (element 9 of manques-genre.md): Food and Materials bought and sold for Credits, by lots, Age of
/// Empires style. Hugo ended a match with 13 709 Credits he could not spend, then another with 6 000 Food and 7 000
/// Credits, looking for a way to convert them: the market is held by the Centre de gouvernement, open from the first
/// second, and reached by a button of the HUD.
/// Each player has his own prices: what an ally or an enemy trades never moves them. A lot bought raises the price, a lot
/// sold lowers it, and the price drifts back to its base with time. A commission on both sides makes a round trip lose
/// 60 Credits a lot at the base price, nearly half of what was paid: the market helps out of a shortage, it never replaces the gathering nor feeds itself.
/// </summary>
public sealed class MarketRules
{
    /// <summary>The building that holds the market: while the player has a complete one, the market is open to him.</summary>
    public string BuildingKey { get; init; } = "hq";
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
    /// <summary>Most lots one order may carry: the panel sends one, or five with Shift; the cap bounds a forged order.</summary>
    public int MaxLotsPerOrder { get; init; } = 10;

    /// <summary>
    /// Lowest commission a player's <see cref="Stat.TradeFee"/> may bring it to: with a commission on both sides, buying a
    /// lot back always costs more than selling it brought, whatever the nation (a constant of the rules, not of the content).
    /// </summary>
    public const int MinCommissionPercent = 10;

    /// <summary>
    /// The commission of a player whose <see cref="Stat.TradeFee"/> adds <paramref name="fee"/> points: never below
    /// <see cref="MinCommissionPercent"/> nor above 90 once a fee moves it.
    /// </summary>
    public int Commission(int fee) => fee == 0 ? CommissionPercent : System.Math.Min(90, System.Math.Max(MinCommissionPercent, CommissionPercent + fee));

    /// <summary>Credits paid for one lot at <paramref name="price"/>, commission included.</summary>
    public int BuyCost(int price, int fee = 0) => price * (100 + Commission(fee)) / 100;
    /// <summary>Credits received for one lot at <paramref name="price"/>, commission taken.</summary>
    public int SellGain(int price, int fee = 0) => price * (100 - Commission(fee)) / 100;

    public int GoodIndex(ResourceKind kind) => System.Array.IndexOf(Goods, kind);
}

public sealed partial class GameContent
{
    public MarketRules Market { get; init; } = new();
}
