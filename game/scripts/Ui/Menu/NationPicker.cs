using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The choice of a nation, over the menu page that opened it ("Nouvelle partie", "Héberger", "Rejoindre", "En ligne"):
/// one tile per nation along the top, and the sheet of the one shown below, its illustration, how it plays, its advantages
/// and drawbacks and its own units read from the content (<see cref="NationSheet"/>), and the hand-written advice.
/// A tile shows its nation; the shown tile pressed again (Entrée, a second click) or "Choisir" confirms; Échap or "Retour"
/// cancels. The page below loses the keyboard while it is open.
/// </summary>
public sealed partial class NationPicker : CanvasLayer
{
    public event Action<string>? Chosen;
    public event Action? Cancelled;

    /// <summary>One size for every nation, so that the window does not jump from one sheet to the next.</summary>
    private static readonly Vector2 SheetSize = new(1540, 840);
    private const float LeftWidth = 560;
    private static readonly Color Demanding = new(1f, 0.72f, 0.36f);

    private readonly string _initial;
    private readonly string _who;
    private readonly Control? _page;
    private readonly NationArt _art = new();
    private readonly List<(string Key, Button Tile)> _tiles = new();
    private IconFactory _icons = null!;
    private Control _sheet = null!;
    private VBoxContainer _left = null!, _right = null!;
    private HBoxContainer _units = null!;
    private Button _confirm = null!;
    private bool _closed;
    private Control.FocusBehaviorRecursiveEnum _pageFocus = Control.FocusBehaviorRecursiveEnum.Inherited;

    /// <param name="page">The menu page below, which gives the keyboard back when the picker closes.</param>
    /// <param name="who">Whose nation is chosen, under the title ("Votre pays", "Votre pays, envoyé à l'hôte").</param>
    public NationPicker(string current, string who, Control? page)
    {
        _initial = NationCatalog.Contains(current) ? current : NationCatalog.Default;
        _who = who;
        _page = page;
        Layer = 40;
        Name = "NationPicker";
    }

    /// <summary>The nation whose sheet is shown.</summary>
    public string Shown { get; private set; } = "";
    /// <summary>The sheet as drawn (client checks).</summary>
    public Control Sheet => _sheet;
    public IReadOnlyList<Button> Tiles => _tiles.Select(t => t.Tile).ToList();
    public Button ConfirmButton => _confirm;
    /// <summary>Pictures that could not be read (client checks).</summary>
    public IReadOnlyCollection<string> MissingArt => _art.Missing;

    /// <summary>Opens the picker over <paramref name="page"/> and calls <paramref name="chosen"/> with the nation confirmed.</summary>
    public static NationPicker Open(Control page, string current, string who, Action<string> chosen)
    {
        var picker = new NationPicker(current, who, page);
        picker.Chosen += chosen;
        page.AddChild(picker);
        return picker;
    }

    public override void _Ready()
    {
        _opener = GetViewport().GuiGetFocusOwner();
        if (_page != null)
        {
            _pageFocus = _page.FocusBehaviorRecursive;
            _page.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled;
        }
        var root = new Control { Theme = MenuStyle.Theme, MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        root.AddChild(_icons = new IconFactory { Name = "Icons" });
        var veil = new ColorRect { Color = new Color(MenuStyle.Void, 0.88f), MouseFilter = Control.MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(veil);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(center);

        var sheet = new PanelContainer { Name = "Sheet", CustomMinimumSize = SheetSize };
        var style = MenuStyle.Sheet();
        style.BgColor = new Color(MenuStyle.Night, 0.97f);
        style.ContentMarginLeft = style.ContentMarginRight = 30;
        style.ContentMarginTop = style.ContentMarginBottom = 22;
        sheet.AddThemeStyleboxOverride("panel", style);
        center.AddChild(sheet);
        _sheet = sheet;

        var col = MenuStyle.Column(14);
        sheet.AddChild(col);
        col.AddChild(Header());
        var body = MenuStyle.Bar(30);
        body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        col.AddChild(body);
        _left = MenuStyle.Column(12, LeftWidth);
        body.AddChild(_left);
        _right = MenuStyle.Column(12);
        _right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        body.AddChild(_right);
        col.AddChild(MenuStyle.Heading("Unités propres", 19));
        _units = MenuStyle.Bar(14);
        _units.Name = "Units";
        _units.CustomMinimumSize = new Vector2(0, 92);
        col.AddChild(_units);
        var back = MenuStyle.Back();
        back.Name = "PickerBack";
        back.Pressed += Cancel;
        _confirm = MenuStyle.Primary(new Button { Name = "Confirm", CustomMinimumSize = new Vector2(320, 54) });
        _confirm.Pressed += Confirm;
        col.AddChild(MenuStyle.Footer(back, _confirm));

        ShowNation(_initial);
        MenuStyle.Reveal(sheet);
        _tiles.First(t => t.Key == _initial).Tile.CallDeferred(Control.MethodName.GrabFocus);
    }

    public override void _ExitTree()
    {
        if (_page != null && IsInstanceValid(_page)) _page.FocusBehaviorRecursive = _pageFocus;
    }

    /// <summary>Échap cancels here, before the menu page reads it as its own "Retour".</summary>
    public override void _Input(InputEvent e)
    {
        if (_closed || !e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Cancel();
    }

    public void Confirm()
    {
        if (_closed) return;
        _closed = true;
        Chosen?.Invoke(Shown);
        Close();
    }

    public void Cancel()
    {
        if (_closed) return;
        _closed = true;
        Cancelled?.Invoke();
        Close();
    }

    /// <summary>Where the keyboard goes back once closed (the page rebuilt its button): else the control that opened it.</summary>
    public Func<Control?>? FocusAfter { get; set; }
    private Control? _opener;

    private void Close()
    {
        var page = _page;
        var opener = _opener;
        var after = FocusAfter;
        if (page != null && IsInstanceValid(page)) page.FocusBehaviorRecursive = _pageFocus;
        Callable.From(() =>
        {
            var target = after?.Invoke() ?? (opener != null && IsInstanceValid(opener) && opener.IsVisibleInTree() ? opener : null);
            if (target != null) target.GrabFocus();
            else if (page != null && IsInstanceValid(page)) MenuStyle.FocusFirst(page);
        }).CallDeferred();
        QueueFree();
    }

    /// <summary>A button that shows a nation (emblem and name) and opens this screen when pressed, on the menu pages.</summary>
    public static Button ChoiceButton(string nation, float width)
    {
        var b = new Button { CustomMinimumSize = new Vector2(width, 40), Alignment = HorizontalAlignment.Left, ClipText = true };
        b.AddThemeConstantOverride("icon_max_width", 26);
        b.AddThemeConstantOverride("h_separation", 8);
        SetChoice(b, nation);
        return b;
    }

    /// <summary>Shows a nation on a <see cref="ChoiceButton"/>, null for a choice left to the host.</summary>
    public static void SetChoice(Button b, string? nation, string none = "")
    {
        b.Icon = nation == null ? null : NationArt.LoadEmblem(nation);
        b.Text = nation == null ? none : NationCatalog.Name(nation);
        b.TooltipText = "Voir les pays, leurs avantages et inconvénients, et choisir le vôtre.\n" + (nation == null ? "" : NationCatalog.Describe(nation));
    }

    // Header: the title and one tile per nation ------------------------------------------------------

    private Control Header()
    {
        var bar = MenuStyle.Bar(16);
        var titles = MenuStyle.Column(0);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        titles.AddChild(MenuStyle.Title("Choisir un pays", 40));
        titles.AddChild(MenuStyle.Text(_who, 16, MenuStyle.Soft, MenuStyle.StrongFont));
        bar.AddChild(titles);
        var tiles = MenuStyle.Bar(6);
        bar.AddChild(tiles);
        foreach (var n in NationCatalog.All)
        {
            var tile = Tile(n);
            tiles.AddChild(tile);
            _tiles.Add((n.Key, tile));
        }
        return bar;
    }

    private Button Tile(NationDef n)
    {
        var b = new Button { Name = "Tile_" + n.Key, ToggleMode = true, CustomMinimumSize = new Vector2(112, 96), TooltipText = n.Identity };
        b.AddThemeStyleboxOverride("normal", MenuStyle.Box(new Color(MenuStyle.Plate, 0.25f), MenuStyle.Line, 12));
        b.AddThemeStyleboxOverride("hover", MenuStyle.Box(new Color(MenuStyle.Plate, 0.7f), new Color(MenuStyle.Cyan, 0.5f), 12));
        var on = MenuStyle.Box(MenuStyle.Blue.Darkened(0.35f), MenuStyle.Cyan, 12);
        on.SetBorderWidthAll(2);
        b.AddThemeStyleboxOverride("pressed", on);
        b.AddThemeStyleboxOverride("hover_pressed", on);
        var inside = MenuStyle.Column(4);
        inside.MouseFilter = Control.MouseFilterEnum.Ignore;
        inside.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        inside.OffsetTop = 8; inside.OffsetBottom = -6;
        inside.Alignment = BoxContainer.AlignmentMode.Center;
        b.AddChild(inside);
        inside.AddChild(new TextureRect
        {
            Texture = _art.Emblem(n.Key), CustomMinimumSize = new Vector2(52, 52), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var name = MenuStyle.Text(n.Name, 14, MenuStyle.Chalk, MenuStyle.StrongFont);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        name.MouseFilter = Control.MouseFilterEnum.Ignore;
        inside.AddChild(name);
        // The keyboard shows a nation as it reaches its tile; a click shows it on release (Pressed), so that the press of
        // a click never also confirms it.
        b.FocusEntered += () => { if (!Input.IsMouseButtonPressed(MouseButton.Left)) ShowNation(n.Key); };
        // No button group: a grouped toggle already down may swallow the second press, which is the one that confirms.
        b.Pressed += () =>
        {
            if (Shown == n.Key && _shownBefore) Confirm();
            else ShowNation(n.Key);
            b.SetPressedNoSignal(Shown == n.Key);
        };
        b.ButtonDown += () => _shownBefore = Shown == n.Key;
        return b;
    }

    /// <summary>Whether the tile pressed was already the one shown when the press began.</summary>
    private bool _shownBefore = true;

    // The sheet ---------------------------------------------------------------------------------------

    /// <summary>Shows a nation's sheet and presses its tile.</summary>
    public void ShowNation(string key)
    {
        if (!NationCatalog.Contains(key) || key == Shown) return;
        Shown = key;
        _shownBefore = true;
        bool keyboard = _tiles.Any(t => t.Tile.HasFocus());
        foreach (var (k, tile) in _tiles)
        {
            tile.SetPressedNoSignal(k == key);
            if (k == key && keyboard) tile.GrabFocus();
        }
        var sheet = NationSheet.Build(Guide.GuideBook.Content, key);
        Clear(_left);
        Clear(_right);
        Clear(_units);
        _left.AddChild(Banner(sheet));
        _left.AddChild(GeniusBlock(sheet));
        if (Own(sheet) is { } own) _left.AddChild(own);
        FillRight(sheet);
        foreach (var u in sheet.Units.Where(u => Math.Max(1, u.Unit.Age) <= MatchSetupPanel.ClientMaxAge))
            _units.AddChild(UnitCard(key, u));
        _confirm.Text = $"Choisir : {sheet.Nation.Name}";
    }

    private static void Clear(Control c)
    {
        foreach (var child in c.GetChildren()) { c.RemoveChild(child); child.QueueFree(); }
    }

    private Control Banner(NationSheet s)
    {
        var banner = new Control { Name = "Banner", CustomMinimumSize = new Vector2(LeftWidth, 220), ClipContents = true };
        var picture = new TextureRect
        {
            Texture = _art.Illustration(s.Nation.Key), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        banner.AddChild(picture);
        // Night from the bottom up, where the name and the sentence sit.
        var shade = new TextureRect
        {
            Texture = new GradientTexture2D
            {
                Gradient = new Gradient { Offsets = [0f, 0.3f, 1f], Colors = [new Color(MenuStyle.Void, 0f), new Color(MenuStyle.Void, 0.35f), new Color(MenuStyle.Void, 0.94f)] },
                Width = 4, Height = 128, FillFrom = new Vector2(0, 0), FillTo = new Vector2(0, 1),
            },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        banner.AddChild(shade);
        var edge = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        var line = MenuStyle.Box(new Color(0, 0, 0, 0), MenuStyle.Line, 0);
        line.DrawCenter = false;
        edge.AddThemeStyleboxOverride("panel", line);
        edge.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        banner.AddChild(edge);

        var chip = DifficultyChip(s.Difficulty);
        chip.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        chip.GrowHorizontal = Control.GrowDirection.Begin;
        chip.OffsetRight = -14; chip.OffsetTop = 14;
        banner.AddChild(chip);

        var text = MenuStyle.Bar(16);
        text.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        text.GrowVertical = Control.GrowDirection.Begin;
        text.OffsetLeft = 18; text.OffsetRight = -18; text.OffsetBottom = -14;
        banner.AddChild(text);
        text.AddChild(new TextureRect
        {
            Texture = _art.Emblem(s.Nation.Key), CustomMinimumSize = new Vector2(84, 84), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
        });
        var words = MenuStyle.Column(2);
        words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        words.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        text.AddChild(words);
        var name = MenuStyle.Title(s.Nation.Name, 44);
        name.Name = "NationName";
        words.AddChild(name);
        var identity = MenuStyle.Paragraph(s.Nation.Identity, 16, MenuStyle.Chalk);
        identity.Name = "Identity";
        words.AddChild(identity);
        return banner;
    }

    private static Control DifficultyChip(NationDifficulty d)
    {
        var color = d switch { NationDifficulty.Easy => MenuStyle.Good, NationDifficulty.Medium => MenuStyle.Cyan, _ => Demanding };
        var chip = new PanelContainer { Name = "Difficulty", TooltipText = d switch
        {
            NationDifficulty.Easy => "Prise en main facile : ses forces se jouent sans calcul, un bon premier pays.",
            NationDifficulty.Medium => "Prise en main moyenne : un temps fort ou une ressource à surveiller.",
            _ => "Prise en main exigeante : forte entre de bonnes mains, punie quand on la joue de face.",
        } };
        var box = MenuStyle.Box(new Color(MenuStyle.Void, 0.82f), new Color(color, 0.8f), 14);
        box.ContentMarginLeft = box.ContentMarginRight = 12;
        box.ContentMarginTop = box.ContentMarginBottom = 4;
        chip.AddThemeStyleboxOverride("panel", box);
        chip.AddChild(MenuStyle.Text($"Prise en main : {NationSheet.DifficultyName(d)}", 14, color, MenuStyle.StrongFont));
        return chip;
    }

    private Control GeniusBlock(NationSheet s)
    {
        var col = MenuStyle.Column(2);
        col.Name = "Genius";
        var g = s.Genius;
        col.AddChild(MenuStyle.Text($"Génie : {g.Name}, {g.Title}", 16, MenuStyle.Chalk, MenuStyle.StrongFont));
        col.AddChild(MenuStyle.Paragraph($"Accueil : {Texts.CostText(g.HostCost)}. Vient deux fois plus vite en : {SystemsInfo.GeniusCondition(Guide.GuideBook.Content, g)}.", 14, MenuStyle.Soft, LeftWidth));
        col.TooltipText = g.Inspiration + "\n" + g.Description;
        col.MouseFilter = Control.MouseFilterEnum.Pass;
        return col;
    }

    /// <summary>"Propre à la nation : ..." its own technologies and buildings, null when it has none.</summary>
    private static Control? Own(NationSheet s)
    {
        var c = Guide.GuideBook.Content;
        var parts = s.Techs.Select(t => $"{t.Name} (technologie, {c.Buildings[t.Building].Name}{(t.Tag == EthicsTag.Predatory ? ", voie prédatrice" : t.Tag == EthicsTag.Virtuous ? ", voie vertueuse" : "")})")
            .Concat(s.Buildings.Select(b => $"{b.Name} (bâtiment)")).ToList();
        if (parts.Count == 0) return null;
        var l = MenuStyle.Paragraph("Propre à ce pays : " + string.Join(" ; ", parts) + ".", 14, MenuStyle.Soft, LeftWidth);
        l.Name = "Own";
        l.MouseFilter = Control.MouseFilterEnum.Pass;
        l.TooltipText = string.Join("\n\n", s.Techs.Select(t => $"{t.Name} : {t.Description}").Concat(s.Buildings.Select(b => $"{b.Name} : {Texts.CostText(b.Cost)}")));
        return l;
    }

    /// <summary>One of its own units, as a card: its model (or its age when the unit has none yet), where it comes from, and how it differs from its family.</summary>
    private Control UnitCard(string nation, UniqueUnitSheet u)
    {
        var card = new PanelContainer { Name = "Unit_" + u.Unit.Key, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
        var box = MenuStyle.Box(new Color(MenuStyle.Plate, 0.22f), MenuStyle.Line, 12);
        box.ContentMarginLeft = box.ContentMarginRight = 10;
        box.ContentMarginTop = box.ContentMarginBottom = 8;
        card.AddThemeStyleboxOverride("panel", box);
        card.TooltipText = $"{u.Unit.Description}\nCoût : {Texts.CostText(u.Unit.Cost)} ({u.Family.Name} : {Texts.CostText(u.Family.Cost)}).";
        var inside = MenuStyle.Column(6);
        inside.MouseFilter = Control.MouseFilterEnum.Ignore;
        card.AddChild(inside);
        var row = MenuStyle.Bar(10);
        row.MouseFilter = Control.MouseFilterEnum.Ignore;
        inside.AddChild(row);
        var frame = new PanelContainer { CustomMinimumSize = new Vector2(54, 54), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, MouseFilter = Control.MouseFilterEnum.Ignore };
        var plate = MenuStyle.Box(new Color(MenuStyle.Plate, 0.5f), MenuStyle.Line, 10);
        plate.ContentMarginLeft = plate.ContentMarginRight = plate.ContentMarginTop = plate.ContentMarginBottom = 2;
        frame.AddThemeStyleboxOverride("panel", plate);
        if (IconFactory.HasModel(u.Unit.Key, nation))
            frame.AddChild(new TextureRect { Texture = _icons.GetForNation(u.Unit.Key, nation), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore });
        else
        {
            var age = MenuStyle.Text($"Âge {Math.Max(1, u.Unit.Age)}", 13, MenuStyle.Soft, MenuStyle.StrongFont);
            age.HorizontalAlignment = HorizontalAlignment.Center;
            age.VerticalAlignment = VerticalAlignment.Center;
            frame.AddChild(age);
        }
        row.AddChild(frame);
        var words = MenuStyle.Column(2);
        words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        words.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.AddChild(words);
        words.AddChild(MenuStyle.Text(u.Unit.Name, 16, MenuStyle.Chalk, MenuStyle.StrongFont));
        string how = u.Replaces ? "à la place de" : "en plus de";
        words.AddChild(MenuStyle.Paragraph($"Âge {Math.Max(1, u.Unit.Age)}, {u.Building.Name}, {how} : {u.Family.Name}", 13, MenuStyle.Faint));
        // One label per difference: a line breaks between two of them, never inside one.
        var flow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        flow.AddThemeConstantOverride("h_separation", 12);
        flow.AddThemeConstantOverride("v_separation", 0);
        foreach (var t in u.Better) flow.AddChild(MenuStyle.Text("+ " + t, 13, MenuStyle.Good, MenuStyle.StrongFont));
        foreach (var t in u.Worse) flow.AddChild(MenuStyle.Text("- " + t, 13, Demanding, MenuStyle.StrongFont));
        inside.AddChild(flow);
        return card;
    }

    private static string Glue(string s) => Escape(s).Replace(' ', '\u00A0');

    private void FillRight(NationSheet s)
    {
        var lists = MenuStyle.Bar(26);
        lists.Name = "Lists";
        _right.AddChild(lists);
        // The genius' age 4 effect stays off the menu while age 4 cannot be chosen there (ClientMaxAge, lot 10).
        static List<SheetLine> Playable(IReadOnlyList<SheetLine> lines) =>
            lines.Where(l => MatchSetupPanel.ClientMaxAge >= 4 || l.Source != NationSheet.Age4GeniusSource).ToList();
        lists.AddChild(LineList("Avantages", "Advantages", MenuStyle.Good, "+", Playable(s.Advantages), ""));
        lists.AddChild(LineList("Inconvénients", "Drawbacks", Demanding, "-", Playable(s.Drawbacks),
            "Aucun malus de pays ni de génie : ses faiblesses sont dans ses unités propres, plus bas."));
        _right.AddChild(new HSeparator());
        var tips = MenuStyle.Column(8);
        tips.Name = "Tips";
        _right.AddChild(tips);
        tips.AddChild(MenuStyle.Heading("Comment en tirer parti", 19));
        for (int i = 0; i < s.Tips.Count; i++)
        {
            var row = MenuStyle.Bar(10);
            var number = MenuStyle.Text($"{i + 1}", 16, MenuStyle.Cyan, MenuStyle.HeadingFont);
            number.CustomMinimumSize = new Vector2(18, 0);
            number.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            row.AddChild(number);
            var tip = MenuStyle.Paragraph(s.Tips[i], 15, MenuStyle.Chalk);
            tip.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(tip);
            tips.AddChild(row);
        }
    }

    /// <summary>Advantages or drawbacks: one line each, its source dimmed after it, a wrapped line indented under its text.</summary>
    private static Control LineList(string title, string name, Color color, string mark, IReadOnlyList<SheetLine> lines, string empty)
    {
        var col = MenuStyle.Column(6);
        col.Name = name;
        col.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        col.AddChild(MenuStyle.Text(title, 19, color, MenuStyle.HeadingFont));
        if (lines.Count == 0) col.AddChild(MenuStyle.Paragraph(empty, 14, MenuStyle.Soft));
        string faint = MenuStyle.Faint.ToHtml(false);
        foreach (var l in lines)
        {
            var row = MenuStyle.Bar(8);
            var sign = MenuStyle.Text(mark, 15, color, MenuStyle.StrongFont);
            sign.CustomMinimumSize = new Vector2(10, 0);
            sign.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            row.AddChild(sign);
            row.AddChild(Rich($"{Escape(l.Text)}  [color=#{faint}][font_size=13]{Glue(l.Source)}[/font_size][/color]", 15));
            col.AddChild(row);
        }
        return col;
    }

    private static string Escape(string s) => s.Replace("[", "[lb]");

    private static RichTextLabel Rich(string bbcode, int size)
    {
        var r = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = bbcode, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        r.AddThemeFontOverride("normal_font", MenuStyle.BodyFont);
        r.AddThemeFontOverride("bold_font", MenuStyle.StrongFont);
        r.AddThemeFontSizeOverride("normal_font_size", size);
        r.AddThemeColorOverride("default_color", MenuStyle.Chalk);
        return r;
    }
}
