using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render;

namespace Kardashev.Client.Ui;

/// <summary>
/// The column of small buttons beside the minimap, as in the genre: four display modes (all, military, economy,
/// terrain), the colour scheme (seat colours, or me, allies and enemies), and the signal to the allies.
/// Shortcuts by key position, so AZERTY and QWERTY agree: Alt + 1 to 4, Alt + C, Alt + F; Alt + click drops a signal
/// directly. Alt is free everywhere else in a match, and none of these keys moves the camera.
/// </summary>
public sealed partial class MinimapBar : VBoxContainer
{
    public const float ButtonSide = 30;
    public const float Width = ButtonSide + 6;

    private Minimap _minimap = null!;
    private AllySignals _signals = null!;
    private readonly List<Button> _modes = new();
    private Button _colors = null!, _signal = null!;

    public IReadOnlyList<Button> ModeButtons => _modes;
    public Button ColorsButton => _colors;
    public Button SignalButton => _signal;

    private static readonly (MinimapMode Mode, MinimapGlyph.Kind Glyph, string Tip)[] Modes =
    [
        (MinimapMode.All, MinimapGlyph.Kind.All, "Minicarte : tout (Alt + 1)"),
        (MinimapMode.Military, MinimapGlyph.Kind.Military, "Minicarte : militaire seulement (Alt + 2)\nUnités de combat et défenses"),
        (MinimapMode.Economy, MinimapGlyph.Kind.Economy, "Minicarte : économie seulement (Alt + 3)\nRessources, ouvriers, dépôts, fermes et Centres"),
        (MinimapMode.Terrain, MinimapGlyph.Kind.Terrain, "Minicarte : terrain seul (Alt + 4)"),
    ];

    public void Init(Minimap minimap, AllySignals signals)
    {
        _minimap = minimap;
        _signals = signals;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(Width, 0);
        AddThemeConstantOverride("separation", 3);
        Alignment = AlignmentMode.Center;
        var group = new ButtonGroup();
        foreach (var (mode, glyph, tip) in Modes)
        {
            var b = Make(glyph, tip, () => SetMode(mode));
            b.ToggleMode = true;
            b.ButtonGroup = group;
            b.ButtonPressed = mode == MinimapMode.All;
            _modes.Add(b);
            AddChild(b);
        }
        AddChild(new Control { CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore });
        _colors = Make(MinimapGlyph.Kind.Players, "", ToggleColors);
        AddChild(_colors);
        _signal = Make(MinimapGlyph.Kind.Signal, "Signal aux alliés (Alt + F, puis clic sur la carte ou la minicarte)\nAlt + clic : signal direct", () => signals.SetArmed(!signals.Armed));
        _signal.ToggleMode = true;
        AddChild(_signal);
        signals.ArmedChanged += () => _signal.SetPressedNoSignal(signals.Armed);
        RefreshColors();
    }

    private static Button Make(MinimapGlyph.Kind glyph, string tip, System.Action onPress)
    {
        var b = new Button
        {
            CustomMinimumSize = new Vector2(ButtonSide, ButtonSide), FocusMode = FocusModeEnum.None, TooltipText = tip,
            MouseDefaultCursorShape = CursorShape.PointingHand, SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        // The theme's button boxes with small margins: the icon takes the whole button.
        b.AddThemeStyleboxOverride("normal", Box(new Color(0.10f, 0.15f, 0.20f, 0.95f), new Color(UiTheme.Accent, 0.25f)));
        b.AddThemeStyleboxOverride("hover", Box(new Color(0.13f, 0.21f, 0.28f, 0.98f), new Color(UiTheme.Accent, 0.7f)));
        b.AddThemeStyleboxOverride("pressed", Box(new Color(0.07f, 0.28f, 0.38f, 1f), UiTheme.Accent));
        b.AddThemeStyleboxOverride("hover_pressed", Box(new Color(0.09f, 0.33f, 0.44f, 1f), UiTheme.Accent));
        var icon = new MinimapGlyph(glyph) { MouseFilter = MouseFilterEnum.Ignore };
        icon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 5);
        b.AddChild(icon);
        b.Pressed += onPress;
        return b;
    }

    private static StyleBoxFlat Box(Color bg, Color border)
    {
        var box = UiTheme.ButtonBox(bg, border);
        box.SetCornerRadiusAll(5);
        box.ContentMarginLeft = box.ContentMarginRight = box.ContentMarginTop = box.ContentMarginBottom = 3;
        return box;
    }

    public void SetMode(MinimapMode mode)
    {
        _minimap.Filter.Mode = mode;
        _modes[(int)mode].ButtonPressed = true;
    }

    public void ToggleColors()
    {
        _minimap.Filter.Relations = !_minimap.Filter.Relations;
        RefreshColors();
    }

    private void RefreshColors()
    {
        bool rel = _minimap.Filter.Relations;
        _colors.TooltipText = rel
            ? "Couleurs : moi en vert, alliés en jaune, ennemis en rouge (Alt + C : couleurs des joueurs)"
            : "Couleurs des joueurs (Alt + C : moi en vert, alliés en jaune, ennemis en rouge)";
        if (_colors.GetChild(0) is MinimapGlyph g) g.Glyph = rel ? MinimapGlyph.Kind.Relations : MinimapGlyph.Kind.Players;
    }

    /// <summary>Alt shortcuts, read before the match input: Alt + digit would otherwise recall a group.</summary>
    public override void _Input(InputEvent ev)
    {
        // Ctrl + Alt is AltGr on a Windows AZERTY keyboard: its characters are not shortcuts.
        if (ev is not InputEventKey { Pressed: true, Echo: false, AltPressed: true, CtrlPressed: false } k || !IsVisibleInTree()) return;
        bool done = true;
        switch (k.PhysicalKeycode)
        {
            case >= Key.Key1 and <= Key.Key4: SetMode((MinimapMode)(k.PhysicalKeycode - Key.Key1)); break;
            // Alt + any digit belongs to the minimap: Alt + 5 recalling group 5 while Alt + 1 does not would surprise.
            case Key.Key0 or (>= Key.Key5 and <= Key.Key9): break;
            case Key.C: ToggleColors(); break;
            case Key.F: _signals.SetArmed(!_signals.Armed); break;
            default: done = false; break;
        }
        if (done) GetViewport().SetInputAsHandled();
    }
}

/// <summary>The line icons of the minimap buttons, drawn in a unit square so they stay sharp at any size.</summary>
public sealed partial class MinimapGlyph : Control
{
    public enum Kind { All, Military, Economy, Terrain, Players, Relations, Signal }

    private Kind _glyph;
    public Kind Glyph { get => _glyph; set { _glyph = value; QueueRedraw(); } }

    public MinimapGlyph(Kind glyph) => _glyph = glyph;

    public override void _Draw()
    {
        float s = Mathf.Min(Size.X, Size.Y);
        var o = (Size - new Vector2(s, s)) / 2;
        Vector2 P(float x, float y) => o + new Vector2(x, y) * s;
        var ink = UiTheme.Text;
        switch (_glyph)
        {
            case Kind.All:
                DrawRect(new Rect2(P(0.08f, 0.08f), new Vector2(s, s) * 0.84f), new Color(0.28f, 0.44f, 0.2f));
                DrawRect(new Rect2(P(0.08f, 0.6f), new Vector2(s * 0.4f, s * 0.32f)), new Color(0.12f, 0.36f, 0.52f));
                DrawRect(new Rect2(P(0.22f, 0.22f), new Vector2(s, s) * 0.18f), Palette.TeamColor(0));
                DrawRect(new Rect2(P(0.62f, 0.58f), new Vector2(s, s) * 0.18f), Palette.TeamColor(1));
                DrawRect(new Rect2(P(0.62f, 0.2f), new Vector2(s, s) * 0.12f), UiTheme.Materials);
                DrawRect(new Rect2(P(0.08f, 0.08f), new Vector2(s, s) * 0.84f), ink, false, 1f);
                break;
            case Kind.Military:
                // Two crossed blades.
                DrawLine(P(0.18f, 0.18f), P(0.82f, 0.82f), ink, s * 0.11f, true);
                DrawLine(P(0.82f, 0.18f), P(0.18f, 0.82f), ink, s * 0.11f, true);
                DrawLine(P(0.18f, 0.62f), P(0.38f, 0.82f), UiTheme.Warning, s * 0.12f, true);
                DrawLine(P(0.82f, 0.62f), P(0.62f, 0.82f), UiTheme.Warning, s * 0.12f, true);
                break;
            case Kind.Economy:
                // A stack of coins and a sprout.
                for (int i = 0; i < 3; i++)
                    DrawRect(new Rect2(P(0.14f, 0.72f - i * 0.17f), new Vector2(s * 0.44f, s * 0.13f)), UiTheme.Credits);
                DrawLine(P(0.74f, 0.88f), P(0.74f, 0.36f), UiTheme.Food, s * 0.08f, true);
                DrawCircle(P(0.62f, 0.38f), s * 0.12f, UiTheme.Food, true, -1, true);
                DrawCircle(P(0.86f, 0.24f), s * 0.12f, UiTheme.Food, true, -1, true);
                break;
            case Kind.Terrain:
                DrawColoredPolygon([P(0.04f, 0.8f), P(0.38f, 0.22f), P(0.6f, 0.56f), P(0.72f, 0.4f), P(0.96f, 0.8f)], new Color(0.62f, 0.6f, 0.56f));
                DrawColoredPolygon([P(0.3f, 0.36f), P(0.38f, 0.22f), P(0.46f, 0.36f)], Colors.White);
                DrawLine(P(0.04f, 0.88f), P(0.96f, 0.88f), new Color(0.35f, 0.65f, 0.9f), s * 0.08f);
                break;
            case Kind.Players:
            case Kind.Relations:
                Color[] dots = _glyph == Kind.Relations
                    ? [MinimapFilter.Me, MinimapFilter.Ally, MinimapFilter.Enemy]
                    : [Palette.Team[0], Palette.Team[2], Palette.Team[4]];
                DrawCircle(P(0.5f, 0.27f), s * 0.2f, dots[0], true, -1, true);
                DrawCircle(P(0.27f, 0.7f), s * 0.2f, dots[1], true, -1, true);
                DrawCircle(P(0.73f, 0.7f), s * 0.2f, dots[2], true, -1, true);
                break;
            case Kind.Signal:
                DrawArc(P(0.5f, 0.5f), s * 0.46f, 0, Mathf.Tau, 32, new Color(MinimapFilter.Me, 0.55f), s * 0.06f, true);
                AllySignals.Diamond(this, P(0.5f, 0.5f), s * 0.26f, MinimapFilter.Me);
                break;
        }
    }
}
