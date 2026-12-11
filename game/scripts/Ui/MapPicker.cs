using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// The map type of a match, shared by the solo menu and the network host page: a card with the picture, name and line
/// of the type chosen, which opens a grid of the ten choices (the nine types and "Aléatoire") over the menu.
/// </summary>
public sealed partial class MapPicker : PanelContainer
{
    /// <summary>The choices in menu order: the nine types, then null for "Aléatoire".</summary>
    public static readonly MapType?[] Choices = [.. MapTypeNames.All.Select(t => (MapType?)t.Type), null];

    public const string RandomKey = "random";

    /// <summary>The type chosen, or null for "Aléatoire".</summary>
    public MapType? Choice { get; private set; } = MapType.Continent;
    /// <summary>The choice as --map spells it ("random" for "Aléatoire"): what user://last_match.cfg keeps.</summary>
    public string ChoiceKey => Choice is { } t ? MapTypeNames.Key(t) : RandomKey;
    /// <summary>The grid of the ten choices while it is open (client checks).</summary>
    public MapGrid? Grid { get; private set; }

    /// <summary>Size of the picture on the card, in virtual pixels of the 1600 x 900 canvas: the captures' 16:9.</summary>
    public static readonly Vector2 PictureSize = new(256, 144);

    private Control _frame = null!;
    private Label _name = null!, _line = null!;
    private StyleBoxFlat _normal = null!, _hover = null!;

    public override void _Ready()
    {
        _normal = CardBox(false, false);
        _hover = CardBox(false, true);
        AddThemeStyleboxOverride("panel", _normal);
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => AddThemeStyleboxOverride("panel", _hover);
        MouseExited += () => AddThemeStyleboxOverride("panel", _normal);
        FocusEntered += () => AddThemeStyleboxOverride("panel", _hover);
        FocusExited += () => AddThemeStyleboxOverride("panel", _normal);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 14);
        AddChild(row);
        _frame = new Control { CustomMinimumSize = PictureSize, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(_frame);
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        text.AddThemeConstantOverride("separation", 6);
        row.AddChild(text);
        _name = UiTheme.Label("", 19, UiTheme.Text, true);
        _line = UiTheme.Label("", 15, UiTheme.TextDim);
        _line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _line.SizeFlagsVertical = SizeFlags.ExpandFill;
        var change = UiTheme.Label("Changer de carte", 14, UiTheme.Accent, true);
        foreach (var c in new Control[] { _name, _line, change })
        {
            c.MouseFilter = MouseFilterEnum.Ignore;
            text.AddChild(c);
        }
        ShowChoice(Choice);
        // The grid is a layer of its own: it would stay on screen over the next page of the menu.
        VisibilityChanged += () => { if (!IsVisibleInTree()) Close(); };
    }

    public override void _ExitTree() => Close();

    public override void _GuiInput(InputEvent e)
    {
        bool click = e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };
        if (!click && !e.IsActionPressed("ui_accept")) return;
        AcceptEvent();
        Open();
    }

    public void Select(MapType? choice)
    {
        Choice = choice;
        if (_frame != null) ShowChoice(choice);
    }

    /// <summary>The choice of a <see cref="ChoiceKey"/>; an unknown key (another version's) gives Continent.</summary>
    public void SelectKey(string key) =>
        Select(key == RandomKey ? null : MapTypeNames.All.Select(t => (MapType?)t.Type).FirstOrDefault(t => MapTypeNames.Key(t!.Value) == key) ?? MapType.Continent);

    /// <summary>The type the match plays: the one chosen, or the one "Aléatoire" draws from this seed.</summary>
    public MapType Resolve(ulong seed) => Choice ?? MapTypeNames.Draw(seed);

    /// <summary>Opens the grid of the ten choices over the whole screen.</summary>
    public void Open()
    {
        if (Grid != null) return;
        Grid = new MapGrid(Choice, pick => { Select(pick); Close(); }, Close);
        AddChild(Grid);
    }

    public void Close()
    {
        if (Grid == null) return;
        Grid.QueueFree();
        Grid = null;
        if (IsVisibleInTree()) GrabFocus();
    }

    private void ShowChoice(MapType? choice)
    {
        foreach (var c in _frame.GetChildren()) { _frame.RemoveChild(c); c.QueueFree(); }
        _frame.AddChild(Thumbnail(choice, PictureSize.Y));
        _name.Text = NameOf(choice);
        _line.Text = LineOf(choice);
        TooltipText = choice is { } t ? MapTypeNames.All.First(x => x.Type == t).Tip : MapTypeNames.RandomLine;
    }

    public static string NameOf(MapType? choice) => choice is { } t ? MapTypeNames.Name(t) : MapTypeNames.RandomName;
    public static string LineOf(MapType? choice) => choice is { } t ? MapTypeNames.Line(t) : MapTypeNames.RandomLine;

    internal static StyleBoxFlat CardBox(bool selected, bool hover)
    {
        var s = UiTheme.ButtonBox(
            selected ? new Color(0.07f, 0.24f, 0.33f, 0.98f) : hover ? new Color(0.12f, 0.19f, 0.25f, 0.98f) : new Color(0.08f, 0.12f, 0.16f, 0.95f),
            selected ? UiTheme.Accent : hover ? new Color(0.31f, 0.82f, 1f, 0.75f) : new Color(0.31f, 0.82f, 1f, 0.25f));
        s.SetBorderWidthAll(selected ? 3 : 1);
        s.SetCornerRadiusAll(8);
        s.ContentMarginLeft = s.ContentMarginRight = s.ContentMarginTop = s.ContentMarginBottom = selected ? 8 : 10;
        return s;
    }

    // Pictures -----------------------------------------------------------------------------------

    public const string Folder = "res://assets/ui/maps";
    private static readonly Dictionary<MapType, Texture2D?> Cache = new();

    /// <summary>Pictures asked for and not found: the client check fails on any.</summary>
    public static HashSet<MapType> Missing { get; } = new();

    /// <summary>
    /// The picture of a type, read from the bytes of its file (importer "keep", like the guide's pictures): no import
    /// cache needed, and packed as is by the export.
    /// </summary>
    public static Texture2D? Picture(MapType type)
    {
        if (Cache.TryGetValue(type, out var cached)) return cached;
        string path = $"{Folder}/{MapTypeNames.Key(type)}.png";
        var bytes = FileAccess.FileExists(path) ? FileAccess.GetFileAsBytes(path) : [];
        var img = new Image();
        Texture2D? tex = bytes.Length > 0 && img.LoadPngFromBuffer(bytes) == Error.Ok ? ImageTexture.CreateFromImage(img) : null;
        if (tex == null)
        {
            Missing.Add(type);
            GD.PushError($"vignette de carte illisible : {path}");
        }
        return Cache[type] = tex;
    }

    /// <summary>The nine types in the "Aléatoire" mosaic: a dark one in the middle, under the question mark, not the white tundra.</summary>
    private static readonly MapType[] Mosaic =
    [
        MapType.Desert, MapType.Lakes, MapType.Highlands,
        MapType.Tundra, MapType.Jungle, MapType.Savanna,
        MapType.Continent, MapType.Archipelago, MapType.Pangaea,
    ];

    /// <summary>
    /// A picture filling its parent: the type's capture, or for "Aléatoire" the nine pictures in a darkened mosaic under a
    /// big question mark.
    /// </summary>
    public static Control Thumbnail(MapType? choice, float height)
    {
        var box = new Control { MouseFilter = MouseFilterEnum.Ignore };
        box.SetAnchorsPreset(LayoutPreset.FullRect);
        if (choice is { } type)
        {
            box.AddChild(Fill(Picture(type), MapTypeNames.Name(type)));
            return box;
        }
        var mosaic = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
        mosaic.AddThemeConstantOverride("h_separation", 0);
        mosaic.AddThemeConstantOverride("v_separation", 0);
        mosaic.SetAnchorsPreset(LayoutPreset.FullRect);
        box.AddChild(mosaic);
        foreach (var t in Mosaic)
        {
            var cell = Fill(Picture(t), "");
            cell.SetAnchorsPreset(LayoutPreset.TopLeft);
            cell.SizeFlagsHorizontal = cell.SizeFlagsVertical = SizeFlags.ExpandFill;
            mosaic.AddChild(cell);
        }
        var veil = new ColorRect { Color = new Color(0.02f, 0.04f, 0.07f, 0.58f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsPreset(LayoutPreset.FullRect);
        box.AddChild(veil);
        var mark = UiTheme.Label("?", Mathf.RoundToInt(height * 0.62f), UiTheme.Accent, true);
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;
        mark.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(height * 0.05f));
        mark.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.04f, 0.07f));
        mark.SetAnchorsPreset(LayoutPreset.FullRect);
        mark.MouseFilter = MouseFilterEnum.Ignore;
        box.AddChild(mark);
        return box;
    }

    private static Control Fill(Texture2D? tex, string name)
    {
        Control c;
        if (tex != null)
            c = new TextureRect { Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        else
        {
            // Never seen in a normal build (the check fails on a missing picture), but a hole must still say what it is.
            var missing = UiTheme.Label(name.Length > 0 ? $"Image manquante : {name}" : "", 13, UiTheme.Warning);
            missing.HorizontalAlignment = HorizontalAlignment.Center;
            missing.VerticalAlignment = VerticalAlignment.Center;
            c = missing;
        }
        c.MouseFilter = MouseFilterEnum.Ignore;
        c.SetAnchorsPreset(LayoutPreset.FullRect);
        return c;
    }
}

/// <summary>The ten choices of <see cref="MapPicker"/> in a grid over the whole screen: a click picks, Échap or a click outside closes.</summary>
public sealed partial class MapGrid : CanvasLayer
{
    public const int Columns = 5;
    private static readonly Vector2 PictureSize = new(250, 141);

    private readonly MapType? _current;
    private readonly Action<MapType?> _pick;
    private readonly Action _close;

    /// <summary>One tile per choice, in <see cref="MapPicker.Choices"/> order (client checks).</summary>
    public List<Control> Tiles { get; } = new();
    public Control Box { get; private set; } = null!;

    public MapGrid(MapType? current, Action<MapType?> pick, Action close)
    {
        _current = current;
        _pick = pick;
        _close = close;
        // Above the menu, like the briefing.
        Layer = 20;
    }

    public override void _Ready()
    {
        // A layer does not inherit the menu's theme: its root carries it, for the fonts and the buttons.
        var root = new Control { Theme = UiTheme.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.62f), MouseFilter = Control.MouseFilterEnum.Stop };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dim.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) _close(); };
        root.AddChild(dim);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(center);

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        var box = UiTheme.Panel(12);
        box.BgColor = new Color(0.045f, 0.065f, 0.09f, 0.98f);
        box.ContentMarginLeft = box.ContentMarginRight = 24;
        box.ContentMarginTop = box.ContentMarginBottom = 18;
        panel.AddThemeStyleboxOverride("panel", box);
        center.AddChild(panel);
        Box = panel;
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 14);
        panel.AddChild(col);
        var head = new HBoxContainer();
        col.AddChild(head);
        var title = UiTheme.Label("Type de carte", 22, UiTheme.Text, true);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(title);
        var close = new Button { Text = "Fermer (Échap)", CustomMinimumSize = new Vector2(150, 36) };
        close.Pressed += _close;
        head.AddChild(close);

        var grid = new GridContainer { Columns = Columns };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 14);
        col.AddChild(grid);
        foreach (var choice in MapPicker.Choices)
        {
            var tile = Tile(choice);
            Tiles.Add(tile);
            grid.AddChild(tile);
        }
        (Tiles[Math.Max(0, Array.IndexOf(MapPicker.Choices, _current))]).CallDeferred(Control.MethodName.GrabFocus);
    }

    public override void _Input(InputEvent e)
    {
        if (!e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        _close();
    }

    private Control Tile(MapType? choice)
    {
        bool selected = choice == _current;
        var tile = new PanelContainer { FocusMode = Control.FocusModeEnum.All, MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = choice is { } t ? MapTypeNames.All.First(x => x.Type == t).Tip : MapTypeNames.RandomLine };
        var normal = MapPicker.CardBox(selected, false);
        var hover = MapPicker.CardBox(selected, true);
        tile.AddThemeStyleboxOverride("panel", normal);
        tile.MouseEntered += () => tile.AddThemeStyleboxOverride("panel", hover);
        tile.MouseExited += () => tile.AddThemeStyleboxOverride("panel", normal);
        tile.FocusEntered += () => tile.AddThemeStyleboxOverride("panel", hover);
        tile.FocusExited += () => tile.AddThemeStyleboxOverride("panel", normal);
        tile.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } || e.IsActionPressed("ui_accept"))
            {
                tile.AcceptEvent();
                _pick(choice);
            }
        };
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 4);
        tile.AddChild(col);
        var frame = new Control { CustomMinimumSize = PictureSize, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        frame.AddChild(MapPicker.Thumbnail(choice, PictureSize.Y));
        if (selected)
        {
            var badge = UiTheme.Label(" Choisie ", 13, new Color(0.02f, 0.06f, 0.09f), true);
            var bg = new StyleBoxFlat { BgColor = UiTheme.Accent };
            bg.SetCornerRadiusAll(4);
            badge.AddThemeStyleboxOverride("normal", bg);
            badge.Position = new Vector2(6, 6);
            badge.MouseFilter = Control.MouseFilterEnum.Ignore;
            frame.AddChild(badge);
        }
        col.AddChild(frame);
        var name = UiTheme.Label(MapPicker.NameOf(choice), 16, selected ? UiTheme.Accent : UiTheme.Text, true);
        name.MouseFilter = Control.MouseFilterEnum.Ignore;
        col.AddChild(name);
        var line = UiTheme.Label(MapPicker.LineOf(choice), 13, UiTheme.TextDim);
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        line.CustomMinimumSize = new Vector2(PictureSize.X, 52);
        line.MouseFilter = Control.MouseFilterEnum.Ignore;
        col.AddChild(line);
        return tile;
    }
}
