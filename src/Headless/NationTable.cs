using Kardashev.Bots;
using Kardashev.Bots.Balance;
using Kardashev.Sim;

namespace Kardashev.Headless;

/// <summary>
/// --nation-table veryeasy,easy,normal,hard: the civilisations' balance. Every pair of nations at each level, both sides
/// played by the same level, each seed played once with each nation at each seat; a table per level, then each nation's record over all of them.
/// --nations picks the nations (all of the content by default), --games the games per pair and level (20: ten seeds, each nation once at each seat).
/// --nation-check KEY: what a civilisation's agent runs before handing it in (tools/check-nation.sh): the bench of each of
/// its unique units, then its games against every other nation at the four levels; exit code 1 if a rule fails.
/// --nation-bench KEY: the bench alone, in a few seconds, to tune a unit.
/// --start-age N (2 to 4): the matches start at that age (ScenarioCatalog.ForAge) and end with it; seeds of their own.
/// --points: a match still running at the time limit is decided on points (NationBalance.Adjudicate); always at age 4.
/// </summary>
internal static class NationTable
{
    private const double Threshold = NationBalance.Threshold;

    public static bool Handles(Dictionary<string, string> opts) =>
        opts.ContainsKey("nation-table") || opts.ContainsKey("nation-check") || opts.ContainsKey("nation-bench");

    public static void Run(Dictionary<string, string> opts)
    {
        if (opts.TryGetValue("nation-bench", out var benched))
        {
            if (!Bench(benched)) Environment.ExitCode = 1;
            return;
        }
        string? focus = opts.GetValueOrDefault("nation-check");
        if (focus != null && !Bench(focus)) Environment.ExitCode = 1;
        string spec = opts.GetValueOrDefault("nation-table", "true");
        var levelNames = spec == "true" ? ["veryeasy", "easy", "normal", "hard"] : spec.Split(',');
        var levels = levelNames.Select(n => BotLevels.TryParse(n, out var l) ? l : throw new ArgumentException($"niveau inconnu : {n}")).ToArray();
        var nations = opts.TryGetValue("nations", out var csv) ? MatchRunner.ParseNations(csv).Distinct().ToArray()
            : Kardashev.Sim.Content.GameContent.CreateDefault().Nations.All.Select(n => n.Key).ToArray();
        if (nations.Length < 2) throw new ArgumentException("--nation-table demande au moins deux nations");
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int games = int.Parse(opts.GetValueOrDefault("games", "20"));
        int startAge = int.Parse(opts.GetValueOrDefault("start-age", "1"));
        // Age 4: 40 min, as the tables were measured before lot 7b; since, the bots end nearly every match in the galaxy before.
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", startAge >= 4 ? "40" : "45"));
        int size = int.Parse(opts.GetValueOrDefault("size", "96"));
        bool onPoints = opts.ContainsKey("points") || startAge >= 4;

        Console.WriteLine($"== Équilibre des nations : chaque paire {games} parties par niveau, même niveau des deux côtés, sièges alternés, {minutes} min max, carte {size}" +
                          (startAge > Kardashev.Sim.MatchSetup.FirstAge ? $", départ à l'âge {startAge} ({Kardashev.Sim.Scenarios.ScenarioCatalog.ForAge(startAge).Key}), âge maximal {startAge}" : "") +
                          (onPoints ? $", aux points à la limite (gagner {NationBalance.PointsMarginPercent} % de la base de départ de plus que l'autre)" : ""));
        var all = new List<NationDuel>();
        foreach (var level in levels)
        {
            var duels = NationBalance.RoundRobin(nations, level, seed, games, minutes, size, focus, startAge, onPoints);
            all.AddRange(duels);
            Console.WriteLine();
            Console.WriteLine($"-- {BotLevels.Name(level)} : victoires de la ligne contre la colonne (sur les parties décidées)");
            PrintMatrix(nations, duels);
            PrintRecords(nations, duels);
        }
        if (levels.Length > 1)
        {
            Console.WriteLine();
            Console.WriteLine("-- Tous niveaux");
            PrintRecords(nations, all);
        }
        if (focus != null && NationBalance.Records(nations, all).First(r => r.Nation == focus) is { } mine)
        {
            bool ok = !NationBalance.IsImbalanced(mine);
            Console.WriteLine($"NATION-CHECK {focus} parties : {(ok ? "OK" : "ÉCHEC")} ({mine.Wins} / {mine.Decided}, {mine.Rate:P0}, {mine.Sigma:0.0} σ, attendu entre {1 - Threshold:P0} et {Threshold:P0} ou à moins de {NationBalance.Sigmas} écarts types)");
            if (!ok) Environment.ExitCode = 1;
        }
        PrintVictoryKinds(nations, all);
        var durations = all.Select(d => d.Ticks / (double)Simulation.TicksPerSecond / 60).ToList();
        Console.WriteLine();
        int capped = all.Count(d => d.Ticks >= minutes * 60 * Simulation.TicksPerSecond);
        Console.WriteLine($"{all.Count} parties, {all.Count(d => d.Winner == 0)} nulles, durée moyenne {durations.Average():0.0} min, " +
                          $"{capped} arrêtées à la limite de {minutes} min" + (onPoints ? $" dont {all.Count(d => d.OnPoints)} décidées aux points" : ""));
    }

    /// <summary>How each nation's victories came (conquest, the Petal, the Grand Faisceau...): which lever a gap calls for.</summary>
    private static void PrintVictoryKinds(IReadOnlyList<string> nations, IReadOnlyList<NationDuel> duels)
    {
        var kinds = duels.Where(d => d.Winner != 0).Select(VictoryLabel).Distinct().OrderBy(k => k).ToList();
        if (kinds.Count == 0) return;
        Console.WriteLine();
        Console.WriteLine("-- Victoires par type (tous niveaux)");
        Console.WriteLine($"{"nation",-13}" + string.Concat(kinds.Select(k => $"{k,12}")));
        foreach (var n in nations)
        {
            var won = duels.Where(d => d.Winner != 0 && (d.Winner == 1 ? d.NationA : d.NationB) == n).ToList();
            Console.WriteLine($"{n,-13}" + string.Concat(kinds.Select(k => $"{won.Count(d => VictoryLabel(d) == k),12}")));
        }
    }

    private static string VictoryLabel(NationDuel d) => d.OnPoints ? "aux points" : d.Victory switch
    {
        VictoryKind.Conquest => "conquête",
        VictoryKind.Planetary => "planétaire",
        VictoryKind.Petal => "Pétale",
        VictoryKind.GreatBeam => "Faisceau",
        VictoryKind.TypeIII => "type III",
        VictoryKind.Transcendence => "transcend.",
        _ => "autre",
    };

    /// <summary>The bench of each unique unit of the nation (NationUnitBench), printed; false if one rule fails.</summary>
    private static bool Bench(string nation)
    {
        var content = Kardashev.Sim.Content.GameContent.CreateDefault();
        if (!content.Nations.Contains(nation)) throw new ArgumentException($"nation inconnue : {nation}");
        bool ok = true;
        Console.WriteLine($"== Banc des unités propres de {nation} : à coût égal ({NationUnitBench.Budget}), valeur adverse battue par unité de valeur");
        foreach (var nu in content.Nations[nation].UniqueUnits)
        {
            var unit = content.Units[nu.Unit];
            Console.WriteLine();
            Console.WriteLine($"-- {unit.Name} ({unit.Key}), famille {unit.BaseUnit}, {(nu.Replaces ? "remplace" : "s'ajoute")} à {nu.Building}");
            var lines = NationUnitBench.Lines(content, unit);
            if (lines == null) { Console.WriteLine("   banc pas encore disponible hors de la Terre : à mesurer à la main (--bench-solar, --bench-galaxy)"); continue; }
            Console.WriteLine("   adversaire       rôle      elle bat   il bat   verdict");
            foreach (var l in lines)
            {
                Console.WriteLine($"   {l.Opponent,-16} {l.Role,-8} {l.Ratio,8:0.00} {l.Reverse,8:0.00}   {(l.Pass ? "ok" : "ÉCHEC")} {l.Rule}");
                ok &= l.Pass;
            }
        }
        Console.WriteLine($"NATION-CHECK {nation} banc : {(ok ? "OK" : "ÉCHEC")}");
        return ok;
    }

    private static void PrintMatrix(string[] nations, List<NationDuel> duels)
    {
        Console.WriteLine("            " + string.Concat(nations.Select(n => $"{n,10}")));
        foreach (var row in nations)
        {
            var cells = nations.Select(col =>
            {
                if (col == row) return $"{"-",10}";
                var pair = duels.Where(d => d.NationA == row && d.NationB == col || d.NationA == col && d.NationB == row).ToList();
                int won = pair.Count(d => d.Winner != 0 && (d.Winner > 0 ? d.NationA : d.NationB) == row);
                return $"{$"{won}/{pair.Count(d => d.Winner != 0)}",10}";
            });
            Console.WriteLine($"{row,-12}" + string.Concat(cells));
        }
    }

    private static void PrintRecords(string[] nations, List<NationDuel> duels)
    {
        Console.WriteLine("nation       victoires / décidées  nulles   taux   écart au hasard");
        foreach (var r in NationBalance.Records(nations, duels))
        {
            string flag = NationBalance.IsImbalanced(r) ? "   DÉSÉQUILIBRE" : r.Rate > Threshold ? $"   AU-DESSUS DE {Threshold:P0}" : r.Sigma > 2.5 ? "   ÉCART" : "";
            Console.WriteLine($"{r.Nation,-12} {r.Wins,6} / {r.Decided,-8}      {r.Draws,4}   {r.Rate,5:P0}   {r.Sigma,4:0.0} σ{flag}");
        }
    }
}
