using System;
using System.Collections.Generic;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The market (Simulation.Market.cs), opened by the "Marché" button under the Government button, by the "Prochaine étape"
/// card when a stock piles up, or by <see cref="Hud.OpenMarket"/>. One row per good: what we hold, the price, a button to
/// buy a lot and one to sell it (Shift: five lots). The rules are spelled out under the rows.
/// </summary>
public sealed partial class MarketPanel : PanelContainer
{
    public const int ShiftLots = 5;

    private Simulation _sim = null!;
    private PlayerInput _input = null!;
    private int _player;
    private Label _credits = null!, _closed = null!, _rule = null!;
    private readonly List<(ResourceKind Good, Label Held, Label Price, Button Buy, Button Sell)> _rows = new();

    public event Action? CloseRequested;

    /// <summary>The buy or sell button of a good (self-test).</summary>
    public Button TradeButton(ResourceKind good, bool buy)
    {
        var row = _rows.Find(r => r.Good == good);
        return buy ? row.Buy : row.Sell;
    }

    public void Init(Simulation sim, PlayerInput input, int player)
    {
        _sim = sim;
        _input = input;
        _player = player;
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        var st = UiTheme.Panel(10);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 12;
        AddThemeStyleboxOverride("panel", st);
        var rules = sim.Content.Market;
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        col.AddThemeConstantOverride("separation", 8);
        AddChild(col);

        var head = new HBoxContainer();
        var title = UiTheme.Label("Marché", 20, UiTheme.Text, true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        var close = new Button { Text = "✕", FocusMode = FocusModeEnum.None, TooltipText = "Fermer (Échap)" };
        close.Pressed += () => CloseRequested?.Invoke();
        head.AddChild(close);
        col.AddChild(head);
        col.AddChild(Wrapped($"Changez un surplus en crédits, ou des crédits en ce qui vous manque, par lots de {rules.LotSize} (Maj + clic : {ShiftLots} lots).", 14, UiTheme.Text));

        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        col.AddChild(grid);
        foreach (var good in rules.Goods)
        {
            var name = UiTheme.Label(StockStyle.Title(good), 15, StockStyle.Color(good), true);
            name.CustomMinimumSize = new Vector2(100, 0);
            grid.AddChild(name);
            var held = UiTheme.Label("", 14, UiTheme.TextDim);
            held.CustomMinimumSize = new Vector2(90, 0);
            grid.AddChild(held);
            var price = UiTheme.Label("", 14, UiTheme.TextDim);
            price.CustomMinimumSize = new Vector2(80, 0);
            grid.AddChild(price);
            var g = good;
            var buy = TradeButtonFor(() => Trade(g, true));
            grid.AddChild(buy);
            var sell = TradeButtonFor(() => Trade(g, false));
            grid.AddChild(sell);
            _rows.Add((good, held, price, buy, sell));
        }
        _credits = UiTheme.Label("", 14, UiTheme.Credits, true);
        col.AddChild(_credits);
        _closed = UiTheme.Label("", 14, UiTheme.Warning, true);
        col.AddChild(_closed);
        _rule = Wrapped(RuleText(), 13, UiTheme.TextDim);
        col.AddChild(_rule);
    }

    /// <summary>The commission is the player's own: a nation or a genius may lower it (Stat.TradeFee).</summary>
    private string RuleText()
    {
        var rules = _sim.Content.Market;
        return $"Commission de {_sim.MarketCommission(_player)} % à l'achat comme à la vente : le marché dépanne, il ne remplace pas la récolte. "
            + $"Chaque lot acheté fait monter votre cours de {rules.PriceStep}, chaque lot vendu le fait baisser ; il revient vers {rules.BasePrice} "
            + $"d'un crédit toutes les {rules.RecoveryTicks / Simulation.TicksPerSecond} s. Vos cours ne dépendent que de vos échanges.";
    }

    private static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Label(text, size, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(560, 0);
        return label;
    }

    private static Button TradeButtonFor(Action onPress)
    {
        var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 32) };
        b.AddThemeFontSizeOverride("font_size", 14);
        b.Pressed += onPress;
        return b;
    }

    private void Trade(ResourceKind good, bool buy)
    {
        int lots = Input.IsKeyPressed(Key.Shift) ? ShiftLots : 1;
        _input.Trade(good, buy ? lots : -lots);
    }

    public void Open()
    {
        Visible = true;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible) Refresh();
    }

    private void Refresh()
    {
        var rules = _sim.Content.Market;
        var me = _sim.Players[_player];
        foreach (var (good, held, price, buy, sell) in _rows)
        {
            held.Text = $"vous : {Texts.Count(me.Get(good).ToIntFloor())}";
            price.Text = $"cours {me.MarketPrice(rules, good)}";
            buy.Text = $"Acheter {rules.LotSize} : {_sim.MarketBuyCost(_player, good)} Cr";
            sell.Text = $"Vendre {rules.LotSize} : {_sim.MarketSellGain(_player, good)} Cr";
            SetState(buy, _sim.TradeBlocker(_player, good, buy: true),
                $"Payer {_sim.MarketBuyCost(_player, good)} crédits pour {rules.LotSize} {StockStyle.Lower(good)}");
            SetState(sell, _sim.TradeBlocker(_player, good, buy: false),
                $"Céder {rules.LotSize} {StockStyle.Lower(good)} contre {_sim.MarketSellGain(_player, good)} crédits");
        }
        _credits.Text = $"Crédits : {Texts.Count(me.Credits.ToIntFloor())}";
        string rule = RuleText();
        if (_rule.Text != rule) _rule.Text = rule;
        var hq = _sim.MarketBuilding(_player);
        _closed.Visible = hq == null;
        _closed.Text = $"Marché fermé : il faut un {_sim.Content.Buildings[rules.BuildingKey].Name}.";
    }

    private static void SetState(Button b, string? blocker, string tip)
    {
        b.Disabled = blocker != null;
        b.TooltipText = blocker != null ? $"{tip}\nImpossible : {blocker}" : $"{tip}\nMaj + clic : {ShiftLots} lots";
    }
}
