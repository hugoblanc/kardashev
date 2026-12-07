using System;
using Godot;
using Kardashev.Bots;

namespace Kardashev.Client.Ui;

/// <summary>Title screen: solo match against the AI (nation, AI level, map seed) or quit.</summary>
public sealed partial class MainMenu : Control
{
    public event Action<string, ulong, BotLevel>? StartSolo;

    private string _nation = "usa";
    private BotLevel _level = BotLevel.Easy;
    private readonly System.Collections.Generic.List<(BotLevel Level, Button Button)> _levels = new();
    private LineEdit _seed = null!;
    private Button _usa = null!, _china = null!;

    public override void _Ready()
    {
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var bg = new TextureRect { Texture = Background(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        AddChild(new Orbits());

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        col.AddThemeConstantOverride("separation", 14);
        center.AddChild(col);

        var title = UiTheme.Label("KARDASHEV", 64, Colors.White);
        title.AddThemeFontOverride("font", new FontVariation { BaseFont = UiTheme.Bold, VariationEmbolden = 0.5f, SpacingGlyph = 10 });
        title.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(title);
        var sub = UiTheme.Label("De nos jours vers les étoiles", 18, UiTheme.Accent);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(sub);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 24) });

        var panel = new PanelContainer();
        var ps = UiTheme.Panel(12);
        ps.ContentMarginLeft = ps.ContentMarginRight = 28;
        ps.ContentMarginTop = ps.ContentMarginBottom = 24;
        panel.AddThemeStyleboxOverride("panel", ps);
        col.AddChild(panel);
        var form = new VBoxContainer();
        form.AddThemeConstantOverride("separation", 12);
        panel.AddChild(form);

        form.AddChild(UiTheme.Label("Partie solo contre l'IA", 20, UiTheme.Text, true));
        form.AddChild(UiTheme.Label("Votre pays", 14, UiTheme.TextDim));
        var nations = new HBoxContainer();
        nations.AddThemeConstantOverride("separation", 10);
        form.AddChild(nations);
        _usa = NationButton("États-Unis", "usa");
        _china = NationButton("Chine", "china");
        nations.AddChild(_usa);
        nations.AddChild(_china);

        form.AddChild(UiTheme.Label("Niveau de l'IA", 14, UiTheme.TextDim));
        var levels = new HBoxContainer();
        levels.AddThemeConstantOverride("separation", 10);
        form.AddChild(levels);
        levels.AddChild(LevelButton("Facile", BotLevel.Easy, "Pour découvrir le jeu : économie lente, première petite attaque vers 12 minutes."));
        levels.AddChild(LevelButton("Normal", BotLevel.Normal, "Première attaque vers 13 minutes, contre-attaque quand vous échouez chez elle."));
        levels.AddChild(LevelButton("Difficile", BotLevel.Hard, "Grosse économie, contre-attaques, raids sur vos ouvriers."));

        form.AddChild(UiTheme.Label("Graine de carte", 14, UiTheme.TextDim));
        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 10);
        form.AddChild(seedRow);
        _seed = new LineEdit { Text = "1", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38) };
        seedRow.AddChild(_seed);
        var random = new Button { Text = "Aléatoire", CustomMinimumSize = new Vector2(120, 38) };
        random.Pressed += () => _seed.Text = (GD.Randi() % 100000).ToString();
        seedRow.AddChild(random);

        form.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        var play = new Button { Text = "Lancer la partie", CustomMinimumSize = new Vector2(0, 50) };
        play.AddThemeFontSizeOverride("font_size", 19);
        play.AddThemeFontOverride("font", UiTheme.Bold);
        play.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
        play.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.1f, 0.45f, 0.62f), Colors.White));
        play.Pressed += () => StartSolo?.Invoke(_nation, ulong.TryParse(_seed.Text.Trim(), out var s) ? s : 1, _level);
        form.AddChild(play);

        var quit = new Button { Text = "Quitter", CustomMinimumSize = new Vector2(0, 40) };
        quit.Pressed += () => GetTree().Quit();
        col.AddChild(quit);

        var footer = UiTheme.Label("Prototype - âge 1 : contemporain", 13, UiTheme.TextDim);
        footer.SetAnchorsPreset(LayoutPreset.BottomRight);
        footer.OffsetLeft = -300; footer.OffsetTop = -36; footer.OffsetRight = -20; footer.OffsetBottom = -14;
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(footer);

        SelectNation("usa");
        SelectLevel(BotLevel.Easy);
    }

    private Button LevelButton(string label, BotLevel level, string tip)
    {
        var b = new Button { Text = label, ToggleMode = true, TooltipText = tip, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        b.AddThemeFontSizeOverride("font_size", 15);
        b.Pressed += () => SelectLevel(level);
        _levels.Add((level, b));
        return b;
    }

    private void SelectLevel(BotLevel level)
    {
        _level = level;
        foreach (var (l, b) in _levels) b.ButtonPressed = l == level;
    }

    private Button NationButton(string label, string key)
    {
        var b = new Button { Text = label, ToggleMode = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 44) };
        b.AddThemeFontSizeOverride("font_size", 16);
        b.Pressed += () => SelectNation(key);
        return b;
    }

    private void SelectNation(string key)
    {
        _nation = key;
        _usa.ButtonPressed = key == "usa";
        _china.ButtonPressed = key == "china";
    }

    private static Texture2D Background()
    {
        var g = new Gradient();
        g.SetColor(0, new Color(0.03f, 0.06f, 0.10f));
        g.SetColor(1, new Color(0.02f, 0.02f, 0.04f));
        g.AddPoint(0.55f, new Color(0.05f, 0.12f, 0.18f));
        return new GradientTexture2D { Gradient = g, Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.35f), FillTo = new Vector2(1.1f, 1.1f) };
    }

    /// <summary>Slowly turning orbit rings behind the title: the Kardashev ladder, planet to star to galaxy.</summary>
    private sealed partial class Orbits : Control
    {
        private float _t;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Process(double delta)
        {
            _t += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var c = new Vector2(Size.X * 0.5f, Size.Y * 0.36f);
            for (int i = 0; i < 4; i++)
            {
                float r = 180 + i * 120;
                var col = new Color(UiTheme.Accent, 0.07f - i * 0.012f);
                DrawArc(c, r, 0, Mathf.Tau, 128, col, 1.5f, true);
                float a = _t * (0.12f / (i + 1)) + i * 1.7f;
                DrawCircle(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 3.5f - i * 0.5f, new Color(UiTheme.Accent, 0.5f));
            }
            DrawCircle(c, 6, new Color(1f, 0.72f, 0.31f, 0.8f));
        }
    }
}
