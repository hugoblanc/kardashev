using System;
using System.Collections.Generic;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// A square HUD action at a <see cref="CommandGrid"/> slot: icon, key letter, optional cost line, tooltip.
/// The tooltip and a corner badge can follow the game state (research status, launch counter).
/// </summary>
public sealed partial class CommandButton : Button
{
    /// <summary>Grid slot, or -1 for a button without a key.</summary>
    public int Slot { get; }
    /// <summary>Called with true when Shift is held (train five, keep the mode).</summary>
    public Action<bool> OnUse { get; }
    public Func<string?>? Blocker { get; set; }
    /// <summary>Built when the tooltip opens, so it always tells the current state.</summary>
    public Func<string>? TooltipSource { get; set; }
    /// <summary>Small pill in the top-right corner, hidden when empty (units queued, launch counter).</summary>
    public Func<string>? Badge { get; set; }
    /// <summary>An acquired upgrade: the button stays on the grid, ticked in green, and can no longer be used.</summary>
    public Func<bool>? Done { get; set; }
    public bool IsDone { get; private set; }
    /// <summary>What the button buys, read live: each amount <see cref="Payer"/> lacks turns red, on the button and in the tooltip.</summary>
    public Func<Cost>? Price { get; set; }
    public PlayerState? Payer { get; set; }
    /// <summary>Red of an amount the player cannot pay, apart from the orange of the Materials.</summary>
    public static readonly Color Lacking = new(1f, 0.27f, 0.25f);
    private string? _costShown;
    private Cost _priceShown;
    private int _lackingShown;
    private Control? _doneMark;
    /// <summary>Times the button was used, by click or key (self-test).</summary>
    public int Uses { get; private set; }
    private readonly RichTextLabel _cost;
    private readonly ColorRect _flash;
    private Label? _badge;
    /// <summary>Slot and time of the last use: the grid is rebuilt when the queue changes, the new button replays the flash.</summary>
    public static int LastUsedSlot { get; private set; } = -1;
    public static double LastUsedAt { get; private set; } = -100;
    private const double FlashSeconds = 0.3;

    /// <param name="stripe">A thin line along the top edge: research buttons, in the colour of their ethics tag.</param>
    public CommandButton(Texture2D? icon, string glyph, int slot, string cost, string tooltip, Action<bool> onUse, string? keyLabel = null, Control? art = null, Color? stripe = null)
    {
        Slot = slot;
        OnUse = shift =>
        {
            Uses++;
            LastUsedSlot = slot;
            LastUsedAt = Time.GetTicksMsec() / 1000.0;
            Flash(1f);
            onUse(shift);
        };
        CustomMinimumSize = CommandGrid.ButtonSize;
        TooltipText = tooltip;
        cost = FitCost(cost);
        float iconBottom = cost.Length == 0 ? -4 : cost.Contains('\n') ? -30 : -16;
        FocusMode = FocusModeEnum.None;
        ClipContents = true;
        Pressed += () => OnUse(Input.IsKeyPressed(Key.Shift));

        if (art != null)
        {
            art.MouseFilter = MouseFilterEnum.Ignore;
            art.SetAnchorsPreset(LayoutPreset.FullRect);
            art.OffsetLeft = 5; art.OffsetRight = -5; art.OffsetTop = 3; art.OffsetBottom = iconBottom;
            AddChild(art);
        }
        else if (icon != null)
        {
            var tr = new TextureRect
            {
                Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            tr.SetAnchorsPreset(LayoutPreset.FullRect);
            tr.OffsetLeft = 5; tr.OffsetRight = -5; tr.OffsetTop = 3; tr.OffsetBottom = iconBottom;
            AddChild(tr);
        }
        else
        {
            var g = UiTheme.Label(glyph, 22, UiTheme.Text, true);
            g.HorizontalAlignment = HorizontalAlignment.Center;
            g.VerticalAlignment = VerticalAlignment.Center;
            g.SetAnchorsPreset(LayoutPreset.FullRect);
            g.MouseFilter = MouseFilterEnum.Ignore;
            AddChild(g);
        }

        if (stripe is { } line)
        {
            var bar = new ColorRect { Color = line, MouseFilter = MouseFilterEnum.Ignore };
            bar.SetAnchorsPreset(LayoutPreset.TopWide);
            bar.OffsetLeft = 6; bar.OffsetRight = -6; bar.OffsetTop = 1; bar.OffsetBottom = 4;
            AddChild(bar);
        }

        keyLabel ??= CommandGrid.Label(slot);
        if (keyLabel.Length > 0)
        {
            var hk = UiTheme.Label(keyLabel, 13, UiTheme.Accent, true);
            hk.Position = new Vector2(5, 2);
            hk.MouseFilter = MouseFilterEnum.Ignore;
            AddChild(hk);
        }

        // Cost line in BBCode: each amount in the colour of its resource in the top bar.
        _cost = new RichTextLabel { BbcodeEnabled = true, Text = $"[center]{cost}[/center]", ScrollActive = false, FitContent = false, AutowrapMode = TextServer.AutowrapMode.Off };
        _cost.AddThemeFontSizeOverride("normal_font_size", 13);
        _cost.AddThemeFontOverride("normal_font", UiTheme.Bold);
        _cost.SetAnchorsPreset(LayoutPreset.BottomWide);
        _cost.OffsetTop = cost.Contains('\n') ? -32 : -17;
        _cost.OffsetBottom = 0;
        _cost.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_cost);

        _flash = new ColorRect { Color = new Color(UiTheme.Accent, 0f), MouseFilter = MouseFilterEnum.Ignore };
        _flash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_flash);
    }

    /// <summary>The button sinks and lights up: a key press or a click on a crowded selection must show it landed.</summary>
    public override void _Ready()
    {
        double age = Time.GetTicksMsec() / 1000.0 - LastUsedAt;
        if (Slot >= 0 && Slot == LastUsedSlot && age < FlashSeconds) Flash(1f - (float)(age / FlashSeconds));
    }

    private void Flash(float strength)
    {
        PivotOffset = CommandGrid.ButtonSize / 2;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(this, "scale", Vector2.One, 0.16).From(Vector2.One * (1f - 0.14f * strength)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_flash, "color", new Color(UiTheme.Accent, 0f), 0.3).From(new Color(UiTheme.Accent, 0.45f * strength));
    }

    private void UpdateBadge()
    {
        string text = Badge?.Invoke() ?? "";
        if (text.Length == 0) { if (_badge != null) _badge.Visible = false; return; }
        if (_badge == null)
        {
            _badge = UiTheme.Label("", 13, new Color(0.02f, 0.05f, 0.07f), true);
            var bg = new StyleBoxFlat { BgColor = UiTheme.Accent, ContentMarginLeft = 4, ContentMarginRight = 4 };
            bg.SetCornerRadiusAll(6);
            _badge.AddThemeStyleboxOverride("normal", bg);
            _badge.MouseFilter = MouseFilterEnum.Ignore;
            _badge.HorizontalAlignment = HorizontalAlignment.Center;
            _badge.SetAnchorsPreset(LayoutPreset.TopRight);
            _badge.GrowHorizontal = GrowDirection.Begin;
            _badge.OffsetLeft = _badge.OffsetRight = -3;
            _badge.OffsetTop = 2;
            AddChild(_badge);
        }
        _badge.Visible = true;
        _badge.Text = text;
    }

    public void Refresh()
    {
        IsDone = Done?.Invoke() == true;
        string? reason = IsDone ? null : Blocker?.Invoke();
        Disabled = IsDone || reason != null;
        Modulate = reason != null ? new Color(1, 1, 1, 0.55f) : Colors.White;
        UpdateBadge();
        UpdateDoneMark();
        UpdateCost();
    }

    private void UpdateCost()
    {
        if (Price == null || Payer == null) return;
        // Runs every frame for each button: the text is rebuilt only when the price or the lacking amounts change.
        var price = Price();
        int lacking = 0;
        if (!IsDone)
            foreach (var k in Cost.Kinds)
                if (price[k] > 0 && Payer.Get(k).ToIntFloor() < price[k]) lacking |= 1 << (int)k;
        if (_costShown != null && price.Equals(_priceShown) && lacking == _lackingShown) return;
        _priceShown = price;
        _lackingShown = lacking;
        _costShown = FitCost(CostLine(price, IsDone ? null : Payer));
        _cost.Text = $"[center]{_costShown}[/center]";
    }

    /// <summary>
    /// The cost line in BBCode: each amount in the colour of its resource in the top bar, or in red when
    /// <paramref name="payer"/> has less of it.
    /// </summary>
    public static string CostLine(Cost c, PlayerState? payer)
    {
        var parts = new List<string>();
        foreach (var k in Cost.Kinds)
        {
            if (c[k] <= 0) continue;
            var colour = payer != null && payer.Get(k).ToIntFloor() < c[k] ? Lacking : StockStyle.Color(k);
            parts.Add($"[color=#{colour.ToHtml(false)}]{c[k]}[/color]");
        }
        return string.Join(" ", parts);
    }

    /// <summary>The amounts drawn in red on the button right now, by resource (self-test).</summary>
    public List<ResourceKind> LackingKinds()
    {
        var kinds = new List<ResourceKind>();
        if (Price == null || Payer == null || IsDone) return kinds;
        var c = Price();
        foreach (var k in Cost.Kinds)
            if (c[k] > 0 && Payer.Get(k).ToIntFloor() < c[k]) kinds.Add(k);
        return kinds;
    }

    /// <summary>The cost line as drawn, in BBCode (self-test).</summary>
    public string CostBbcode => _cost.Text;

    private void UpdateDoneMark()
    {
        if (!IsDone) { if (_doneMark != null) _doneMark.Visible = false; return; }
        if (_doneMark == null)
        {
            var frame = new Panel { MouseFilter = MouseFilterEnum.Ignore };
            var box = new StyleBoxFlat { DrawCenter = true, BgColor = new Color(UiTheme.Good, 0.10f), BorderColor = UiTheme.Good };
            box.SetBorderWidthAll(2);
            box.SetCornerRadiusAll(4);
            frame.AddThemeStyleboxOverride("panel", box);
            frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var check = UiTheme.Label("✓", 16, UiTheme.Good, true);
            check.MouseFilter = MouseFilterEnum.Ignore;
            check.SetAnchorsPreset(LayoutPreset.TopRight);
            check.GrowHorizontal = GrowDirection.Begin;
            check.OffsetLeft = check.OffsetRight = -4;
            check.OffsetTop = -1;
            frame.AddChild(check);
            AddChild(frame);
            _doneMark = frame;
        }
        _doneMark.Visible = true;
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        string text = TooltipSource?.Invoke() ?? TooltipText;
        // What is missing, said once: a research tooltip already ends on it.
        if (Price == null || Payer == null || IsDone || SystemsInfo.Missing(Payer, Price()) is not { Length: > 0 } missing || text.Contains(missing)) return text;
        return text.TrimEnd() + "\n" + Texts.Capitalized(missing);
    }

    /// <summary>
    /// A purchase the player cannot pay gets a rich tooltip, the amounts it lacks and the "il manque" sentence in red.
    /// Any other tooltip stays Godot's plain one.
    /// </summary>
    public override GodotObject? _MakeCustomTooltip(string forText)
    {
        if (Price == null || Payer == null || IsDone) return null;
        var cost = Price();
        if (Payer.CanAfford(cost)) return null;
        var label = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.Off,
            Text = TooltipBbcode(forText, cost, Payer), MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("normal_font_size", 14);
        label.AddThemeColorOverride("default_color", UiTheme.Text);
        return label;
    }

    /// <summary>The plain tooltip in BBCode, the lacking amounts of its cost line and the missing sentence in red.</summary>
    public static string TooltipBbcode(string text, Cost cost, PlayerState payer)
    {
        string red = Lacking.ToHtml(false);
        string bb = text.Replace("[", "[lb]");
        var parts = new List<string>();
        foreach (var k in Cost.Kinds)
        {
            if (cost[k] <= 0) continue;
            string part = $"{Texts.Count(cost[k])} {StockStyle.Lower(k)}";
            parts.Add(payer.Get(k).ToIntFloor() < cost[k] ? $"[color=#{red}]{part}[/color]" : part);
        }
        string plain = Texts.CostText(cost);
        int at = bb.IndexOf(plain, StringComparison.Ordinal);
        if (at >= 0) bb = bb[..at] + string.Join(", ", parts) + bb[(at + plain.Length)..];
        string missing = SystemsInfo.Missing(payer, cost);
        if (missing.Length == 0) return bb;
        foreach (var sentence in new[] { missing, Texts.Capitalized(missing) })
        {
            int m = bb.LastIndexOf(sentence, StringComparison.Ordinal);
            if (m >= 0) return bb[..m] + $"[color=#{red}]{sentence}[/color]" + bb[(m + sentence.Length)..];
        }
        return bb;
    }

    /// <summary>The text the tooltip shows right now (also read by the self-test).</summary>
    public string CurrentTooltip => _GetTooltip(Vector2.Zero);

    /// <summary>Most characters a one-row cost line holds at the minimum text size: "100 100 50" fits, "400 1200 600" does not.</summary>
    private const int CostCharsPerRow = 10;

    /// <summary>
    /// A cost too long for the button (the Premier Pétale's) goes on two rows instead of being cut at both ends.
    /// Each amount is one coloured part without spaces, so the rows split between parts.
    /// </summary>
    public static string FitCost(string cost)
    {
        if (System.Text.RegularExpressions.Regex.Replace(cost, @"\[[^\]]*\]", "").Length <= CostCharsPerRow) return cost;
        var parts = cost.Split(' ');
        if (parts.Length < 2) return cost;
        int half = (parts.Length + 1) / 2;
        return string.Join(" ", parts[..half]) + "\n" + string.Join(" ", parts[half..]);
    }
}
