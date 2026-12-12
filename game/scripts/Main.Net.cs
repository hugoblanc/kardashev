using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Game;
using Kardashev.Client.Network;
using Kardashev.Net.Discovery;
using Kardashev.Net.Lobby;

namespace Kardashev.Client;

/// <summary>Network matches: --host, --join, --nettest, and swapping the match when a guest reconnects.</summary>
public sealed partial class Main
{
    public const string NetUsage =
        "--host [PORT]            héberge une partie réseau (port 47800 par défaut) et la lance dès que --guests invités sont là (1)\n" +
        "                         réglages : --seed, --map, --size, --nation, --max-age, --scenario, --net-bots N, --level, --coop\n" +
        "--host PORT --net-resume FICHIER  reprend cette sauvegarde réseau d'hôte dès que ses invités sont revenus\n" +
        "--join ADRESSE[:PORT]    rejoint la partie réseau de cette adresse\n" +
        "--join FICHIER.kdsave    reprend sa place dans la partie de cette sauvegarde d'invité (hôte, siège et jeton)\n" +
        "--name NOM               nom montré aux autres joueurs (sinon celui du menu)\n" +
        "--nettest DOSSIER        avec --host ou --join : une IA joue chaque joueur, la partie s'arrête à --nettest-seconds (120)\n" +
        "                         secondes de jeu (après la reprise pour une partie reprise), toutes les machines comparent\n" +
        "                         leur état final et écrivent leur verdict ; l'hôte sauvegarde alors la partie\n" +
        "--nettest-drop-at S      (invité) coupe la connexion à S secondes de jeu puis se reconnecte tout seul\n" +
        "--nettest-quit-at S      (invité) sauvegarde et ferme le jeu à S secondes de jeu, pour le relancer avec --join FICHIER\n" +
        "--net-saves DOSSIER      sauvegardes automatiques réseau dans ce dossier (par défaut celui de --nettest)\n" +
        "--server ADRESSE         serveur de parties en ligne (https par défaut ; http://127.0.0.1:8080 pour un serveur local)\n" +
        "--online-host            comme --host, mais la partie est listée sur le serveur en ligne au lieu du réseau local\n" +
        "                         (avec --nettest DOSSIER, l'identifiant interne de la partie est écrit dans DOSSIER/partie-en-ligne.txt)\n" +
        "--online-join [ID]       rejoint la partie en ligne de cet identifiant, ou la première partie ouverte de cette version\n";

    private bool WantsNetLobby => _args.ContainsKey("host") || _args.ContainsKey("join") || _args.ContainsKey("online-host") || _args.ContainsKey("online-join");
    private NetTestCheck? _netTest;

    /// <summary>
    /// --join, once: after the first match, the menu must not reconnect by itself. A guest's save (.kdsave) gives the
    /// host's address and the seat to take back.
    /// </summary>
    private NetJoinTarget? TakeJoinArg()
    {
        UseTestSaves();
        if (!_args.Remove("join", out var address)) return null;
        if (!address.EndsWith(".kdsave", StringComparison.OrdinalIgnoreCase))
        {
            if (Endpoints.TryParse(address == "true" ? "127.0.0.1" : address, out var host, out int port)) return new NetJoinTarget(new TcpRoute(host, port));
            GD.PushError($"--join {address} : adresse invalide");
            return null;
        }
        var save = LoadNetSave(address);
        if (save == null || NetSaves.Rejoin(save) is not { } r)
        {
            GD.PushError($"--join {address} : pas une sauvegarde d'invité d'une partie réseau");
            if (_args.ContainsKey("nettest")) GetTree().Quit(1);
            return null;
        }
        return new NetJoinTarget(r.Route, (r.Seat, r.Token));
    }

    /// <summary>Test runs never write the player's own network saves: --net-saves, or the --nettest folder.</summary>
    private void UseTestSaves()
    {
        if (_args.TryGetValue("net-saves", out var saves)) NetSaves.Folder = saves;
        else if (_args.TryGetValue("nettest", out var dir)) NetSaves.Folder = dir == "true" ? "nettest" : dir;
    }

    private static Kardashev.Net.Replays.SaveGame? LoadNetSave(string path)
    {
        try { return Kardashev.Net.Replays.SaveGame.Load(path); }
        catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushError($"sauvegarde réseau illisible {path} : {e.Message}");
            return null;
        }
    }

    private (NetHostSettings, int, int, Kardashev.Net.Replays.SaveGame?)? AutoHostArgs()
    {
        UseTestSaves();
        if (!_args.Remove("host", out var port) && !_args.ContainsKey("online-host")) return null;
        port ??= "0";
        Kardashev.Net.Replays.SaveGame? resume = null;
        if (_args.TryGetValue("net-resume", out var resumePath))
        {
            resume = LoadNetSave(resumePath);
            string? problem = resume == null ? "illisible"
                : NetSaves.HostMatch(resume) == null ? "pas une sauvegarde d'hôte d'une partie réseau"
                : Kardashev.Net.ContentFingerprint.Compute(Kardashev.Sim.Content.GameContent.CreateDefault()) != resume.Replay.ContentFingerprint ? "elle vient d'une autre version du jeu"
                : null;
            if (problem != null)
            {
                GD.PushError($"--net-resume {resumePath} : {problem}");
                // A test run fails now, instead of waiting at the menu for its watchdog.
                if (_args.ContainsKey("nettest")) GetTree().Quit(1);
                return null;
            }
        }
        var options = OptionsFromArgs();
        var settings = new NetHostSettings
        {
            Together = _args.ContainsKey("coop"),
            Bots = int.TryParse(_args.GetValueOrDefault("net-bots", "0"), out int bots) ? Math.Clamp(bots, 0, 3) : 0,
            BotLevel = ParseLevel(_args.GetValueOrDefault("level", "easy")),
            HostNation = options.Seats[0].Nation,
            Seed = options.Seed,
            MapSize = _args.ContainsKey("size") ? options.MapSize : Kardashev.Sim.MapSizes.Small,
            MapType = options.MapType,
            RandomMap = options.MapTypeDrawn,
            MaxAge = WithScenarioArg(options).MaxAge,
            Scenario = WithScenarioArg(options).Scenario,
            TickLimit = _args.ContainsKey("nettest") ? NetTestSeconds * Kardashev.Sim.Simulation.TicksPerSecond : 0,
        };
        int guests = int.TryParse(_args.GetValueOrDefault("guests", "1"), out int g) ? Math.Clamp(g, 1, NetHostSettings.MaxGuests) : 1;
        int listen = int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out int p) && p is > 0 and < 65536 ? p : LanDiscovery.DefaultGamePort;
        return (settings, guests, listen, resume);
    }

    /// <summary>--server, --online-host and --online-join, once: after the first match the menu acts no more by itself.</summary>
    private NetOnlineArgs? OnlineArgs()
    {
        bool host = _args.Remove("online-host");
        bool join = _args.Remove("online-join", out var room);
        _args.TryGetValue("server", out var server);
        if (server == null && !host && !join) return null;
        string? file = host && _args.TryGetValue("nettest", out var dir) ? System.IO.Path.Combine(System.IO.Path.GetFullPath(dir == "true" ? "nettest" : dir), "partie-en-ligne.txt") : null;
        return new NetOnlineArgs(server, host, join ? (room == "true" ? "" : room) : null, file);
    }

    private int NetTestSeconds => int.TryParse(_args.GetValueOrDefault("nettest-seconds", "120"), out int s) ? Math.Max(10, s) : 120;

    /// <summary>A network match from the menu (or --host / --join): the lobby is done, the match starts now.</summary>
    private void StartNetMatch(NetLaunch launch, IReadOnlyList<BotLevel?> levels)
    {
        double speed = _args.TryGetValue("fast", out var fast) ? (fast == "true" ? 4 : double.Parse(fast, CultureInfo.InvariantCulture)) : 1.0;
        bool autoplay = _args.ContainsKey("nettest") || _args.ContainsKey("autoplay");
        var match = new MatchScene { Name = "Match" };
        MatchOptions options;
        try
        {
            options = launch.ToOptions(levels, speed) with
            {
                Autoplay = autoplay,
                Director = autoplay,
                RevealMap = _args.ContainsKey("reveal"),
            };
            match.Setup(options);
        }
        catch (Exception e) when (e is System.IO.IOException or ArgumentException or InvalidOperationException)
        {
            // A match this machine cannot play (history that does not rebuild the host's state, seat without a
            // player): back to the menu with the reason, the connection closed.
            match.Free();
            launch.Lobby.Transport.Dispose();
            GD.PushError($"partie réseau impossible : {e}");
            ShowMenu();
            if (_current is Ui.MainMenu menu) menu.ResumeFailed("Partie réseau impossible : " + e.Message);
            return;
        }
        GD.Print($"partie réseau : siège {launch.Lobby.LocalSeat}, joueur {options.LocalPlayer}, tick {match.Sim.Tick}, pays {string.Join(" ", launch.Lobby.Match.Setup.Players.Select(p => p.Nation))}" +
                 (launch.Lobby.Resume != null ? $" (historique rejoué en {match.RestoreTime.TotalMilliseconds:0} ms)" : ""));
        Swap(match);
        match.Exit += () => CallDeferred(MethodName.ShowMenu);
        match.LoadRequested += LoadQuickSaveLater;
        match.Net!.Rejoined += result => Callable.From(() => StartNetMatch(launch with { Lobby = result }, levels)).CallDeferred();
        if (launch.Lobby.Resume != null)
        {
            int seconds = match.Sim.Tick / Kardashev.Sim.Simulation.TicksPerSecond;
            match.Hud.ShowMessage($"Partie reprise à {seconds / 60}:{seconds % 60:00}");
        }
        if (_args.TryGetValue("nettest", out var dir) && _netTest == null)
        {
            _netTest = new NetTestCheck(this, dir == "true" ? "nettest" : dir,
                _args.TryGetValue("nettest-drop-at", out var drop) ? double.Parse(drop, CultureInfo.InvariantCulture) : -1,
                _args.TryGetValue("nettest-quit-at", out var quit) ? double.Parse(quit, CultureInfo.InvariantCulture) : -1) { Name = "NetTest" };
            AddChild(_netTest);
        }
    }
}
