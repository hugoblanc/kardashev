using System;
using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The look of the title screen and its pages, shared with the site (site/css/site.css): Bricolage Grotesque, very bold
/// and narrow for titles, the night blues of the orbit and the system, the team blue for the one action that starts
/// something, chalk white for text. Only the menu uses it: the match keeps <see cref="UiTheme"/>.
/// </summary>
public static class MenuStyle
{
    // Colours of the site's night zones.
    public static readonly Color Void = Color.FromHtml("#05070f");
    public static readonly Color Night = Color.FromHtml("#0a1122");
    public static readonly Color Plate = Color.FromHtml("#172b54");
    public static readonly Color Blue = Color.FromHtml("#1f6fe6");
    public static readonly Color Cyan = Color.FromHtml("#62d6f7");
    public static readonly Color Chalk = Color.FromHtml("#eef3ff");
    public static readonly Color Soft = Color.FromHtml("#b4c4e6");
    public static readonly Color Faint = Color.FromHtml("#7d8bab");
    public static readonly Color Line = new(0.93f, 0.95f, 1f, 0.14f);
    public static readonly Color Field = new(0.035f, 0.06f, 0.12f, 0.96f);
    public static readonly Color Warning = UiTheme.Warning;
    public static readonly Color Good = UiTheme.Good;

    /// <summary>Seconds of a page change: short enough never to wait for it.</summary>
    public const float Transition = 0.18f;

    public const string FontPath = "res://assets/fonts/bricolage-grotesque.woff2";

    private static FontFile? _file;
    private static Font? _body, _strong, _heading, _display;
    private static Theme? _theme;

    /// <summary>The font file read from its bytes (importer "keep", like the map pictures), the system font behind it for any missing glyph.</summary>
    public static Font File
    {
        get
        {
            if (_file != null) return _file;
            var bytes = FileAccess.FileExists(FontPath) ? FileAccess.GetFileAsBytes(FontPath) : [];
            _file = new FontFile
            {
                Data = bytes,
                Antialiasing = TextServer.FontAntialiasing.Gray,
                SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
                Hinting = TextServer.Hinting.Light,
                Fallbacks = [UiTheme.Font],
            };
            if (bytes.Length == 0) GD.PushError($"police du menu illisible : {FontPath}");
            return _file;
        }
    }

    /// <summary>True when the menu font was read (client checks).</summary>
    public static bool FontLoaded => ((FontFile)File).Data.Length > 0;

    /// <summary>Running text: regular weight, full width.</summary>
    public static Font BodyFont => _body ??= Variation(440, 100);
    /// <summary>Buttons, field labels, names.</summary>
    public static Font StrongFont => _strong ??= Variation(620, 100);
    /// <summary>Section headings: bold and a little narrow.</summary>
    public static Font HeadingFont => _heading ??= Variation(760, 84);
    /// <summary>Titles: the heaviest and narrowest cut, tightened like the site's.</summary>
    public static Font DisplayFont => _display ??= Variation(800, 75, -2);

    private static Font Variation(int weight, int width, int spacing = 0)
    {
        var ts = TextServerManager.GetPrimaryInterface();
        var v = new FontVariation
        {
            BaseFont = File,
            VariationOpentype = new Godot.Collections.Dictionary { [ts.NameToTag("wght")] = weight, [ts.NameToTag("wdth")] = width },
        };
        if (spacing != 0) v.SetSpacing(TextServer.SpacingType.Glyph, spacing);
        return v;
    }

    // Theme --------------------------------------------------------------------------------------

    public static Theme Theme => _theme ??= MakeTheme();

    private static Theme MakeTheme()
    {
        var t = new Theme { DefaultFont = BodyFont, DefaultFontSize = 16 };
        t.SetColor("font_color", "Label", Chalk);
        t.SetStylebox("panel", "PanelContainer", Sheet());
        t.SetStylebox("panel", "Panel", Sheet());

        foreach (var type in new[] { "Button", "OptionButton" })
        {
            t.SetStylebox("normal", type, Box(new Color(Plate, 0.55f), Line));
            t.SetStylebox("hover", type, Box(new Color(Plate.Lightened(0.12f), 0.85f), new Color(Cyan, 0.55f)));
            t.SetStylebox("pressed", type, Box(Blue.Darkened(0.25f), Cyan));
            t.SetStylebox("hover_pressed", type, Box(Blue.Darkened(0.15f), Cyan));
            t.SetStylebox("disabled", type, Box(new Color(Plate, 0.18f), new Color(Line, 0.06f)));
            t.SetStylebox("focus", type, FocusRing());
            t.SetFont("font", type, StrongFont);
            t.SetFontSize("font_size", type, 16);
            t.SetColor("font_color", type, Chalk);
            t.SetColor("font_hover_color", type, Colors.White);
            t.SetColor("font_pressed_color", type, Colors.White);
            t.SetColor("font_hover_pressed_color", type, Colors.White);
            t.SetColor("font_focus_color", type, Colors.White);
            t.SetColor("font_disabled_color", type, new Color(Faint, 0.7f));
        }
        t.SetConstant("arrow_margin", "OptionButton", 12);
        t.SetColor("icon_normal_color", "OptionButton", Soft);

        // A check box is text and a box, never a wide button.
        var none = new StyleBoxEmpty();
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) t.SetStylebox(state, "CheckBox", none);
        t.SetStylebox("focus", "CheckBox", FocusRing(6));
        t.SetFont("font", "CheckBox", BodyFont);
        t.SetFontSize("font_size", "CheckBox", 16);
        t.SetColor("font_color", "CheckBox", Chalk);
        t.SetColor("font_hover_color", "CheckBox", Colors.White);
        t.SetColor("font_pressed_color", "CheckBox", Chalk);
        t.SetColor("font_hover_pressed_color", "CheckBox", Colors.White);
        t.SetColor("font_focus_color", "CheckBox", Colors.White);
        t.SetColor("font_disabled_color", "CheckBox", new Color(Faint, 0.8f));
        t.SetConstant("h_separation", "CheckBox", 10);

        var popup = Box(Night, new Color(Cyan, 0.35f), 10);
        popup.ContentMarginLeft = popup.ContentMarginRight = 6;
        popup.ContentMarginTop = popup.ContentMarginBottom = 6;
        popup.ShadowColor = new Color(0, 0, 0, 0.5f);
        popup.ShadowSize = 18;
        t.SetStylebox("panel", "PopupMenu", popup);
        var item = Box(Blue, Blue, 6);
        item.SetBorderWidthAll(0);
        t.SetStylebox("hover", "PopupMenu", item);
        t.SetFont("font", "PopupMenu", StrongFont);
        t.SetFontSize("font_size", "PopupMenu", 16);
        t.SetColor("font_color", "PopupMenu", Chalk);
        t.SetColor("font_hover_color", "PopupMenu", Colors.White);
        t.SetColor("font_disabled_color", "PopupMenu", new Color(Faint, 0.75f));
        t.SetConstant("v_separation", "PopupMenu", 10);
        t.SetConstant("item_start_padding", "PopupMenu", 10);
        t.SetConstant("item_end_padding", "PopupMenu", 14);

        t.SetStylebox("normal", "LineEdit", Box(Field, Line));
        t.SetStylebox("focus", "LineEdit", FocusRing());
        t.SetStylebox("read_only", "LineEdit", Box(new Color(Field, 0.5f), new Color(Line, 0.06f)));
        t.SetFont("font", "LineEdit", StrongFont);
        t.SetFontSize("font_size", "LineEdit", 16);
        t.SetColor("font_color", "LineEdit", Chalk);
        t.SetColor("font_placeholder_color", "LineEdit", new Color(Faint, 0.8f));
        t.SetColor("caret_color", "LineEdit", Cyan);
        t.SetColor("selection_color", "LineEdit", new Color(Blue, 0.6f));

        var track = new StyleBoxFlat { BgColor = new Color(Chalk, 0.16f), ContentMarginTop = 2, ContentMarginBottom = 2 };
        track.SetCornerRadiusAll(2);
        var filled = new StyleBoxFlat { BgColor = Blue.Lightened(0.15f), ContentMarginTop = 2, ContentMarginBottom = 2 };
        filled.SetCornerRadiusAll(2);
        t.SetStylebox("slider", "HSlider", track);
        t.SetStylebox("grabber_area", "HSlider", filled);
        t.SetStylebox("grabber_area_highlight", "HSlider", filled);
        t.SetStylebox("focus", "HSlider", FocusRing(4));

        var sep = new StyleBoxLine { Color = Line, Thickness = 1, Vertical = true };
        t.SetStylebox("separator", "VSeparator", sep);
        t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Line, Thickness = 1 });

        var tip = Box(new Color(Night, 0.98f), new Color(Cyan, 0.3f), 8);
        tip.ContentMarginLeft = tip.ContentMarginRight = 12;
        tip.ContentMarginTop = tip.ContentMarginBottom = 9;
        t.SetStylebox("panel", "TooltipPanel", tip);
        t.SetColor("font_color", "TooltipLabel", Chalk);
        t.SetFont("font", "TooltipLabel", BodyFont);
        t.SetFontSize("font_size", "TooltipLabel", 15);
        return t;
    }

    /// <summary>A page of the menu: night glass over the scene, a hairline edge, generous margins.</summary>
    public static StyleBoxFlat Sheet()
    {
        var s = new StyleBoxFlat
        {
            BgColor = new Color(Night, 0.86f),
            BorderColor = Line,
            ShadowColor = new Color(0, 0, 0, 0.45f),
            ShadowSize = 30,
            ContentMarginLeft = 40, ContentMarginRight = 40, ContentMarginTop = 30, ContentMarginBottom = 30,
        };
        s.SetBorderWidthAll(1);
        s.SetCornerRadiusAll(20);
        return s;
    }

    /// <summary>A group inside a page (the local network, online): a slightly lighter plate.</summary>
    public static StyleBoxFlat Card()
    {
        var s = Box(new Color(Plate, 0.32f), Line, 14);
        s.ContentMarginLeft = s.ContentMarginRight = 24;
        s.ContentMarginTop = s.ContentMarginBottom = 20;
        return s;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int radius = 10)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(1);
        s.SetCornerRadiusAll(radius);
        s.ContentMarginLeft = s.ContentMarginRight = 14;
        s.ContentMarginTop = s.ContentMarginBottom = 6;
        return s;
    }

    /// <summary>Keyboard focus: a cyan ring just outside the control, over whatever it shows.</summary>
    public static StyleBoxFlat FocusRing(int radius = 12)
    {
        var s = new StyleBoxFlat { DrawCenter = false, BorderColor = Cyan };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(radius);
        s.SetExpandMarginAll(3);
        return s;
    }

    // Controls -----------------------------------------------------------------------------------

    public static Label Text(string text, int size = 16, Color? color = null, Font? font = null)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Chalk);
        if (font != null) l.AddThemeFontOverride("font", font);
        return l;
    }

    /// <summary>Wrapping text kept to a readable measure.</summary>
    public static Label Paragraph(string text, int size = 16, Color? color = null, float width = 0)
    {
        var l = Text(text, size, color ?? Soft);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (width > 0) l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>The title of a page, in the display cut.</summary>
    public static Label Title(string text, int size = 54) => Text(text, size, Chalk, DisplayFont);

    /// <summary>The heading of a group of settings.</summary>
    public static Label Heading(string text, int size = 22) => Text(text, size, Chalk, HeadingFont);

    /// <summary>The action that starts something: the team blue, raised on a dark ledge like the site's download button.</summary>
    public static T Primary<T>(T b, int size = 20) where T : Button
    {
        b.AddThemeFontOverride("font", HeadingFont);
        b.AddThemeFontSizeOverride("font_size", size);
        b.AddThemeStyleboxOverride("normal", Raised(Blue));
        b.AddThemeStyleboxOverride("hover", Raised(Blue.Lightened(0.14f)));
        b.AddThemeStyleboxOverride("focus", FocusRing(14));
        var pressed = Raised(Blue.Darkened(0.12f));
        pressed.ShadowOffset = new Vector2(0, 1);
        pressed.ExpandMarginTop = -3;
        b.AddThemeStyleboxOverride("pressed", pressed);
        b.AddThemeStyleboxOverride("hover_pressed", pressed);
        var off = Raised(new Color(Plate, 0.35f));
        off.ShadowColor = new Color(0, 0, 0, 0);
        off.BorderColor = Line;
        off.SetBorderWidthAll(1);
        b.AddThemeStyleboxOverride("disabled", off);
        b.AddThemeColorOverride("font_color", Colors.White);
        return b;
    }

    private static StyleBoxFlat Raised(Color bg)
    {
        var s = new StyleBoxFlat { BgColor = bg, ShadowColor = new Color(0.01f, 0.02f, 0.05f, 0.95f), ShadowSize = 1, ShadowOffset = new Vector2(0, 5) };
        s.SetCornerRadiusAll(12);
        s.ContentMarginLeft = s.ContentMarginRight = 22;
        s.ContentMarginTop = s.ContentMarginBottom = 8;
        return s;
    }

    /// <summary>A quiet way out ("Retour"): text and a hairline until hovered.</summary>
    public static Button Back(string text = "Retour")
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(150, 50) };
        b.AddThemeStyleboxOverride("normal", Box(new Color(0, 0, 0, 0), Line, 12));
        b.AddThemeStyleboxOverride("hover", Box(new Color(Plate, 0.6f), new Color(Chalk, 0.35f), 12));
        b.AddThemeColorOverride("font_color", Soft);
        return b;
    }

    /// <summary>A check box with a box drawn for the night pages (Godot's own is dark grey on dark).</summary>
    public static CheckBox Toggle(string text, bool on, string tip)
    {
        var box = new CheckBox { Text = text, ButtonPressed = on, TooltipText = tip };
        box.AddThemeIconOverride("unchecked", Tick(false, false));
        box.AddThemeIconOverride("checked", Tick(true, false));
        box.AddThemeIconOverride("unchecked_disabled", Tick(false, true));
        box.AddThemeIconOverride("checked_disabled", Tick(true, true));
        return box;
    }

    // One set per box, not statics: a static texture outlives the engine and leaks at exit.
    private static Texture2D Tick(bool on, bool off)
    {
        const int size = 20;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var fill = on ? (off ? new Color(Blue, 0.4f) : Blue) : Field;
        var edge = on ? fill : new Color(Soft, off ? 0.3f : 0.75f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Rounded square: the four corner pixels stay clear.
                bool corner = (x is 0 or size - 1) && (y is 0 or size - 1);
                bool border = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                img.SetPixel(x, y, corner ? new Color(0, 0, 0, 0) : border ? edge : fill);
            }
        if (on)
        {
            var mark = off ? new Color(1, 1, 1, 0.5f) : Colors.White;
            // A tick: down from (5,10) to (8,13), up to (15,6), two pixels thick.
            for (int i = 0; i <= 3; i++) { img.SetPixel(5 + i, 10 + i, mark); img.SetPixel(5 + i, 11 + i, mark); }
            for (int i = 0; i <= 7; i++) { img.SetPixel(8 + i, 13 - i, mark); img.SetPixel(8 + i, 14 - i, mark); }
        }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>A labelled field: the label on a fixed column, the field taking the rest.</summary>
    public static HBoxContainer Row(string label, Control field, float labelWidth = 128)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var l = Text(label, 15, Soft, StrongFont);
        l.CustomMinimumSize = new Vector2(labelWidth, 0);
        l.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(l);
        field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(field);
        return row;
    }

    public static OptionButton Choice(IEnumerable<string> items, int selected, float width = 0, Action<int>? changed = null)
    {
        // A fixed width stays fixed (the column headers of the players line up on it), a long item is clipped.
        var o = new OptionButton { CustomMinimumSize = new Vector2(width, 40), FitToLongestItem = width <= 0, ClipText = width > 0 };
        foreach (var item in items) o.AddItem(item);
        o.Selected = Math.Max(0, selected);
        if (changed != null) o.ItemSelected += i => changed((int)i);
        return o;
    }

    public static VBoxContainer Column(int separation = 12, float width = 0)
    {
        var c = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        c.AddThemeConstantOverride("separation", separation);
        return c;
    }

    public static HBoxContainer Bar(int separation = 12)
    {
        var r = new HBoxContainer();
        r.AddThemeConstantOverride("separation", separation);
        return r;
    }

    /// <summary>Footer of a page: "Retour" on the left, the page's action on the right.</summary>
    public static HBoxContainer Footer(Control back, Control? action)
    {
        var row = Bar(16);
        row.AddChild(back);
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        if (action != null) row.AddChild(action);
        return row;
    }

    /// <summary>The keyboard lands on the first control of a page just shown.</summary>
    public static void FocusFirst(Control page) => Callable.From(() =>
    {
        if (page.IsVisibleInTree() && page.FindNextValidFocus() is { } first && page.IsAncestorOf(first)) first.GrabFocus();
    }).CallDeferred();

    /// <summary>A page fades into place: what changed is where the eye already is.</summary>
    public static void Reveal(Control page)
    {
        page.Modulate = new Color(1, 1, 1, 0);
        var tween = page.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(page, "modulate:a", 1f, Transition);
    }
}
