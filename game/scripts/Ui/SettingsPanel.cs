using System;
using Godot;
using Kardashev.Client.Audio;
using Kardashev.Client.Settings;

namespace Kardashev.Client.Ui;

/// <summary>"Réglages" screen: volumes, camera speed, display. Every change applies at once; volumes are saved at once, the rest on "Retour".</summary>
public sealed partial class SettingsPanel : PanelContainer
{
    public event Action? Back;

    /// <summary>False in test runs, which choose their own resolution: the display settings are then shown but not applied.</summary>
    public bool ApplyDisplay { get; set; } = true;

    public override void _Ready()
    {
        var box = UiTheme.Panel(12);
        box.ContentMarginLeft = box.ContentMarginRight = 28;
        box.ContentMarginTop = box.ContentMarginBottom = 22;
        AddThemeStyleboxOverride("panel", box);
        CustomMinimumSize = new Vector2(560, 0);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        AddChild(col);
        col.AddChild(UiTheme.Label("Réglages", 22, UiTheme.Text, true));

        col.AddChild(UiTheme.Label("Son", 15, UiTheme.TextDim, true));
        col.AddChild(Volume("Volume général", AudioBus.Master));
        col.AddChild(Volume("Musique", AudioBus.Music));
        col.AddChild(Volume("Combats et travaux", AudioBus.Effects));
        col.AddChild(Volume("Voix", AudioBus.Voices));
        col.AddChild(Volume("Interface et alertes", AudioBus.Interface));
        col.AddChild(Volume("Ambiance", AudioBus.Ambience));

        col.AddChild(UiTheme.Label("Caméra", 15, UiTheme.TextDim, true));
        col.AddChild(Slider("Défilement", GameSettings.CameraSpeed, 50, 200, "%", v => GameSettings.CameraSpeed = v));

        col.AddChild(UiTheme.Label("Partie", 15, UiTheme.TextDim, true));
        var briefing = Toggle("Briefing avant chaque partie", GameSettings.ShowBriefing, "Comment gagner et rappels du guide, avant « Démarrer »");
        briefing.Toggled += on => GameSettings.ShowBriefing = on;
        col.AddChild(briefing);

        col.AddChild(UiTheme.Label("Affichage", 15, UiTheme.TextDim, true));
        var full = Toggle("Plein écran", GameSettings.Fullscreen, "");
        col.AddChild(full);
        var sizes = new OptionButton { CustomMinimumSize = new Vector2(0, 34), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var s in GameSettings.WindowSizes) sizes.AddItem($"{s.X} x {s.Y}");
        sizes.Selected = Math.Max(0, Array.IndexOf(GameSettings.WindowSizes, GameSettings.WindowSize));
        sizes.Disabled = GameSettings.Fullscreen;
        col.AddChild(Row("Fenêtre", sizes));
        full.Toggled += on =>
        {
            GameSettings.Fullscreen = on;
            sizes.Disabled = on;
            if (ApplyDisplay) GameSettings.ApplyDisplay(GetWindow());
        };
        sizes.ItemSelected += i =>
        {
            GameSettings.WindowSize = GameSettings.WindowSizes[i];
            if (ApplyDisplay) GameSettings.ApplyDisplay(GetWindow());
        };

        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        var back = new Button { Text = "Retour", CustomMinimumSize = new Vector2(0, 44) };
        back.Pressed += () => { GameSettings.Save(); Back?.Invoke(); };

        col.AddChild(back);
    }

    // Also on quit from this page: "Retour" is not the only way out.
    public override void _ExitTree() => GameSettings.Save();

    /// <summary>A plain check box: the theme's button panel made it look like a wide button.</summary>
    internal static CheckBox Toggle(string text, bool on, string tip)
    {
        var box = new CheckBox { Text = text, ButtonPressed = on, TooltipText = tip, FocusMode = FocusModeEnum.None };
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            box.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        box.AddThemeColorOverride("font_hover_color", Colors.White);
        // Godot's unchecked box is dark grey on our dark panels: invisible until ticked.
        box.AddThemeIconOverride("unchecked", UncheckedIcon());
        return box;
    }

    // One per box, not a static: a static texture outlives the engine and leaks at exit.
    private static Texture2D UncheckedIcon()
    {
        const int size = 16;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        img.Fill(new Color(0.08f, 0.11f, 0.15f));
        var edge = new Color(UiTheme.TextDim, 0.9f);
        for (int i = 0; i < size; i++)
        {
            img.SetPixel(i, 0, edge); img.SetPixel(i, size - 1, edge);
            img.SetPixel(0, i, edge); img.SetPixel(size - 1, i, edge);
        }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>The sound code owns the volumes (applied and saved at once in user://audio.cfg).</summary>
    private static Control Volume(string label, AudioBus bus) =>
        Slider(label, Mathf.RoundToInt(AudioSettings.GetVolume(bus) * 100), 0, 100, "%", v => AudioSettings.SetVolume(bus, v / 100f));

    private static Control Slider(string label, int value, int min, int max, string unit, Action<int> set)
    {
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = 5, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var shown = UiTheme.Label($"{value} {unit}", 14, UiTheme.Text);
        shown.CustomMinimumSize = new Vector2(60, 0);
        shown.HorizontalAlignment = HorizontalAlignment.Right;
        slider.ValueChanged += v =>
        {
            set((int)v);
            shown.Text = $"{(int)v} {unit}";
        };
        var row = Row(label, slider);
        row.AddChild(shown);
        return row;
    }

    private static HBoxContainer Row(string label, Control field)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var l = UiTheme.Label(label, 14, UiTheme.Text);
        l.CustomMinimumSize = new Vector2(140, 0);
        row.AddChild(l);
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(field);
        return row;
    }
}
