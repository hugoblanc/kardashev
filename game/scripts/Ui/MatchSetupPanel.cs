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
    /// <summary>The formation buttons with their teams by seat: the one matching the seats is shown pressed.</summary>
    private readonly List<(Button Button, int[] Teams)> _presets = new();
    private VBoxContainer _seatRows = null!;
    private Button _addAi = null!;
    private OptionButton _size = null!, _stock = null!, _speed = null!, _start = null!, _maxAge = null!;
    private SeedField _seed = null!;
    private MapPicker _map = null!;
    private CheckBox _planetary = null!, _fog = null!, _conquest = null!;
    private Label _problem = null!;
    /// <summary>What the player's nation is, under the seats: its play, bonus, genius and own units.</summary>
    private Label _nationInfo = null!;
    private Button _play = null!;

    public override void _Ready()
    {
        Theme = MenuStyle.Theme;
        CustomMinimumSize = new Vector2(1440, 0);

        var col = MenuStyle.Column(20);
        AddChild(col);
        col.AddChild(MenuStyle.Title("Nouvelle partie"));

        // Who plays, where, under which rules: three columns read left to right.
        var columns = MenuStyle.Bar(26);
        col.AddChild(columns);
        columns.AddChild(PlayersColumn());
        columns.AddChild(new VSeparator());
        columns.AddChild(MapColumn());
        columns.AddChild(new VSeparator());
        columns.AddChild(RulesColumn());

        var footer = MenuStyle.Bar(24);
        col.AddChild(footer);
        var back = MenuStyle.Back();
        back.Name = "Back";
        back.Pressed += () => Back?.Invoke();
        footer.AddChild(back);
        // Why the match cannot start, beside the button it greys.
        _problem = MenuStyle.Text("", 15, MenuStyle.Warning, MenuStyle.StrongFont);
        _problem.HorizontalAlignment = HorizontalAlignment.Right;
        _problem.VerticalAlignment = VerticalAlignment.Center;
        _problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _problem.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(_problem);
        _play = MenuStyle.Primary(new Button { Text = "Lancer la partie", CustomMinimumSize = new Vector2(300, 56) });
        _play.Pressed += Launch;
        footer.AddChild(_play);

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

    private ulong Seed => _seed.Value;

    /// <summary>The map type picker (client checks).</summary>
    public MapPicker Map => _map;

    // Players -----------------------------------------------------------------------------------

    private Control PlayersColumn()
    {
        var col = MenuStyle.Column(10, 600);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var head = MenuStyle.Bar(10);
        col.AddChild(head);
        var heading = MenuStyle.Heading("Joueurs");
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(heading);
        var presets = MenuStyle.Bar(8);
        head.AddChild(presets);
        presets.AddChild(Preset("1 contre 1", [0, 1]));
        presets.AddChild(Preset("2 contre 2", [0, 0, 1, 1]));
        presets.AddChild(Preset("Chacun pour soi à 4", [0, 1, 2, 3]));
        _seatRows = MenuStyle.Column(6);
        col.AddChild(_seatRows);
        _addAi = new Button { Text = "+ Ajouter une IA", CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _addAi.Pressed += () =>
        {
            if (_seats.Count >= MatchSetup.MaxPlayers) return;
            int team = Enumerable.Range(0, MatchSetup.MaxPlayers).First(t => _seats.All(s => s.Team != t));
            _seats.Add(new SeatOptions(NextNation(), team, _seats.LastOrDefault(s => s.Bot != null)?.Bot ?? BotLevel.Easy));
            RebuildSeats();
        };
        col.AddChild(_addAi);
        _nationInfo = MenuStyle.Text("", 15, MenuStyle.Chalk);
        _nationInfo.Name = "NationInfo";
        _nationInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _nationInfo.CustomMinimumSize = new Vector2(560, 0);
        col.AddChild(_nationInfo);
        return col;
    }

    private Button Preset(string label, int[] teams)
    {
        // A toggle so that its pressed look says which formation is set; Refresh keeps it in step with the seats.
        var b = new Button { Text = label, CustomMinimumSize = new Vector2(0, 36), ToggleMode = true };
        b.AddThemeFontSizeOverride("font_size", 15);
        _presets.Add((b, teams));
        b.Pressed += () =>
        {
            var level = _seats.FirstOrDefault(s => s.Bot != null)?.Bot ?? BotLevel.Easy;
            string mine = _seats.Count > 0 ? _seats[0].Nation : NationCatalog.Default;
            _seats.Clear();
            for (int p = 0; p < teams.Length; p++)
                _seats.Add(new SeatOptions(NationCatalog.AtSeat(mine, p), teams[p], p == 0 ? null : level));
            RebuildSeats();
        };
        return b;
    }

    /// <summary>The formation the seats form, by its button's text, or null when no button matches (client checks).</summary>
    public string? Formation => _presets.FirstOrDefault(p => p.Button.ButtonPressed).Button?.Text;

    /// <summary>Presses the button of the formation the seats form, and only it: none when the seats match none.</summary>
    private void ShowFormation()
    {
        var teams = _seats.Select(s => s.Team).ToList();
        foreach (var (button, preset) in _presets) button.SetPressedNoSignal(teams.SequenceEqual(preset));
    }

    /// <summary>The keyboard lands on the formation set (the first one when none is), never on another one.</summary>
    public void FocusFormation() => Callable.From(() =>
    {
        if (IsVisibleInTree() && _presets.Count > 0 && GetNodeOrNull("NationPicker") == null) (_presets.FirstOrDefault(p => p.Button.ButtonPressed).Button ?? _presets[0].Button).GrabFocus();
    }).CallDeferred();

    /// <summary>The next nations of the content around the table, starting from the player's.</summary>
    private string NextNation() => NationCatalog.AtSeat(_seats.Count > 0 ? _seats[0].Nation : NationCatalog.Default, _seats.Count);

    private void RebuildSeats()
    {
        foreach (var c in _seatRows.GetChildren()) { _seatRows.RemoveChild(c); c.QueueFree(); }
        _swatches.Clear();
        var header = MenuStyle.Bar(8);
        foreach (var (text, width) in new[] { ("", 14), ("Joueur", 56), ("Pays", 168), ("Équipe", 112), ("Niveau de l'IA", 140) })
        {
            var l = MenuStyle.Text(text, 15, MenuStyle.Faint, MenuStyle.StrongFont);
            l.CustomMinimumSize = new Vector2(width, 0);
            header.AddChild(l);
        }
        _seatRows.AddChild(header);
        for (int p = 0; p < _seats.Count; p++) _seatRows.AddChild(SeatRow(p));
        _addAi.Disabled = _seats.Count >= MatchSetup.MaxPlayers;
        ShowNation();
        Refresh();
    }

    private void ShowNation()
    {
        if (_nationInfo == null || _seats.Count == 0) return;
        _nationInfo.Text = $"{NationCatalog.Name(_seats[0].Nation)} : {NationCatalog.Describe(_seats[0].Nation)}";
    }

    private Control SeatRow(int p)
    {
        var seat = _seats[p];
        var row = MenuStyle.Bar(8);
        var swatch = new ColorRect { CustomMinimumSize = new Vector2(14, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _swatches.Add(swatch);
        row.AddChild(swatch);
        row.AddChild(MenuStyle.Text(seat.Bot == null ? "Vous" : $"IA {p + 1}", 16, seat.Bot == null ? MenuStyle.Cyan : MenuStyle.Chalk, seat.Bot == null ? MenuStyle.HeadingFont : MenuStyle.StrongFont));
        row.GetChild<Control>(1).CustomMinimumSize = new Vector2(56, 0);

        var nations = NationCatalog.All;
        // The player's own nation opens the choice-of-nation screen, with each nation's sheet; the AIs keep a list.
        if (seat.Bot == null) row.AddChild(NationButton(p));
        else row.AddChild(NationCatalog.Describe(Choice(nations.Select(n => n.Name), Math.Max(0, nations.ToList().FindIndex(n => n.Key == seat.Nation)), 168,
            i => { _seats[p] = _seats[p] with { Nation = nations[i].Key }; ShowNation(); })));
        row.AddChild(Choice(Enumerable.Range(1, MatchSetup.MaxPlayers).Select(t => $"Équipe {t}"), seat.Team, 112,
            i => { _seats[p] = _seats[p] with { Team = i }; Refresh(); }));
        if (seat.Bot is { } level)
        {
            row.AddChild(LevelTooltips.Describe(Choice(Levels.Select(l => l.Name), Array.FindIndex(Levels, l => l.Level == level), 140,
                i => _seats[p] = _seats[p] with { Bot = Levels[i].Level }), BotLevels.Skirmish));
            if (_seats.Count > MatchSetup.MinPlayers)
            {
                var remove = MenuStyle.Back("Retirer");
                remove.CustomMinimumSize = new Vector2(80, 40);
                remove.TooltipText = "Retirer cette IA de la partie";
                remove.Pressed += () => { _seats.RemoveAt(p); RebuildSeats(); };
                row.AddChild(remove);
            }
        }
        return row;
    }

    /// <summary>The player's nation: its emblem and name, opening the choice-of-nation screen.</summary>
    private Button NationButton(int p)
    {
        var b = NationPicker.ChoiceButton(_seats[p].Nation, 168);
        b.Name = "NationButton";
        b.Pressed += () => OpenNationPicker();
        return b;
    }

    /// <summary>
    /// The choice-of-nation screen for the player's seat, on <paramref name="shown"/>'s sheet or the seat's own (--menu pays
    /// --nation KEY); the nation confirmed is the player's.
    /// </summary>
    public NationPicker? OpenNationPicker(string? shown = null)
    {
        int p = _seats.FindIndex(s => s.Bot == null);
        if (p < 0 || GetNodeOrNull<NationPicker>("NationPicker") != null) return null;
        var picker = NationPicker.Open(this, shown ?? _seats[p].Nation, "Votre pays pour cette partie", key =>
        {
            _seats[p] = _seats[p] with { Nation = key };
            RebuildSeats();
        });
        picker.FocusAfter = () => FindChild("NationButton", true, false) as Control;
        return picker;
    }

    // Map and rules -----------------------------------------------------------------------------

    private Control MapColumn()
    {
        var col = MenuStyle.Column(12, MapPicker.PictureSize.X + 20);
        col.AddChild(MenuStyle.Heading("Carte"));
        col.AddChild(_map = new MapPicker());
        _size = Choice(Sizes.Select(s => $"{s.Name} ({s.Size} x {s.Size})"), 0, 0, _ => Refresh());
        col.AddChild(MenuStyle.Row("Taille", _size, 70));
        col.AddChild(SeedField.Row(_seed = new SeedField(), 70));
        return col;
    }

    private Control RulesColumn()
    {
        var col = MenuStyle.Column(12, 300);
        col.AddChild(MenuStyle.Heading("Règles"));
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
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        var conquest = _conquest = Toggle("Victoire par conquête (toujours active)", true, "Détruire le Centre de gouvernement de chaque adversaire.");
        conquest.Disabled = true;
        col.AddChild(conquest);
        _planetary = Toggle("Victoire par le Projet planétaire", true, "Achever le Projet planétaire au centre spatial fait gagner toute l'équipe.");
        _planetary.Toggled += _ => Refresh();
        col.AddChild(_planetary);
        _fog = Toggle("Brouillard de guerre", true, "Décoché : toute la carte est visible dès le départ.");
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

    private static Control Row(string label, Control field) => MenuStyle.Row(label, field, 122);

    private static OptionButton Choice(IEnumerable<string> items, int selected, int width, Action<int>? changed) => MenuStyle.Choice(items, selected, width, changed);

    /// <summary>A rule's check box, wrapping within its column.</summary>
    private static CheckBox Toggle(string text, bool on, string tip)
    {
        var box = MenuStyle.Toggle(text, on, tip);
        box.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.CustomMinimumSize = new Vector2(300, 0);
        return box;
    }

    /// <summary>Sizes too small for the seats are greyed out (and left), and a match without two teams cannot start.</summary>
    private void Refresh()
    {
        // The colours the match will use, from the player's side: they follow the teams.
        var colors = Render.Palette.SeatColors(_seats.Select(s => s.Team).ToList(), 0);
        for (int i = 0; i < _swatches.Count; i++) _swatches[i].Color = colors[i];
        ShowFormation();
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
        // Each match its own map, unless the player typed a seed.
        _seed.Redraw();
        var options = Options;
        SaveLast(options);
        Start?.Invoke(options);
    }

    // Last match ------------------------------------------------------------------------------------

    private void ResetSeats()
    {
        _seats.Clear();
        _seats.Add(new SeatOptions(NationCatalog.AtSeat(NationCatalog.Default, 0), 0, null));
        _seats.Add(new SeatOptions(NationCatalog.AtSeat(NationCatalog.Default, 1), 1, BotLevel.Easy));
    }

    private void SaveLast(MatchOptions o)
    {
        if (!RememberLast) return;
        var cfg = new ConfigFile();
        cfg.SetValue("match", "seats", string.Join(";", o.Seats.Select(s => $"{s.Nation}:{s.Team}:{(s.Bot?.ToString() ?? "human")}")));
        // Only a seed the player typed comes back: "seed", always written before, is no longer read.
        if (_seed.Fixed is { } typed) cfg.SetValue("match", "fixed-seed", typed.ToString());
        cfg.SetValue("match", "last-seed", o.Seed.ToString());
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
            if (f.Length != 3 || !NationCatalog.Contains(f[0]) || !int.TryParse(f[1], out int team) || team < 0 || team >= MatchSetup.MaxPlayers) continue;
            BotLevel? bot = f[2] == "human" ? null : Enum.TryParse<BotLevel>(f[2], out var l) && Levels.Any(x => x.Level == l) ? l : BotLevel.Easy;
            if ((_seats.Count == 0) != (bot == null)) continue;
            _seats.Add(new SeatOptions(f[0], team, bot));
        }
        if (_seats.Count < MatchSetup.MinPlayers || _seats.Count > MatchSetup.MaxPlayers) ResetSeats();
        if (!found) return;
        _seed.Input.Text = cfg.GetValue("match", "fixed-seed", "").AsString();
        if (ulong.TryParse(cfg.GetValue("match", "last-seed", "").AsString(), out var last)) _seed.OfferReplay(last);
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
