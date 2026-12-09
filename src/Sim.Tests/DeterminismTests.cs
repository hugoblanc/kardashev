using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

public class DeterminismTests
{
    private static (ulong Hash, List<List<Command>> Log) RunBotMatch(ulong seed, int ticks)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed });
        var bots = new IBot[] { new BasicBot(0), new BasicBot(1) };
        var log = new List<List<Command>>();
        for (int t = 0; t < ticks; t++)
        {
            var cmds = bots.SelectMany(b => b.Think(sim)).ToList();
            log.Add(cmds);
            sim.Step(cmds);
        }
        return (sim.ComputeHash(), log);
    }

    [Fact]
    public void Same_seed_and_commands_give_the_same_state()
    {
        var a = RunBotMatch(42, 20 * 60 * 6);
        var b = RunBotMatch(42, 20 * 60 * 6);
        Assert.Equal(a.Hash, b.Hash);
    }

    [Fact]
    public void Different_seeds_give_different_states()
    {
        Assert.NotEqual(RunBotMatch(1, 200).Hash, RunBotMatch(2, 200).Hash);
    }

    /// <summary>
    /// A replay is the seed plus the command log, serialized as bytes (what the network sends).
    /// Replaying it on a fresh simulation, without bots, must reach the same hash.
    /// </summary>
    [Fact]
    public void Replay_from_serialized_commands_reaches_the_same_hash()
    {
        var (hash, log) = RunBotMatch(9, 20 * 60 * 5);
        var bytes = log.Select(Command.Serialize).ToList();

        var replay = Simulation.Create(new MatchSetup { Seed = 9 });
        foreach (var frame in bytes) replay.Step(Command.Deserialize(frame));

        Assert.Equal(hash, replay.ComputeHash());
    }

    [Fact]
    public void Fixed_point_math_is_exact()
    {
        Assert.Equal(Fix.FromInt(3), Fix.Ratio(3, 2) * Fix.FromInt(2));
        Assert.Equal(Fix.FromInt(5), Fix.Sqrt(Fix.FromInt(25)));
        Assert.Equal(Fix.FromInt(5), new FixVec2(Fix.FromInt(3), Fix.FromInt(4)).Length());
        Assert.Equal(92681, Fix.Sqrt(Fix.FromInt(2)).Raw); // floor(sqrt(2) * 65536)
    }

    /// <summary>
    /// Guard rail: the simulation must not use floating point, System.Random, wall-clock time or
    /// hash-ordered iteration. Any of them can make two machines diverge.
    /// </summary>
    [Fact]
    public void Simulation_source_has_no_nondeterministic_constructs()
    {
        var root = FindRepoRoot();
        var banned = new (string Pattern, string Why)[]
        {
            (@"\b(float|double|decimal)\b", "floating point differs between CPUs"),
            (@"\bMathF?\.", "System.Math uses floating point (use Fix, or System.Math.Min/Max/Abs on integers)"),
            (@"\bnew\s+Random\b|\bSystem\.Random\b", "System.Random is not stable across runtimes"),
            (@"\bDateTime\b|\bStopwatch\b|\bEnvironment\.TickCount", "wall-clock time differs between machines"),
            (@"\bHashSet<|\bDictionary<|\bToHashSet\b|\bToDictionary\b|\.Keys\b|\.Values\b", "hash-ordered iteration (iterate a List; a lookup-only dictionary goes in the allowed list below)"),
            (@"\bforeach\s*\([^)]*\bin\s+(_byId|_byKey|_gatherers|taken)\b", "the allowed dictionaries are for lookups, never iteration"),
            (@"\b(_byId|_byKey|_gatherers|taken)\.(Select|Where|First|Last|Any|All|Sum|Aggregate|OrderBy|ToList|ToArray|GetEnumerator)\b", "the allowed dictionaries are for lookups, never iteration"),
            (@"\bParallel\.|\bTask\b|\basync\b|\bThread\b|\block\s*\(", "threads change ordering"),
            (@"\.GetHashCode\(", "string hash codes are randomized per process"),
            (@"\bToLower\b|\bToUpper\b|\bstring\.Compare\b|\bCurrentCulture\b|\bEnvironment\.", "depends on the machine's culture or environment"),
            (@"^\s*(private |internal |public |protected )?static\s+(?!readonly\b|class\b|partial\b)[\w<>\[\],.? ]+\s+\w+\s*(=(?![=>])|;)",
             "mutable static state is shared between matches (use readonly, or an instance field)"),
        };
        var allowed = new Regex(@"ToDoubleForDisplay|System\.Math\.(Min|Max|Abs)\(|Raw / \(double\)OneRaw|override int GetHashCode|" +
                                @"Dictionary<int, Entity> _byId = new|Dictionary<string, int> _byKey = new|Dictionary<int, int> _gatherers = new|" +
                                @"taken = new HashSet<\(int, int\)>|HashSet<\(int, int\)> taken\b");
        var violations = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src", "Sim"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = Regex.Replace(lines[i], @"//.*$|/// .*$", "");
                if (allowed.IsMatch(line)) continue;
                foreach (var (pattern, why) in banned)
                    if (Regex.IsMatch(line, pattern))
                        violations.Add($"{Path.GetFileName(file)}:{i + 1}: {why}: {lines[i].Trim()}");
            }
        }
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Kardashev.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
