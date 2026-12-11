using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>
/// --selftest-only age1,age2,age3,age4: runs only the named sections (each age 2 and 3 section restarts its own match, so
/// none depends on another). A filtered run says so in its AUTOTEST line, so it can never pass for a full one.
/// Each section prints its duration and number of checks.
/// </summary>
public sealed partial class SelfTest
{
    public const string Age1 = "age1", Age2 = "age2", Age3 = "age3", Age4 = "age4";
    private static readonly string[] AllSections = { Age1, Age2, Age3, Age4 };

    private readonly HashSet<string> _only = ReadOnly();
    private bool _saved;

    private static HashSet<string> ReadOnly()
    {
        var args = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).ToList();
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            string? value = a.StartsWith("--selftest-only=") ? a["--selftest-only=".Length..]
                : a == "--selftest-only" && i + 1 < args.Count ? args[i + 1] : null;
            if (value == null) continue;
            var set = value.Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries).ToHashSet();
            return set;
        }
        return new HashSet<string>();
    }

    private bool Wants(string section) => _only.Count == 0 || _only.Contains(section);

    private bool Partial => _only.Count > 0;

    private string? _section;
    private ulong _sectionStart;
    private int _sectionChecks;

    /// <summary>
    /// Closes the running section (prints its time) and opens the next; null closes the last one, fails a filter that
    /// ran nothing (an unknown section must not pass as an empty success) and removes the run's own test save.
    /// </summary>
    private void Section(string? name)
    {
        if (name == null)
        {
            var unknown = _only.Where(s => !AllSections.Contains(s)).ToList();
            if (unknown.Count > 0) Check(false, $"--selftest-only : section inconnue {string.Join(", ", unknown)} (attendu : {string.Join(", ", AllSections)})");
            if (_checks == 0) Check(false, "aucun contrôle n'a tourné");
            if (System.IO.Path.GetFileName(QuickSave.QuickPath).StartsWith("selftest-") && System.IO.File.Exists(QuickSave.QuickPath))
                System.IO.File.Delete(QuickSave.QuickPath);
            RemoveTestArchive();
        }
        if (_section != null)
            GD.Print($"SECTION {_section} : {(Time.GetTicksMsec() - _sectionStart) / 1000.0:0.0} s, {_checks - _sectionChecks} contrôles");
        _section = name;
        _sectionStart = Time.GetTicksMsec();
        _sectionChecks = _checks;
    }

    private string PartialNote => Partial ? $" (partiel : {string.Join(",", AllSections.Where(_only.Contains))})" : "";
}
