using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Replays;
using Kardashev.Sim;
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
        string version = save.Options.TryGetValue("version", out var v) ? v : "";
        if (ContentFingerprint.Compute(content) != save.Replay.ContentFingerprint)
            throw new AnalysisException(OtherVersion(file.Id, version, "son contenu (unités, bâtiments, coûts) a changé depuis"));

        Simulation sim;
        var watcher = default(MatchWatcher);
        try
        {
            sim = Simulation.Create(save.Replay.Setup, content);
            watcher = new MatchWatcher(sim);
            ReplayPlayer.CatchUp(sim, save.Replay, afterStep: (s, _) =>
            {
                cancel.ThrowIfCancellationRequested();
                watcher.AfterStep();
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is not AnalysisException)
        {
            throw new AnalysisException($"La partie « {file.Id} » n'a pas pu être rejouée : sauvegarde abîmée ou d'une autre version du jeu.", ex);
        }
        // The same rules give the same state, tick for tick: a different final hash means other rules, so wrong figures.
        if (sim.ComputeHash() != save.Replay.FinalHash)
            throw new AnalysisException(OtherVersion(file.Id, version, "ses règles ont changé depuis : la rejouer donnerait une autre partie"));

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
            ClimateEnd = $"+{sim.ClimateDeg.ToString().Replace('.', ',')} °C",
            Minutes = watcher.Minutes,
            Totals = watcher.Totals,
            Events = watcher.Events(),
            GameVersion = version,
        };
    }

    private static string OtherVersion(string id, string version, string why) =>
        $"La partie « {id} » vient d'une autre version du jeu{(version.Length > 0 ? $" ({version})" : "")} que ce serveur d'analyse ({SimBuild.Current}) : {why}. " +
        "Installez le serveur d'analyse de la même version que le jeu (il est publié avec chaque version), puis rejouez une partie.";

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
        catch (IOException ex) { throw new AnalysisException($"La partie « {file.Id} » n'a pas pu être lue : {ex.Message}", ex); }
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
        bool watched = save.Options.TryGetValue("watch", out var w) && w == bool.TrueString;
        var seats = new List<SeatInfo>();
        for (int i = 0; i < save.Replay.Setup.Players.Count; i++)
        {
            var p = save.Replay.Setup.Players[i];
            string level = i < levels.Length ? levels[i] : i == 0 ? "human" : "";
            bool player = level == "human" && !watched;
            string control = player ? "vous" : Enum.TryParse<BotLevel>(level, out var b) && Enum.IsDefined(b) ? $"IA {BotLevels.Name(b)}" : "IA";
            string nation = content.Nations.Contains(p.Nation) ? content.Nations[p.Nation].Name : p.Nation;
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
