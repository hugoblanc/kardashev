using System;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>A square HUD action at a <see cref="CommandGrid"/> slot: icon, key letter, optional cost line, tooltip.</summary>
public sealed partial class CommandButton : Button
{
    /// <summary>Grid slot, or -1 for a button without a key.</summary>
    public int Slot { get; }
    /// <summary>Called with true when Shift is held (train five, keep the mode).</summary>
    public Action<bool> OnUse { get; }
    public Func<string?>? Blocker { get; set; }
    private readonly RichTextLabel _cost;

    public CommandButton(Texture2D? icon, string glyph, int slot, string cost, string tooltip, Action<bool> onUse, string? keyLabel = null)
    {
        Slot = slot;
        OnUse = onUse;
        CustomMinimumSize = CommandGrid.ButtonSize;
        TooltipText = tooltip;
        FocusMode = FocusModeEnum.None;
        ClipContents = true;
        Pressed += () => OnUse(Input.IsKeyPressed(Key.Shift));

        if (icon != null)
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
    }
}
