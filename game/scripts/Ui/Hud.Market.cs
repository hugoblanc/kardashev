using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// The market (Simulation.Market.cs, MarketPanel.cs): a "Marché" button under the Government button, in sight from the
/// first second, the panel it opens, and the message of a gift from an ally.
/// Other parts of the HUD (the "Prochaine étape" card, a surplus alert) open it with <see cref="OpenMarket"/>.
/// </summary>
public sealed partial class Hud
{
    private MarketPanel _market = null!;
    private Button _marketButton = null!;

    public MarketPanel Market => _market;
    public Button MarketButton => _marketButton;
    public bool MarketVisible => _market.Visible;

    private void BuildMarket()
    {
        _marketButton = new Button
        {
            Text = "Marché", FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "Marché : vendre un surplus de nourriture ou de matériaux contre des crédits,\nou acheter ce qui vous manque avec vos crédits",
            CustomMinimumSize = new Vector2(IdleButtonWidth, 32), SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        _marketButton.AddThemeFontSizeOverride("font_size", 14);
        _marketButton.Pressed += ToggleMarket;
        _leftColumn.AddChild(_marketButton);

        _market = new MarketPanel { Name = "Market", SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _market.CloseRequested += CloseMarket;
        _topColumn.AddChild(_market);
        _market.Init(_sim, _input, _player);
    }

    /// <summary>
    /// Opens the market panel (and closes the Government panel, which takes the same place). Does nothing in a watched
    /// match: its buttons would trade for an AI's seat.
    /// </summary>
    public void OpenMarket()
    {
        if (Watching) return;
        if (_government.Visible) ToggleGovernment();
        if (_help != null) _help.Visible = false;
        if (GovernorPanel != null) GovernorPanel.Visible = false;
        CloseAi();
        _market.Open();
    }

    public void CloseMarket() => _market.Visible = false;

    public void ToggleMarket()
    {
        if (_market.Visible) CloseMarket();
        else OpenMarket();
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
