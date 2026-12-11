using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kardashev.Net.Update;

/// <summary>
/// latest.json, published with each release by .github/workflows/release.yml and signed (latest.json.sig): which build
/// is the newest, and for each platform the archive of the whole game, with its sha256 and size.
/// </summary>
public sealed record UpdateManifest
{
    /// <summary>Layout of the manifest and of the installed versions; a game that does not know it sends to the download page.</summary>
    public const int SupportedFormat = 1;

    public int Format { get; init; }
    /// <summary>Increasing build number (commits on main): the only thing compared to decide what is newer.</summary>
    public long Build { get; init; }
    /// <summary>As shown to the player: the release tag ("v2026.12.11-1a3594f").</summary>
    public string Version { get; init; } = "";
    /// <summary>When the build was made (ISO 8601, UTC).</summary>
    public string Date { get; init; } = "";
    public string Commit { get; init; } = "";
    /// <summary>The identity the online list compares: protocol, content fingerprint, simulation build.</summary>
    public int Protocol { get; init; }
    public string Content { get; init; } = "";
    public string SimBuild { get; init; } = "";
    /// <summary>Platform key (<see cref="UpdatePlatform"/>) to its archive.</summary>
    public Dictionary<string, UpdateDownload> Downloads { get; init; } = new();

    /// <summary>Null and the reason when the bytes are not a manifest this game can use.</summary>
    public static UpdateManifest? Parse(ReadOnlySpan<byte> json, out string? error)
    {
        error = null;
        UpdateManifest? m;
        try { m = JsonSerializer.Deserialize(json, UpdateJson.Default.UpdateManifest); }
        catch (JsonException e) { error = "manifeste illisible : " + e.Message; return null; }
        if (m == null || m.Build <= 0 || m.Version.Length is 0 or > 32 || m.Downloads.Count == 0)
        {
            error = "manifeste incomplet";
            return null;
        }
        return m;
    }

    /// <summary>The archive for this machine: the first of its platform keys that the manifest has.</summary>
    public UpdateDownload? DownloadFor(IEnumerable<string> platformKeys)
    {
        foreach (var key in platformKeys)
            if (Downloads.TryGetValue(key, out var d)) return d;
        return null;
    }
}

/// <param name="Name">File name of the archive in the release ("Kardashev-macos.zip").</param>
public sealed record UpdateDownload(string Name, string Url, string Sha256, long Size);

/// <summary>
/// Which build this game is, injected at build time (src/Sim/Version.props): the version shown to players (the release's
/// tag, or "1a3594f-dev" for a build made elsewhere), the increasing build number the updater compares, and the date.
/// </summary>
public sealed record BuildInfo
{
    public long Build { get; init; }
    public string Version { get; init; } = "";
    public string Date { get; init; } = "";

    /// <summary>This game: a release when its build number is set, otherwise a development build that never updates itself.</summary>
    public static BuildInfo Current { get; } = FromAssembly(typeof(Kardashev.Sim.Simulation).Assembly);

    public bool IsRelease => Build > 0;

    private static BuildInfo FromAssembly(System.Reflection.Assembly a)
    {
        string Meta(string key) => System.Linq.Enumerable.FirstOrDefault(
            System.Reflection.CustomAttributeExtensions.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>(a), m => m.Key == key)?.Value ?? "";
        return new BuildInfo
        {
            Build = long.TryParse(Meta("KardashevBuild"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long b) ? b : 0,
            Version = SimBuild.Current,
            Date = Meta("KardashevDate"),
        };
    }

    /// <summary>"11 décembre 2026" from the ISO date, or "" when there is none.</summary>
    public static string FrenchDate(string iso)
    {
        if (!DateTimeOffset.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var d)) return "";
        string[] months = ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre"];
        return $"{d.Day} {months[d.Month - 1]} {d.Year}";
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(UpdateManifest))]
[JsonSerializable(typeof(InstalledVersion))]
public sealed partial class UpdateJson : JsonSerializerContext;
