using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Kardashev.Net.Update;

/// <summary>install.json, written last into an installed version's folder: the folder is complete only with it.</summary>
public sealed record InstalledVersion(long Build, string Version, string Platform, string Sha256);

/// <summary>
/// The versions installed by the updater, out of the application the player downloaded (which is never modified: on
/// macOS that would break its signature, and a quarantined app runs from a read-only copy). One folder per build under
/// the root: the archive of the release unpacked as is. The application the player opens finds the newest one at
/// launch and hands over to it (<see cref="FindNewer"/>).
/// </summary>
public sealed class UpdateStore(string root)
{
    public const string InstallFile = "install.json";
    private const string StagingPrefix = ".staging-";
    /// <summary>A zip that unpacks to more than this, or into more files, is not one of ours.</summary>
    private const long MaxUnpackedBytes = 4L << 30;
    private const int MaxEntries = 20_000;

    public string Root { get; } = root;

    /// <summary>
    /// Unpacks an archive already checked against the signed manifest into the folder of its build, and returns that
    /// folder. Unpacked aside then moved: a folder with its build's name is always complete.
    /// </summary>
    public string Install(string archive, UpdateManifest manifest, UpdateDownload download, UpdatePlatform platform)
    {
        Directory.CreateDirectory(Root);
        string final = Path.Combine(Root, manifest.Build.ToString(CultureInfo.InvariantCulture));
        if (Read(final, platform) != null) return final;
        string staging = Path.Combine(Root, StagingPrefix + manifest.Build + "-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Unpack(archive, staging);
            string exe = Path.Combine(staging, platform.Executable);
            if (!File.Exists(exe)) throw new UpdateException("archive sans le programme du jeu : refusée");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(exe, File.GetUnixFileMode(exe) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
            var installed = new InstalledVersion(manifest.Build, manifest.Version, platform.Name, download.Sha256);
            File.WriteAllBytes(Path.Combine(staging, InstallFile), JsonSerializer.SerializeToUtf8Bytes(installed, UpdateJson.Default.InstalledVersion));
            if (Directory.Exists(final)) Directory.Delete(final, recursive: true);
            Directory.Move(staging, final);
            return final;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new UpdateException("installation impossible : " + e.Message);
        }
        finally
        {
            TryDelete(staging);
        }
    }

    /// <summary>The newest complete version of this platform strictly newer than <paramref name="build"/>: its folder, or null.</summary>
    public (string Dir, InstalledVersion Version)? FindNewer(long build, UpdatePlatform platform)
    {
        if (!Directory.Exists(Root)) return null;
        (string, InstalledVersion)? best = null;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            if (!long.TryParse(Path.GetFileName(dir), NumberStyles.None, CultureInfo.InvariantCulture, out long b) || b <= build) continue;
            if (best is { } kept && kept.Item2.Build >= b) continue;
            if (Read(dir, platform) is { } v && v.Build == b && FailedStarts(dir) < MaxFailedStarts) best = (dir, v);
        }
        return best;
    }

    /// <summary>
    /// A version handed over to this many times without ever reaching its menu is skipped: a broken update must not
    /// lock the player out of the game (the application they downloaded starts instead).
    /// </summary>
    public const int MaxFailedStarts = 3;
    private const string StartsFile = "starts";

    /// <summary>Counted by the version that hands over, just before it does.</summary>
    public static void CountStart(string dir)
    {
        try { File.WriteAllText(Path.Combine(dir, StartsFile), (FailedStarts(dir) + 1).ToString(CultureInfo.InvariantCulture)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Called by an installed version once its menu has been on screen a few seconds: it starts fine.</summary>
    public static void MarkHealthy(string dir)
    {
        try { File.Delete(Path.Combine(dir, StartsFile)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static int FailedStarts(string dir)
    {
        try { return int.TryParse(File.ReadAllText(Path.Combine(dir, StartsFile)), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
    }

    /// <summary>The folder of the installed version this executable belongs to, or null when it is not one of the store's.</summary>
    public string? DirOf(string executable)
    {
        string root = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        string exe = Path.GetFullPath(executable);
        if (!exe.StartsWith(root, StringComparison.Ordinal)) return null;
        string first = exe[root.Length..].Split(Path.DirectorySeparatorChar)[0];
        return long.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? Path.Combine(Root, first) : null;
    }

    /// <summary>
    /// Removes the versions older than the one running and the unpacking leftovers. A folder still in use (Windows) is
    /// left for a later launch.
    /// </summary>
    public void RemoveOlderThan(long build)
    {
        if (!Directory.Exists(Root)) return;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            string name = Path.GetFileName(dir);
            bool old = long.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out long b) && b < build;
            bool leftover = name.StartsWith(StagingPrefix, StringComparison.Ordinal) && Directory.GetLastWriteTimeUtc(dir) < DateTime.UtcNow.AddHours(-1);
            if (old || leftover) TryDelete(dir);
        }
    }

    private static InstalledVersion? Read(string dir, UpdatePlatform platform)
    {
        try
        {
            string file = Path.Combine(dir, InstallFile);
            if (!File.Exists(file) || !File.Exists(Path.Combine(dir, platform.Executable))) return null;
            var v = JsonSerializer.Deserialize(File.ReadAllBytes(file), UpdateJson.Default.InstalledVersion);
            return v != null && v.Platform == platform.Name ? v : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>
    /// Unzips into <paramref name="dir"/>, refusing what an archive of ours never has: paths out of the folder, links,
    /// and sizes or counts out of proportion. Keeps the Unix permission bits (the executables), never setuid.
    /// </summary>
    public static void Unpack(string archive, string dir)
    {
        Directory.CreateDirectory(dir);
        string rootFull = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count > MaxEntries) throw new UpdateException("archive anormale (trop de fichiers) : refusée");
        if (zip.Entries.Sum(e => e.Length) > MaxUnpackedBytes) throw new UpdateException("archive anormale (trop grande une fois ouverte) : refusée");
        foreach (var entry in zip.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            if (name.Length == 0 || name.StartsWith('/') || name.Contains(':') || name.Split('/').Any(part => part == ".."))
                throw new UpdateException($"chemin interdit dans l'archive ({name}) : refusée");
            int mode = (entry.ExternalAttributes >> 16) & 0xFFFF;
            if ((mode & 0xF000) == 0xA000) throw new UpdateException($"lien dans l'archive ({name}) : refusée");
            string target = Path.GetFullPath(Path.Combine(dir, name));
            if (!target.StartsWith(rootFull, StringComparison.Ordinal)) throw new UpdateException($"chemin hors du dossier ({name}) : refusée");
            if (name.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: false);
            if (!OperatingSystem.IsWindows())
            {
                // Read and write for the player, execute where the archive says so; never setuid, setgid or sticky.
                var perms = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
                if ((mode & 0x49) != 0) perms |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
                File.SetUnixFileMode(target, perms);
            }
        }
    }

    private static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
