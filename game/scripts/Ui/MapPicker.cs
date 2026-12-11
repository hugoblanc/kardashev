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

    /// <summary>Size of the picture on the card, in virtual pixels of the 1600 x 900 canvas: the captures' 16:9, the width of a menu column.</summary>
    public static readonly Vector2 PictureSize = new(304, 171);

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
        // The picture over the text: the card is as wide as a column of the page, and the picture is what one chooses by.
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 6);
        AddChild(col);
        _frame = new Control { CustomMinimumSize = PictureSize, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        col.AddChild(_frame);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore });
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddChild(head);
        _name = MenuStyle.Text("", 22, MenuStyle.Chalk, MenuStyle.HeadingFont);
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var change = MenuStyle.Text("Changer de carte", 15, MenuStyle.Cyan, MenuStyle.StrongFont);
        change.VerticalAlignment = VerticalAlignment.Center;
        _line = MenuStyle.Paragraph("", 15, MenuStyle.Soft, PictureSize.X);
        _line.CustomMinimumSize = new Vector2(PictureSize.X, 40);
        head.AddChild(_name);
        head.AddChild(change);
        col.AddChild(_line);
        foreach (var c in new Control[] { _name, _line, change }) c.MouseFilter = MouseFilterEnum.Ignore;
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
        var s = MenuStyle.Box(
            selected ? new Color(MenuStyle.Blue.Darkened(0.45f), 0.9f) : hover ? new Color(MenuStyle.Plate.Lightened(0.1f), 0.8f) : new Color(MenuStyle.Plate, 0.42f),
            selected || hover ? MenuStyle.Cyan : MenuStyle.Line, 14);
        s.SetBorderWidthAll(selected || hover ? 2 : 1);
        // Equal margins whatever the border: the card does not move under the pointer.
        s.ContentMarginLeft = s.ContentMarginRight = s.ContentMarginTop = s.ContentMarginBottom = 10;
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
        var veil = new ColorRect { Color = new Color(MenuStyle.Void, 0.58f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsPreset(LayoutPreset.FullRect);
        box.AddChild(veil);
        var mark = MenuStyle.Text("?", Mathf.RoundToInt(height * 0.62f), MenuStyle.Cyan, MenuStyle.DisplayFont);
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;
        mark.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(height * 0.05f));
        mark.AddThemeColorOverride("font_outline_color", MenuStyle.Void);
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
        var root = new Control { Theme = MenuStyle.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        var dim = new ColorRect { Color = new Color(MenuStyle.Void, 0.72f), MouseFilter = Control.MouseFilterEnum.Stop };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dim.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) _close(); };
        root.AddChild(dim);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(center);

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        var box = MenuStyle.Sheet();
        box.BgColor = new Color(MenuStyle.Night, 0.97f);
        box.ContentMarginTop = box.ContentMarginBottom = 26;
        panel.AddThemeStyleboxOverride("panel", box);
        center.AddChild(panel);
        Box = panel;
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 20);
        panel.AddChild(col);
        var head = new HBoxContainer();
        col.AddChild(head);
        var title = MenuStyle.Title("Type de carte", 46);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(title);
        var close = MenuStyle.Back("Fermer (Échap)");
        close.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        close.Pressed += _close;
        head.AddChild(close);

        var grid = new GridContainer { Columns = Columns };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 16);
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
            var badge = MenuStyle.Text("Choisie", 14, MenuStyle.Void, MenuStyle.HeadingFont);
            var bg = new StyleBoxFlat { BgColor = MenuStyle.Cyan, ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 1, ContentMarginBottom = 2 };
            bg.SetCornerRadiusAll(6);
            badge.AddThemeStyleboxOverride("normal", bg);
            badge.Position = new Vector2(8, 8);
            badge.MouseFilter = Control.MouseFilterEnum.Ignore;
            frame.AddChild(badge);
        }
        col.AddChild(frame);
        var name = MenuStyle.Text(MapPicker.NameOf(choice), 19, selected ? MenuStyle.Cyan : MenuStyle.Chalk, MenuStyle.HeadingFont);
        name.MouseFilter = Control.MouseFilterEnum.Ignore;
        col.AddChild(name);
        var line = MenuStyle.Text(MapPicker.LineOf(choice), 14, MenuStyle.Soft);
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        line.CustomMinimumSize = new Vector2(PictureSize.X, 52);
        line.MouseFilter = Control.MouseFilterEnum.Ignore;
        col.AddChild(line);
        return tile;
    }
}
