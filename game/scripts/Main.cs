using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Client.Ui;

namespace Kardashev.Client;

/// <summary>
/// Entry point: switches between the main menu and a match, and reads the command-line options
/// used to check the game without a human (see <see cref="Usage"/>).
/// </summary>
public sealed partial class Main : Node
{
    public const string Usage =
        "--autostart              lance directement une partie (graine 1)\n" +
        "--seed N                 graine de carte\n" +
        "--nation CLÉ             pays du joueur (usa, china, france...)\n" +
        "--level easy|normal|hard|basic  niveau de l'IA adverse (easy par défaut, comme le menu)\n" +
        "--teams 2v2|1v1v1v1|...  équipes (le joueur est le premier siège ; défaut 1v1)\n" +
        "--players N              chacun pour soi à N joueurs (2 à 8)\n" +
        "--map continent|lakes|highlands|desert|tundra|jungle|savanna|archipelago|pangaea|random  type de carte (random : tiré de la graine)\n" +
        "--size small|medium|large|huge   taille de carte (défaut : la plus petite qui convient)\n" +
        "--menu home|setup|cartes|settings|guide|multijoueur|heberger|rejoindre|regarder  page du menu affichée au lancement (captures ; cartes : grille des types, --map pour un choix)\n" +
        "--teamcheck DOSSIER      partie à 4 (2 contre 2, --teams pour changer) : vérifie alliés, minicarte, HUD, fin, et capture\n" +
        "--autoplay               un bot joue aussi le joueur humain\n" +
        "--fast [X]               accélère la simulation (x8 par défaut)\n" +
        "--reveal                 désactive le brouillard de guerre\n" +
        "--screenshot F.png       capture la fenêtre puis quitte\n" +
        "--frames N               ... après N images\n" +
        "--sim-seconds S          ... après S secondes de jeu simulées\n" +
        "--fight                  ... puis attend un combat visible et le cadre (avec --autoplay)\n" +
        "--zoom D                 distance de la caméra\n" +
        "--selftest F.png         joue les contrôles par événements simulés, vérifie, capture et quitte\n" +
        "--foe-resigns-at S       les adversaires abandonnent à S secondes de jeu (teste l'écran de fin)\n" +
        "--profiles A,B           posture éthique des bots, joueur puis adversaire (balanced, virtuous, predator)\n" +
        "--endcheck DOSSIER       partie automatique accélérée jusqu'à la fin (abandon de l'IA à 18 min) :\n" +
        "                         capture l'alerte et le détail du climat, chaque onglet de l'écran de fin et la carte\n" +
        "--max-age N              âge maximal de la partie : 1 (le Projet planétaire gagne), 2 (il ouvre l'orbite, le Pétale gagne)\n" +
        "                         ou 3 (le Pétale ouvre le système solaire, le Grand Faisceau gagne)\n" +
        "--scenario NOM           point de départ : debut, eco, militaire, spatial, fin-age1, orbite (âge 2), systeme (âge 3) (voir ScenarioCatalog)\n" +
        "--start-age N            âge de départ (menu « Âge de départ ») : 1 à 4, le départ de cet âge (orbite, systeme, galaxie)\n" +
        "--theatre CARTE          carte affichée au départ : ground, orbit (vraie partie d'âge 2, départ « orbite » sauf --scenario),\n" +
        "                         orbit-test (bac à sable : la vraie orbite et des flottes), solar (bac à sable : la Terre, l'orbite\n" +
        "                         et le système solaire, des vaisseaux d'essai), galaxy (bac à sable : les quatre cartes, la vraie\n" +
        "                         galaxie ouverte à chacun, --players 2 à 8), test (bac à sable : une carte de test) ;\n" +
        "                         onglets ou F6 pour changer de carte\n" +
        "--load FICHIER|rapide    reprend une partie sauvegardée (rapide = la sauvegarde F5)\n" +
        "--rich                   les deux joueurs démarrent avec 20 000 de chaque ressource (tests ; implicite avec --selftest, qui retire aussi l'IA adverse)\n" +
        "--gallery CLÉ|all|lineup planche de modèles 3D (avec --screenshot : horloge fixe, image reproductible) ; personnages : closeup:CLÉ, nations[:rôle], reel[:rôle]\n" +
        "--anim                   ... chaque pose du modèle à quatre instants de son cycle\n" +
        "--perf S [--perf-from T] mesure le temps par image pendant S secondes, à partir de T secondes de jeu (30)\n" +
        "  --perf-units N          avec --theatre test : deux armées de N unités se battent sur la Terre pendant la mesure\n" +
        "  --perf-mix RÔLE         avec --perf-units : des armées d'un seul rôle (infantry, worker) ; --perf-models old : la figurine ; --perf-lod off : tout animé\n" +
        "  --perf-select [alt]     avec --perf-units : la première armée est sélectionnée (alt : toutes ses portées affichées)\n" +
        "--workercheck DOSSIER    cinq ouvriers envoyés sur un arbre : captures de la forêt et du dépôt\n" +
        "--combatcheck DOSSIER    combat (bac à sable) : postures, obus et zone d'impact dans un vrai combat, captures et contrôles\n" +
        "--rulescheck DOSSIER     règles génériques des civilisations (bac à sable) : camouflage, régénération, réparation ; captures et contrôles\n" +
        "--unitcheck DOSSIER      deux armées de toutes les unités au sol se battent (bac à sable) : captures, chaque nouvelle unité agit\n" +
        "--readcheck DOSSIER      lisibilité du combat (bac à sable) : cercles de portée, fiche d'unité, infobulle, cible, combat chargé ; captures et contrôles\n" +
        "--guidecheck DOSSIER     guide « Comment jouer » et briefing joués depuis le menu : vérifie et capture chaque page\n" +
        "--galaxyshots DOSSIER    captures du plateau de la galaxie (bac à sable, --players, --seed) : arrivée, à demi explorée, révélée\n" +
        "--guideshots DOSSIER     vues de l'orbite sans HUD pour le guide (avec --theatre orbit --autoplay --fast 12 --reveal)\n" +
        NetUsage +
        WatchUsage +
        UpdateUsage +
        Prototypes.Space.SpaceProto.Usage;

    private readonly Dictionary<string, string> _args = new();
    private Node? _current;
    private MatchScene? _match;
    private int _frames;
    private string? _screenshot;
    private int _shotFrames = -1;
    private double _shotSimSeconds = -1;
    private int _settleFrames = -1;

    public override void _Ready()
    {
        ParseArgs();
        if (StartUpdates()) return;
        GetWindow().Title = WindowTitle;
        GetWindow().MinSize = new Vector2I(1280, 720);
        if (_args.ContainsKey("help")) GD.Print(Usage);
        // Test and automated runs keep the defaults: a player's settings must not change captures or the self-test,
        // nor put an agent's run in full screen.
        if (!IsAutomated)
        {
            Settings.GameSettings.Load();
            Settings.GameSettings.ApplyDisplay(GetWindow());
        }
        Audio.AudioSettings.Persist = !IsTestRun;
        // Automated runs and games launched by agents (tools/lock.sh) leave no replay among the player's matches; the
        // self-test points the archive elsewhere to check it.
        if (IsAutomated || OS.GetEnvironment("KARDASHEV_NO_REPLAY") == "1") Game.MatchArchive.Folder = null;
        AddChild(new Audio.AudioManager { Name = "Audio" });
        if (IsAutomated && !BackgroundRun.Disabled) BackgroundRun.Apply(GetWindow());
        _screenshot = _args.GetValueOrDefault("screenshot");
        if (_args.TryGetValue("frames", out var f)) _shotFrames = int.Parse(f);
        if (_args.TryGetValue("sim-seconds", out var s)) _shotSimSeconds = double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        if (_screenshot != null && _shotFrames < 0 && _shotSimSeconds < 0) _shotFrames = 120;

        if (_args.TryGetValue("proto", out var proto)) ShowProto(proto);
        else if (_args.TryGetValue("gallery", out var gallery)) ShowGallery(gallery);
        else if (WantsNetLobby) ShowMenu();
        else if (WantsWatch) StartMatch(WatchOptionsFromArgs());
        else if (_args.TryGetValue("load", out var load)) LoadSave(load == "rapide" || load == "true" ? QuickSave.QuickPath : load);
        else if (_args.ContainsKey("autostart") || _args.ContainsKey("autoplay") || _args.ContainsKey("selftest") || _args.ContainsKey("endcheck") || _args.ContainsKey("teamcheck") || _args.ContainsKey("workercheck") || _args.ContainsKey("unitcheck") || _args.ContainsKey("readcheck") || _args.ContainsKey("combatcheck") || _args.ContainsKey("rulescheck") || _args.ContainsKey("guideshots") || _args.ContainsKey("galaxyshots") || _args.ContainsKey("theatre"))
            StartMatch(OptionsFromArgs());
        else ShowMenu();
        if (_args.TryGetValue("guidecheck", out var guideDir)) AddChild(new GuideCheck(this, guideDir == "true" ? "guidecheck" : guideDir));
    }

    public MainMenu? Menu => _current as MainMenu;
    public MatchScene? Match => _match;

    /// <summary>--guidecheck: back to the menu between its matches, as "Retour au menu" does.</summary>
    internal void ShowMenuForCheck() => ShowMenu();

    /// <summary>Automated runs keep the window size they were given instead of the player's display settings.</summary>
    private bool IsTestRun => _args.ContainsKey("screenshot") || _args.ContainsKey("selftest") || _args.ContainsKey("endcheck")
        || _args.ContainsKey("teamcheck") || _args.ContainsKey("gallery") || _args.ContainsKey("guideshots") || _args.ContainsKey("guidecheck")
        || _args.ContainsKey("nettest") || _args.ContainsKey("galaxyshots") || _args.ContainsKey("watchcheck") || _args.ContainsKey("updatecheck") || _args.ContainsKey("styleshots") || _args.ContainsKey("rigshots")
        // Godot consumes --resolution itself: it is not in OS.GetCmdlineArgs.
        || System.Environment.GetCommandLineArgs().Contains("--resolution");

    /// <summary>Runs launched by a script or an agent, not by a player: they stay silent and off the main screen.</summary>
    private bool IsAutomated => IsTestRun || _args.ContainsKey("workercheck") || _args.ContainsKey("unitcheck") || _args.ContainsKey("readcheck") || _args.ContainsKey("combatcheck") || _args.ContainsKey("rulescheck") || _args.ContainsKey("autoplay")
        || _args.ContainsKey("fight") || _args.ContainsKey("sim-seconds") || _args.ContainsKey("frames")
        // A watched match launched by an agent (tools/godot.sh sets this): silent, off the main screen, without the player's display settings.
        || _args.ContainsKey("watch") && OS.GetEnvironment("KARDASHEV_NO_REPLAY") == "1";

    private void ParseArgs()
    {
        var all = new List<string>(OS.GetCmdlineArgs());
        all.AddRange(OS.GetCmdlineUserArgs());
        for (int i = 0; i < all.Count; i++)
        {
            if (!all[i].StartsWith("--")) continue;
            string key = all[i][2..];
            int eq = key.IndexOf('=');
            if (eq > 0) { _args[key[..eq]] = key[(eq + 1)..]; continue; }
            _args[key] = i + 1 < all.Count && !all[i + 1].StartsWith("--") ? all[++i] : "true";
        }
    }

    private void ShowMenu()
    {
        Swap(null);
        var page = _args.GetValueOrDefault("menu", "home") switch
        {
            "setup" or "cartes" or "pays" => MainMenu.Page.Setup, "settings" => MainMenu.Page.Settings,
            "multijoueur" or "heberger" or "rejoindre" or "en-ligne" => MainMenu.Page.Multiplayer, "regarder" => MainMenu.Page.Watch, _ => MainMenu.Page.Home,
        };
        if (WantsNetLobby) page = MainMenu.Page.Multiplayer;
        var menu = new MainMenu { Name = "Menu", FirstPage = page, ApplyDisplay = !IsTestRun, RememberLast = !IsTestRun,
            AutoHost = AutoHostArgs(), AutoJoin = TakeJoinArg(), Online = OnlineArgs(), PlayerName = _args.GetValueOrDefault("name"), PlayerNation = _args.GetValueOrDefault("nation"),
            MultiplayerFirst = _args.GetValueOrDefault("menu") switch { "heberger" => Ui.MultiplayerPanel.Page.Host, "rejoindre" => Ui.MultiplayerPanel.Page.Join, "en-ligne" => Ui.MultiplayerPanel.Page.Online, _ => Ui.MultiplayerPanel.Page.Choice },
            InitialSeats = _args.ContainsKey("teams") || _args.ContainsKey("players") ? OptionsFromArgs().Seats : null,
            CanResume = !IsTestRun && System.IO.File.Exists(QuickSave.QuickPath) };
        menu.StartMatch += StartFromMenu;
        menu.Resume += () => LoadSave(QuickSave.QuickPath);
        menu.StartNet += (launch, levels) => Callable.From(() => StartNetMatch(launch, levels)).CallDeferred();
        AddChild(menu);
        _current = menu;
        if (_args.GetValueOrDefault("menu") == "guide" && _args.Remove("menu")) menu.OpenGuide();
        ShowMapPickerArgs(menu);
        Audio.AudioManager.Instance?.Music.PlayMenu();
    }

    /// <summary>"2v2", "1v1v1", or "ffa" / "ffa4" (everyone for themselves); anything else falls back to 1v1 with a warning.</summary>
    private static List<int> ParseTeams(string spec)
    {
        spec = spec.ToLowerInvariant();
        if (spec.StartsWith("ffa"))
            return Enumerable.Range(0, spec.Length > 3 ? ParsePlayerCount(spec[3..]) : 4).ToList();
        var counts = spec.Split('v');
        if (counts.All(c => int.TryParse(c, out int k) && k >= 1) && counts.Sum(int.Parse) is >= 2 and <= 8)
            return counts.SelectMany((count, t) => Enumerable.Repeat(t, int.Parse(count))).ToList();
        GD.PushWarning($"--teams {spec} inconnu (exemples : 1v1, 2v2, 1v1v1, ffa4) : 1v1 utilisé");
        return [0, 1];
    }

    private static int ParsePlayerCount(string value)
    {
        if (int.TryParse(value, out int k) && k is >= 2 and <= 8) return k;
        GD.PushWarning($"nombre de joueurs {value} invalide (2 à 8) : 4 utilisé");
        return 4;
    }

    public override void _ExitTree() => Render.Models.GlbModel.ReleaseTemplates();

    private void ShowGallery(string what)
    {
        GetWindow().Title = $"Kardashev - galerie {what}";
        var gallery = new Render.Gallery.ModelGallery(what == "true" ? "all" : what, _args.ContainsKey("anim"), _screenshot != null) { Name = "Gallery" };
        Swap(gallery);
    }

    private void ShowProto(string which)
    {
        GetWindow().Title = $"Kardashev - maquette {which}";
        if (Prototypes.Space.SpaceProto.Create(which, _args) is { } proto) Swap(proto);
        else
        {
            GD.PushError($"--proto {which} inconnu (space-board)");
            ShowMenu();
        }
    }

    private static Kardashev.Bots.BotLevel ParseLevel(string s)
    {
        // Names only (Enum.TryParse also accepts numbers, so "--level 7" silently gave the Basic bot), French ones too.
        if (Kardashev.Bots.BotLevels.TryParse(s, out var level)) return level;
        GD.PushWarning($"--level {s} inconnu (veryeasy, easy, normal, hard, extreme, basic) : easy");
        return Kardashev.Bots.BotLevel.Easy;
    }

    /// <summary>The match the command line asks for: seat 0 is the player, the others are bots of --level.</summary>
    private MatchOptions OptionsFromArgs()
    {
        string nation = _args.GetValueOrDefault("nation", Ui.NationCatalog.Default);
        // An unknown key would play without bonus, genius nor unit of its own, silently.
        if (!Ui.NationCatalog.Contains(nation))
        {
            GD.PushWarning($"--nation {nation} inconnue ({string.Join(", ", Ui.NationCatalog.All.Select(n => n.Key))}) : {Ui.NationCatalog.Default}");
            nation = Ui.NationCatalog.Default;
        }
        var level = ParseLevel(_args.GetValueOrDefault("level", "easy"));
        string teamSpec = _args.GetValueOrDefault("teams", _args.ContainsKey("teamcheck") ? "2v2" : "1v1");
        var teams = _args.TryGetValue("players", out var n) && !_args.ContainsKey("teams")
            ? Enumerable.Range(0, ParsePlayerCount(n)).ToList()
            : ParseTeams(teamSpec);
        var seats = teams.Select((t, p) => new SeatOptions(Ui.NationCatalog.AtSeat(nation, p), t, p == 0 ? null : level)).ToList();
        ulong seed = ulong.Parse(_args.GetValueOrDefault("seed", "1"));
        bool drawn = _args.GetValueOrDefault("map") == "random";
        var type = drawn ? Ui.MapTypeNames.Draw(seed)
            : System.Enum.TryParse<Kardashev.Sim.MapType>(_args.GetValueOrDefault("map", "continent"), true, out var m) ? m : Kardashev.Sim.MapType.Continent;
        // --theatre orbit is a real age 2 match: at least age 2, and the "orbite" start unless --scenario says otherwise.
        bool orbit = _args.GetValueOrDefault("theatre") == MatchScene.OrbitTheatre;
        return new MatchOptions
        {
            Scenario = orbit ? OrbitScenario : Kardashev.Sim.Scenarios.ScenarioCatalog.Default,
            Seed = seed,
            Seats = seats,
            MapType = type,
            MapTypeDrawn = drawn,
            MaxAge = orbit && !_args.ContainsKey("max-age") ? OrbitAge : MaxAgeArg(),
            MapSize = _args.GetValueOrDefault("size", "") switch
            {
                "medium" => Kardashev.Sim.MapSizes.Medium,
                "large" => Kardashev.Sim.MapSizes.Large,
                "huge" => Kardashev.Sim.MapSizes.Huge,
                "small" => Kardashev.Sim.MapSizes.Small,
                _ => Kardashev.Sim.MapSizes.MinFor(seats.Count),
            },
        };
    }

    /// <summary>The briefing shown while the match loads, until "Démarrer"; null when none is up.</summary>
    public Ui.Guide.BriefingScreen? Briefing { get; private set; }

    /// <summary>
    /// "Lancer la partie": the briefing first (unless "Ne plus afficher"), drawn before the match is built behind it,
    /// then the match waits, frozen, until "Démarrer". Launches from the command line never come this way.
    /// </summary>
    public async void StartFromMenu(MatchOptions chosen)
    {
        if (Briefing != null) return;
        // A watched match has nobody to brief.
        if (!Settings.GameSettings.ShowBriefing || chosen.Watch != null) { StartMatch(chosen); return; }
        var layer = new CanvasLayer { Name = "BriefingLayer", Layer = 20 };
        var briefing = Briefing = new Ui.Guide.BriefingScreen(chosen);
        layer.AddChild(briefing);
        AddChild(layer);
        // Two frames: the briefing is on screen before the match setup takes the main thread.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var match = StartMatch(chosen);
        if (match == null) { layer.QueueFree(); Briefing = null; return; }
        match.Freeze(true);
        briefing.Started += () =>
        {
            if (IsInstanceValid(match)) match.Freeze(false);
            layer.QueueFree();
            Briefing = null;
        };
        briefing.MarkReady();
    }

    /// <summary>Starts a match from the menu or the command line; test flags of the command line apply on top. Null if refused.</summary>
    private MatchScene? StartMatch(MatchOptions chosen)
    {
        bool endcheck = _args.TryGetValue("endcheck", out var endDir);
        bool teamcheck = _args.TryGetValue("teamcheck", out var teamDir);
        double speed = endcheck ? 12 : chosen.Speed;
        if (_args.TryGetValue("fast", out var fast)) speed = fast == "true" ? 8 : double.Parse(fast, System.Globalization.CultureInfo.InvariantCulture);
        bool autoplay = _args.ContainsKey("autoplay") || endcheck || teamcheck || chosen.Watch != null;
        var profiles = _args.GetValueOrDefault("profiles", endcheck ? "predator,virtuous" : "balanced,balanced").Split(',')
            .Select(p => System.Enum.TryParse<Kardashev.Bots.BotProfile>(p, true, out var v) ? v : Kardashev.Bots.BotProfile.Balanced).ToArray();
        if (profiles.Length < 2) profiles = [profiles[0], Kardashev.Bots.BotProfile.Balanced];
        var match = new MatchScene { Name = "Match" };
        chosen = WithScenarioArg(chosen);
        try { chosen.ToSetup().Validate(); }
        catch (System.ArgumentException e)
        {
            GD.PushError($"Partie impossible : {e.Message}");
            ShowMenu();
            return null;
        }
        var options = chosen with
        {
            Speed = speed,
            Autoplay = autoplay,
            RevealMap = chosen.RevealMap || _args.ContainsKey("reveal") || _args.ContainsKey("readcheck") || chosen.Watch != null,
            // A watched match has its own camera, which goes from map to map (WatchDirector).
            Director = autoplay && !teamcheck && chosen.Watch == null,
            HumanBotProfile = profiles[0],
            FoeProfile = profiles[1],
            FoeResignsAt = _args.TryGetValue("foe-resigns-at", out var r) ? double.Parse(r, System.Globalization.CultureInfo.InvariantCulture) : endcheck ? 18 * 60 : -1,
            Rich = _args.ContainsKey("rich") || _args.ContainsKey("selftest"),
            // The unit check plays both armies itself: a bot on the other side would call its army home (lot B, Easy bot).
            PassiveFoe = _args.ContainsKey("selftest") || _args.ContainsKey("unitcheck") || _args.ContainsKey("readcheck") || _args.ContainsKey("combatcheck") || _args.ContainsKey("rulescheck") || _args.ContainsKey("galaxyshots"),
            RulesProbes = _args.ContainsKey("rulescheck"),
            // The unit check needs a sandbox to raise its armies: the one of --theatre test.
            Theatre = _args.ContainsKey("unitcheck") || _args.ContainsKey("readcheck") || _args.ContainsKey("combatcheck") || _args.ContainsKey("rulescheck") ? MatchScene.TestTheatre : _args.ContainsKey("galaxyshots") ? MatchScene.GalaxySandbox : _args.TryGetValue("theatre", out var theatre) ? theatre : chosen.Theatre,
        };
        try { match.Setup(options); }
        catch (UnshowableMatchException e)
        {
            // A map of the match has no board yet (the galaxy): back to the menu with the reason, nothing built.
            match.Free();
            GD.PushError($"Partie impossible : {e.Message}");
            if (IsAutomated)
            {
                // A check (--selftest, --endcheck...) would otherwise wait for its timeout on the menu.
                GD.Print($"AUTOTEST ÉCHEC partie impossible : {e.Message}");
                GetTree().Quit(1);
                return null;
            }
            ShowMenu();
            if (_current is Ui.MainMenu menu) menu.ResumeFailed("Partie impossible : " + e.Message);
            return null;
        }
        Swap(match);
        match.Exit += () => CallDeferred(MethodName.ShowMenu);
        match.LoadRequested += LoadQuickSaveLater;
        if (_args.TryGetValue("zoom", out var z)) match.Camera.SetZoom(float.Parse(z, System.Globalization.CultureInfo.InvariantCulture));
        if (endcheck) match.AddChild(new EndScreenCheck(match, endDir == "true" ? "endcheck" : endDir!));
        if (teamcheck) match.AddChild(new TeamCheck(match, teamDir == "true" ? "teamcheck" : teamDir!));
        if (_args.TryGetValue("workercheck", out var workerDir)) match.AddChild(new WorkerCheck(match, workerDir == "true" ? "workercheck" : workerDir));
        if (_args.TryGetValue("unitcheck", out var unitDir)) match.AddChild(new UnitCheck(match, unitDir == "true" ? "unitcheck" : unitDir));
        if (_args.TryGetValue("combatcheck", out var combatDir)) match.AddChild(new CombatCheck(match, combatDir == "true" ? "combatcheck" : combatDir));
        if (_args.TryGetValue("rulescheck", out var rulesDir)) match.AddChild(new RulesCheck(match, rulesDir == "true" ? "rulescheck" : rulesDir));
        if (_args.TryGetValue("readcheck", out var readDir)) match.AddChild(new ReadabilityCheck(match, readDir == "true" ? "readcheck" : readDir));
        if (_args.TryGetValue("galaxyshots", out var galaxyDir)) match.AddChild(new GalaxyShots(match, galaxyDir == "true" ? "galaxyshots" : galaxyDir));
        if (_args.TryGetValue("guideshots", out var guideDir)) match.AddChild(new GuideShots(match, guideDir == "true" ? "guideshots" : guideDir));
        if (_args.TryGetValue("watchcheck", out var watchDir)) match.AddChild(new WatchCheck(match, watchDir == "true" ? "watchcheck" : watchDir));
        if (_args.TryGetValue("selftest", out var shot)) match.AddChild(new SelfTest(match, shot == "true" ? "selftest.png" : shot));
        return match;
    }

    private void Swap(Node? next)
    {
        _current?.QueueFree();
        _current = next;
        _match = next as MatchScene;
        if (next != null) AddChild(next);
    }

    public override void _Process(double delta)
    {
        _frames++;
        ProbePerf(delta);
        if (_screenshot == null) return;
        if (_settleFrames < 0)
        {
            bool framesOk = _shotFrames < 0 || _frames >= _shotFrames;
            bool simOk = _shotSimSeconds < 0 || (_match != null && _match.Sim.Tick >= _shotSimSeconds * Sim.Simulation.TicksPerSecond) || (_match?.Sim.IsOver ?? false);
            if (!framesOk || !simOk) return;
            // Let the picture settle at normal speed: camera on the action, effects alive.
            if (_match != null && _shotSimSeconds >= 0)
            {
                // --fight: wait (up to two more minutes of game) for a fight to frame.
                bool waitFight = _args.ContainsKey("fight") &&!_match.Sim.IsOver && _match.Sim.Tick < (_shotSimSeconds + 120) * Sim.Simulation.TicksPerSecond;
                if (!_match.SnapDirector() && waitFight) return;
                _match.Driver.Speed = 1;
                _settleFrames = 40;
            }
            else _settleFrames = 0;
        }
        if (_settleFrames-- > 0) return;
        string path = System.IO.Path.GetFullPath(_screenshot);
        var img = NoWindow.Capture(GetViewport(), path);
        var err = img?.SavePng(path) ?? Error.Unavailable;
        if (img != null) GD.Print(err == Error.Ok ? $"capture : {path} ({img.GetWidth()}x{img.GetHeight()}, tick {_match?.Sim.Tick})" : $"échec de la capture : {err}");
        _screenshot = null;
        GetTree().Quit(err == Error.Ok ? 0 : 1);
    }
}
