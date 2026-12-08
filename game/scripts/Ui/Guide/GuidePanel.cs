using System;
using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Ui.Guide;

/// <summary>
/// "Comment jouer": the guide's chapters as tabs, one page at a time (a picture, three lines at most), turned with the
/// buttons or the arrow keys. Opened from the main menu, and in a match from the "?" button on the page of the map shown.
/// </summary>
public sealed partial class GuidePanel : Control
{
    public event Action? Closed;
    /// <summary>"Revoir le briefing": shown only when the opener has a match to brief (the menu's setup, the match played).</summary>
    public event Action? BriefingRequested;

    public bool CanReplayBriefing { get; init; }
    public GuideArt Art { get; } = new();
    public int Chapter { get; private set; }
    public int PageIndex { get; private set; }
    public GuidePage Current => GuideBook.Chapters[Chapter].Pages[PageIndex];

    private readonly string _firstPage;
    private readonly List<Button> _tabs = new();
    private Label _title = null!, _counter = null!;
    private Control _visual = null!;
    private VBoxContainer _lines = null!;
    private Button _previous = null!, _next = null!;

    public GuidePanel(string firstPage = "but") => _firstPage = firstPage;

    public override void _Ready()
    {
        Name = "Guide";
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var dim = new ColorRect { Color = new Color(0.01f, 0.02f, 0.04f, 0.82f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        var st = UiTheme.Panel(12);
        st.BgColor = new Color(0.045f, 0.065f, 0.09f);
        st.ContentMarginLeft = st.ContentMarginRight = 24;
        st.ContentMarginTop = st.ContentMarginBottom = 16;
        panel.AddThemeStyleboxOverride("panel", st);
        center.AddChild(panel);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        panel.AddChild(col);

        col.AddChild(Header());
        col.AddChild(Tabs());
        _title = UiTheme.Label("", 24, UiTheme.Text, true);
        col.AddChild(_title);
        _visual = new Control { CustomMinimumSize = GuideVisuals.Size, MouseFilter = MouseFilterEnum.Ignore };
        col.AddChild(_visual);
        _lines = new VBoxContainer { CustomMinimumSize = new Vector2(GuideVisuals.Size.X, 84) };
        _lines.AddThemeConstantOverride("separation", 4);
        col.AddChild(_lines);
        col.AddChild(Navigation());

        var (c, p) = GuideBook.Find(_firstPage);
        Show(c, p);
    }

    private Control Header()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var title = UiTheme.Label("Comment jouer", 20, UiTheme.Accent, true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(title);
        if (CanReplayBriefing)
        {
            var brief = new Button { Text = "Revoir le briefing", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
            brief.Pressed += () => BriefingRequested?.Invoke();
            row.AddChild(brief);
        }
        var close = new Button { Text = "Fermer (Échap)", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
        close.Pressed += Close;
        row.AddChild(close);
        return row;
    }

    private Control Tabs()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < GuideBook.Chapters.Count; i++)
        {
            int chapter = i;
            var tab = new Button { Text = GuideBook.Chapters[i].Title, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 36), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            tab.AddThemeFontSizeOverride("font_size", 15);
            tab.Pressed += () => Show(chapter, 0);
            _tabs.Add(tab);
            row.AddChild(tab);
        }
        return row;
    }

    private Control Navigation()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _previous = new Button { Text = "‹  Précédent", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(180, 40) };
        _previous.Pressed += () => Turn(-1);
        row.AddChild(_previous);
        _counter = UiTheme.Label("", 15, UiTheme.TextDim);
        _counter.HorizontalAlignment = HorizontalAlignment.Center;
        _counter.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(_counter);
        _next = new Button { Text = "Suivant  ›", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(180, 40) };
        _next.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
        _next.Pressed += () => Turn(+1);
        row.AddChild(_next);
        return row;
    }

    /// <summary>Shows a page by its key (see <see cref="GuideBook"/>).</summary>
    public void ShowPage(string key)
    {
        var (c, p) = GuideBook.Find(key);
        Show(c, p);
    }

    private void Show(int chapter, int page)
    {
        Chapter = chapter;
        PageIndex = page;
        var ch = GuideBook.Chapters[chapter];
        var pg = ch.Pages[page];
        for (int i = 0; i < _tabs.Count; i++)
        {
            bool on = i == chapter;
            if (on) _tabs[i].AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.28f, 0.38f, 1f), UiTheme.Accent));
            else _tabs[i].RemoveThemeStyleboxOverride("normal");
            _tabs[i].AddThemeColorOverride("font_color", on ? Colors.White : UiTheme.TextDim);
        }
        _title.Text = pg.Title;
        foreach (var c in _visual.GetChildren()) c.QueueFree();
        var visual = pg.Visual(Art);
        _visual.AddChild(visual);
        visual.Position = (GuideVisuals.Size - visual.GetCombinedMinimumSize()) / 2;
        foreach (var c in _lines.GetChildren()) c.QueueFree();
        foreach (var line in pg.Lines)
        {
            var l = UiTheme.Label(line, 17, UiTheme.Text);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.CustomMinimumSize = new Vector2(GuideVisuals.Size.X, 0);
            _lines.AddChild(l);
        }
        _counter.Text = $"{ch.Title}  ·  page {page + 1} sur {ch.Pages.Count}";
        _previous.Disabled = chapter == 0 && page == 0;
        _next.Disabled = chapter == GuideBook.Chapters.Count - 1 && page == ch.Pages.Count - 1;
    }

    /// <summary>One page forward or back, across chapters.</summary>
    public void Turn(int step)
    {
        int c = Chapter, p = PageIndex + step;
        if (p >= GuideBook.Chapters[c].Pages.Count) { if (c + 1 >= GuideBook.Chapters.Count) return; c++; p = 0; }
        else if (p < 0) { if (c == 0) return; c--; p = GuideBook.Chapters[c].Pages.Count - 1; }
        Show(c, p);
    }

    public bool AtLastPage => _next.Disabled;

    public void Close()
    {
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>Arrows turn the pages, Escape closes; no key reaches the match underneath (hotkeys, pause, camera).</summary>
    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree() || e is not InputEventKey key) return;
        GetViewport().SetInputAsHandled();
        if (!key.Pressed) return;
        switch (key.Keycode)
        {
            case Key.Right or Key.Pagedown: Turn(+1); break;
            case Key.Left or Key.Pageup: Turn(-1); break;
            case Key.Escape: Close(); break;
        }
    }
}
