using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// The mock-up's own HUD, in the game's style but separate from the real <c>Hud</c>: resources of the current map,
/// one tab per map with who is present there, a minimap, the selection and its commands, and the mock-up caption.
/// The raccord between two maps is a frame kept on a layer under the HUD, zoomed and faded out.
/// </summary>
public sealed partial class BoardHud : CanvasLayer
{
    public static readonly string[] MapNames = ["Terre (âge 1)", "Orbite terrestre (âge 2)", "Système solaire (âge 3)", "Bras d'Orion (âge 4)"];

    public event Action<int>? TabPressed;
    public MiniMap Mini { get; private set; } = null!;

    private Label _map = null!, _stage = null!, _body = null!, _hints = null!, _selection = null!, _elimination = null!;
    private HBoxContainer _resources = null!;
    private PanelContainer _selectionPanel = null!;
    private readonly List<(Button Tab, HBoxContainer Dots, Label Alert)> _tabs = new();
    private SelectionBox _box = null!;
    private CanvasLayer _fadeLayer = null!;
    private Control _root = null!;
    private TextureRect _fade = null!;
    private float _fadeLeft, _fadeTotal, _fadeScale;
    private int _styledTab = -1;
    private readonly bool _mapTabs;
    private readonly string _header;
    private readonly float _captionWidth;

    /// <summary>Without map tabs (a single-board mock-up), the right column is <see cref="Side"/>, filled by the caller.</summary>
    public BoardHud(bool mapTabs = true, string header = "Maquette - chaque âge est un plateau RTS", float captionWidth = 500)
    {
        _captionWidth = captionWidth;
        _mapTabs = mapTabs;
        _header = header;
    }

    public BoardHud() : this(true) { }

    public VBoxContainer Side { get; } = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>Right-hand text of the top bar, when the mock-up does not show the four maps' elimination rule.</summary>
    public string? Status { get; set; }

    public override void _Ready()
    {
        Layer = 6;
        _fadeLayer = new CanvasLayer { Layer = 5 };
        AddChild(_fadeLayer);
        _fade = new TextureRect { StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _fade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _fadeLayer.AddChild(_fade);

        var root = _root = new Control { Theme = UiTheme.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        root.AddChild(_box = new SelectionBox());

        // Top bar: map name and its resources on the left, the elimination rule on the right.
        var bar = Panel(root, 0);
        bar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        bar.CustomMinimumSize = new Vector2(0, 40);
        var barRow = new HBoxContainer();
        barRow.AddThemeConstantOverride("separation", 22);
        bar.AddChild(barRow);
        barRow.AddChild(_map = UiTheme.Label("", 17, UiTheme.Accent, bold: true));
        barRow.AddChild(_resources = new HBoxContainer());
        _resources.AddThemeConstantOverride("separation", 22);
        barRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        barRow.AddChild(_elimination = UiTheme.Label("", 14, UiTheme.TextDim));

        // Map tabs, under the bar on the right: which maps exist, who is on each, where a fight is going on.
        var right = Margins(root, top: 52);
        var tabsPanel = Panel(right);
        tabsPanel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        tabsPanel.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        var tabs = _mapTabs ? new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore } : Side;
        tabs.AddThemeConstantOverride("separation", 5);
        tabsPanel.AddChild(tabs);
        if (_mapTabs) tabs.AddChild(UiTheme.Label("Cartes de la partie", 13, UiTheme.TextDim, bold: true));
        for (int i = 0; i < (_mapTabs ? MapNames.Length : 0); i++)
        {
            int index = i;
            var tab = new Button { Text = $"{i + 1}  {MapNames[i]}", Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(300, 34), FocusMode = Control.FocusModeEnum.None };
            tab.AddThemeFontSizeOverride("font_size", 14);
            tab.Pressed += () => TabPressed?.Invoke(index);
            var dots = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
            Pin(dots, -40, -10, 12);
            dots.AddThemeConstantOverride("separation", 4);
            tab.AddChild(dots);
            var alert = UiTheme.Label("combat", 12, UiTheme.Warning, bold: true);
            alert.HorizontalAlignment = HorizontalAlignment.Right;
            Pin(alert, -100, -46, 8);
            alert.Visible = false;
            tab.AddChild(alert);
            tabs.AddChild(tab);
            _tabs.Add((tab, dots, alert));
        }

        // Mock-up caption, top left: what the picture shows.
        var caption = Panel(root);
        caption.Position = new Vector2(14, 52);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        caption.AddChild(box);
        box.AddChild(UiTheme.Label(_header, 13, UiTheme.TextDim, bold: true));
        box.AddChild(_stage = UiTheme.Label("", 19, UiTheme.Text, bold: true));
        _body = UiTheme.Label("", 14, UiTheme.Text);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.CustomMinimumSize = new Vector2(_captionWidth, 0);
        box.AddChild(_body);

        // Bottom: minimap on the left, selection and its commands in the middle, controls on the right.
        var bottom = Margins(root, top: 0);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd };
        row.AddThemeConstantOverride("separation", 14);
        bottom.AddChild(row);
        var minimap = Panel(row);
        minimap.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        minimap.AddChild(Mini = new MiniMap { CustomMinimumSize = new Vector2(180, 180) });
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _selectionPanel = Panel(row);
        _selectionPanel.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        var sel = new VBoxContainer();
        sel.AddThemeConstantOverride("separation", 8);
        _selectionPanel.AddChild(sel);
        sel.AddChild(_selection = UiTheme.Label("", 15, UiTheme.Text, bold: true));
        var commands = new HBoxContainer();
        commands.AddThemeConstantOverride("separation", 6);
        sel.AddChild(commands);
        foreach (var name in new[] { "Déplacer", "Attaquer", "Patrouiller", "Récolter", "Construire" })
        {
            var b = new Button { Text = name, CustomMinimumSize = new Vector2(104, 34), FocusMode = Control.FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 14);
            commands.AddChild(b);
        }
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        var hints = Panel(row);
        hints.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        hints.AddChild(_hints = UiTheme.Label("", 13, UiTheme.TextDim));
        _hints.HorizontalAlignment = HorizontalAlignment.Right;
    }

    /// <summary>A full-screen container with the HUD's 14-pixel margins, to lay panels out by container rather than by offsets.</summary>
    private static MarginContainer Margins(Control parent, int top)
    {
        var m = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        m.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "bottom" }) m.AddThemeConstantOverride($"margin_{side}", 14);
        m.AddThemeConstantOverride("margin_top", top);
        parent.AddChild(m);
        return m;
    }

    /// <summary>Pins a control to the right part of a tab, between two offsets from its right edge.</summary>
    private static void Pin(Control c, float left, float right, float top)
    {
        c.MouseFilter = Control.MouseFilterEnum.Ignore;
        c.AnchorLeft = c.AnchorRight = 1;
        c.OffsetLeft = left;
        c.OffsetRight = right;
        c.OffsetTop = top;
        c.OffsetBottom = top + 14;
    }

    private static PanelContainer Panel(Control parent, float radius = 8)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var style = UiTheme.Panel(radius);
        style.ContentMarginLeft = style.ContentMarginRight = 14;
        style.ContentMarginTop = style.ContentMarginBottom = 8;
        p.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(p);
        return p;
    }

    public void SetCaption(string stage, string body)
    {
        _stage.Text = stage;
        _body.Text = body;
        _stage.GetParent().GetParent<Control>().Visible = stage.Length > 0;
    }

    public void SetHints(string text) => _hints.Text = text;

    /// <summary>Hides the HUD for the one frame kept as the raccord picture.</summary>
    public bool Chrome
    {
        set => _root.Visible = value;
    }

    /// <summary>Refreshes everything that depends on the shown board and on the state of all the boards.</summary>
    public void Refresh(int shown, Board board, IReadOnlyList<Board> all)
    {
        _map.Text = $"Âge {board.Age}  ·  {board.MapName}";
        if (_resources.GetChildCount() != board.Resources.Length || _resources.GetMeta("map", "").AsString() != board.MapName)
        {
            foreach (var c in _resources.GetChildren())
            {
                _resources.RemoveChild(c);
                c.QueueFree();
            }
            foreach (var (name, colour) in board.Resources) _resources.AddChild(UiTheme.Label("", 15, colour, bold: true));
            _resources.SetMeta("map", board.MapName);
        }
        for (int i = 0; i < board.Resources.Length && i < _resources.GetChildCount(); i++)
        {
            var (name, _) = board.Resources[i];
            ((Label)_resources.GetChild(i)).Text = $"{name}  {board.Stock.GetValueOrDefault(name):0}";
        }

        int maps = all.Count(b => b.Presence.Contains(1));
        _elimination.Text = Status ?? (maps > 0
            ? $"Chine : présente sur {maps} carte{(maps > 1 ? "s" : "")} - pour l'éliminer, la battre sur chacune"
            : "Chine éliminée");

        for (int i = 0; i < _tabs.Count; i++)
        {
            var (tab, dots, alert) = _tabs[i];
            if (shown != _styledTab)
            {
                bool on = i == shown;
                var styleBox = UiTheme.ButtonBox(on ? new Color(0.10f, 0.30f, 0.42f, 0.95f) : new Color(0.05f, 0.08f, 0.11f, 0.88f), on ? UiTheme.Accent : UiTheme.PanelBorder);
                styleBox.ContentMarginLeft = 12;
                tab.AddThemeStyleboxOverride("normal", styleBox);
                tab.AddThemeStyleboxOverride("hover", styleBox);
            }
            string presence = string.Join(",", all[i].Presence);
            if (dots.GetMeta("presence", "").AsString() != presence)
            {
                foreach (var c in dots.GetChildren())
                {
                    dots.RemoveChild(c);
                    c.QueueFree();
                }
                foreach (int owner in all[i].Presence) dots.AddChild(Dot(Palette.TeamColor(owner)));
                dots.SetMeta("presence", presence);
            }
            alert.Visible = all[i].SinceCombat < 1.5f;
        }
        _styledTab = shown;

        var selected = board.Selection.ToList();
        _selectionPanel.Visible = selected.Count > 0;
        if (selected.Count > 0)
        {
            int ships = selected.Count(c => c.Role == CraftRole.Warship);
            int others = selected.Count - ships;
            string ship = board.ShipName;
            _selection.Text = ships > 0
                ? $"{ships} {ship}{(ships > 1 ? "s" : "")} sélectionné{(ship.EndsWith('e') ? "e" : "")}{(ships > 1 ? "s" : "")}  ·  coque {selected.Average(c => c.Health) * 100:0} %"
                : $"{others} vaisseau{(others > 1 ? "x" : "")} de récolte sélectionné{(others > 1 ? "s" : "")}";
        }
        Mini.Board = board;
        Mini.QueueRedraw();
    }

    private static Control Dot(Color colour)
    {
        var p = new Panel { CustomMinimumSize = new Vector2(10, 10), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        p.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = colour, CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5 });
        return p;
    }

    public void ShowBox(Rect2? rect) => _box.Show(rect);

    /// <summary>The raccord: the last frame of the old map, under the HUD, zoomed to <paramref name="scale"/> while it fades.</summary>
    public void CrossFade(Image lastFrame, float seconds, float scale)
    {
        _fade.Texture = ImageTexture.CreateFromImage(lastFrame);
        _fade.Visible = true;
        _fade.Modulate = Colors.White;
        _fade.Scale = Vector2.One;
        _fadeLeft = _fadeTotal = seconds;
        _fadeScale = scale;
    }

    public void Advance(float delta)
    {
        if (!_fade.Visible) return;
        _fadeLeft -= delta;
        float k = 1f - Mathf.Clamp(_fadeLeft / _fadeTotal, 0f, 1f);
        _fade.PivotOffset = _fade.Size / 2;
        _fade.Scale = Vector2.One * Mathf.Lerp(1f, _fadeScale, k * (2 - k));
        float a = 1f - k;
        _fade.Modulate = new Color(1, 1, 1, a * a * (3 - 2 * a));
        if (_fadeLeft <= 0) _fade.Visible = false;
    }

    /// <summary>The rubber band of box selection, as on the age-1 map.</summary>
    private sealed partial class SelectionBox : Control
    {
        private Rect2? _rect;

        public SelectionBox()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
        }

        public void Show(Rect2? rect)
        {
            _rect = rect;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_rect is not { } r) return;
            DrawRect(r, new Color(0.45f, 1f, 0.55f, 0.10f));
            DrawRect(r, new Color(0.45f, 1f, 0.55f, 0.9f), false, 1.5f);
        }
    }
}

/// <summary>Minimap of a board: bodies and bases, units as dots, the camera's footprint as a frame.</summary>
public sealed partial class MiniMap : Control
{
    public Board? Board { get; set; }

    public MiniMap()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
    }

    public override void _Draw()
    {
        if (Board == null) return;
        var size = Size;
        Vector2 Map(Vector3 p) => new(p.X / Board.Size.X * size.X, p.Z / Board.Size.Y * size.Y);
        float k = size.X / Board.Size.X;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.02f, 0.03f, 0.05f, 0.9f));
        foreach (var (p, colour, radius) in Board.Landmarks) DrawCircle(Map(p), Mathf.Max(2f, radius * k), colour);
        foreach (var c in Board.Crafts) DrawRect(new Rect2(Map(c.Position) - Vector2.One * 1.5f, Vector2.One * 3f), Palette.TeamColor(c.Team).Lightened(0.25f));
        var vp = Board.GetViewport();
        if (vp == null || !Board.IsInsideTree()) return;
        var screen = vp.GetVisibleRect().Size;
        var corners = new[] { Vector2.Zero, new Vector2(screen.X, 0), screen, new Vector2(0, screen.Y) }
            .Select(s => Board.Cam.GroundPoint(s)).ToList();
        if (corners.Any(c => c == null)) return;
        var pts = corners.Select(c => Map(c!.Value)).ToArray();
        for (int i = 0; i < 4; i++) DrawLine(pts[i], pts[(i + 1) % 4], new Color(1, 1, 1, 0.8f), 1.2f);
    }
}
