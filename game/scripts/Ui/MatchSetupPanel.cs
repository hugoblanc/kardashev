using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Game;
using Kardashev.Sim;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Ui;

/// <summary>
/// "Nouvelle partie" screen: the seats (nation, team, AI level), the map (size, type, seed) and the
/// rules (starting resources, speed, victories, fog). The last choices are kept in user://last_match.cfg.
/// </summary>
public sealed partial class MatchSetupPanel : PanelContainer
{
    public event Action<MatchOptions>? Start;
    public event Action? Back;

    /// <summary>Seats shown instead of the last match's (command line, for screenshots).</summary>
    public IReadOnlyList<SeatOptions>? InitialSeats { get; init; }
    /// <summary>Reads and writes user://last_match.cfg (off in test runs).</summary>
    public bool RememberLast { get; init; } = true;

    private const string SavePath = "user://last_match.cfg";
    private static readonly (string Key, string Name)[] Nations = [("usa", "États-Unis"), ("china", "Chine")];
    private static readonly (BotLevel Level, string Name)[] Levels = BotLevels.Skirmish.Select(l => (l, BotLevels.Name(l))).ToArray();
    private static readonly (int Size, string Name)[] Sizes =
        [(MapSizes.Small, "Petite"), (MapSizes.Medium, "Moyenne"), (MapSizes.Large, "Grande"), (MapSizes.Huge, "Très grande")];
    private static readonly (ResourceLevel Level, string Name)[] Stocks = [(ResourceLevel.Low, "Réduites"), (ResourceLevel.Standard, "Standard"), (ResourceLevel.High, "Abondantes")];
    /// <summary>
    /// Last age the menu offers (the solar system since lot 10 of plan-technique-age3.md). Not MatchSetup.MaxSupportedAge:
    /// the simulation accepts age 4 from lot 1 of plan-technique-age4.md, but the menu keeps it greyed until lot 10, since
    /// Hugo and his friends play main.
    /// </summary>
    public const int ClientMaxAge = 3;
    /// <summary>Index i is age i + 1 (GDD, section 4). Ages above ClientMaxAge are shown greyed out.</summary>
    public static readonly string[] Ages = ["1 - Contemporain", "2 - Planétaire", "3 - Stellaire", "4 - Galactique"];
    private static readonly (double Speed, string Name)[] Speeds = [(0.75, "Lente"), (1.0, "Normale"), (1.5, "Rapide")];

    private readonly List<SeatOptions> _seats = new();
    private readonly List<ColorRect> _swatches = new();
    private VBoxContainer _seatRows = null!;
    private Button _addAi = null!;
    private OptionButton _size = null!, _stock = null!, _speed = null!, _start = null!, _maxAge = null!;
    private LineEdit _seed = null!;
    private MapPicker _map = null!;
    private CheckBox _planetary = null!, _fog = null!, _conquest = null!;
    private Label _problem = null!;
    private Button _play = null!;

    public override void _Ready()
    {
        var box = UiTheme.Panel(12);
        box.ContentMarginLeft = box.ContentMarginRight = 26;
        box.ContentMarginTop = box.ContentMarginBottom = 20;
        AddThemeStyleboxOverride("panel", box);
        CustomMinimumSize = new Vector2(1120, 0);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        AddChild(col);
        col.AddChild(UiTheme.Label("Nouvelle partie", 22, UiTheme.Text, true));

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 28);
        col.AddChild(columns);
        columns.AddChild(PlayersColumn());
        columns.AddChild(new VSeparator());
        columns.AddChild(MapColumn());

        _problem = UiTheme.Label("", 14, UiTheme.Warning);
        col.AddChild(_problem);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 12);
        col.AddChild(buttons);
        var back = new Button { Text = "Retour", CustomMinimumSize = new Vector2(160, 46) };
        back.Pressed += () => Back?.Invoke();
        buttons.AddChild(back);
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _play = new Button { Text = "Lancer la partie", CustomMinimumSize = new Vector2(280, 46) };
        _play.AddThemeFontSizeOverride("font_size", 19);
        _play.AddThemeFontOverride("font", UiTheme.Bold);
        _play.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
        _play.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.1f, 0.45f, 0.62f), Colors.White));
        _play.Pressed += Launch;
        buttons.AddChild(_play);

        if (RememberLast) LoadLast(); else ResetSeats();
        if (InitialSeats != null) { _seats.Clear(); _seats.AddRange(InitialSeats); }
        RebuildSeats();
    }

    /// <summary>The options as chosen on screen, seat 0 being the local player.</summary>
    public MatchOptions Options => new()
    {
        Seed = Seed,
        Seats = _seats.ToList(),
        MapSize = Sizes[_size.Selected].Size,
        MapType = _map.Resolve(Seed),
        MapTypeDrawn = _map.Choice == null,
        StartingResources = Stocks[_stock.Selected].Level,
        PlanetaryVictory = _planetary.ButtonPressed,
        MaxAge = _maxAge.Selected + 1,
        RevealMap = !_fog.ButtonPressed,
        Speed = Speeds[_speed.Selected].Speed,
        Scenario = ScenarioCatalog.All[_start.Selected].Key,
    };

    public static string NewSeed() => (GD.Randi() % 100000).ToString();

    private ulong Seed => ulong.TryParse(_seed.Text.Trim(), out var s) ? s : 1;

    /// <summary>The map type picker (client checks).</summary>
    public MapPicker Map => _map;

    // Players -----------------------------------------------------------------------------------

    private Control PlayersColumn()
    {
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 8);
        col.AddChild(UiTheme.Label("Joueurs", 15, UiTheme.TextDim, true));
        var presets = new HBoxContainer();
        presets.AddThemeConstantOverride("separation", 8);
        col.AddChild(presets);
        presets.AddChild(Preset("1 contre 1", [0, 1]));
        presets.AddChild(Preset("2 contre 2", [0, 0, 1, 1]));
        presets.AddChild(Preset("Chacun pour soi à 4", [0, 1, 2, 3]));
        _seatRows = new VBoxContainer();
        _seatRows.AddThemeConstantOverride("separation", 6);
        col.AddChild(_seatRows);
        _addAi = new Button { Text = "+ Ajouter une IA", CustomMinimumSize = new Vector2(0, 34), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _addAi.Pressed += () =>
        {
            int team = Enumerable.Range(0, MatchSetup.MaxPlayers).First(t => _seats.All(s => s.Team != t));
            _seats.Add(new SeatOptions(NextNation(), team, _seats.LastOrDefault(s => s.Bot != null)?.Bot ?? BotLevel.Easy));
            RebuildSeats();
        };
        col.AddChild(_addAi);
        // The map type under the seats, where the column has room for its picture whatever the number of players.
        col.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 8) });
        col.AddChild(UiTheme.Label("Type de carte", 15, UiTheme.TextDim, true));
        col.AddChild(_map = new MapPicker());
        return col;
    }

    private Button Preset(string label, int[] teams)
    {
        var b = new Button { Text = label, CustomMinimumSize = new Vector2(0, 34) };
        b.Pressed += () =>
        {
            var level = _seats.FirstOrDefault(s => s.Bot != null)?.Bot ?? BotLevel.Easy;
            string mine = _seats.Count > 0 ? _seats[0].Nation : "usa";
            _seats.Clear();
            for (int p = 0; p < teams.Length; p++)
                _seats.Add(new SeatOptions(p == 0 ? mine : Other(mine, p), teams[p], p == 0 ? null : level));
            RebuildSeats();
        };
        return b;
    }

    /// <summary>Alternates the two nations around the table, starting from the player's.</summary>
    private static string Other(string mine, int seat) => seat % 2 == 0 ? mine : mine == "usa" ? "china" : "usa";

    private string NextNation() => Other(_seats.Count > 0 ? _seats[0].Nation : "usa", _seats.Count);

    private void RebuildSeats()
    {
        foreach (var c in _seatRows.GetChildren()) { _seatRows.RemoveChild(c); c.QueueFree(); }
        _swatches.Clear();
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        foreach (var (text, width) in new[] { ("", 14), ("Joueur", 110), ("Pays", 150), ("Équipe", 120), ("Niveau de l'IA", 150) })
        {
            var l = UiTheme.Label(text, 13, UiTheme.TextDim);
            l.CustomMinimumSize = new Vector2(width, 0);
            header.AddChild(l);
        }
        _seatRows.AddChild(header);
        for (int p = 0; p < _seats.Count; p++) _seatRows.AddChild(SeatRow(p));
        _addAi.Disabled = _seats.Count >= MatchSetup.MaxPlayers;
        Refresh();
    }

    private Control SeatRow(int p)
    {
        var seat = _seats[p];
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var swatch = new ColorRect { CustomMinimumSize = new Vector2(14, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _swatches.Add(swatch);
        row.AddChild(swatch);
        row.AddChild(UiTheme.Label(seat.Bot == null ? "Vous" : $"IA {p + 1}", 15, seat.Bot == null ? UiTheme.Accent : UiTheme.Text, seat.Bot == null));
        row.GetChild<Control>(1).CustomMinimumSize = new Vector2(110, 0);

        row.AddChild(Choice(Nations.Select(n => n.Name), Array.FindIndex(Nations, n => n.Key == seat.Nation), 150,
            i => _seats[p] = _seats[p] with { Nation = Nations[i].Key }));
        row.AddChild(Choice(Enumerable.Range(1, MatchSetup.MaxPlayers).Select(t => $"Équipe {t}"), seat.Team, 120,
            i => { _seats[p] = _seats[p] with { Team = i }; Refresh(); }));
        if (seat.Bot is { } level)
        {
            row.AddChild(LevelTooltips.Describe(Choice(Levels.Select(l => l.Name), Array.FindIndex(Levels, l => l.Level == level), 150,
                i => _seats[p] = _seats[p] with { Bot = Levels[i].Level }), BotLevels.Skirmish));
            if (_seats.Count > MatchSetup.MinPlayers)
            {
                var remove = new Button { Text = "Retirer", CustomMinimumSize = new Vector2(84, 32), TooltipText = "Retirer cette IA de la partie" };
                remove.Pressed += () => { _seats.RemoveAt(p); RebuildSeats(); };
                row.AddChild(remove);
            }
        }
        return row;
    }

    // Map and rules -----------------------------------------------------------------------------

    private Control MapColumn()
    {
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(330, 0) };
        col.AddThemeConstantOverride("separation", 8);
        col.AddChild(UiTheme.Label("Carte", 15, UiTheme.TextDim, true));
        _size = Choice(Sizes.Select(s => $"{s.Name} ({s.Size} x {s.Size})"), 0, 0, _ => Refresh());
        col.AddChild(Row("Taille", _size));
        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 8);
        _seed = new LineEdit { Text = "1", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 34), TooltipText = "La même graine donne la même carte." };
        _seed.TextChanged += t =>
        {
            var digits = new string(t.Where(char.IsAsciiDigit).Take(18).ToArray());
            if (digits != t) { _seed.Text = digits; _seed.CaretColumn = digits.Length; }
        };
        seedRow.AddChild(_seed);
        var random = new Button { Text = "Aléatoire", CustomMinimumSize = new Vector2(100, 34) };
        random.Pressed += () => _seed.Text = NewSeed();
        seedRow.AddChild(random);
        col.AddChild(Row("Graine", seedRow));

        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        col.AddChild(UiTheme.Label("Règles", 15, UiTheme.TextDim, true));
        _stock = Choice(Stocks.Select(s => s.Name), 1, 0, null);
        col.AddChild(Row("Ressources", _stock));
        _speed = Choice(Speeds.Select(s => s.Name), 1, 0, null);
        col.AddChild(Row("Vitesse", _speed));
        _start = Choice(ScenarioCatalog.All.Select(s => s.Name), 0, 0, i =>
        {
            _start.TooltipText = ScenarioCatalog.All[i].Description;
            // "Orbite" needs age 2: picking it raises the last age rather than refusing the start.
            if (ScenarioCatalog.All[i].MinAge > _maxAge.Selected + 1) _maxAge.Selected = ScenarioCatalog.All[i].MinAge - 1;
            Refresh();
        });
        _start.TooltipText = ScenarioCatalog.All[0].Description;
        for (int i = 0; i < ScenarioCatalog.All.Count; i++)
            if (ScenarioCatalog.All[i].MinAge > ClientMaxAge) _start.SetItemDisabled(i, true);
        col.AddChild(Row("Point de départ", _start));
        col.AddChild(Row("Âge maximal", MaxAgeChoice()));
        var conquest = _conquest = SettingsPanel.Toggle("Victoire par conquête (toujours active)", true, "Détruire le Centre de gouvernement de chaque adversaire.");
        conquest.Disabled = true;
        col.AddChild(conquest);
        _planetary = SettingsPanel.Toggle("Victoire par le Projet planétaire", true, "Achever le Projet planétaire au centre spatial fait gagner toute l'équipe.");
        _planetary.Toggled += _ => Refresh();
        col.AddChild(_planetary);
        _fog = SettingsPanel.Toggle("Brouillard de guerre", true, "Décoché : toute la carte est visible dès le départ.");
        col.AddChild(_fog);
        return col;
    }

    /// <summary>Only the playable ages can be picked; the next ones are listed, greyed out, as "bientôt".</summary>
    private OptionButton MaxAgeChoice()
    {
        _maxAge = Choice(Ages.Select((name, i) => i + 1 > ClientMaxAge ? $"{name} (bientôt)" : name), 0, 0, _ => Refresh());
        for (int i = ClientMaxAge; i < Ages.Length; i++)
        {
            _maxAge.SetItemDisabled(i, true);
            _maxAge.SetItemTooltip(i, "Bientôt : cet âge n'est pas encore jouable.\n" + MaxAgeTip(i + 1));
        }
        _maxAge.TooltipText = MaxAgeTip(1);
        return _maxAge;
    }

    /// <summary>
    /// How long a match to each last age lasts from the "debut" start, in minutes: design-age4-galactique.md, section 6.4
    /// (age 1 in 25 to 30 minutes, about 20 more for each of the orbit and the system, 20 to 25 for the galaxy), which the
    /// bot series of the age 3 lots bear out (45 to 60 minutes to the Grand Faisceau). Lot 10b measures them again.
    /// </summary>
    private static readonly string[] Durations = ["25 à 30 min", "45 min à 1 h", "1 h à 1 h 15", "1 h 30 à 1 h 45"];

    /// <summary>
    /// The victories of the age chosen: each gate opens the next map until the last one, which wins, and how long such a
    /// match lasts. Durations and the Segments needed are read from the content.
    /// </summary>
    public static string MaxAgeTip(int age)
    {
        var c = Guide.GuideBook.Content;
        string project = SystemsInfo.Duration(c.Rules.PlanetaryTicks), petal = SystemsInfo.Duration(c.PetalCountdownTicks);
        string duration = $"\nDurée estimée d'une partie jusqu'à cet âge, depuis le départ « Début » : {Durations[Math.Clamp(age, 1, Durations.Length) - 1]}.";
        return "Dernier âge de la partie.\n" + age switch
        {
            1 => $"Âge 1 : la partie se joue sur Terre. Le Projet planétaire, tenu {project}, donne la victoire.\nOn gagne aussi en détruisant le Centre de gouvernement de chaque adversaire.",
            2 => $"Âge 2 : le Projet planétaire ouvre l'orbite, une deuxième carte. Le Premier Pétale, bâti en orbite et tenu {petal}, donne la victoire.\nOn gagne aussi en éliminant chaque adversaire sur toutes ses cartes.",
            3 => "Âge 3 : le Projet planétaire ouvre l'orbite, le Premier Pétale ouvre le système solaire, une troisième carte. "
                + $"Le Grand Faisceau, bâti dans le système une fois {c.GreatBeamSegments} Segments d'essaim debout, puis tenu {SystemsInfo.Duration(c.GreatBeamCountdownTicks)} une fois les adversaires installés, donne la victoire."
                + "\nOn gagne aussi en éliminant chaque adversaire sur toutes ses cartes.",
            _ => "Âge 4 : le Grand Faisceau ouvre le bras galactique, une quatrième carte. Trois victoires :\n"
                + "- la conquête, en éliminant chaque adversaire sur ses quatre cartes ;\n"
                + "- le Type III, en tenant une part des étoiles de la galaxie pendant un décompte ;\n"
                + "- la Transcendance, en bâtissant le Cerveau en couches autour d'une étoile tenue, puis en le gardant pendant un décompte.\n"
                + "Les deux décomptes attendent que chaque adversaire soit installé dans la galaxie.",
        } + duration;
    }

    private static Control Row(string label, Control field)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var l = UiTheme.Label(label, 14, UiTheme.Text);
        l.CustomMinimumSize = new Vector2(118, 0);
        row.AddChild(l);
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(field);
        return row;
    }

    private static OptionButton Choice(IEnumerable<string> items, int selected, int width, Action<int>? changed)
    {
        var o = new OptionButton { CustomMinimumSize = new Vector2(width, 34) };
        foreach (var item in items) o.AddItem(item);
        o.Selected = Math.Max(0, selected);
        if (changed != null) o.ItemSelected += i => changed((int)i);
        return o;
    }

    /// <summary>Sizes too small for the seats are greyed out (and left), and a match without two teams cannot start.</summary>
    private void Refresh()
    {
        // The colours the match will use, from the player's side: they follow the teams.
        var colors = Render.Palette.SeatColors(_seats.Select(s => s.Team).ToList(), 0);
        for (int i = 0; i < _swatches.Count; i++) _swatches[i].Color = colors[i];
        if (_size == null) return;
        int min = MapSizes.MinFor(_seats.Count);
        for (int i = 0; i < Sizes.Length; i++) _size.SetItemDisabled(i, Sizes[i].Size < min);
        if (Sizes[_size.Selected].Size < min) _size.Selected = Array.FindIndex(Sizes, s => s.Size >= min);
        _problem.Text = Problem() ?? "";
        _play.Disabled = _problem.Text.Length > 0;
        bool beyond = _maxAge.Selected + 1 > MatchSetup.FirstAge;
        _maxAge.TooltipText = MaxAgeTip(_maxAge.Selected + 1);
        // Beyond age 1 the Project opens the orbit and an opponent falls only when it has lost every map it holds.
        _planetary.Text = beyond ? "Projet planétaire (ouvre l'orbite)" : "Victoire par le Projet planétaire";
        _planetary.TooltipText = beyond ? "Achever le Projet planétaire au centre spatial ouvre l'orbite : un Dock orbital et deux Cargos." : "Achever le Projet planétaire au centre spatial fait gagner toute l'équipe.";
        _conquest.TooltipText = !beyond ? "Détruire le Centre de gouvernement de chaque adversaire."
            : _maxAge.Selected + 1 > 2 ? "Éliminer chaque adversaire sur toutes ses cartes : son Centre de gouvernement sur Terre, son Dock orbital et sa Forge stellaire."
            : "Éliminer chaque adversaire sur toutes ses cartes : son Centre de gouvernement sur Terre et son Dock orbital.";
    }

    /// <summary>Why this setup cannot start (MatchSetup.Validate, worded for the player), or null.</summary>
    private string? Problem()
    {
        if (_seats.Select(s => s.Team).Distinct().Count() < 2) return "Tous les joueurs sont dans la même équipe : mettez au moins une IA dans une autre équipe.";
        int age = _maxAge.Selected + 1;
        var start = ScenarioCatalog.All[_start.Selected];
        if (start.MinAge > age) return $"Le départ « {start.Name} » demande l'âge maximal {start.MinAge} ou plus.";
        if (start.OrbitOpen && !_planetary.ButtonPressed) return $"Le départ « {start.Name} » ouvre l'orbite par le Projet planétaire : cochez-le.";
        return null;
    }

    private void Launch()
    {
        // "Aléatoire" draws from the seed: a new seed each launch, or the remembered one would give the same type every time.
        if (_map.Choice == null) _seed.Text = NewSeed();
        var options = Options;
        SaveLast(options);
        Start?.Invoke(options);
    }

    // Last match ------------------------------------------------------------------------------------

    private void ResetSeats()
    {
        _seats.Clear();
        _seats.Add(new SeatOptions("usa", 0, null));
        _seats.Add(new SeatOptions("china", 1, BotLevel.Easy));
    }

    private void SaveLast(MatchOptions o)
    {
        if (!RememberLast) return;
        var cfg = new ConfigFile();
        cfg.SetValue("match", "seats", string.Join(";", o.Seats.Select(s => $"{s.Nation}:{s.Team}:{(s.Bot?.ToString() ?? "human")}")));
        cfg.SetValue("match", "seed", o.Seed.ToString());
        cfg.SetValue("match", "size", o.MapSize);
        // The choice, not the type it gave: "Aléatoire" stays "Aléatoire" for the next match.
        cfg.SetValue("match", "map", _map.ChoiceKey);
        cfg.SetValue("match", "stock", (int)o.StartingResources);
        cfg.SetValue("match", "speed", o.Speed);
        cfg.SetValue("match", "planetary", o.PlanetaryVictory);
        cfg.SetValue("match", "fog", !o.RevealMap);
        cfg.SetValue("match", "scenario", o.Scenario);
        cfg.SetValue("match", "max-age", o.MaxAge);
        cfg.Save(SavePath);
    }

    /// <summary>The last launched setup, or a 1v1 against an easy AI. Unreadable entries fall back to the defaults.</summary>
    private void LoadLast()
    {
        var cfg = new ConfigFile();
        bool found = cfg.Load(SavePath) == Error.Ok;
        _seats.Clear();
        foreach (var part in (found ? cfg.GetValue("match", "seats", "").AsString() : "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Split(':');
            if (f.Length != 3 || !Nations.Any(n => n.Key == f[0]) || !int.TryParse(f[1], out int team) || team < 0 || team >= MatchSetup.MaxPlayers) continue;
            BotLevel? bot = f[2] == "human" ? null : Enum.TryParse<BotLevel>(f[2], out var l) && Levels.Any(x => x.Level == l) ? l : BotLevel.Easy;
            if ((_seats.Count == 0) != (bot == null)) continue;
            _seats.Add(new SeatOptions(f[0], team, bot));
        }
        if (_seats.Count < MatchSetup.MinPlayers || _seats.Count > MatchSetup.MaxPlayers) ResetSeats();
        if (!found) return;
        _seed.Text = cfg.GetValue("match", "seed", "1").AsString();
        _size.Selected = Math.Max(0, Array.FindIndex(Sizes, s => s.Size == cfg.GetValue("match", "size", MapSizes.Small).AsInt32()));
        // "type" is the MapType number written before the picker, which had no "Aléatoire".
        int before = cfg.GetValue("match", "type", 0).AsInt32();
        _map.SelectKey(cfg.GetValue("match", "map", Enum.IsDefined((MapType)before) ? MapTypeNames.Key((MapType)before) : "").AsString());
        _stock.Selected = Math.Clamp(cfg.GetValue("match", "stock", 1).AsInt32(), 0, Stocks.Length - 1);
        _speed.Selected = Math.Max(0, Array.FindIndex(Speeds, s => Math.Abs(s.Speed - cfg.GetValue("match", "speed", 1.0).AsDouble()) < 0.01));
        _planetary.ButtonPressed = cfg.GetValue("match", "planetary", true).AsBool();
        _fog.ButtonPressed = cfg.GetValue("match", "fog", true).AsBool();
        string scenario = cfg.GetValue("match", "scenario", ScenarioCatalog.Default).AsString();
        _start.Selected = Math.Max(0, ScenarioCatalog.All.ToList().FindIndex(s => s.Key == scenario && s.MinAge <= ClientMaxAge));
        _start.TooltipText = ScenarioCatalog.All[_start.Selected].Description;
        // An age this build cannot play (a newer build wrote it) falls back to the first one.
        int maxAge = cfg.GetValue("match", "max-age", MatchSetup.FirstAge).AsInt32();
        _maxAge.Selected = maxAge >= MatchSetup.FirstAge && maxAge <= ClientMaxAge ? maxAge - 1 : 0;
    }
}
