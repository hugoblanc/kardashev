using System;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Game;
using Kardashev.Client.Watch;
using Kardashev.Sim;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Ui;

/// <summary>
/// "Regarder une partie": a match between AIs only, to see how a match unfolds or to check it (QA). The chapter is the
/// starting point (a scenario of the catalogue), so that a later phase is watched at real speed without the start.
/// </summary>
public sealed partial class WatchSetupPanel : PanelContainer
{
    public event Action<MatchOptions>? Start;
    public event Action? Back;

    private static readonly (BotLevel Level, string Name)[] Levels = BotLevels.Skirmish.Select(l => (l, BotLevels.Name(l))).ToArray();
    private static readonly (string Name, int[] Teams)[] Tables =
    [
        ("1 contre 1", [0, 1]), ("2 contre 2", [0, 0, 1, 1]), ("Chacun pour soi à 3", [0, 1, 2]), ("Chacun pour soi à 4", [0, 1, 2, 3]),
    ];
    private static readonly (double Speed, string Name)[] Readings = [(1, "x1 (temps réel)"), (2, "x2"), (4, "x4")];

    private OptionButton _chapter = null!, _maxAge = null!, _players = null!, _level = null!, _reading = null!;
    private LineEdit _seed = null!;
    private CheckBox _deadTime = null!, _explain = null!;

    public override void _Ready()
    {
        var box = UiTheme.Panel(12);
        box.ContentMarginLeft = box.ContentMarginRight = 26;
        box.ContentMarginTop = box.ContentMarginBottom = 20;
        AddThemeStyleboxOverride("panel", box);
        CustomMinimumSize = new Vector2(620, 0);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        AddChild(col);
        col.AddChild(UiTheme.Label("Regarder une partie", 22, UiTheme.Text, true));
        var intro = UiTheme.Label("Des IA à toutes les places, sans brouillard. La caméra suit l'action d'une carte à l'autre, une frise marque les moments clés et une carte explique chacun d'eux.", 14, UiTheme.TextDim);
        intro.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(intro);

        _chapter = Choice(ScenarioCatalog.All.Where(s => s.MinAge <= MatchSetupPanel.ClientMaxAge).Select(s => s.Key == ScenarioCatalog.Default ? "Toute la partie" : s.Name), 0, i =>
        {
            var s = ScenarioCatalog.All[i];
            _chapter.TooltipText = s.Description;
            if (s.MinAge > _maxAge.Selected + 1) _maxAge.Selected = s.MinAge - 1;
        });
        _chapter.TooltipText = ScenarioCatalog.All[0].Description;
        col.AddChild(Row("Chapitre", _chapter));
        _maxAge = Choice(MatchSetupPanel.Ages.Take(MatchSetupPanel.ClientMaxAge), MatchSetupPanel.ClientMaxAge - 1, i =>
        {
            // A chapter of a later age needs that age: the chapter goes back to the start rather than a refused match.
            if (ScenarioCatalog.All[_chapter.Selected].MinAge > i + 1) _chapter.Selected = 0;
            _maxAge.TooltipText = MatchSetupPanel.MaxAgeTip(i + 1);
        });
        _maxAge.TooltipText = MatchSetupPanel.MaxAgeTip(MatchSetupPanel.ClientMaxAge);
        col.AddChild(Row("Âge maximal", _maxAge));
        _players = Choice(Tables.Select(t => t.Name), 0, null);
        col.AddChild(Row("Joueurs", _players));
        _level = LevelTooltips.Describe(Choice(Levels.Select(l => l.Name), Array.FindIndex(Levels, l => l.Level == BotLevel.Normal), null), BotLevels.Skirmish);
        col.AddChild(Row("Niveau des IA", _level));
        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 8);
        _seed = new LineEdit { Text = (GD.Randi() % 100000).ToString(), SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 34),
            TooltipText = "La même graine, les mêmes réglages et le même chapitre rejouent exactement la même partie." };
        _seed.TextChanged += t =>
        {
            var digits = new string(t.Where(char.IsAsciiDigit).Take(18).ToArray());
            if (digits != t) { _seed.Text = digits; _seed.CaretColumn = digits.Length; }
        };
        seedRow.AddChild(_seed);
        var random = new Button { Text = "Aléatoire", CustomMinimumSize = new Vector2(100, 34) };
        random.Pressed += () => _seed.Text = (GD.Randi() % 100000).ToString();
        seedRow.AddChild(random);
        col.AddChild(Row("Graine", seedRow));

        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        col.AddChild(UiTheme.Label("Lecture", 15, UiTheme.TextDim, true));
        _reading = Choice(Readings.Select(r => r.Name), 0, null);
        _reading.TooltipText = "Vitesse des moments à regarder. En partie : + et - (de x0,5 à x32).";
        col.AddChild(Row("Vitesse", _reading));
        _deadTime = SettingsPanel.Toggle("Accélérer les temps morts (x16 puis x32)", true, "Quand rien ne se passe, la partie accélère, puis revient à la vitesse de lecture dès qu'une armée part, qu'un combat commence ou qu'un décompte touche à sa fin.\nDécoché : toute la partie à la vitesse de lecture. Touche L en partie.");
        col.AddChild(_deadTime);
        _explain = SettingsPanel.Toggle("S'arrêter sur les moments clés pour les expliquer", true, "Une courte carte dit ce qui vient de se passer et pourquoi ça compte ; un clic ou Espace reprend. Touche E en partie.");
        col.AddChild(_explain);
        var keys = UiTheme.Label("En partie : R caméra auto, N moment suivant, B noter un problème (QA), I intentions des IA, F3 pause.", 13, UiTheme.TextDim);
        keys.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(keys);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 12);
        col.AddChild(buttons);
        var back = new Button { Text = "Retour", CustomMinimumSize = new Vector2(160, 46) };
        back.Pressed += () => Back?.Invoke();
        buttons.AddChild(back);
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var go = new Button { Text = "Regarder", CustomMinimumSize = new Vector2(240, 46) };
        go.AddThemeFontSizeOverride("font_size", 19);
        go.AddThemeFontOverride("font", UiTheme.Bold);
        go.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
        go.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.1f, 0.45f, 0.62f), Colors.White));
        go.Pressed += () => Start?.Invoke(Options);
        buttons.AddChild(go);
    }

    /// <summary>The match as chosen: every seat an AI of the level picked, nations alternating, the fog lifted.</summary>
    public MatchOptions Options
    {
        get
        {
            var teams = Tables[_players.Selected].Teams;
            var level = Levels[_level.Selected].Level;
            var seats = teams.Select((t, p) => new SeatOptions(p % 2 == 0 ? "usa" : "china", t, level)).ToList();
            return new MatchOptions
            {
                Seed = ulong.TryParse(_seed.Text.Trim(), out var s) ? s : 1,
                Seats = seats,
                MapSize = MapSizes.MinFor(seats.Count),
                MaxAge = _maxAge.Selected + 1,
                Scenario = ScenarioCatalog.All[_chapter.Selected].Key,
                RevealMap = true,
                Watch = new WatchSettings(Readings[_reading.Selected].Speed, _deadTime.ButtonPressed, _explain.ButtonPressed),
            };
        }
    }

    private static Control Row(string label, Control field)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var l = UiTheme.Label(label, 14, UiTheme.Text);
        l.CustomMinimumSize = new Vector2(130, 0);
        row.AddChild(l);
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(field);
        return row;
    }

    private static OptionButton Choice(System.Collections.Generic.IEnumerable<string> items, int selected, Action<int>? changed)
    {
        var o = new OptionButton { CustomMinimumSize = new Vector2(0, 34) };
        foreach (var item in items) o.AddItem(item);
        o.Selected = Math.Max(0, selected);
        if (changed != null) o.ItemSelected += i => changed((int)i);
        return o;
    }
}
