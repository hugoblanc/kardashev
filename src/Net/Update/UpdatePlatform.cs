using System;
using System.Collections.Generic;

namespace Kardashev.Net.Update;

/// <summary>
/// The archives of one platform, as tools/export-release.sh makes them, and how to start the game they contain.
/// macOS: Kardashev.app at the root of the zip. Windows: Kardashev.exe, its .pck and its data_Game_windows_x86_64 folder.
/// </summary>
public sealed record UpdatePlatform(string Name, IReadOnlyList<string> Keys, string Executable, bool MacBundle)
{
    public const string MacApp = "Kardashev.app";

    /// <summary>Godot's OS name ("macOS", "Windows") and architecture ("arm64", "x86_64"); null where no archive is made.</summary>
    public static UpdatePlatform? For(string osName, string arch) => (osName, arch) switch
    {
        // The thin archive of the processor first, the universal one (the download page's) when a release has no thin one.
        ("macOS", "arm64" or "x86_64") => new("macOS", ["macos-" + arch, "macos"], MacApp + "/Contents/MacOS/Kardashev", true),
        ("Windows", "x86_64") => new("Windows", ["windows"], "Kardashev.exe", false),
        _ => null,
    };

    /// <summary>
    /// The program and its arguments that start an installed version. macOS: "open -n" starts the application as Finder
    /// would, with its own Dock icon and the focus. Windows: the executable itself.
    /// </summary>
    public (string Program, string[] Args) Launch(string installDir, IEnumerable<string> gameArgs)
    {
        var args = new List<string>();
        if (MacBundle)
        {
            args.AddRange(["-n", System.IO.Path.Combine(installDir, MacApp)]);
            var rest = new List<string>(gameArgs);
            if (rest.Count > 0) { args.Add("--args"); args.AddRange(rest); }
            return ("/usr/bin/open", args.ToArray());
        }
        args.AddRange(gameArgs);
        return (System.IO.Path.Combine(installDir, Executable), args.ToArray());
    }

    /// <summary>The arguments of this launch worth handing to the newer version (what macOS adds on its own is dropped).</summary>
    public static IEnumerable<string> PassedOn(IEnumerable<string> args)
    {
        foreach (var a in args)
            if (!a.StartsWith("-psn_", StringComparison.Ordinal)) yield return a;
    }
}
