using System.Collections.Generic;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// A gift to an ally (Simulation.Market.cs), opened from the players list: one row per stock of age 1, with what we hold
/// and two amounts to send. The gift goes through the simulation like any order, so every machine sees it.
/// </summary>
public sealed partial class DonatePanel : PanelContainer
{
    public static readonly int[] Amounts = [100, 500];
    private static readonly ResourceKind[] Stocks = [ResourceKind.Food, ResourceKind.Materials, ResourceKind.Credits];

    private Simulation _sim = null!;
    private PlayerInput _input = null!;
    private int _player;
    private Label _title = null!;
    private readonly List<(ResourceKind Stock, Label Held, List<Button> Sends)> _rows = new();

    /// <summary>The ally the panel gives to, or -1 when closed.</summary>
    public int Ally { get; private set; } = -1;
    /// <summary>The buttons by stock and amount (self-test).</summary>
    public Button SendButton(ResourceKind stock, int amount) =>
        _rows.Find(r => r.Stock == stock).Sends[System.Array.IndexOf(Amounts, amount)];

    public void Init(Simulation sim, PlayerInput input, int player)
    {
        _sim = sim;
        _input = input;
        _player = player;
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        var st = UiTheme.Panel(8);
        st.ContentMarginLeft = st.ContentMarginRight = 12;
        st.ContentMarginTop = st.ContentMarginBottom = 8;
        AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        AddChild(col);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 10);
        _title = UiTheme.Label("", 15, UiTheme.Text, true);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(_title);
        var close = new Button { Text = "✕", FocusMode = FocusModeEnum.None, TooltipText = "Fermer (Échap)" };
        close.Pressed += Close;
        head.AddChild(close);
        col.AddChild(head);

        var grid = new GridContainer { Columns = 2 + Amounts.Length };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 4);
        col.AddChild(grid);
        foreach (var stock in Stocks)
        {
            var name = UiTheme.Label(StockStyle.Title(stock), 14, StockStyle.Color(stock), true);
            name.CustomMinimumSize = new Vector2(96, 0);
            grid.AddChild(name);
            var held = UiTheme.Label("", 13, UiTheme.TextDim);
            held.CustomMinimumSize = new Vector2(78, 0);
            grid.AddChild(held);
            var sends = new List<Button>();
            foreach (int amount in Amounts)
            {
                var send = new Button { Text = $"+{amount}", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(64, 0) };
                var s = stock;
                int a = amount;
                send.Pressed += () => Send(s, a);
                grid.AddChild(send);
                sends.Add(send);
            }
            _rows.Add((stock, held, sends));
        }
        col.AddChild(UiTheme.Label("Sans commission : votre allié reçoit tout ce que vous donnez.", 12, UiTheme.TextDim));
    }

    public void Open(int ally)
    {
        Ally = ally;
        _title.Text = $"Donner à {Texts.PlayerName(_sim, ally, _player)}";
        Visible = true;
        Refresh();
    }

    public void Close()
    {
        Ally = -1;
        Visible = false;
    }

    private void Send(ResourceKind stock, int amount)
    {
        if (Ally < 0) return;
        _input.Donate(Ally, stock, amount);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // An ally out of the match closes the panel: nothing more can reach him.
        if (Ally < 0 || _sim.Players[Ally].Defeated || _sim.Players[_player].Defeated) { Close(); return; }
        Refresh();
    }

    private void Refresh()
    {
        var me = _sim.Players[_player];
        foreach (var (stock, held, sends) in _rows)
        {
            int have = me.Get(stock).ToIntFloor();
            held.Text = $"vous : {Texts.Count(have)}";
            for (int i = 0; i < sends.Count; i++)
            {
                // Short of the amount, the button gives what is left: the rules cap a gift at the giver's stock.
                sends[i].Disabled = have <= 0;
                sends[i].TooltipText = have <= 0 ? $"Vous n'avez pas de {StockStyle.Lower(stock)}"
                    : have < Amounts[i] ? $"Donner tout ce qui reste : {Texts.Count(have)} {StockStyle.Lower(stock)}" : $"Donner {Amounts[i]} {StockStyle.Lower(stock)}";
            }
        }
    }
}
