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
        "--nation usa|china       pays du joueur\n" +
        "--level easy|normal|hard|basic  niveau de l'IA adverse (easy par défaut, comme le menu)\n" +
        "--autoplay               un bot joue aussi le joueur humain\n" +
        "--fast [X]               accélère la simulation (x8 par défaut)\n" +
        "--reveal                 désactive le brouillard de guerre\n" +
        "--screenshot F.png       capture la fenêtre puis quitte\n" +
        "--frames N               ... après N images\n" +
        "--sim-seconds S          ... après S secondes de jeu simulées\n" +
        "--fight                  ... puis attend un combat visible et le cadre (avec --autoplay)\n" +
        "--zoom D                 distance de la caméra\n" +
        "--selftest F.png         joue les contrôles par événements simulés, vérifie, capture et quitte\n" +
        "--foe-resigns-at S       l'IA abandonne à S secondes de jeu (teste l'écran de fin)\n" +
        "--profiles A,B           posture éthique des bots, joueur puis adversaire (balanced, virtuous, predator)\n" +
        "--endcheck DOSSIER       partie automatique accélérée jusqu'à la fin (abandon de l'IA à 18 min) :\n" +
        "                         capture l'alerte et le détail du climat, chaque onglet de l'écran de fin et la carte\n" +
        "--scenario NOM           point de départ : debut, eco, militaire, spatial, fin-age1 (voir ScenarioCatalog)\n" +
        "--load FICHIER|rapide    reprend une partie sauvegardée (rapide = la sauvegarde F5)\n" +
        "--rich                   les deux joueurs démarrent avec 20 000 de chaque ressource (tests ; implicite avec --selftest, qui retire aussi l'IA adverse)\n" +
        "--gallery CLÉ|all|lineup planche de modèles 3D (avec --screenshot : horloge fixe, image reproductible)\n" +
        "--anim                   ... chaque pose du modèle à quatre instants de son cycle\n" +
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
        GetWindow().Title = "Kardashev";
        GetWindow().MinSize = new Vector2I(1280, 720);
        if (_args.ContainsKey("help")) GD.Print(Usage);
        AddChild(new Audio.AudioManager { Name = "Audio" });
        _screenshot = _args.GetValueOrDefault("screenshot");
        if (_args.TryGetValue("frames", out var f)) _shotFrames = int.Parse(f);
        if (_args.TryGetValue("sim-seconds", out var s)) _shotSimSeconds = double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        if (_screenshot != null && _shotFrames < 0 && _shotSimSeconds < 0) _shotFrames = 120;

        if (_args.TryGetValue("proto", out var proto)) ShowProto(proto);
        else if (_args.TryGetValue("gallery", out var gallery)) ShowGallery(gallery);
        else if (_args.TryGetValue("load", out var load)) LoadSave(load == "rapide" || load == "true" ? QuickSave.QuickPath : load);
        else if (_args.ContainsKey("autostart") || _args.ContainsKey("autoplay") || _args.ContainsKey("selftest") || _args.ContainsKey("endcheck")) StartMatch(_args.GetValueOrDefault("nation", "usa"), ulong.Parse(_args.GetValueOrDefault("seed", "1")), ParseLevel(_args.GetValueOrDefault("level", "easy")));
        else ShowMenu();
    }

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
        var menu = new MainMenu { Name = "Menu" };
        menu.StartSolo += StartMatch;
        AddChild(menu);
        _current = menu;
        Audio.AudioManager.Instance?.Music.PlayMenu();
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
        // Names only: Enum.TryParse also accepts numbers, so "--level 7" silently gave the Basic bot.
        if (System.Enum.GetNames<Kardashev.Bots.BotLevel>().FirstOrDefault(n => n.Equals(s, System.StringComparison.OrdinalIgnoreCase)) is { } name)
            return System.Enum.Parse<Kardashev.Bots.BotLevel>(name);
        GD.PushWarning($"--level {s} inconnu (easy, normal, hard, basic) : easy");
        return Kardashev.Bots.BotLevel.Easy;
    }

    private void StartMatch(string nation, ulong seed, Kardashev.Bots.BotLevel level)
    {
        bool endcheck = _args.TryGetValue("endcheck", out var endDir);
        double speed = endcheck ? 12 : 1;
        if (_args.TryGetValue("fast", out var fast)) speed = fast == "true" ? 8 : double.Parse(fast, System.Globalization.CultureInfo.InvariantCulture);
        bool autoplay = _args.ContainsKey("autoplay") || endcheck;
        var profiles = _args.GetValueOrDefault("profiles", endcheck ? "predator,virtuous" : "balanced,balanced").Split(',')
            .Select(p => System.Enum.TryParse<Kardashev.Bots.BotProfile>(p, true, out var v) ? v : Kardashev.Bots.BotProfile.Balanced).ToArray();
        if (profiles.Length < 2) profiles = [profiles[0], Kardashev.Bots.BotProfile.Balanced];
        var match = new MatchScene { Name = "Match" };
        match.Setup(new MatchOptions
        {
            Seed = seed,
            HumanNation = nation,
            Autoplay = autoplay,
            FoeLevel = level,
            Speed = speed,
            RevealMap = _args.ContainsKey("reveal"),
            Director = autoplay,
            HumanBotProfile = profiles[0],
            FoeProfile = profiles[1],
            FoeResignsAt = _args.TryGetValue("foe-resigns-at", out var r) ? double.Parse(r, System.Globalization.CultureInfo.InvariantCulture) : endcheck ? 18 * 60 : -1,
            Rich = _args.ContainsKey("rich") || _args.ContainsKey("selftest"),
            PassiveFoe = _args.ContainsKey("selftest"),
            Scenario = ScenarioArg(),
        });
        Swap(match);
        match.Exit += () => CallDeferred(MethodName.ShowMenu);
        match.LoadRequested += LoadQuickSaveLater;
        if (_args.TryGetValue("zoom", out var z)) match.Camera.SetZoom(float.Parse(z, System.Globalization.CultureInfo.InvariantCulture));
        if (endcheck) match.AddChild(new EndScreenCheck(match, endDir == "true" ? "endcheck" : endDir!));
        if (_args.TryGetValue("selftest", out var shot)) match.AddChild(new SelfTest(match, shot == "true" ? "selftest.png" : shot));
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
        var img = GetViewport().GetTexture().GetImage();
        string path = System.IO.Path.GetFullPath(_screenshot);
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} ({img.GetWidth()}x{img.GetHeight()}, tick {_match?.Sim.Tick})" : $"échec de la capture : {err}");
        _screenshot = null;
        GetTree().Quit();
    }
}
