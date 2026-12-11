using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// End of the match: the outcome, a summary with each civilisation's ethics verdict and the key moments,
/// then one tab of charts per theme (economy, army, energy and climate, society). "Voir la carte" hides it,
/// lifts the fog of war and frees the camera; a small bar brings it back.
/// </summary>
public sealed partial class EndScreen : Control
{
    public static readonly string[] TabNames = ["Résumé", "Économie", "Armée", "Énergie et climat", "Société"];
    /// <summary>The sixth tab of a match that has the galaxy (lot 5b of plan-technique-age4.md).</summary>
    public const string GalaxyTabName = "Galaxie";

    /// <summary>The tabs of this match: the five of every match, then the galaxy's when it has one.</summary>
    public IReadOnlyList<string> Tabs => HasGalaxy ? [.. TabNames, GalaxyTabName] : TabNames;

    public event Action? BackToMenu;

    private readonly Simulation _sim;
    private readonly MatchStats _stats;
    private readonly int _player;
    private readonly TheatreViews _views;
    private readonly RtsCamera _camera;
    private readonly List<Control> _pages = new();
    private readonly List<Button> _tabs = new();
    private Control _summary = null!;
    private Control _mapBar = null!;

    public EndScreen(Simulation sim, MatchStats stats, int player, TheatreViews views, RtsCamera camera)
    {
        _sim = sim;
        _stats = stats;
        _player = player;
        _views = views;
        _camera = camera;
    }

    public bool SummaryVisible => _summary.Visible;
    public bool MapMode => _mapBar.Visible;
    public int CurrentTab { get; private set; }
    public IReadOnlyList<Control> Pages => _pages;

    /// <summary>Someone reached the solar system (age 3): the Sun's share and the Flux join the charts, never as flat zeros.</summary>
    private bool HasSystem => SystemsInfo.HasSolarSystem(_sim) && _sim.Players.Any(p => p.PetalDone);

    private bool Won => _sim.WinningTeam >= 0 && _sim.WinningTeam == _sim.Players[_player].Team;

    /// <summary>A watched match: nobody here won or lost, the header names the winners instead.</summary>
    public bool Spectator { get; init; }

    private string SpectatorOutcome()
    {
        if (_sim.WinningTeam < 0) return "Aucune civilisation ne reste debout.";
        string winners = string.Join(" et ", _sim.Players.Where(p => p.Team == _sim.WinningTeam).Select(p => Texts.PlayerName(_sim, p.Index, -1)));
        return _sim.Victory switch
        {
            VictoryKind.Planetary => $"{winners} : le Projet planétaire a tenu, passage au type I.",
            VictoryKind.Petal => $"{winners} : le Premier Pétale a tenu, passage au type II.",
            VictoryKind.GreatBeam => $"{winners} : le Grand Faisceau a tenu.",
            VictoryKind.TypeIII => $"{winners} : les étoiles du bras galactique ont tenu, passage au type III.",
            VictoryKind.Transcendence => $"{winners} : le Cerveau en couches a tenu, c'est la transcendance.",
            _ => $"{winners} : tous les adversaires sont éliminés.",
        };
    }
    private int EndSecond => Math.Max(1, _stats.LastSecond);

    public override void _Ready()
    {
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        BuildSummary();
        BuildMapBar();
        ShowTab(0);
    }

    // Frame --------------------------------------------------------------------------------------------

    private void BuildSummary()
    {
        var root = new Control { MouseFilter = MouseFilterEnum.Stop };
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddChild(new ColorRect { Color = new Color(0.01f, 0.02f, 0.03f, 0.80f), AnchorRight = 1, AnchorBottom = 1, MouseFilter = MouseFilterEnum.Ignore });
        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 44);
        margin.AddThemeConstantOverride("margin_right", 44);
        margin.AddThemeConstantOverride("margin_top", 30);
        margin.AddThemeConstantOverride("margin_bottom", 30);
        root.AddChild(margin);

        var panel = new PanelContainer();
        var ps = UiTheme.Panel(14);
        ps.ContentMarginLeft = ps.ContentMarginRight = 30;
        ps.ContentMarginTop = 22;
        ps.ContentMarginBottom = 22;
        ps.BgColor = new Color(0.05f, 0.075f, 0.10f, 0.97f);
        ps.BorderColor = Won ? new Color(UiTheme.Good, 0.6f) : new Color(UiTheme.Warning, 0.6f);
        panel.AddThemeStyleboxOverride("panel", ps);
        margin.AddChild(panel);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 14);
        panel.AddChild(col);
        col.AddChild(Header());
        col.AddChild(TabBar());
        var content = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        col.AddChild(content);
        AddPage(content, SummaryPage());
        AddPage(content, ChartPage(EconomyCharts()));
        AddPage(content, ChartPage(ArmyCharts()));
        AddPage(content, ChartPage(EnergyCharts(), HasSystem ? 3 : 2));
        AddPage(content, SocietyPage());
        if (HasGalaxy) AddPage(content, GalaxyPage());
        col.AddChild(Footer());
        AddChild(root);
        _summary = root;
    }

    private void AddPage(Control content, Control page)
    {
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        content.AddChild(page);
        _pages.Add(page);
    }

    private Control Header()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 22);
        bool draw = _sim.WinningTeam < 0;
        var title = Spectator ? UiTheme.Label(draw ? "Match nul" : "Fin de la partie", 42, UiTheme.Text, true)
            : UiTheme.Label(draw ? "Match nul" : Won ? "Victoire" : "Défaite", 42, draw ? UiTheme.Text : Won ? UiTheme.Good : UiTheme.Warning, true);
        row.AddChild(title);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        left.AddThemeConstantOverride("separation", 2);
        left.AddChild(UiTheme.Label(Spectator ? SpectatorOutcome() : Outcome(), 17, UiTheme.Text));
        left.AddChild(UiTheme.Label(Matchup(), 14, UiTheme.TextDim));
        row.AddChild(left);

        var right = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        right.AddThemeConstantOverride("separation", 2);
        var duration = UiTheme.Label($"Durée {EndSecond / 60} min {EndSecond % 60:00} s", 17, UiTheme.Text, true);
        duration.HorizontalAlignment = HorizontalAlignment.Right;
        right.AddChild(duration);
        int tier = _sim.ClimateTier;
        string climate = $"Climat final {StatChart.Degrees(_sim.ClimateNanoDeg / 1e9)}" + (tier > 0 ? $" · {_sim.Content.ClimateTiers[tier - 1].Name}" : " · aucun palier");
        var cl = UiTheme.Label(climate, 14, tier > 0 ? ClimateGauge.Hot : UiTheme.TextDim);
        cl.HorizontalAlignment = HorizontalAlignment.Right;
        right.AddChild(cl);
        row.AddChild(right);
        return row;
    }

    private string Outcome()
    {
        if (_sim.WinningTeam < 0) return "Aucune civilisation ne reste debout.";
        if (_sim.Victory == VictoryKind.Petal) return PetalOutcome();
        if (_sim.Victory == VictoryKind.GreatBeam) return GreatBeamOutcome();
        if (_sim.Victory is VictoryKind.TypeIII or VictoryKind.Transcendence) return GalaxyOutcome();
        bool planetary = _sim.Victory == VictoryKind.Planetary;
        var foes = _sim.Players.Where(p => p.Team != _sim.Players[_player].Team).Select(p => p.Index).ToList();
        bool several = foes.Count > 1;
        bool team = _sim.Players.Count(p => p.Team == _sim.Players[_player].Team) > 1;
        if (MapsOutcome(foes, several) is { } maps) return maps;
        if (Won)
            return planetary ? (team ? "Le Projet planétaire de votre équipe est achevé : votre civilisation passe au type I." : "Votre Projet planétaire est achevé : votre civilisation passe au type I.")
                : foes.All(_stats.Resigned.Contains) ? (several ? "Les adversaires ont abandonné la partie." : "L'adversaire a abandonné la partie.")
                : several ? "Les Centres de gouvernement adverses sont tombés." : "Le Centre de gouvernement adverse est tombé.";
        return planetary ? (several ? "Un adversaire a achevé son Projet planétaire." : "L'adversaire a achevé son Projet planétaire.")
            : _stats.Resigned.Contains(_player) ? "Vous avez abandonné la partie."
            : "Votre Centre de gouvernement est tombé.";
    }

    private string PetalOutcome()
    {
        bool team = _sim.Players.Count(p => p.Team == _sim.Players[_player].Team) > 1;
        bool several = _sim.Players.Count(p => p.Team != _sim.Players[_player].Team) > 1;
        if (Won) return team ? "Le Premier Pétale de votre équipe a tenu : l'essaim de Dyson est lancé." : "Votre Premier Pétale a tenu : l'essaim de Dyson est lancé.";
        return several ? "Un adversaire a lancé l'essaim de Dyson avec son Premier Pétale." : "L'adversaire a lancé l'essaim de Dyson avec son Premier Pétale.";
    }

    private string GreatBeamOutcome()
    {
        bool team = _sim.Players.Count(p => p.Team == _sim.Players[_player].Team) > 1;
        bool several = _sim.Players.Count(p => p.Team != _sim.Players[_player].Team) > 1;
        if (Won) return team ? "Le Grand Faisceau de votre équipe a tenu : la première sonde part vers une autre étoile." : "Votre Grand Faisceau a tenu : la première sonde part vers une autre étoile.";
        return several ? "Un adversaire a lancé la première sonde vers une autre étoile avec son Grand Faisceau." : "L'adversaire a lancé la première sonde vers une autre étoile avec son Grand Faisceau.";
    }

    /// <summary>The victories of the galaxy (lot 6c of plan-technique-age4.md): the Type III, a team's, and the Transcendance.</summary>
    private string GalaxyOutcome()
    {
        bool team = _sim.Players.Count(p => p.Team == _sim.Players[_player].Team) > 1;
        bool several = _sim.Players.Count(p => p.Team != _sim.Players[_player].Team) > 1;
        int winner = _sim.Players.First(p => p.Team == _sim.WinningTeam).Index;
        string stars = $"{_sim.StarsHeld(winner)} étoiles sur {_sim.GalaxyStars}";
        if (_sim.Victory == VictoryKind.TypeIII)
            return Won ? $"{(team ? "Votre équipe a tenu" : "Vous avez tenu")} {stars} du bras galactique : votre civilisation passe au type III."
                : $"{(several ? "Un adversaire a tenu" : "L'adversaire a tenu")} {stars} du bras galactique : sa civilisation passe au type III.";
        if (Won) return team ? "Le Cerveau en couches de votre équipe a tenu : votre civilisation se transporte dans le calcul." : "Votre Cerveau en couches a tenu : votre civilisation se transporte dans le calcul.";
        return several ? "Un adversaire a achevé la transcendance avec son Cerveau en couches." : "L'adversaire a achevé la transcendance avec son Cerveau en couches.";
    }

    /// <summary>Teams against each other, the local player's team first: "États-Unis (vous) et Chine 2  contre  ...".</summary>
    private string Matchup() =>
        string.Join("  contre  ", _sim.Players.GroupBy(p => p.Team).OrderBy(g => g.Key != _sim.Players[_player].Team)
            .Select(g => string.Join(" et ", g.Select(p => SeatName(p.Index)))));

    /// <summary>Nation, numbered when two players share it; "(vous)" for the local player unless <paramref name="mark"/> is false.</summary>
    private string SeatName(int player, bool mark = true) =>
        Texts.SeatName(_sim, player, _player) + (player == _player && mark && !Spectator ? " (vous)" : "");

    private Control TabBar()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var group = new ButtonGroup();
        for (int i = 0; i < Tabs.Count; i++)
        {
            int index = i;
            var b = new Button { Text = Tabs[i], ToggleMode = true, ButtonGroup = group, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 36) };
            b.AddThemeFontSizeOverride("font_size", 15);
            b.Pressed += () => ShowTab(index);
            row.AddChild(b);
            _tabs.Add(b);
        }
        return row;
    }

    public void ShowTab(int index)
    {
        CurrentTab = index;
        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Visible = i == index;
            _tabs[i].SetPressedNoSignal(i == index);
        }
    }

    private Control Footer()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        foreach (var p in _sim.Players)
        {
            var sw = new ColorRect { Color = TeamColor(p.Index), CustomMinimumSize = new Vector2(14, 4), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(sw);
            row.AddChild(UiTheme.Label(SeatName(p.Index), 14, UiTheme.TextDim));
        }
        var diamond = UiTheme.Label("◆", 13, UiTheme.Text);
        diamond.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(diamond);
        row.AddChild(UiTheme.Label("moment clé : survolez une courbe pour le détail", 14, UiTheme.TextDim));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(FooterButton("Voir la carte", ViewMap, primary: true));
        row.AddChild(FooterButton("Retour au menu", () => BackToMenu?.Invoke(), primary: false));
        return row;
    }

    private static Button FooterButton(string text, Action onPress, bool primary)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(200, 42), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 16);
        if (primary)
        {
            b.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.24f, 0.32f, 1f), UiTheme.Accent));
            b.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.10f, 0.32f, 0.42f, 1f), UiTheme.Accent));
        }
        b.Pressed += onPress;
        return b;
    }

    // Map view -----------------------------------------------------------------------------------------------

    private void BuildMapBar()
    {
        var holder = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        holder.SetAnchorsPreset(LayoutPreset.TopWide);
        holder.OffsetTop = 58;
        holder.OffsetBottom = 112;
        var panel = new PanelContainer();
        var st = UiTheme.Panel(10);
        st.ContentMarginLeft = st.ContentMarginRight = 16;
        st.ContentMarginTop = st.ContentMarginBottom = 8;
        st.BorderColor = new Color(UiTheme.Accent, 0.6f);
        panel.AddThemeStyleboxOverride("panel", st);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var text = UiTheme.Label("Carte révélée : déplacez la caméra (flèches, bords de l'écran, clic molette, minicarte)", 14, UiTheme.Text);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(text);
        row.AddChild(SmallButton("Revenir au bilan", BackToSummary));
        row.AddChild(SmallButton("Menu principal", () => BackToMenu?.Invoke()));
        panel.AddChild(row);
        holder.AddChild(panel);
        AddChild(holder);
        _mapBar = holder;
    }

    private static Button SmallButton(string text, Action onPress)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 34), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 14);
        b.Pressed += onPress;
        return b;
    }

    public void ViewMap()
    {
        _summary.Visible = false;
        _mapBar.Visible = true;
        _views.RevealAll();
        _camera.EdgeScroll = true;
    }

    public void BackToSummary()
    {
        _mapBar.Visible = false;
        _summary.Visible = true;
    }

    // Summary ------------------------------------------------------------------------------------------------

    private Control SummaryPage()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.15f };
        left.AddThemeConstantOverride("separation", 12);
        left.AddChild(Card("Bilan chiffré", StatsTable()));
        if (IdleCreditsAdvice() is { } advice) left.AddChild(advice);
        // The story of the match at a glance: the armies and every key moment.
        var army = Chart("Unités militaires au fil de la partie", s => s.Army, StatChart.Int);
        // Beyond age 1 the table has more rows (maps held, Sun's share): a shorter chart keeps the page above the footer.
        if (_sim.Theatres.Count > 1) army.CustomMinimumSize = new Vector2(320, 140);
        left.AddChild(army);
        row.AddChild(left);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 12);
        // Side by side for a duel, two per row beyond: four cards in a row would not fit.
        var verdicts = new GridContainer { Columns = System.Math.Min(2, _sim.Players.Count) };
        verdicts.AddThemeConstantOverride("h_separation", 12);
        verdicts.AddThemeConstantOverride("v_separation", 12);
        foreach (var p in _sim.Players) verdicts.AddChild(VerdictCard(p.Index));
        right.AddChild(verdicts);
        var moments = Card("Moments clés", MomentList());
        moments.SizeFlagsVertical = SizeFlags.ExpandFill;
        right.AddChild(moments);
        row.AddChild(right);
        return row;
    }

    private static PanelContainer Card(string title, Control body)
    {
        var card = new PanelContainer();
        var st = UiTheme.Panel(10);
        st.ShadowSize = 0;
        st.BgColor = new Color(0.04f, 0.06f, 0.085f, 0.95f);
        st.BorderColor = new Color(1, 1, 1, 0.08f);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 12;
        card.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        col.AddChild(UiTheme.Label(title, 15, UiTheme.Text, true));
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        col.AddChild(body);
        card.AddChild(col);
        return card;
    }

    private Control StatsTable()
    {
        var grid = new GridContainer { Columns = 1 + _sim.Players.Count };
        grid.AddThemeConstantOverride("h_separation", 28);
        grid.AddThemeConstantOverride("v_separation", 5);
        grid.AddChild(new Control());
        foreach (var p in _sim.Players)
            grid.AddChild(Cell(SeatName(p.Index, false), TeamColor(p.Index).Lightened(0.2f), true));

        void Row(string label, Func<IReadOnlyList<StatSample>, string> value)
        {
            var l = UiTheme.Label(label, 14, UiTheme.TextDim);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(l);
            foreach (var p in _sim.Players)
            {
                var samples = _stats.Of(p.Index);
                grid.AddChild(Cell(samples.Count == 0 ? "-" : value(samples), UiTheme.Text, false));
            }
        }

        Row("Ressources récoltées", s => StatChart.Int(s[^1].Gathered));
        Row("Crédits inutilisés en fin de partie", s => StatChart.Int(s[^1].Credits));
        Row("Population maximale", s => s.Max(x => x.Population).ToString());
        Row("Armée maximale (unités)", s => s.Max(x => x.Army).ToString());
        Row("Unités ennemies éliminées", s => s[^1].Kills.ToString());
        Row("Unités perdues", s => s[^1].Losses.ToString());
        Row("Bâtiments (maximum)", s => s.Max(x => x.Buildings).ToString());
        Row("Énergie produite (maximum)", s => StatChart.Megawatts(s.Max(x => x.EnergyProduced)));
        Row("Énergie propre en fin de partie", s => StatChart.Percent(s.LastOrDefault(x => x.EnergyProduced > 0).CleanPercent));
        Row("Part du réchauffement", s => StatChart.Percent(s[^1].Responsibility));
        Row("Cohésion moyenne", s => StatChart.Int(s.Average(x => x.Cohesion)));
        Row("Indice Kardashev atteint", s => StatChart.Index(s.Max(x => x.Kardashev)));
        if (HasSystem) Row("Part du Soleil captée (maximum)", s => StatChart.Percent(s.Max(x => x.SunPercent)));
        if (_sim.Theatres.Count > 1) MapRows(grid);
        return grid;
    }

    /// <summary>Age 2: the maps each player held at the end, and the losses that put it out (plan, section 7).</summary>
    private void MapRows(GridContainer grid)
    {
        void Row(string label, Func<int, string> value)
        {
            grid.AddChild(UiTheme.Label(label, 14, UiTheme.TextDim));
            foreach (var p in _sim.Players) grid.AddChild(Cell(value(p.Index), UiTheme.Text, false));
        }
        Row("Cartes tenues à la fin", p => _sim.Players[p].Defeated ? "aucune" : MapList(_sim.Theatres.Where(t => _sim.Players[p].InTheatre(t.Index)).Select(t => t.Index)));
        Row("Éliminé par", Elimination);
    }

    /// <summary>Short names, so that three maps fit a column of eight players: "Terre, Orbite, Système".</summary>
    private string MapList(IEnumerable<int> maps) =>
        !maps.Any() ? "aucune" : _sim.Theatres.Count >= 4 && maps.Count() == _sim.Theatres.Count ? $"toutes ({maps.Count()})" : string.Join(", ", maps.Select(ShortMapName));

    private string ShortMapName(int theatre) => Texts.ShortMapName(_sim.Theatres[theatre].Def);

    /// <summary>"abandon", or the maps lost in order ("perte de Orbite puis Terre"), or "-" for a player still standing.</summary>
    private string Elimination(int player)
    {
        if (!_sim.Players[player].Defeated) return "-";
        if (_stats.Resigned.Contains(player)) return "abandon";
        var lost = _stats.LostMaps(player);
        return lost.Count == 0 ? "-" : "perte de " + string.Join(" puis ", lost.Select(ShortMapName));
    }

    /// <summary>A conquest of a match with several maps: every map of the losers fell (no resign).</summary>
    private string? MapsOutcome(List<int> foes, bool several)
    {
        bool resigned = Won ? foes.All(_stats.Resigned.Contains) : _stats.Resigned.Contains(_player);
        if (_sim.Theatres.Count <= 1 || _sim.Victory is VictoryKind.Planetary or VictoryKind.GreatBeam or VictoryKind.TypeIII or VictoryKind.Transcendence || resigned) return null;
        if (Won) return several ? "Chaque adversaire a perdu toutes ses cartes." : "L'adversaire a perdu toutes ses cartes.";
        return $"Vous avez perdu toutes vos cartes : {string.Join(" puis ", _stats.LostMaps(_player).Select(t => _sim.Theatres[t].Def.Name))}.";
    }

    private static Label Cell(string text, Color color, bool bold)
    {
        var l = UiTheme.Label(text, 14, color, bold);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        l.CustomMinimumSize = new Vector2(110, 0);
        return l;
    }

    /// <summary>A treasure that sleeps wins nothing: says so when the player ends with a big unspent stock.</summary>
    private Control? IdleCreditsAdvice()
    {
        var mine = _stats.Of(_player);
        if (Spectator || mine.Count == 0 || mine[^1].Credits < 1000) return null;
        int credits = (int)mine[^1].Credits;
        int project = _sim.Content.Rules.TransitionCost.Credits;
        string text = $"Vous finissez avec {StatChart.Int(credits)} Crédits inutilisés"
            + (project > 0 && credits >= project ? $", de quoi payer {credits / project} fois la part en Crédits du Projet planétaire." : ".")
            + " Un trésor qui dort ne fait pas gagner : technologies, lancements, armée ou Centres d'affaires en auraient profité.";
        var l = UiTheme.Label(text, 14, UiTheme.Credits);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var card = new PanelContainer();
        var st = UiTheme.Panel(10);
        st.ShadowSize = 0;
        st.BgColor = new Color(0.12f, 0.10f, 0.04f, 0.9f);
        st.BorderColor = new Color(UiTheme.Credits, 0.45f);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 10;
        card.AddThemeStyleboxOverride("panel", st);
        card.AddChild(l);
        return card;
    }

    private Control VerdictCard(int player)
    {
        var v = EthicsVerdict.For(_stats, player);
        var color = v.Lean switch { EthicsLean.Virtuous => UiTheme.Good, EthicsLean.Predatory => UiTheme.Warning, _ => UiTheme.Credits };
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var st = UiTheme.Panel(10);
        st.ShadowSize = 0;
        st.BgColor = new Color(0.04f, 0.06f, 0.085f, 0.95f);
        st.BorderColor = new Color(color, 0.5f);
        st.BorderWidthLeft = 4;
        st.ContentMarginLeft = st.ContentMarginRight = 16;
        st.ContentMarginTop = st.ContentMarginBottom = 10;
        card.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 3);
        var p = _sim.Players[player];
        col.AddChild(UiTheme.Label(SeatName(player), 13, TeamColor(player).Lightened(0.25f), true));
        col.AddChild(UiTheme.Label(v.Title, 18, color, true));
        col.AddChild(UiTheme.Label(v.Reason, 13, UiTheme.TextDim));
        card.AddChild(col);
        return card;
    }

    private Control MomentList()
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);
        if (_stats.Moments.Count == 0) list.AddChild(UiTheme.Label("Aucun moment marquant.", 14, UiTheme.TextDim));
        foreach (var m in _stats.Moments)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var time = UiTheme.Label(StatChart.Clock(m.Second), 14, UiTheme.TextDim, true);
            time.CustomMinimumSize = new Vector2(48, 0);
            row.AddChild(time);
            row.AddChild(UiTheme.Label("◆", 13, StatChart.MomentColor(m)));
            row.AddChild(UiTheme.Label(m.Label, 14, UiTheme.Text));
            list.AddChild(row);
        }
        return scroll;
    }

    // Charts -------------------------------------------------------------------------------------------------

    private static Color TeamColor(int player) => Palette.TeamColor(player).Lightened(0.15f);

    private List<StatChart.Series> PerPlayer(Func<StatSample, double> pick) =>
        _sim.Players.Select(p => new StatChart.Series(SeatName(p.Index, false), TeamColor(p.Index),
            _stats.Of(p.Index).Select(s => (s.Second, pick(s))).ToList())).ToList();

    private StatChart Chart(string title, Func<StatSample, double> pick, Func<double, string> format, double? max = null, double min = 0, double span = 1) =>
        new(title, PerPlayer(pick), _stats.Moments, EndSecond, format, max, min, span);

    private static Control ChartPage(IEnumerable<Control> charts, int columns = 2)
    {
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 14);
        foreach (var c in charts) grid.AddChild(c);
        return grid;
    }

    private IEnumerable<Control> EconomyCharts() =>
    [
        Chart("Ressources récoltées (cumul)", s => s.Gathered, StatChart.Int),
        Chart("Crédits en réserve", s => s.Credits, StatChart.Int),
        Chart("Nourriture en réserve", s => s.Food, StatChart.Int),
        Chart("Matériaux en réserve", s => s.Materials, StatChart.Int),
    ];

    private IEnumerable<Control> ArmyCharts() =>
    [
        Chart("Unités militaires", s => s.Army, StatChart.Int),
        Chart("Population", s => s.Population, StatChart.Int),
        Chart("Unités ennemies éliminées (cumul)", s => s.Kills, StatChart.Int),
        Chart("Unités perdues (cumul)", s => s.Losses, StatChart.Int),
    ];

    private IEnumerable<Control> EnergyCharts()
    {
        var tiers = _sim.Content.ClimateTiers;
        var climate = new StatChart("Climat mondial (partagé)",
            [new StatChart.Series("Climat", ClimateGauge.Hot, _stats.Climate.Select(c => (c.Second, c.Degrees)).ToList())],
            _stats.Moments.Where(m => m.Kind == MomentKind.ClimateTier).ToList(), EndSecond, StatChart.Degrees, 3.0, 1.0)
        {
            AxisFormat = v => "+" + Texts.Number(v, "0.0") + " °C",
            References = tiers.Select(t => new StatChart.Reference(t.ThresholdNanoDeg / 1e9, t.Name, ClimateGauge.Hot)).ToList(),
        };
        var energy = Chart("Énergie produite", s => s.EnergyProduced, StatChart.Megawatts);
        var clean = Chart("Part d'énergie propre (solaire, fusion)", s => s.CleanPercent, StatChart.Percent, 100);
        var warming = Chart("Part du réchauffement causé", s => s.Responsibility, StatChart.Percent, 100);
        // Age 3: the Sun's share of each player (never a total, which passes 100 % with many players) and its Flux.
        if (HasSystem)
            return [energy, clean, Chart("Part du Soleil captée", s => s.SunPercent, StatChart.Percent, null, 0, 4), climate, warming, Chart("Flux en réserve", s => s.Flux, StatChart.Int)];
        return [energy, clean, climate, warming];
    }

    private Control SocietyPage()
    {
        var r = _sim.Content.Rules;
        var cohesion = new StatChart("Cohésion nationale", PerPlayer(s => s.Cohesion), _stats.Moments, EndSecond, StatChart.Int, 100)
        {
            References =
            [
                new(r.CohesionBonusAbove, "bonus", UiTheme.Good),
                new(r.CohesionMalusBelow, "malus", UiTheme.Credits),
                new(r.StrikesBelow, "grèves", UiTheme.Warning),
                new(r.RiotsBelow, "émeutes", UiTheme.Warning),
            ],
        };
        var kardashev = Chart("Indice Kardashev", s => s.Kardashev, StatChart.Index, null, 0.65, 0.05);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 14);
        grid.AddChild(cohesion);
        grid.AddChild(kardashev);
        foreach (var p in _sim.Players)
        {
            var card = Card($"Choix éthiques : {SeatName(p.Index, false)}", ChoiceList(p.Index));
            card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            card.SizeFlagsVertical = SizeFlags.ExpandFill;
            card.CustomMinimumSize = new Vector2(0, 200);
            grid.AddChild(card);
        }
        return grid;
    }

    private Control ChoiceList(int player)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);
        var choices = _stats.Choices.Where(c => c.Player == player).ToList();
        if (choices.Count == 0) list.AddChild(UiTheme.Label("Aucune technologie ni aucun décret marqué : une voie neutre.", 14, UiTheme.TextDim));
        foreach (var c in choices)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var time = UiTheme.Label(StatChart.Clock(c.Second), 14, UiTheme.TextDim, true);
            time.CustomMinimumSize = new Vector2(48, 0);
            row.AddChild(time);
            bool good = c.Tag == EthicsTag.Virtuous;
            var tag = UiTheme.Label(good ? "vertueux" : "prédateur", 13, good ? UiTheme.Good : UiTheme.Warning, true);
            tag.CustomMinimumSize = new Vector2(78, 0);
            row.AddChild(tag);
            row.AddChild(UiTheme.Label(c.Name, 14, UiTheme.Text));
            list.AddChild(row);
        }
        return scroll;
    }
}
