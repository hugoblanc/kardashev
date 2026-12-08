using Godot;

namespace Kardashev.Client.Ui;

/// <summary>One visual language for every screen: dark glass panels, cyan accents, system sans-serif.</summary>
public static class UiTheme
{
    /// <summary>
    /// Smallest text size, in virtual pixels of the 1600 x 900 canvas. The canvas shrinks with the
    /// window: at 1280 x 720 this is 10.4 real pixels, and the 11 and 12 used before fell to 9.
    /// </summary>
    public const int MinTextSize = 13;

    /// <summary>
    /// Visible texts under <see cref="MinTextSize"/> below a node, as "name size « text »", for the client checks.
    /// Texts drawn by hand (charts, overlays) and tooltips are not nodes: they are not seen here.
    /// </summary>
    public static System.Collections.Generic.List<string> TextsTooSmall(Node root)
    {
        var small = new System.Collections.Generic.List<string>();
        void Visit(Node n)
        {
            if (n is CanvasItem { Visible: false }) return;
            (int size, string text) = n switch
            {
                Label l => (l.GetThemeFontSize("font_size"), l.Text),
                RichTextLabel r => (r.GetThemeFontSize("normal_font_size"), r.GetParsedText()),
                Button b => (b.GetThemeFontSize("font_size"), b.Text),
                _ => (int.MaxValue, ""),
            };
            if (text.Length > 0 && size < MinTextSize) small.Add($"{n.Name} {size} « {(text.Length > 30 ? text[..30] + "…" : text)} »");
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(root);
        return small;
    }

    public static readonly Color Text = new(0.90f, 0.94f, 0.97f);
    public static readonly Color TextDim = new(0.60f, 0.68f, 0.75f);
    public static readonly Color Accent = new(0.31f, 0.82f, 1.00f);
    public static readonly Color Warning = new(1.00f, 0.42f, 0.36f);
    public static readonly Color Good = new(0.45f, 0.95f, 0.55f);
    public static readonly Color PanelBg = new(0.055f, 0.08f, 0.11f, 0.90f);
    public static readonly Color PanelBorder = new(0.31f, 0.82f, 1.00f, 0.28f);
    public static readonly Color Food = new(0.55f, 0.85f, 0.35f);
    public static readonly Color Materials = new(0.85f, 0.62f, 0.35f);
    public static readonly Color Credits = new(1.00f, 0.84f, 0.30f);
    public static readonly Color Energy = new(0.45f, 0.85f, 1.00f);

    private static Theme? _theme;
    private static Font? _font, _bold;

    public static Font Font => _font ??= MakeFont(400);
    public static Font Bold => _bold ??= MakeFont(650);

    private static Font MakeFont(int weight)
    {
        var f = new SystemFont
        {
            FontNames = new[] { "SF Pro Text", "Helvetica Neue", "Segoe UI", "Inter", "Arial", "sans-serif" },
            FontWeight = weight,
            Antialiasing = TextServer.FontAntialiasing.Gray,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
        };
        return f;
    }

    public static Theme Theme
    {
        get
        {
            if (_theme != null) return _theme;
            var t = new Theme { DefaultFont = Font, DefaultFontSize = 15 };
            t.SetColor("font_color", "Label", Text);
            t.SetStylebox("panel", "PanelContainer", Panel());
            t.SetStylebox("panel", "Panel", Panel());

            t.SetStylebox("normal", "Button", ButtonBox(new Color(0.10f, 0.15f, 0.20f, 0.95f), new Color(0.31f, 0.82f, 1f, 0.25f)));
            t.SetStylebox("hover", "Button", ButtonBox(new Color(0.13f, 0.21f, 0.28f, 0.98f), new Color(0.31f, 0.82f, 1f, 0.7f)));
            t.SetStylebox("pressed", "Button", ButtonBox(new Color(0.07f, 0.28f, 0.38f, 1f), Accent));
            t.SetStylebox("focus", "Button", new StyleBoxEmpty());
            t.SetStylebox("disabled", "Button", ButtonBox(new Color(0.08f, 0.09f, 0.11f, 0.9f), new Color(1, 1, 1, 0.06f)));
            t.SetColor("font_color", "Button", Text);
            t.SetColor("font_hover_color", "Button", Colors.White);
            t.SetColor("font_pressed_color", "Button", Colors.White);
            t.SetColor("font_disabled_color", "Button", new Color(0.45f, 0.5f, 0.55f));

            var tip = Panel();
            tip.BgColor = new Color(PanelBg, 0.97f); // tooltips often open over the HUD's own text
            tip.ContentMarginLeft = tip.ContentMarginRight = 10;
            tip.ContentMarginTop = tip.ContentMarginBottom = 8;
            t.SetStylebox("panel", "TooltipPanel", tip);
            t.SetColor("font_color", "TooltipLabel", Text);
            t.SetFontSize("font_size", "TooltipLabel", 14);

            t.SetStylebox("normal", "LineEdit", ButtonBox(new Color(0.04f, 0.06f, 0.08f, 1f), new Color(0.31f, 0.82f, 1f, 0.3f)));
            t.SetStylebox("focus", "LineEdit", ButtonBox(new Color(0.04f, 0.06f, 0.08f, 1f), Accent));
            t.SetColor("font_color", "LineEdit", Text);
            _theme = t;
            return t;
        }
    }

    public static StyleBoxFlat Panel(float radius = 8)
    {
        var s = new StyleBoxFlat
        {
            BgColor = PanelBg,
            BorderColor = PanelBorder,
            ShadowColor = new Color(0, 0, 0, 0.35f),
            ShadowSize = 6,
        };
        s.SetBorderWidthAll(1);
        s.SetCornerRadiusAll((int)radius);
        s.ContentMarginLeft = s.ContentMarginRight = 12;
        s.ContentMarginTop = s.ContentMarginBottom = 8;
        return s;
    }

    public static StyleBoxFlat ButtonBox(Color bg, Color border)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(1);
        s.SetCornerRadiusAll(6);
        s.ContentMarginLeft = s.ContentMarginRight = 8;
        s.ContentMarginTop = s.ContentMarginBottom = 4;
        return s;
    }

    public static Label Label(string text, int size = 15, Color? color = null, bool bold = false)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        if (bold) l.AddThemeFontOverride("font", Bold);
        return l;
    }

    /// <summary>A dim word for the cost line of a <see cref="CommandButton"/> that costs nothing: says what the button acts on.</summary>
    public static string Caption(string text) => $"[color=#{TextDim.ToHtml(false)}]{text}[/color]";
}
