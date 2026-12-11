using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Sim;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Ui.Guide;

/// <summary>
/// Before a match started from the menu: how this match is won, in one line, and one to three cards of the guide
/// chosen for it. It covers the loading of the match and stays until "Démarrer" (or Entrée); the match waits, paused.
/// The same screen, without the start button, replays the briefing from the guide (<see cref="Preview"/>).
/// </summary>
public sealed partial class BriefingScreen : Control
{
    public event Action? Started;
    public event Action? Closed;

    private readonly MatchOptions _options;
    /// <summary>Opened from the guide: a "Fermer" button instead of the wait and "Démarrer".</summary>
    public bool Preview { get; init; }
    public bool IsReady { get; private set; }
    public GuideArt Art { get; } = new();
    public IReadOnlyList<string> CardKeys { get; }
    public string WinText { get; }

    private Button _start = null!;
    private Label _status = null!;
    public CheckBox? DontShow { get; private set; }

    public BriefingScreen(MatchOptions options)
    {
        _options = options;
        CardKeys = Cards(options);
        WinText = WinLine(options);
    }

    /// <summary>The one line that says how this match is won, from its last age and its victories.</summary>
    public static string WinLine(MatchOptions o)
    {
        var start = ScenarioCatalog.Find(o.Scenario);
        bool orbit = o.MaxAge >= 2 && (o.PlanetaryVictory || start is { OrbitOpen: true });
        string petal = SystemsInfo.Duration(GuideBook.Content.PetalCountdownTicks);
        string project = SystemsInfo.Duration(GuideBook.Content.Rules.PlanetaryTicks);
        if (orbit && o.MaxAge >= 3)
            return start is { SystemOpen: true }
                ? "Pour gagner : bâtissez le Grand Faisceau dans le système solaire, ou battez chaque adversaire sur toutes ses cartes."
                : "Pour gagner : bâtissez le Grand Faisceau dans le système solaire, que votre Premier Pétale vous ouvre, ou battez chaque adversaire sur toutes ses cartes."
                  + (start is { OrbitOpen: true } ? "" : " Le Projet planétaire vous ouvre l'orbite.");
        if (orbit)
            return $"Pour gagner : faites tenir votre Premier Pétale {petal} sur L1, en orbite, ou battez chaque adversaire sur toutes ses cartes."
                + (start is { OrbitOpen: true } ? "" : " Le Projet planétaire vous ouvre l'orbite.");
        if (o.PlanetaryVictory)
            return $"Pour gagner : lancez le Projet planétaire au Centre spatial et tenez {project}, ou détruisez le Centre de gouvernement de chaque adversaire.";
        return "Pour gagner : détruisez le Centre de gouvernement de chaque adversaire.";
    }

    /// <summary>The guide pages worth a reminder for this start: the orbit's when it opens there, the Earth's otherwise.</summary>
    public static IReadOnlyList<string> Cards(MatchOptions o)
    {
        var start = ScenarioCatalog.Find(o.Scenario);
        if (start is { SystemOpen: true }) return ["systeme", "segments", "faisceau-chantier"];
        if (start is { OrbitOpen: true }) return ["dock", "petale-chantier", "onglets"];
        bool age2 = o.MaxAge >= 2 && o.PlanetaryVictory;
        // The wonder that wins this match: the Grand Faisceau once the system is in play.
        string goal = age2 ? (o.MaxAge >= 3 ? "faisceau" : "petale") : o.PlanetaryVictory ? "projet" : "conquete";
        return o.Scenario switch
        {
            "militaire" => ["armee", age2 ? "projet" : goal, "groupes"],
            "spatial" or "fin-age1" => age2 ? ["projet", "orbite", goal] : [goal, "genies", "ethique"],
            _ => age2 ? ["ressources", "projet", goal] : ["ressources", goal, "armee"],
        };
    }

    public override void _Ready()
    {
        Name = "Briefing";
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var bg = new ColorRect { Color = new Color(0.025f, 0.045f, 0.07f), MouseFilter = MouseFilterEnum.Ignore };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(1240, 0) };
        col.AddThemeConstantOverride("separation", 16);
        center.AddChild(col);

        col.AddChild(UiTheme.Label("Votre partie", 30, UiTheme.Text, true));
        col.AddChild(UiTheme.Label(Summary(), 16, UiTheme.TextDim));
        col.AddChild(Win());
        col.AddChild(CardsRow());
        col.AddChild(Footer());
        Refresh();
    }

    private string Summary()
    {
        var me = _options.Seats[_options.LocalPlayer];
        var foes = _options.Seats.Skip(1).Where(s => s.Team != me.Team).Select(s => Texts.Nation(s.Nation)).Distinct();
        var start = ScenarioCatalog.Find(_options.Scenario);
        return $"{Texts.Nation(me.Nation)} contre {string.Join(", ", foes)}   ·   âge maximal {_options.MaxAge}   ·   départ « {start?.Name ?? _options.Scenario} »"
            + $"   ·   carte « {MapTypeNames.Name(_options.MapType)} »{(_options.MapTypeDrawn ? " tirée au sort" : "")}";
    }

    private Control Win()
    {
        var box = new PanelContainer();
        var st = UiTheme.Panel(10);
        st.BorderColor = new Color(UiTheme.Credits, 0.8f);
        st.SetBorderWidthAll(2);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 12;
        box.AddThemeStyleboxOverride("panel", st);
        var l = UiTheme.Label(WinText, 19, UiTheme.Credits, true);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(1200, 0);
        box.AddChild(l);
        return box;
    }

    private Control CardsRow()
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 16);
        float width = (1240 - 16 * (CardKeys.Count - 1)) / (float)CardKeys.Count - 24;
        width = Mathf.Min(width, 380);
        foreach (var key in CardKeys)
        {
            var page = GuideBook.Page(key);
            var card = new PanelContainer { CustomMinimumSize = new Vector2(width + 24, 0) };
            var st = UiTheme.Panel(10);
            st.ContentMarginLeft = st.ContentMarginRight = 12;
            st.ContentMarginTop = st.ContentMarginBottom = 12;
            card.AddThemeStyleboxOverride("panel", st);
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 8);
            var visual = new Control { CustomMinimumSize = new Vector2(width, width * 0.56f), ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
            var picture = page.Visual(Art);
            // A diagram made for the whole guide page is shrunk to the card; a picture fills it.
            if (picture is TextureRect tex) { tex.CustomMinimumSize = visual.CustomMinimumSize; visual.AddChild(tex); }
            else
            {
                float k = visual.CustomMinimumSize.Y / GuideVisuals.Size.Y;
                picture.Scale = new Vector2(k, k);
                picture.Position = new Vector2((visual.CustomMinimumSize.X - GuideVisuals.Size.X * k) / 2, 0);
                visual.AddChild(picture);
            }
            col.AddChild(visual);
            col.AddChild(UiTheme.Label(page.Title, 19, UiTheme.Accent, true));
            foreach (var line in page.Lines.Take(2))
            {
                var l = UiTheme.Label(line, 15, UiTheme.Text);
                l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                l.CustomMinimumSize = new Vector2(width, 0);
                col.AddChild(l);
            }
            card.AddChild(col);
            row.AddChild(card);
        }
        return row;
    }

    private Control Footer()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        if (!Preview)
        {
            DontShow = SettingsPanel.Toggle("Ne plus afficher avant une partie", !Settings.GameSettings.ShowBriefing,
                "Le briefing reste disponible dans « Comment jouer », et se réactive dans les Réglages.");
            DontShow.AddThemeFontSizeOverride("font_size", 15);
            DontShow.Toggled += on =>
            {
                Settings.GameSettings.ShowBriefing = !on;
                Settings.GameSettings.Save();
            };
            row.AddChild(DontShow);
        }
        _status = UiTheme.Label("", 15, UiTheme.TextDim);
        _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_status);
        _start = new Button { Text = Preview ? "Fermer (Échap)" : "Démarrer (Entrée)", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(260, 52) };
        _start.AddThemeFontSizeOverride("font_size", 19);
        _start.AddThemeFontOverride("font", UiTheme.Bold);
        _start.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
        _start.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.1f, 0.45f, 0.62f), Colors.White));
        _start.Pressed += Go;
        row.AddChild(_start);
        return row;
    }

    /// <summary>The match is built behind the screen: "Démarrer" can be pressed.</summary>
    public void MarkReady()
    {
        IsReady = true;
        if (IsInsideTree()) Refresh();
    }

    private void Refresh()
    {
        if (Preview) return;
        _start.Disabled = !IsReady;
        _status.Text = IsReady ? "Partie prête" : "Chargement de la partie…";
    }

    public bool StartEnabled => Preview || IsReady;

    private void Go()
    {
        if (Preview) { Closed?.Invoke(); QueueFree(); return; }
        if (!IsReady) return;
        Started?.Invoke();
        QueueFree();
    }

    /// <summary>Entrée starts (Échap closes the preview); no key reaches the match waiting underneath.</summary>
    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree() || e is not InputEventKey key) return;
        GetViewport().SetInputAsHandled();
        if (!key.Pressed || key.Echo) return;
        if (key.Keycode is Key.Enter or Key.KpEnter) Go();
        else if (Preview && key.Keycode == Key.Escape) Go();
    }
}
