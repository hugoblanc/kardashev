using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Analysis;

/// <summary>
/// Replays an archived match exactly (same rules, same content, every recorded command) and watches it go: a sample of
/// every player each minute, totals added up each second, and the moments worth telling. Reads the file, writes nothing.
/// </summary>
public static class GameAnalyzer
{
    public static GameAnalysis Analyze(GameFile file, GameContent content, CancellationToken cancel = default)
    {
        var save = Load(file);
        string version = Version(save);
        if (ContentFingerprint.Compute(content) != save.Replay.ContentFingerprint)
            throw new AnalysisException(OtherVersion(file.Id, version, "son contenu (unités, bâtiments, coûts) a changé depuis"));
        if (save.Replay.FinalTick > MaxTicks)
            throw new AnalysisException($"La partie « {file.Id} » dure plus de 6 heures : ce serveur d'analyse ne la rejoue pas.");

        var (sim, watcher) = Replay(file, save, content, version, cancel);
        // An archive is also written when the player leaves for the menu: a quick save may still resume that match, and
        // showing the opponents' armies and stocks then would tell what the fog of war hides.
        if (!sim.IsOver && Seats(save, content).Any(s => s.IsPlayer))
            throw new AnalysisException($"La partie « {file.Id} » a été quittée avant la fin : elle peut encore être reprise, donc ce serveur n'en montre rien. Seules les parties finies (victoire, défaite ou abandon) s'analysent.");

        watcher.Finish();
        return new GameAnalysis
        {
            File = file,
            Seats = Seats(save, content),
            Map = $"{MapName(save.Replay.Setup.MapType)}, {save.Replay.Setup.MapSize} cases de côté, graine {save.Replay.Setup.Seed}",
            MaxAge = save.Replay.Setup.MaxAge,
            Scenario = save.Replay.Setup.Scenario,
            FinalTick = sim.Tick,
            Finished = sim.IsOver,
            WinningTeam = sim.IsOver ? sim.WinningTeam : -1,
            EndTick = watcher.EndTick,
            HowWon = watcher.HowWon,
            ClimateEnd = $"+{sim.ClimateDeg.ToString().Replace('.', ',')} °C",
            Minutes = watcher.Minutes,
            Totals = watcher.Totals,
            Events = watcher.Events(),
            GameVersion = version,
        };
    }

    /// <summary>Six hours of play: a real match ends long before, a forged archive would hold the server for minutes.</summary>
    private const int MaxTicks = 6 * 3600 * Simulation.TicksPerSecond;

    private static (Simulation, MatchWatcher) Replay(GameFile file, SaveGame save, GameContent content, string version, CancellationToken cancel)
    {
        var expected = new Dictionary<int, ulong>();
        foreach (var (tick, hash) in save.Replay.Checkpoints) expected[tick] = hash;
        Simulation sim;
        MatchWatcher watcher;
        try
        {
            sim = Simulation.Create(save.Replay.Setup, content);
            watcher = new MatchWatcher(sim);
            var w = watcher;
            ReplayPlayer.CatchUp(sim, save.Replay, afterStep: (s, commands) =>
            {
                cancel.ThrowIfCancellationRequested();
                // A checkpoint that differs stops the replay at once, not after hours of another match.
                if (expected.TryGetValue(s.Tick, out var hash) && s.ComputeHash() != hash) throw new AnalysisException(Diverged(file.Id, version));
                Watch(file, w, commands);
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is not AnalysisException)
        {
            throw new AnalysisException($"La partie « {file.Id} » n'a pas pu être rejouée : sauvegarde abîmée ou d'une autre version du jeu.", ex);
        }
        // The same rules give the same state, tick for tick: a different final hash means other rules, so wrong figures.
        if (sim.ComputeHash() != save.Replay.FinalHash) throw new AnalysisException(Diverged(file.Id, version));
        return (sim, watcher);
    }

    /// <summary>A fault of the analysis itself, not of the file: told as such, and written to the server log.</summary>
    private static void Watch(GameFile file, MatchWatcher watcher, IReadOnlyList<Command> commands)
    {
        try { watcher.AfterStep(commands); }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"kardashev-analyse : erreur d'analyse sur {file.Id} : {ex}");
            throw new AnalysisException($"L'analyse de la partie « {file.Id} » a échoué sur une erreur du serveur d'analyse, pas de la sauvegarde.", ex);
        }
    }

    private static string Diverged(string id, string version) =>
        version == SimBuild.Current
            ? $"La partie « {id} » vient de cette version du jeu mais ne se rejoue pas comme elle a été jouée : la sauvegarde est abîmée."
            : OtherVersion(id, version, "ses règles ont changé depuis : la rejouer donnerait une autre partie");

    private static string OtherVersion(string id, string version, string why) =>
        $"La partie « {id} » vient d'une autre version du jeu{(version.Length > 0 ? $" ({version})" : "")} que ce serveur d'analyse ({SimBuild.Current}) : {why}. " +
        "Installez le serveur d'analyse de la même version que le jeu, puis rejouez une partie.";

    // The file may come from anyone (a friend's match): only a well-formed version string is ever repeated.
    private static string Version(SaveGame save) =>
        save.Options.TryGetValue("version", out var v) && v.Length is > 0 and <= 40 && v.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+') ? v : "";

    /// <summary>Reads the whole file (it is small, see <see cref="GameLibrary.MaxFileBytes"/>) without locking it: the game may write it meanwhile.</summary>
    internal static SaveGame Load(GameFile file)
    {
        byte[] bytes;
        try
        {
            using var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > GameLibrary.MaxFileBytes) throw new AnalysisException($"La partie « {file.Id} » est trop grosse pour être une sauvegarde du jeu.");
            bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (IOException ex) { throw new AnalysisException($"La partie « {file.Id} » n'a pas pu être lue (fichier ouvert ailleurs ou disque inaccessible).", ex); }
        catch (UnauthorizedAccessException ex) { throw new AnalysisException($"La partie « {file.Id} » n'a pas pu être lue : accès refusé.", ex); }
        try
        {
            return SaveGame.Read(new MemoryStream(bytes, writable: false));
        }
        catch (InvalidDataException ex)
        {
            throw new AnalysisException($"La partie « {file.Id} » ne se lit pas : {ex.Message} Elle est abîmée, ou vient d'une version du jeu trop différente de ce serveur d'analyse ({SimBuild.Current}).", ex);
        }
    }

    internal static IReadOnlyList<SeatInfo> Seats(SaveGame save, GameContent content)
    {
        // "levels" holds one entry per seat, "human" for the player (game/scripts/Game/MatchScene.Save.cs, SaveOptions).
        var levels = save.Options.TryGetValue("levels", out var l) ? l.Split(',') : [];
        // Watched, or played by an AI on the player's seat (autoplay): nobody there is "you".
        bool watched = save.Options.TryGetValue("watch", out var w) && w == bool.TrueString
                       || save.Options.TryGetValue("autoplay", out var a) && a == bool.TrueString;
        var seats = new List<SeatInfo>();
        for (int i = 0; i < save.Replay.Setup.Players.Count; i++)
        {
            var p = save.Replay.Setup.Players[i];
            string level = i < levels.Length ? levels[i] : i == 0 ? "human" : "";
            bool player = level == "human" && !watched;
            string control = player ? "vous" : Enum.TryParse<BotLevel>(level, out var b) && Enum.IsDefined(b) ? $"IA {BotLevels.Name(b)}" : "IA";
            // Never the raw text of the file: it may come from anyone.
            string nation = content.Nations.Contains(p.Nation) ? content.Nations[p.Nation].Name : "nation inconnue";
            seats.Add(new SeatInfo(i, nation, p.Team, player, control));
        }
        return seats;
    }

    // The names of the menu (game/scripts/Ui/MapTypeNames.cs, which this project cannot reference: it needs Godot).
    internal static string MapName(MapType type) => type switch
    {
        MapType.Continent => "Continent",
        MapType.Lakes => "Lacs",
        MapType.Highlands => "Montagnes et cols",
        MapType.Desert => "Désert",
        MapType.Tundra => "Toundra",
        MapType.Jungle => "Jungle",
        MapType.Savanna => "Savane",
        MapType.Archipelago => "Archipel",
        MapType.Pangaea => "Pangée",
        _ => type.ToString(),
    };
}
