using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The top of the screen: the two-row bar in the middle (what the country has, then how the civilisation is doing),
/// the idle counters on the left and the clock with the resign button on the right.
/// </summary>
public sealed partial class Hud
{
    /// <summary>Height of the top bar: overlays (Government panel, objective card, banners) start below it.</summary>
    public const float TopBarHeight = 56;
    /// <summary>Room kept on each side of the top bar for the corner columns: their width plus margins.</summary>
    private const float IdleColumnWidth = 192;
    /// <summary>Width of the top-left column's buttons: "188 militaires inactifs" on one line at the smallest text size.</summary>
    private const float IdleButtonWidth = 172;
    private const float CornerMargin = 10;
    /// <summary>
    /// Room for the longest usual value of each box (five-digit stock, "500 / 410 MW", "114 / 120", "62 ↗ 70"),
    /// so the centred bar does not shift sideways as the numbers change.
    /// </summary>
    private const float StockWidth = 50, EnergyWidth = 104, PopulationWidth = 74, CohesionWidth = 72, KardashevWidth = 44;
    /// <summary>The climate gauge with its longest tier name ("Sécheresses") after the bar.</summary>
    private const float ClimateWidth = 340;
    private Button _resign = null!;
    private Control _topBar = null!, _clockCorner = null!, _bottom = null!;
    private ClimateGauge _climate = null!;

    /// <summary>Overlays drawn over the objective card's corner: the card steps aside rather than peek out from under them.</summary>
    private bool GuideCovered => _government.Visible || _market.Visible || _ai.Visible || HelpVisible || _climate.DetailsVisible || Watching;

    /// <summary>The HUD blocks on screen, by name: none may overlap another or leave the screen (checked by the self-test).</summary>
    public IEnumerable<(string Name, Control Box)> LayoutBoxes()
    {
        var boxes = new List<(string, Control)> { ("barre du haut", _topBar), ("horloge", _clockCorner), ("colonne de gauche", _leftColumn), ("panneau du bas", _bottom), ("prochaine étape", _guide) };
        boxes.AddRange(_topColumn.GetChildren().OfType<Control>().Select(c => (c == _government ? "Gouvernement" : $"bandeau {c.GetIndex()}", c)));
        return boxes.Where(b => b.Item2.IsVisibleInTree());
    }

    private void BuildTopBar()
    {
        // The height is a floor: the overlays below are placed from it.
        var bar = _topBar = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(0, TopBarHeight) };
        var style = UiTheme.Panel(0);
        style.SetCornerRadiusAll(0);
        style.CornerRadiusBottomLeft = style.CornerRadiusBottomRight = 10;
        style.BorderWidthTop = style.BorderWidthLeft = style.BorderWidthRight = 0;
        style.ContentMarginLeft = style.ContentMarginRight = 20;
        style.ContentMarginTop = 6;
        style.ContentMarginBottom = 7;
        bar.AddThemeStyleboxOverride("panel", style);
        var holder = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        holder.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        // Keep clear of both corner columns (symmetric, so the bar stays centred).
        holder.OffsetLeft = IdleColumnWidth;
        holder.OffsetRight = -IdleColumnWidth;
        holder.AddChild(bar);
        AddChild(holder);

        // Two rows in aligned columns: stocks first, then the state of the civilisation. Nothing hidden, half the width.
        var grid = new GridContainer { Columns = 4, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 26);
        grid.AddThemeConstantOverride("v_separation", 3);
        bar.AddChild(grid);
        (_food, _foodBox) = Resource(grid, "Nourriture", UiTheme.Food, StockWidth);
        (_materials, _materialsBox) = Resource(grid, "Matériaux", UiTheme.Materials, StockWidth);
        (_credits, _creditsBox) = Resource(grid, "Crédits", UiTheme.Credits, StockWidth);
        (_pop, _popBox) = Resource(grid, "Population", new Color(0.8f, 0.85f, 0.95f), PopulationWidth);
        (_energy, _energyBox) = Resource(grid, "Énergie", UiTheme.Energy, EnergyWidth);
        (_cohesion, _cohesionBox) = Resource(grid, "Cohésion", new Color(0.75f, 0.55f, 1f), CohesionWidth);
        (_kardashev, _kardashevBox) = Resource(grid, "Kardashev", new Color(0.92f, 0.94f, 1f), KardashevWidth);
        // The widest item last: its column has nothing to its right, so no gap opens in the first row.
        var climate = _climate = new ClimateGauge { CustomMinimumSize = new Vector2(ClimateWidth, 0) };
        grid.AddChild(climate);
        climate.Init(_sim, _player, this);
        BuildLaterStocks(grid);

        BuildClockCorner();
    }

    /// <summary>Top right, mirroring the idle counters: game clock, speed, the guide and the resign button.</summary>
    private void BuildClockCorner()
    {
        var panel = _clockCorner = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var st = UiTheme.Panel(8);
        st.ContentMarginLeft = st.ContentMarginRight = 10;
        st.ContentMarginTop = st.ContentMarginBottom = 3;
        panel.AddThemeStyleboxOverride("panel", st);
        panel.SetAnchorsPreset(LayoutPreset.TopRight);
        panel.GrowHorizontal = GrowDirection.Begin;
        panel.OffsetRight = -CornerMargin;
        panel.OffsetTop = 8;
        panel.CustomMinimumSize = new Vector2(0, 36);
        AddChild(panel);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddThemeConstantOverride("separation", 8);
        panel.AddChild(row);
        _clock = UiTheme.Label("00:00", 16, UiTheme.Text, true);
        _clock.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(_clock);
        _speed = UiTheme.Label("", 13, UiTheme.Accent, true);
        row.AddChild(_speed);

        row.AddChild(BuildGuideButton());
        // Two clicks to resign: the first one arms the button for three seconds.
        var resign = _resign = new Button { Text = "Abandonner", FocusMode = FocusModeEnum.None, TooltipText = "Quitter la partie (compte comme une défaite)" };
        resign.AddThemeFontSizeOverride("font_size", 13);
        double armedAt = -10;
        resign.Pressed += () =>
        {
            double now = Time.GetTicksMsec() / 1000.0;
            if (now - armedAt < 3) { _driver.Submit(Kardashev.Sim.Commands.Command.Resign(_player)); return; }
            armedAt = now;
            resign.Text = "Confirmer ?";
            GetTree().CreateTimer(3).Timeout += () => { if (IsInstanceValid(resign)) resign.Text = "Abandonner"; };
        };
        row.AddChild(resign);
    }

    /// <summary>One value of the top bar; the whole box shows a tooltip (see <see cref="ResourceTips"/>).</summary>
    private static (Label, Control) Resource(Container row, string name, Color color, float valueWidth)
    {
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.Help };
        box.AddThemeConstantOverride("separation", 7);
        var dot = new Panel { CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        var ds = new StyleBoxFlat { BgColor = color };
        ds.SetCornerRadiusAll(5);
        dot.AddThemeStyleboxOverride("panel", ds);
        box.AddChild(dot);
        box.AddChild(UiTheme.Label(name, 14, UiTheme.TextDim));
        var value = UiTheme.Label("0", 16, UiTheme.Text, true);
        value.CustomMinimumSize = new Vector2(valueWidth, 0);
        box.AddChild(value);
        row.AddChild(box);
        return (value, box);
    }
}
