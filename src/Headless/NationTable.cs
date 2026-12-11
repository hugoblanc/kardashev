using Kardashev.Bots;
using Kardashev.Bots.Balance;
using Kardashev.Sim;

namespace Kardashev.Headless;

/// <summary>
/// --nation-table veryeasy,easy,normal,hard: the civilisations' balance. Every pair of nations at each level, both sides
/// played by the same level, seats swapped each game; a table per level, then each nation's record over all of them.
/// --nations picks the nations (all of the content by default), --games the games per pair and level (20).
/// </summary>
internal static class NationTable
{
    /// <summary>The guard's threshold (NationBalanceTests): a nation above it wins too often.</summary>
    public const double Threshold = 0.60;

    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("nation-table");

    public static void Run(Dictionary<string, string> opts)
    {
        var levelNames = opts["nation-table"] == "true" ? ["veryeasy", "easy", "normal", "hard"] : opts["nation-table"].Split(',');
        var levels = levelNames.Select(n => BotLevels.TryParse(n, out var l) ? l : throw new ArgumentException($"niveau inconnu : {n}")).ToArray();
        var nations = opts.TryGetValue("nations", out var csv) ? MatchRunner.ParseNations(csv).Distinct().ToArray()
            : Kardashev.Sim.Content.GameContent.CreateDefault().Nations.All.Select(n => n.Key).ToArray();
        if (nations.Length < 2) throw new ArgumentException("--nation-table demande au moins deux nations");
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int games = int.Parse(opts.GetValueOrDefault("games", "20"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "45"));
        int size = int.Parse(opts.GetValueOrDefault("size", "96"));

        Console.WriteLine($"== Équilibre des nations : chaque paire {games} parties par niveau, même niveau des deux côtés, sièges alternés, {minutes} min max, carte {size}");
        var all = new List<NationDuel>();
        foreach (var level in levels)
        {
            var duels = NationBalance.RoundRobin(nations, level, seed, games, minutes, size);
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
        var durations = all.Select(d => d.Ticks / (double)Simulation.TicksPerSecond / 60).ToList();
        Console.WriteLine();
        Console.WriteLine($"{all.Count} parties, {all.Count(d => d.Winner == 0)} nulles, durée moyenne {durations.Average():0.0} min");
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
            string flag = r.Rate > Threshold ? $"   AU-DESSUS DE {Threshold:P0}" : r.Sigma > 2.5 ? "   ÉCART" : "";
            Console.WriteLine($"{r.Nation,-12} {r.Wins,6} / {r.Decided,-8}      {r.Draws,4}   {r.Rate,5:P0}   {r.Sigma,4:0.0} σ{flag}");
        }
    }
}
