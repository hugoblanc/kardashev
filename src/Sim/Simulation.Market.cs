using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The market of the Centre de gouvernement and the gifts between allies (element 9 of manques-genre.md). Both only move stocks
/// between players or into Credits: everything goes through a <see cref="Command"/>, so every machine sees the same trade.
/// The rules and their numbers are in <see cref="MarketRules"/>.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Most a single gift may carry: the amount rides a 16-bit field of the command.</summary>
    public const int MaxDonation = 30_000;

    /// <summary>The player's first complete market building (his Centre de gouvernement), or null: the market is closed to him.</summary>
    public Entity? MarketBuilding(int player)
    {
        int market = Content.Buildings[Content.Market.BuildingKey].Index;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == market && e.IsComplete) return e;
        return null;
    }

    /// <summary>Credits one lot of <paramref name="kind"/> costs the player now, commission included.</summary>
    public int MarketBuyCost(int player, ResourceKind kind) => Content.Market.BuyCost(_players[player].MarketPrice(Content.Market, kind), TradeFee(player));

    /// <summary>Credits one lot of <paramref name="kind"/> brings the player now, commission taken.</summary>
    public int MarketSellGain(int player, ResourceKind kind) => Content.Market.SellGain(_players[player].MarketPrice(Content.Market, kind), TradeFee(player));

    /// <summary>Points the player's nation, genius and technologies add to the market's commission (<see cref="Stat.TradeFee"/>).</summary>
    public int TradeFee(int player) => _players[player].Modifier(Stat.TradeFee);

    /// <summary>The market's commission for this player now, in percent of the price.</summary>
    public int MarketCommission(int player) => Content.Market.Commission(TradeFee(player));

    /// <summary>Why the player cannot buy (or sell) one lot of <paramref name="kind"/> now, or null when he can.</summary>
    public string? TradeBlocker(int player, ResourceKind kind, bool buy)
    {
        var rules = Content.Market;
        if (rules.GoodIndex(kind) < 0) return "Le marché n'échange pas cette ressource";
        if (MarketBuilding(player) == null) return $"Il faut un {Content.Buildings[rules.BuildingKey].Name} terminé";
        var p = _players[player];
        if (buy)
        {
            int cost = MarketBuyCost(player, kind);
            return p.Credits < Fix.FromInt(cost) ? $"Pas assez de Crédits ({cost})" : null;
        }
        return p.Get(kind) < Fix.FromInt(rules.LotSize) ? $"Pas assez de {StockName(kind)} ({rules.LotSize})" : null;
    }

    private static string StockName(ResourceKind kind) => kind switch
    {
        ResourceKind.Food => "Nourriture",
        ResourceKind.Materials => "Matériaux",
        _ => "Crédits",
    };

    /// <summary>
    /// DefIndex = the good, TargetId = lots, positive to buy, negative to sell; open while the player holds a complete
    /// market building. Lot after lot, each at the price the one before left; stops at the first the player cannot pay.
    /// </summary>
    private void ApplyTrade(Command cmd)
    {
        var rules = Content.Market;
        if (MarketBuilding(cmd.Player) == null) return;
        if ((uint)cmd.DefIndex >= (uint)Cost.Kinds.Count) return;
        var kind = (ResourceKind)cmd.DefIndex;
        int good = rules.GoodIndex(kind);
        if (good < 0 || cmd.TargetId == 0) return;
        bool buy = cmd.TargetId > 0;
        int lots = cmd.TargetId == int.MinValue ? rules.MaxLotsPerOrder : System.Math.Min(rules.MaxLotsPerOrder, System.Math.Abs(cmd.TargetId));
        var p = _players[cmd.Player];
        var lot = Fix.FromInt(rules.LotSize);
        int fee = TradeFee(cmd.Player);
        for (int i = 0; i < lots; i++)
        {
            int price = p.MarketPrices[good];
            if (buy)
            {
                var cost = Fix.FromInt(rules.BuyCost(price, fee));
                if (p.Credits < cost) break;
                p.Credits -= cost;
                p.AddResource(kind, lot);
                p.MarketPrices[good] = System.Math.Min(rules.MaxPrice, price + rules.PriceStep);
            }
            else
            {
                if (p.Get(kind) < lot) break;
                p.AddResource(kind, -lot);
                p.Credits += Fix.FromInt(rules.SellGain(price, fee));
                p.MarketPrices[good] = System.Math.Max(rules.MinPrice, price - rules.PriceStep);
            }
        }
    }

    /// <summary>Every <see cref="MarketRules.RecoveryTicks"/>, each price of each player moves one Credit back toward its base.</summary>
    private void UpdateMarket()
    {
        var rules = Content.Market;
        // Offset by one tick: the trades of the first tick are not undone at once.
        if ((Tick + 1) % rules.RecoveryTicks != 0) return;
        foreach (var p in _players)
            for (int g = 0; g < p.MarketPrices.Length; g++)
                p.MarketPrices[g] += p.MarketPrices[g] < rules.BasePrice ? 1 : p.MarketPrices[g] > rules.BasePrice ? -1 : 0;
    }

    /// <summary>
    /// DefIndex = the stock (Credits or a good of the market: the stocks of age 1), TargetId = the ally, TileX = the amount.
    /// As much as the giver holds, whole units only, to a living ally (never to oneself nor to an opponent). No commission:
    /// what one gives, the other gets.
    /// </summary>
    private void ApplyDonate(Command cmd)
    {
        if (!Giftable((ResourceKind)cmd.DefIndex) || cmd.TargetId < 0 || cmd.TargetId >= _players.Count) return;
        if (cmd.TargetId == cmd.Player || AreEnemies(cmd.Player, cmd.TargetId) || _players[cmd.TargetId].Defeated) return;
        var kind = (ResourceKind)cmd.DefIndex;
        var giver = _players[cmd.Player];
        int amount = System.Math.Min(System.Math.Min(cmd.TileX, MaxDonation), giver.Get(kind).ToIntFloor());
        if (amount <= 0) return;
        giver.AddResource(kind, -Fix.FromInt(amount));
        _players[cmd.TargetId].AddResource(kind, Fix.FromInt(amount));
        _events.Add(new SimEvent(SimEventType.Donated, cmd.Player, cmd.TargetId, Tick, amount * DonationKindSlots + cmd.DefIndex));
    }

    private const int DonationKindSlots = 16;

    /// <summary>The stocks a gift may carry: Credits and the goods of the market.</summary>
    public bool Giftable(ResourceKind kind) => kind == ResourceKind.Credits || Content.Market.GoodIndex(kind) >= 0;

    /// <summary>The stock and the amount of a <see cref="SimEventType.Donated"/> event (A is the giver, B the ally).</summary>
    public static (ResourceKind Kind, int Amount) DonationOf(SimEvent ev) =>
        ((ResourceKind)(ev.C % DonationKindSlots), ev.C / DonationKindSlots);
}
