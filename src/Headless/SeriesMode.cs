using Kardashev.Sim;

namespace Kardashev.Headless;

/// <summary>--series: every pairing of difficulty levels over many seeds, in parallel (one simulation per thread).</summary>
internal static class SeriesMode
{
    public static List<MatchResult> RunMany(List<(ulong Seed, string[] Bots)> matches, int minutes, int size)
    {
        var results = new MatchResult[matches.Count];
        Parallel.For(0, matches.Count, i => results[i] = MatchRunner.Run(matches[i].Seed, minutes, size, matches[i].Bots));
        return results.ToList();
    }

    public static void Run(string[] levels, ulong seed, int games, int minutes, int size)
    {
        var pairings = new List<(string A, string B)>();
        for (int i = 0; i < levels.Length; i++)
            for (int j = i; j < levels.Length; j++) pairings.Add((levels[i], levels[j]));

        // Sides alternate with the seed so that neither level always gets the same corner.
        var matches = new List<(ulong, string[])>();
        foreach (var (a, b) in pairings)
            for (int g = 0; g < games; g++)
                matches.Add((seed + (ulong)g, g % 2 == 0 ? [a, b] : [b, a]));
        var results = RunMany(matches, minutes, size);

        Console.WriteLine($"== Séries : {games} graines par affrontement, {minutes} min max, carte {size}");
        Console.WriteLine("affrontement         victoires A / B / nuls   durée moy. (min)  [min, max]   victoires côté p0");
        int k = 0;
        foreach (var (a, b) in pairings)
        {
            int winA = 0, winB = 0, draws = 0, p0Wins = 0;
            var durations = new List<double>();
            for (int g = 0; g < games; g++, k++)
            {
                var r = results[k];
                bool aIsP0 = g % 2 == 0;
                if (r.WinningTeam < 0) { draws++; continue; }
                durations.Add(r.Ticks / (double)Simulation.TicksPerSecond / 60);
                if (r.WinningTeam == 0) p0Wins++;
                if ((r.WinningTeam == 0) == aIsP0) winA++; else winB++;
            }
            string dur = durations.Count == 0 ? "   -" : $"{durations.Average(),5:0.0}  [{durations.Min():0.0}, {durations.Max():0.0}]";
            Console.WriteLine($"{a,-7} vs {b,-7}     {winA,3} / {winB,3} / {draws,3}          {dur}      {p0Wins}/{games - draws}");
        }

        Console.WriteLine();
        Console.WriteLine("== Jalons moyens par niveau (secondes de jeu ; - = jamais atteint)");
        Console.WriteLine("niveau   20 ouvriers  armée (10 pop)  1er coup sur bâtiment  crédits < 30 (% du temps)  attaques  pic armée  pic ouvriers");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            string Avg(Func<PlayerStats, int> f)
            {
                var v = ps.Select(f).Where(x => x >= 0).ToList();
                return v.Count == 0 ? "  -  " : MatchRunner.Clock((int)v.Average()) + $" ({v.Count}/{ps.Count})";
            }
            double lowCredits = ps.Sum(p => p.LowCreditsSeconds) * 100.0 / Math.Max(1, ps.Sum(p => p.Seconds));
            Console.WriteLine($"{level,-8} {Avg(p => p.Workers20),-12} {Avg(p => p.FirstArmy),-15} {Avg(p => p.FirstBuildingHit),-22} {lowCredits,6:0}%" +
                              $"                   {ps.Average(p => p.Attacks),5:0.0}    {ps.Average(p => p.PeakArmyPop),5:0}     {ps.Average(p => p.PeakWorkers),5:0}");
        }

        Console.WriteLine();
        Console.WriteLine("== Pression ressentie par un adversaire (moyennes par niveau, toutes parties confondues)");
        Console.WriteLine("niveau   1re vague (moy. / plus tôt)  pop par vague  écart entre vagues  vagues avant 15 min  ouvriers à 10 min  armée à 10 min");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            var first = ps.Where(p => p.Waves.Count > 0).Select(p => p.Waves[0].Second).ToList();
            var pops = ps.SelectMany(p => p.Waves).Select(w => w.Pop).ToList();
            var gaps = ps.SelectMany(p => p.Waves.Zip(p.Waves.Skip(1), (a, b) => b.Second - a.Second)).ToList();
            var at10 = ps.Where(p => p.WorkersAt10 >= 0).ToList();
            string firstText = first.Count == 0 ? "-" : $"{MatchRunner.Clock((int)first.Average())} / {MatchRunner.Clock(first.Min())}";
            Console.WriteLine($"{level,-8} {firstText,-28} {(pops.Count == 0 ? 0 : pops.Average()),8:0}      {(gaps.Count == 0 ? "-" : MatchRunner.Clock((int)gaps.Average())),10}" +
                              $"          {ps.Average(p => p.Waves.Count(w => w.Second < 900)),8:0.0}          {(at10.Count == 0 ? 0 : at10.Average(p => p.WorkersAt10)),8:0}        {(at10.Count == 0 ? 0 : at10.Average(p => p.ArmyPopAt10)),8:0}");
        }

        Console.WriteLine();
        Console.WriteLine($"== Perf : {results.Average(r => r.AvgTickMs):0.000} ms/tick en moyenne, pire tick {results.Max(r => r.WorstTickMs):0.00} ms (matchs en parallèle, donc pessimiste)");
        Console.WriteLine();
        Console.WriteLine("== Exemple de partie (première graine de chaque affrontement)");
        k = 0;
        foreach (var _ in pairings) { PrintMatch(results[k]); k += games; }
    }

    public static void PrintMatch(MatchResult r)
    {
        string winner = r.WinningTeam >= 0 ? $"p{r.WinningTeam} ({r.Players[r.WinningTeam].Bot})" : "aucun";
        Console.WriteLine($"graine {r.Seed}: vainqueur {winner} en {MatchRunner.Clock(r.Ticks / Simulation.TicksPerSecond)}, hash={r.Hash:x16}");
        for (int p = 0; p < r.Players.Length; p++)
        {
            var s = r.Players[p];
            Console.WriteLine($"   p{p} {s.Bot,-7} 20 ouvriers {MatchRunner.Clock(s.Workers20)}, armée {MatchRunner.Clock(s.FirstArmy)}, " +
                              $"1er coup sur bâtiment {MatchRunner.Clock(s.FirstBuildingHit)}, attaques {s.Attacks}, pic armée {s.PeakArmyPop} pop, " +
                              $"tués {s.UnitsKilled} perdus {s.UnitsLost}, collecté {s.Gathered}, crédits bas {s.LowCreditsSeconds * 100 / Math.Max(1, s.Seconds)}%");
        }
    }
}
