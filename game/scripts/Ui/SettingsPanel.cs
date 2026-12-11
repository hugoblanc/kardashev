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
        Theme = MenuStyle.Theme;
        CustomMinimumSize = new Vector2(1140, 0);

        var page = MenuStyle.Column(24);
        AddChild(page);
        page.AddChild(MenuStyle.Title("Réglages"));
        var columns = MenuStyle.Bar(40);
        page.AddChild(columns);

        // Sound on the left, the rest on the right: six volumes would make one column taller than the screen.
        var col = MenuStyle.Column(14);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(col);
        col.AddChild(MenuStyle.Heading("Son"));
        col.AddChild(Volume("Volume général", AudioBus.Master));
        col.AddChild(Volume("Musique", AudioBus.Music));
        col.AddChild(Volume("Combats et travaux", AudioBus.Effects));
        col.AddChild(Volume("Voix", AudioBus.Voices));
        col.AddChild(UnitVoices());
        col.AddChild(Volume("Interface et alertes", AudioBus.Interface));
        col.AddChild(Volume("Ambiance", AudioBus.Ambience));

        columns.AddChild(new VSeparator());
        col = MenuStyle.Column(14);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(col);
        col.AddChild(MenuStyle.Heading("Caméra"));
        col.AddChild(Slider("Défilement", GameSettings.CameraSpeed, 50, 200, "%", v => GameSettings.CameraSpeed = v));

        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        col.AddChild(MenuStyle.Heading("Partie"));
        var briefing = MenuStyle.Toggle("Briefing avant chaque partie", GameSettings.ShowBriefing, "Comment gagner et rappels du guide, avant « Démarrer »");
        briefing.Toggled += on => GameSettings.ShowBriefing = on;
        col.AddChild(briefing);

        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        col.AddChild(MenuStyle.Heading("Affichage"));
        var full = MenuStyle.Toggle("Plein écran", GameSettings.Fullscreen, "");
        col.AddChild(full);
        var sizes = new OptionButton { CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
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

        // Every change is already applied: the way out also saves.
        var back = MenuStyle.Back();
        back.Name = "Back";
        back.Pressed += () => { GameSettings.Save(); Back?.Invoke(); };
        page.AddChild(MenuStyle.Footer(back, null));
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

    /// <summary>How often units answer (Hugo 11/12); the announcements (attack, disaster, age) always speak.</summary>
    private static Control UnitVoices()
    {
        var modes = new OptionButton
        {
            Name = "UnitVoices", CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TooltipText = "Réponses des unités à la sélection et aux ordres. Les annonces (attaque, catastrophe, nouvel âge) restent.",
        };
        (UnitVoiceMode Mode, string Label)[] items = [(UnitVoiceMode.All, "Toutes"), (UnitVoiceMode.Reduced, "Réduites"), (UnitVoiceMode.None, "Aucune")];
        foreach (var (mode, label) in items) modes.AddItem(label, (int)mode);
        modes.Selected = modes.GetItemIndex((int)AudioSettings.UnitVoices);
        modes.ItemSelected += i => AudioSettings.UnitVoices = (UnitVoiceMode)modes.GetItemId((int)i);
        return Row("Voix des unités", modes);
    }

    private static Control Slider(string label, int value, int min, int max, string unit, Action<int> set)
    {
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = 5, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var shown = MenuStyle.Text($"{value} {unit}", 15, MenuStyle.Chalk, MenuStyle.StrongFont);
        shown.CustomMinimumSize = new Vector2(64, 0);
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
        var row = MenuStyle.Row(label, field, 170);
        row.CustomMinimumSize = new Vector2(0, 40);
        return row;
    }
}
