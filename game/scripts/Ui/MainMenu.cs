using System;
using Godot;
using Kardashev.Client.Game;

namespace Kardashev.Client.Ui;

/// <summary>Title screen: new match (seats, map, rules), resume the quick save, the guide, settings, quit.</summary>
public sealed partial class MainMenu : Control
{
    public enum Page { Home, Setup, Settings, Multiplayer, Watch }

    public event Action<MatchOptions>? StartMatch;
    /// <summary>"Reprendre": load the quick save (F5 in a match).</summary>
    public event Action? Resume;
    /// <summary>A network match starts (hosted or joined), with each player's AI level.</summary>
    public event Action<Network.NetLaunch, System.Collections.Generic.IReadOnlyList<Kardashev.Bots.BotLevel?>>? StartNet;
    /// <summary>--host and --join: the multiplayer page acts by itself.</summary>
    public (Network.NetHostSettings Settings, int Guests, int Port, Kardashev.Net.Replays.SaveGame? Resume)? AutoHost { get; init; }
    public Network.NetJoinTarget? AutoJoin { get; init; }
    /// <summary>--server, --online-host, --online-join.</summary>
    public Network.NetOnlineArgs? Online { get; init; }
    public string? PlayerName { get; init; }
    public MultiplayerPanel.Page MultiplayerFirst { get; init; } = MultiplayerPanel.Page.Choice;

    /// <summary>Page shown first (the command line opens the others directly for screenshots).</summary>
    public Page FirstPage { get; init; } = Page.Home;
    /// <summary>False in test runs: the settings page does not resize the window.</summary>
    public bool ApplyDisplay { get; init; } = true;
    /// <summary>False in test runs: the setup page neither reads nor writes the last match.</summary>
    public bool RememberLast { get; init; } = true;
    /// <summary>Seats to show on the setup page instead of the last match's (command line).</summary>
    public System.Collections.Generic.IReadOnlyList<SeatOptions>? InitialSeats { get; init; }
    /// <summary>A quick save exists: "Reprendre" is enabled.</summary>
    public bool CanResume { get; init; }

    private Label _homeMessage = null!;
    private Button _resume = null!;

    private Control _home = null!;
    private Orbits _orbits = null!;
    private MatchSetupPanel _setup = null!;
    private SettingsPanel _settings = null!;
    private MultiplayerPanel _multi = null!;
    private WatchSetupPanel _watch = null!;

    public override void _Ready()
    {
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var bg = new TextureRect { Texture = Background(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        AddChild(_orbits = new Orbits());

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _home = Home();
        center.AddChild(_home);
        _setup = new MatchSetupPanel { Name = "Setup", InitialSeats = InitialSeats, RememberLast = RememberLast };
        _setup.Start += o => StartMatch?.Invoke(o);
        _setup.Back += () => Show(Page.Home);
        center.AddChild(_setup);
        _settings = new SettingsPanel { Name = "Settings", ApplyDisplay = ApplyDisplay };
        _settings.Back += () => Show(Page.Home);
        center.AddChild(_settings);
        _multi = new MultiplayerPanel { Name = "Multiplayer", AutoHost = AutoHost, AutoJoin = AutoJoin, InitialName = PlayerName, Remember = RememberLast, FirstPage = MultiplayerFirst,
            InitialServer = Online?.Server, AutoOnlineHost = Online?.Host == true, AutoOnlineJoin = Online?.Join, RoomIdFile = Online?.RoomIdFile };
        _multi.StartNet += (launch, levels) => StartNet?.Invoke(launch, levels);
        _multi.Back += () => Show(Page.Home);
        center.AddChild(_multi);
        _watch = new WatchSetupPanel { Name = "Watch" };
        _watch.Start += o => StartMatch?.Invoke(o);
        _watch.Back += () => Show(Page.Home);
        center.AddChild(_watch);

        var footer = UiTheme.Label("Prototype - âges 1 à 3 : de la Terre au système solaire" + Update.UpdateService.FooterVersion, 13, UiTheme.TextDim);
        footer.SetAnchorsPreset(LayoutPreset.BottomRight);
        footer.OffsetLeft = -760; footer.OffsetTop = -36; footer.OffsetRight = -20; footer.OffsetBottom = -14;
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(footer);
        _footer = footer;

        AddChild(_updateRow = Update.UpdateService.BannerRow(new Update.UpdateBanner { Name = "UpdateBanner" }));

        Show(FirstPage);
    }

    /// <summary>The update offer, at the top of the title screen only (the Multijoueur page has its own).</summary>
    private Control _updateRow = null!;
    private Label _footer = null!;
    /// <summary>The footer, which ends with the version of the game.</summary>
    public string FooterText => _footer.Text;
    public Update.UpdateBanner UpdateBanner => _updateRow.GetNode<Update.UpdateBanner>("UpdateBanner");

    public MatchSetupPanel Setup => _setup;
    public MultiplayerPanel MultiplayerPage => _multi;
    public WatchSetupPanel WatchPage => _watch;

    public void Show(Page page)
    {
        _home.Visible = page == Page.Home;
        _setup.Visible = page == Page.Setup;
        _settings.Visible = page == Page.Settings;
        _multi.Visible = page == Page.Multiplayer;
        _watch.Visible = page == Page.Watch;
        if (_updateRow != null) _updateRow.Visible = page == Page.Home;
        // Behind the translucent panels, the moving planets read as specks of dust: only the rings stay.
        _orbits.Planets = page == Page.Home;
    }

    private Control Home()
    {
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        col.AddThemeConstantOverride("separation", 14);
        var title = UiTheme.Label("KARDASHEV", 64, Colors.White);
        title.AddThemeFontOverride("font", new FontVariation { BaseFont = UiTheme.Bold, VariationEmbolden = 0.5f, SpacingGlyph = 10 });
        title.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(title);
        var sub = UiTheme.Label("De nos jours vers les étoiles", 18, UiTheme.Accent);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(sub);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 30) });

        var play = new Button { Text = "Nouvelle partie", CustomMinimumSize = new Vector2(0, 54) };
        play.AddThemeFontSizeOverride("font_size", 20);
        play.AddThemeFontOverride("font", UiTheme.Bold);
        play.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
        play.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.1f, 0.45f, 0.62f), Colors.White));
        play.Pressed += () => Show(Page.Setup);
        col.AddChild(play);
        var resume = _resume = new Button { Text = "Reprendre", CustomMinimumSize = new Vector2(0, 44), Disabled = !CanResume,
            TooltipText = CanResume ? "Reprendre la dernière sauvegarde rapide (F5 en partie)" : "Aucune sauvegarde rapide : F5 en partie pour sauvegarder" };
        resume.Pressed += () => Resume?.Invoke();
        col.AddChild(resume);
        var multi = new Button { Text = "Multijoueur", CustomMinimumSize = new Vector2(0, 44), TooltipText = "Jouer à plusieurs ordinateurs : héberger ou rejoindre une partie" };
        multi.Pressed += () => Show(Page.Multiplayer);
        col.AddChild(multi);
        var watch = new Button { Text = "Regarder une partie", CustomMinimumSize = new Vector2(0, 44), TooltipText = "Des IA jouent entre elles : voir le déroulé d'une partie, ou la vérifier moment par moment" };
        watch.Pressed += () => Show(Page.Watch);
        col.AddChild(watch);
        var guide = new Button { Text = "Comment jouer", CustomMinimumSize = new Vector2(0, 44) };
        guide.Pressed += () => OpenGuide();
        col.AddChild(guide);
        var settings = new Button { Text = "Réglages", CustomMinimumSize = new Vector2(0, 44) };
        settings.Pressed += () => Show(Page.Settings);
        col.AddChild(settings);
        var quit = new Button { Text = "Quitter", CustomMinimumSize = new Vector2(0, 44) };
        quit.Pressed += () => GetTree().Quit();
        col.AddChild(quit);
        _homeMessage = UiTheme.Label("", 14, UiTheme.Warning);
        _homeMessage.HorizontalAlignment = HorizontalAlignment.Center;
        _homeMessage.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_homeMessage);
        return col;
    }

    /// <summary>"Comment jouer", over the menu; "Revoir le briefing" briefs the match set up on the "Nouvelle partie" page.</summary>
    public Guide.GuidePanel OpenGuide(string page = "but")
    {
        if (Guide != null) return Guide;
        Guide = new Guide.GuidePanel(page) { CanReplayBriefing = true };
        Guide.Closed += () => Guide = null;
        Guide.BriefingRequested += () => AddChild(new Guide.BriefingScreen(_setup.Options) { Preview = true });
        AddChild(Guide);
        return Guide;
    }

    public Guide.GuidePanel? Guide { get; private set; }

    /// <summary>The quick save cannot be resumed: says why, and greys "Reprendre" until a new save.</summary>
    public void ResumeFailed(string text)
    {
        Show(Page.Home);
        _homeMessage.Text = text;
        _resume.Disabled = true;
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
        public bool Planets { get; set; } = true;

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
                if (!Planets) continue;
                float a = _t * (0.12f / (i + 1)) + i * 1.7f;
                DrawCircle(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 3.5f - i * 0.5f, new Color(UiTheme.Accent, 0.5f));
            }
            // No star at the centre: it fell between the title and its subtitle, on the text.
        }
    }
}
