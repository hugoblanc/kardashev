using System;
using Godot;
using Kardashev.Client.Game;

namespace Kardashev.Client.Ui;

/// <summary>
/// Title screen: the Earth turning behind the title and the Kardashev scale (<see cref="MenuBackdrop"/>,
/// <see cref="KardashevLadder"/>), then the pages: new match (seats, map, rules), multiplayer, watch, settings; also
/// resume the quick save, the guide, quit. Its look is <see cref="MenuStyle"/>, the site's.
/// </summary>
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
    /// <summary>--nation: also the nation a guest asks of the host (--join, --online-join).</summary>
    public string? PlayerNation { get; init; }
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
    private Button _resume = null!, _play = null!;
    private Button? _opener;

    private Control _home = null!;
    private MenuBackdrop _backdrop = null!;
    private ColorRect _veil = null!;
    private MatchSetupPanel _setup = null!;
    private SettingsPanel _settings = null!;
    private MultiplayerPanel _multi = null!;
    private WatchSetupPanel _watch = null!;
    private Page _page = Page.Home;
    private Tween? _veilTween;

    /// <summary>The page shown.</summary>
    public Page Current => _page;
    /// <summary>The living scene behind the menu (client checks).</summary>
    public MenuBackdrop Backdrop => _backdrop;
    /// <summary>The title screen's lines, "Jouer" first (client checks).</summary>
    public Control HomeColumn => _play.GetParent<Control>();

    public override void _Ready()
    {
        Theme = MenuStyle.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var night = new ColorRect { Color = MenuStyle.Void, MouseFilter = MouseFilterEnum.Ignore };
        night.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(night);
        AddChild(_backdrop = new MenuBackdrop { Name = "Backdrop" });
        // The title side stays dark enough to read over the scene; the pages dim all of it.
        var shade = new TextureRect { Texture = Shade(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(shade);
        _veil = new ColorRect { Color = new Color(MenuStyle.Void, 0f), MouseFilter = MouseFilterEnum.Ignore };
        _veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_veil);

        AddChild(_home = Home());
        // Over the title screen: clicks must go through it to the lines below.
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _setup = new MatchSetupPanel { Name = "Setup", InitialSeats = InitialSeats, RememberLast = RememberLast };
        _setup.Start += o => StartMatch?.Invoke(o);
        _setup.Back += () => Show(Page.Home);
        center.AddChild(_setup);
        _settings = new SettingsPanel { Name = "Settings", ApplyDisplay = ApplyDisplay };
        _settings.Back += () => Show(Page.Home);
        center.AddChild(_settings);
        _multi = new MultiplayerPanel { Name = "Multiplayer", AutoHost = AutoHost, AutoJoin = AutoJoin, InitialName = PlayerName, InitialNation = PlayerNation, Remember = RememberLast, FirstPage = MultiplayerFirst,
            InitialServer = Online?.Server, AutoOnlineHost = Online?.Host == true, AutoOnlineJoin = Online?.Join, RoomIdFile = Online?.RoomIdFile };
        _multi.StartNet += (launch, levels) => StartNet?.Invoke(launch, levels);
        _multi.Back += () => Show(Page.Home);
        center.AddChild(_multi);
        _watch = new WatchSetupPanel { Name = "Watch" };
        _watch.Start += o => StartMatch?.Invoke(o);
        _watch.Back += () => Show(Page.Home);
        center.AddChild(_watch);

        var footer = MenuStyle.Text("Prototype" + Update.UpdateService.FooterVersion, 14, MenuStyle.Faint, MenuStyle.StrongFont);
        footer.SetAnchorsPreset(LayoutPreset.BottomRight);
        footer.OffsetLeft = -760; footer.OffsetTop = -42; footer.OffsetRight = -32; footer.OffsetBottom = -18;
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        footer.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(footer);
        _footer = footer;

        AddChild(_updateRow = Update.UpdateService.BannerRow(new Update.UpdateBanner { Name = "UpdateBanner" }));

        Show(FirstPage, false);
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

    public void Show(Page page) => Show(page, true);

    private void Show(Page page, bool animate)
    {
        bool changed = page != _page;
        if (_page == Page.Home && page != Page.Home && GetViewport()?.GuiGetFocusOwner() is Button opener && _home.IsAncestorOf(opener)) _opener = opener;
        _page = page;
        _home.Visible = page == Page.Home;
        _setup.Visible = page == Page.Setup;
        _settings.Visible = page == Page.Settings;
        _multi.Visible = page == Page.Multiplayer;
        _watch.Visible = page == Page.Watch;
        if (_updateRow != null) _updateRow.Visible = page == Page.Home;
        bool home = page == Page.Home;
        float veil = home ? 0f : 0.35f;
        _veilTween?.Kill();
        if (animate && changed)
        {
            MenuStyle.Reveal(PageControl(page));
            _backdrop.Frame(home);
            _veilTween = CreateTween();
            _veilTween.TweenProperty(_veil, "color:a", veil, 0.4f);
        }
        else
        {
            _veil.Color = new Color(MenuStyle.Void, veil);
            if (!home) _backdrop.Frame(false, false);
        }
        // The keyboard keeps a place: the first control of the page, back home the line that opened it.
        if (home) (_opener ?? _play).CallDeferred(Control.MethodName.GrabFocus);
        else if (page == Page.Setup) _setup.FocusFormation();
        else MenuStyle.FocusFirst(PageControl(page));
    }

    private Control PageControl(Page page) => page switch
    {
        Page.Setup => _setup, Page.Settings => _settings, Page.Multiplayer => _multi, Page.Watch => _watch, _ => _home,
    };

    /// <summary>Échap on a page does what its "Retour" does (the grid of maps, the guide and open lists answer it first).</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        if (_page == Page.Home || Guide != null || !e.IsActionPressed("ui_cancel")) return;
        // Hosting or joining: Retour would drop the players, never on a key pressed by habit.
        if (_page == Page.Multiplayer && _multi.Busy) return;
        foreach (var node in PageControl(_page).FindChildren("Back", "Button", true, false))
        {
            if (node is not Button { Disabled: false } back || !back.IsVisibleInTree()) continue;
            GetViewport().SetInputAsHandled();
            back.EmitSignal(BaseButton.SignalName.Pressed);
            return;
        }
    }

    private Control Home()
    {
        var home = new Control { Name = "Home", MouseFilter = MouseFilterEnum.Ignore };
        home.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var ladder = new KardashevLadder { Name = "Ladder" };
        ladder.SetAnchorsPreset(LayoutPreset.CenterLeft);
        ladder.OffsetLeft = 60; ladder.OffsetRight = 260; ladder.OffsetTop = -236; ladder.OffsetBottom = 250;
        home.AddChild(ladder);

        var col = MenuStyle.Column(0);
        col.Name = "Column";
        col.MouseFilter = MouseFilterEnum.Ignore;
        col.SetAnchorsPreset(LayoutPreset.CenterLeft);
        col.OffsetLeft = 300; col.OffsetRight = 1100; col.OffsetTop = -400; col.OffsetBottom = 400;
        col.Alignment = BoxContainer.AlignmentMode.Center;
        home.AddChild(col);
        var title = MenuStyle.Title("Kardashev", 176);
        title.Name = "Title";
        col.AddChild(title);
        var sub = MenuStyle.Text("De nos jours vers les étoiles.", 34, MenuStyle.Soft, MenuStyle.HeadingFont);
        sub.Name = "Tagline";
        col.AddChild(sub);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 44) });

        var buttons = MenuStyle.Column(4, 400);
        buttons.Name = "Lines";
        buttons.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        col.AddChild(buttons);
        _play = MenuStyle.Primary(new Button { Name = "Play", Text = "Jouer", CustomMinimumSize = new Vector2(400, 68), Alignment = HorizontalAlignment.Left,
            TooltipText = "Une partie contre l'IA : votre pays, vos adversaires, la carte et les règles" }, 28);
        _play.Pressed += () => Show(Page.Setup);
        _play.MouseEntered += () => _play.GrabFocus();
        buttons.AddChild(_play);
        buttons.AddChild(new Control { CustomMinimumSize = new Vector2(0, 14), MouseFilter = MouseFilterEnum.Ignore });
        _resume = Entry(buttons, "Reprendre", CanResume ? "Reprendre la dernière sauvegarde rapide (F5 en partie)" : "Aucune sauvegarde rapide : F5 en partie pour sauvegarder", () => Resume?.Invoke());
        _resume.Disabled = !CanResume;
        // A greyed line is skipped by the arrows.
        if (!CanResume) _resume.FocusMode = FocusModeEnum.None;
        Entry(buttons, "Multijoueur", "Jouer à plusieurs ordinateurs : héberger ou rejoindre une partie", () => Show(Page.Multiplayer));
        Entry(buttons, "Regarder une partie", "Des IA jouent entre elles : voir le déroulé d'une partie, ou la vérifier moment par moment", () => Show(Page.Watch));
        Entry(buttons, "Comment jouer", "Le guide : le but, l'économie, les combats et chaque âge", () => OpenGuide());
        Entry(buttons, "Réglages", "Son, caméra et affichage", () => Show(Page.Settings));
        Entry(buttons, "Quitter", "", () => GetTree().Quit());
        _homeMessage = MenuStyle.Paragraph("", 16, MenuStyle.Warning, 400);
        buttons.AddChild(_homeMessage);
        return home;
    }

    /// <summary>
    /// A line of the title screen: large text on the night, a cyan edge and a lighter plate under the pointer or the
    /// keyboard focus, which follow each other (moving the mouse over a line focuses it).
    /// </summary>
    private static Button Entry(Container parent, string text, string tip, Action pressed)
    {
        var b = new Button { Text = text, TooltipText = tip, CustomMinimumSize = new Vector2(400, 50), Alignment = HorizontalAlignment.Left };
        b.AddThemeFontOverride("font", MenuStyle.HeadingFont);
        b.AddThemeFontSizeOverride("font_size", 25);
        b.AddThemeColorOverride("font_color", MenuStyle.Chalk);
        b.AddThemeColorOverride("font_disabled_color", new Color(MenuStyle.Faint, 0.75f));
        var normal = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), ContentMarginLeft = 22, ContentMarginRight = 16 };
        normal.SetCornerRadiusAll(10);
        var lit = (StyleBoxFlat)normal.Duplicate();
        lit.BgColor = new Color(MenuStyle.Plate, 0.62f);
        lit.BorderColor = MenuStyle.Cyan;
        lit.BorderWidthLeft = 4;
        lit.CornerRadiusTopLeft = lit.CornerRadiusBottomLeft = 2;
        b.AddThemeStyleboxOverride("normal", normal);
        b.AddThemeStyleboxOverride("disabled", normal);
        b.AddThemeStyleboxOverride("hover", lit);
        b.AddThemeStyleboxOverride("focus", lit);
        b.AddThemeStyleboxOverride("pressed", lit);
        b.AddThemeStyleboxOverride("hover_pressed", lit);
        b.MouseEntered += () => { if (!b.Disabled) b.GrabFocus(); };
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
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
        _resume.FocusMode = FocusModeEnum.None;
    }

    /// <summary>Night on the left, where the title and the lines are, fading out toward the Earth on the right.</summary>
    private static Texture2D Shade()
    {
        var g = new Gradient { Offsets = [0f, 0.4f, 0.72f], Colors = [new Color(MenuStyle.Void, 0.9f), new Color(MenuStyle.Void, 0.5f), new Color(MenuStyle.Void, 0f)] };
        return new GradientTexture2D { Gradient = g, Width = 256, Height = 4, FillFrom = new Vector2(0, 0), FillTo = new Vector2(1, 0) };
    }
}
