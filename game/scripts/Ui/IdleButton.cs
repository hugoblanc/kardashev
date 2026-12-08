using System;
using Godot;
using Kardashev.Client.Game;

namespace Kardashev.Client.Ui;

/// <summary>
/// Idle units counter in the top-left corner: icon, count, caption. Lit when someone waits for orders,
/// with a short pulse each time the count goes up. Click: the next one; double-click, Shift or Ctrl: all of them.
/// </summary>
public sealed partial class IdleButton : Button
{
    private const double PulseSeconds = 1.8;
    private const int Pulses = 3;

    private readonly Label _count;
    private readonly Label? _caption;
    private readonly string _plural = "", _singular = "";
    private readonly Panel _halo;
    private readonly StyleBoxFlat _haloStyle;
    private double _pulseStart = -100;
    private double _lastPress = -100;

    public int Count { get; private set; }
    /// <summary>Times the count went up (each one starts a pulse).</summary>
    public int Rises { get; private set; }
    private bool _steady;
    /// <summary>True while the button pulses after a rise of the count.</summary>
    public bool Pulsing => Now - _pulseStart < PulseSeconds;

    /// <param name="onUse">Called with true for "all of them".</param>
    public IdleButton(Texture2D icon, string caption, string tooltip, Vector2 size, Action<bool> onUse)
    {
        CustomMinimumSize = size;
        FocusMode = FocusModeEnum.None;
        TooltipText = tooltip;
        MouseDefaultCursorShape = CursorShape.PointingHand;

        float iconSize = size.Y - 10;
        AddChild(new TextureRect
        {
            Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(5, 5), Size = new Vector2(iconSize, iconSize),
        });
        // Tall button: the count above its caption; short one: side by side.
        bool tall = size.Y >= 44;
        BoxContainer col = tall ? new VBoxContainer() : new HBoxContainer();
        col.MouseFilter = MouseFilterEnum.Ignore;
        col.Position = new Vector2(iconSize + 9, 0);
        col.Size = new Vector2(size.X - iconSize - 12, size.Y);
        col.Alignment = tall ? BoxContainer.AlignmentMode.Center : BoxContainer.AlignmentMode.Begin;
        col.AddThemeConstantOverride("separation", tall ? -3 : 6);
        AddChild(col);
        _count = UiTheme.Label("0", tall ? 21 : 17, UiTheme.TextDim, true);
        _count.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _count.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(_count);
        if (caption.Length > 0)
        {
            _plural = caption;
            // French: "0 ouvrier inactif", "1 ouvrier inactif", "2 ouvriers inactifs".
            _singular = string.Join(' ', System.Array.ConvertAll(caption.Split(' '), w => w.EndsWith('s') ? w[..^1] : w));
            _caption = UiTheme.Label(caption, 13, UiTheme.TextDim);
            _caption.MouseFilter = MouseFilterEnum.Ignore;
            _caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            col.AddChild(_caption);
        }

        _haloStyle = UiTheme.ButtonBox(new Color(0, 0, 0, 0), UiTheme.Warning);
        _haloStyle.SetBorderWidthAll(2);
        _haloStyle.DrawCenter = false;
        _halo = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _halo.AddThemeStyleboxOverride("panel", _haloStyle);
        _halo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_halo);

        Pressed += () =>
        {
            double now = Now;
            bool all = now - _lastPress < PlayerInput.DoubleClickSeconds || Input.IsKeyPressed(Key.Shift) || Input.IsKeyPressed(Key.Ctrl) || Input.IsKeyPressed(Key.Meta);
            _lastPress = all ? -100 : now;
            onUse(all);
        };
        SetCount(0);
    }

    private static double Now => Time.GetTicksMsec() / 1000.0;

    public void SetCount(int count)
    {
        if (count > Count) { _pulseStart = Now; Rises++; _steady = false; }
        Count = count;
        _count.Text = count.ToString();
        if (_caption != null) _caption.Text = count < 2 ? _singular : _plural;
        _count.AddThemeColorOverride("font_color", count > 0 ? UiTheme.Warning : UiTheme.TextDim);
        Modulate = count > 0 ? Colors.White : new Color(1, 1, 1, 0.6f);
    }

    public override void _Process(double delta)
    {
        double age = Now - _pulseStart;
        _halo.Visible = Count > 0;
        if (!_halo.Visible || _steady) return;
        _steady = age >= PulseSeconds;
        // A few soft beats after a rise, then a steady warm outline while anyone is idle.
        float beat = age < PulseSeconds ? 0.5f + 0.5f * Mathf.Cos((float)(age / PulseSeconds * Pulses * Mathf.Tau)) : 0f;
        _haloStyle.BorderColor = new Color(UiTheme.Warning, 0.35f + 0.65f * beat);
        _haloStyle.SetExpandMarginAll(1 + 3 * beat);
    }
}
