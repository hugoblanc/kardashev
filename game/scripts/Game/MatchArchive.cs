using System;
using System.IO;
using System.Linq;
using Godot;
using Kardashev.Net.Replays;

namespace Kardashev.Client.Game;

/// <summary>
/// Every solo match leaves a trace (retours-partie-hugo.md, point 15): at its end and when the player leaves it, the whole
/// match is written as a save in user://replays, read back by <c>dotnet run --project src/Headless -- --inspect FILE</c>.
/// <see cref="LatestName"/> is always the last match; each match also keeps a dated copy, the <see cref="Kept"/> newest.
/// </summary>
public static class MatchArchive
{
    public const string LatestName = "derniere-partie.kdsave";
    public const string DatedPrefix = "partie-";
    public const int Kept = 10;

    /// <summary>Where the replays go; null turns the archive off (automated runs, unless a test points it elsewhere).</summary>
    public static string? Folder { get; set; } = ProjectSettings.GlobalizePath("user://replays");

    /// <summary>The dated name of a match started at <paramref name="started"/>: one file per match, rewritten as it goes on.</summary>
    public static string DatedName(DateTime started) => $"{DatedPrefix}{started:yyyy-MM-dd_HH-mm-ss}.kdsave";

    /// <summary>Watched matches keep their own replays: they never push the player's matches out of the newest ten.</summary>
    public const string WatchedFolder = "spectateur";

    /// <summary>Writes the match as the latest replay and as its dated copy, then drops the oldest dated copies. Null when off.</summary>
    public static string? Write(SaveGame save, DateTime started, bool watched = false)
    {
        if (Folder is not { } folder) return null;
        if (watched) Directory.CreateDirectory(folder = Path.Combine(folder, WatchedFolder));
        string latest = Path.Combine(folder, LatestName);
        save.Save(latest);
        string current = Path.Combine(folder, DatedName(started));
        File.Copy(latest, current, overwrite: true);
        // The dated names sort as their dates: the oldest come first. The match being written is never dropped, even
        // if the clock went back.
        var dated = Directory.GetFiles(folder, DatedPrefix + "*.kdsave").Where(f => Path.GetFileName(f) != Path.GetFileName(current))
            .OrderBy(Path.GetFileName, StringComparer.Ordinal).ToList();
        dated.Add(current);
        foreach (var old in dated.Take(Math.Max(0, dated.Count - Kept))) File.Delete(old);
        return latest;
    }
}
