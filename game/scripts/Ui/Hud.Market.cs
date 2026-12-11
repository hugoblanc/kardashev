using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The market of the Centre d'affaires (Simulation.Market.cs): four buttons on the bottom row of its grid, free on a
/// building (Z X C V on QWERTY, W X C V on AZERTY), to buy and sell Food and Materials by lots of 100; its prices in the
/// selection panel; and the message of a gift received from an ally.
/// </summary>
public sealed partial class Hud
{
    /// <summary>Buy Food, sell Food, buy Materials, sell Materials: the first four slots of the bottom row.</summary>
    public const int FirstMarketSlot = CommandGrid.OrdersRow;

    /// <summary>The slot of a market button, for the self-test.</summary>
    public static int MarketSlot(ResourceKind good, bool buy) =>
        FirstMarketSlot + 2 * (good == ResourceKind.Materials ? 1 : 0) + (buy ? 0 : 1);

    private bool IsMarket(Entity building) => _sim.BuildingDef(building).Key == _sim.Content.Market.BuildingKey;

    private void AddMarketButtons(CommandButton?[] grid, List<Entity> buildings)
    {
        var market = buildings.FirstOrDefault(b => b.Owner == _player && IsMarket(b));
        if (market == null) return;
        foreach (var good in _sim.Content.Market.Goods)
            foreach (bool buy in new[] { true, false })
            {
                int slot = MarketSlot(good, buy);
                if (grid[slot] != null) continue;
                grid[slot] = MarketButton(market, buildings, good, buy, slot);
            }
    }

    private CommandButton MarketButton(Entity market, List<Entity> buildings, ResourceKind good, bool buy, int slot)
    {
        var me = _sim.Players[_player];
        int lot = _sim.Content.Market.LotSize;
        Cost Price() => buy ? Cost.Of(ResourceKind.Credits, _sim.MarketBuyCost(_player, good)) : Cost.Of(good, lot);
        return new CommandButton(null, "", slot, ShortCost(Price()), "", shift => Trade(buildings, good, buy, shift ? 5 : 1),
            art: MarketArt(good, buy))
        {
            Blocker = () => !buildings.Any(b => b.IsComplete) ? "Bâtiment en construction" : _sim.TradeBlocker(_player, good, buy),
            TooltipSource = () => MarketTooltip(good, buy, slot),
            Price = Price, Payer = me,
        };
    }

    /// <summary>Through the first complete one: the market is national, any Centre d'affaires will do.</summary>
    private void Trade(List<Entity> buildings, ResourceKind good, bool buy, int lots)
    {
        var at = buildings.FirstOrDefault(b => b.IsComplete && b.Owner == _player);
        if (at != null) _input.Trade(at.Id, good, buy ? lots : -lots);
    }

    /// <summary>The good's model, and an arrow: up in green to buy it, down in amber to sell it.</summary>
    private Control MarketArt(ResourceKind good, bool buy)
    {
        var art = new Control();
        var icon = new TextureRect
        {
            Texture = _icons.Get(good == ResourceKind.Food ? "farm" : "ore", _player),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        icon.SetAnchorsPreset(LayoutPreset.FullRect);
        art.AddChild(icon);
        var arrow = UiTheme.Label(buy ? "▲" : "▼", 17, buy ? UiTheme.Good : UiTheme.Credits, true);
        arrow.SetAnchorsPreset(LayoutPreset.BottomRight);
        arrow.GrowHorizontal = GrowDirection.Begin;
        arrow.GrowVertical = GrowDirection.Begin;
        arrow.AddThemeConstantOverride("outline_size", 4);
        arrow.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        art.AddChild(arrow);
        return art;
    }

    private string MarketTooltip(ResourceKind good, bool buy, int slot)
    {
        var rules = _sim.Content.Market;
        string name = StockStyle.Lower(good);
        int price = _sim.Players[_player].MarketPrice(rules, good);
        string head = buy
            ? $"Acheter {rules.LotSize} {name} pour {_sim.MarketBuyCost(_player, good)} crédits"
            : $"Vendre {rules.LotSize} {name} pour {_sim.MarketSellGain(_player, good)} crédits";
        var lines = new List<string>
        {
            $"{head}   (touche {CommandGrid.Label(slot)}, Maj + clic : 5 lots)",
            $"Cours : {price} crédits les {rules.LotSize}, commission {rules.CommissionPercent} % à l'achat comme à la vente.",
            buy ? $"Chaque lot acheté fait monter le cours de {rules.PriceStep}." : $"Chaque lot vendu fait baisser le cours de {rules.PriceStep}.",
            $"Le cours revient vers {rules.BasePrice} de lui-même, d'un crédit toutes les {rules.RecoveryTicks / Simulation.TicksPerSecond} s.",
            "Vos cours sont à vous : ce qu'échangent les autres joueurs ne les change pas.",
        };
        if (_sim.TradeBlocker(_player, good, buy) is { } why) lines.Add($"Impossible : {why}");
        return string.Join("\n", lines);
    }

    /// <summary>The prices, in the panel of an own complete Centre d'affaires.</summary>
    private string? MarketLine(Entity e)
    {
        if (e.Owner != _player || !e.IsComplete || !IsMarket(e)) return null;
        var parts = _sim.Content.Market.Goods.Select(g =>
            $"{StockStyle.Title(g)} achat {_sim.MarketBuyCost(_player, g)}, vente {_sim.MarketSellGain(_player, g)}");
        return $"Marché, en crédits les {_sim.Content.Market.LotSize} : {string.Join("   ", parts)}";
    }

    /// <summary>A gift from an ally, or the confirmation of one we made.</summary>
    private void OnDonation(SimEvent ev)
    {
        var (kind, amount) = Simulation.DonationOf(ev);
        string what = $"{Texts.Count(amount)} {StockStyle.Lower(kind)}";
        if (ev.B == _player) ShowMessage($"{Texts.PlayerName(_sim, ev.A, _player)} vous donne {what}", 0, null, UiTheme.Good);
        else if (ev.A == _player) ShowMessage($"Don envoyé : {what} à {Texts.PlayerName(_sim, ev.B, _player)}", 0);
    }
}
