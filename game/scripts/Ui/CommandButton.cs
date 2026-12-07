using System;
using Godot;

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
    /// <summary>Small text in the top right corner (launch counter).</summary>
    public Func<string>? Badge { get; set; }
    private readonly RichTextLabel _cost;
    private Label? _badge;

    /// <param name="stripe">A thin line along the top edge: research buttons, in the colour of their ethics tag.</param>
    public CommandButton(Texture2D? icon, string glyph, int slot, string cost, string tooltip, Action<bool> onUse, string? keyLabel = null, Control? art = null, Color? stripe = null)
    {
        Slot = slot;
        OnUse = onUse;
        CustomMinimumSize = CommandGrid.ButtonSize;
        TooltipText = tooltip;
        FocusMode = FocusModeEnum.None;
        ClipContents = true;
        Pressed += () => OnUse(Input.IsKeyPressed(Key.Shift));

        if (art != null)
        {
            art.MouseFilter = MouseFilterEnum.Ignore;
            art.SetAnchorsPreset(LayoutPreset.FullRect);
            art.OffsetLeft = 5; art.OffsetRight = -5; art.OffsetTop = 3; art.OffsetBottom = cost.Length > 0 ? -13 : -4;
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
            tr.OffsetLeft = 5; tr.OffsetRight = -5; tr.OffsetTop = 3; tr.OffsetBottom = cost.Length > 0 ? -13 : -4;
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
            var hk = UiTheme.Label(keyLabel, 12, UiTheme.Accent, true);
            hk.Position = new Vector2(5, 2);
            hk.MouseFilter = MouseFilterEnum.Ignore;
            AddChild(hk);
        }

        // Cost line in BBCode: each amount in the colour of its resource in the top bar.
        _cost = new RichTextLabel { BbcodeEnabled = true, Text = $"[center]{cost}[/center]", ScrollActive = false, FitContent = false, AutowrapMode = TextServer.AutowrapMode.Off };
        _cost.AddThemeFontSizeOverride("normal_font_size", 10);
        _cost.AddThemeFontOverride("normal_font", UiTheme.Bold);
        _cost.SetAnchorsPreset(LayoutPreset.BottomWide);
        _cost.OffsetTop = -15;
        _cost.OffsetBottom = 0;
        _cost.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_cost);
    }

    public void Refresh()
    {
        string? reason = Blocker?.Invoke();
        Disabled = reason != null;
        Modulate = Disabled ? new Color(1, 1, 1, 0.55f) : Colors.White;
        if (Badge == null) return;
        if (_badge == null)
        {
            _badge = UiTheme.Label("", 11, UiTheme.Text, true);
            _badge.SetAnchorsPreset(LayoutPreset.TopRight);
            _badge.GrowHorizontal = GrowDirection.Begin;
            _badge.OffsetRight = -4;
            _badge.OffsetTop = 2;
            _badge.MouseFilter = MouseFilterEnum.Ignore;
            AddChild(_badge);
        }
        _badge.Text = Badge();
    }

    public override string _GetTooltip(Vector2 atPosition) => TooltipSource?.Invoke() ?? TooltipText;

    /// <summary>The text the tooltip shows right now (also read by the self-test).</summary>
    public string CurrentTooltip => _GetTooltip(Vector2.Zero);
}
