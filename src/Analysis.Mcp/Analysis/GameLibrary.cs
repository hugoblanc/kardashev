using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kardashev.Analysis;

/// <summary>An archived match: its id (the file name without extension), its file, and when it was last written.</summary>
public sealed record GameFile(string Id, string Path, long Size, DateTime WrittenUtc);

/// <summary>
/// The folder where the game archives every solo match (game/scripts/Game/MatchArchive.cs): written when the match ends
/// or when the player leaves it, never while it is played. The tools only ever open a file of this folder, named by its
/// id: no path given to a tool can reach another file.
/// </summary>
public sealed partial class GameLibrary
{
    public const string LatestId = "derniere-partie";
    public const string Extension = ".kdsave";
    /// <summary>The biggest archive accepted: real ones weigh 150 to 300 KB, and replaying 16 MB of empty frames already takes 200 MB of memory.</summary>
    public const long MaxFileBytes = 16L * 1024 * 1024;

    public string Folder { get; }

    public GameLibrary(string folder) => Folder = System.IO.Path.GetFullPath(folder);

    /// <summary>
    /// The replays folder of the game, as Godot places user:// for a project named "Kardashev" without a custom user dir
    /// (game/project.godot).
    /// </summary>
    public static string DefaultFolder()
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string root = OperatingSystem.IsWindows()
            ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Godot")
            : OperatingSystem.IsMacOS()
                ? System.IO.Path.Combine(user, "Library", "Application Support", "Godot")
                : System.IO.Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } xdg ? xdg : System.IO.Path.Combine(user, ".local", "share"), "godot");
        return System.IO.Path.Combine(root, "app_userdata", "Kardashev", "replays");
    }

    // The two names the game writes: "derniere-partie" and "partie-2026-12-11_20-32-23" (MatchArchive.DatedName).
    [GeneratedRegex(@"^(derniere-partie|partie-[0-9]{4}-[0-9]{2}-[0-9]{2}_[0-9]{2}-[0-9]{2}-[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    /// <summary>The dated matches, newest first. The latest match is also a dated file: "derniere-partie" is only an alias.</summary>
    public IReadOnlyList<GameFile> List()
    {
        if (!Directory.Exists(Folder)) return [];
        var games = new List<GameFile>();
        foreach (var path in Directory.EnumerateFiles(Folder, "partie-*" + Extension, SearchOption.TopDirectoryOnly))
        {
            string id = System.IO.Path.GetFileNameWithoutExtension(path);
            if (IdPattern().IsMatch(id) && Regular(path) is { } info) games.Add(new GameFile(id, path, info.Length, info.LastWriteTimeUtc));
        }
        return games.OrderByDescending(g => g.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The file of a match id, or an exception with a French message for the player. Only the ids the game writes are
    /// accepted, so no separator, "..", drive or absolute path can get through; links and oversized files are refused too.
    /// </summary>
    public GameFile Resolve(string? id)
    {
        id = string.IsNullOrWhiteSpace(id) || id.Trim() is "derniere" or "dernière" ? LatestId : id.Trim();
        if (id.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) id = id[..^Extension.Length];
        if (!IdPattern().IsMatch(id))
            throw new AnalysisException($"« {Clip(id)} » n'est pas un identifiant de partie. Les identifiants viennent de list_games, par exemple « partie-2026-12-11_20-32-23 » ou « derniere-partie ».");
        string path = System.IO.Path.Combine(Folder, id + Extension);
        var info = Regular(path) ?? throw new AnalysisException($"Aucune partie « {id} » dans {Folder}. list_games donne les parties disponibles.");
        if (info.Length > MaxFileBytes)
            throw new AnalysisException($"La partie « {id} » dépasse les {MaxFileBytes / (1024 * 1024)} Mo acceptés : ce n'est pas une sauvegarde du jeu.");
        var file = new GameFile(id, path, info.Length, info.LastWriteTimeUtc);
        return id == LatestId ? DatedCopy(file) ?? file : file;
    }

    /// <summary>
    /// The dated file the latest match is a copy of (MatchArchive writes both), so that it is told by its date and replayed
    /// once whichever name is asked.
    /// </summary>
    private GameFile? DatedCopy(GameFile latest)
    {
        var newest = List().FirstOrDefault();
        if (newest == null || newest.Size != latest.Size) return null;
        try
        {
            return File.ReadAllBytes(newest.Path).AsSpan().SequenceEqual(File.ReadAllBytes(latest.Path)) ? newest : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>The file, if it is a plain file of the folder: never a symbolic link or another reparse point.</summary>
    private static FileInfo? Regular(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0 || info.LinkTarget != null) return null;
        return info;
    }

    private static string Clip(string text) => text.Length <= 60 ? text : text[..60] + "…";
}

/// <summary>A refusal meant for the player, in French: the tools return its message as is.</summary>
public sealed class AnalysisException(string message, Exception? inner = null) : Exception(message, inner);
