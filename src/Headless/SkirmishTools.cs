using Kardashev.Sim;

namespace Kardashev.Headless;

/// <summary>
/// Entry point of the skirmish AI, balance and performance tools of the headless runner.
///   --bots easy,hard [--seed N --minutes M --size S]  one commented match (basic, easy, normal, hard; 2 to 4 players)
///   --bots easy,hard --games G                        G matches on seeds N..N+G-1, one line each, then totals
///   --series easy,normal,hard --games G               every pairing of the levels, G seeds each, sides alternated
///   --bench [--budget B]                              combat bench at equal cost, counters, siege times
///   --bench-solar                                     the solar system's fleet at equal price: fights and break-even ratios (decision 64)
///   --bench-tiers                                     the army tiers (M8): mirror fights, fights at equal price, counters
///   --bench-galaxy                                    the galaxy's fleet at equal price, over the eight phases of target acquisition (lot 6b of age 4)
///   --defense                                         a base with Tourelles and sheltered workers under the first wave of a Normal bot, with and without artillery
///   --fight "tank 3-10 infantry 21"                   one fight per count of the first unit (add "noswap" or "swap" for one side only)
///   --perf [--seed N --minutes M]                     tick cost: 4 Hard bots free for all (2 then 8 beyond age 1, and 8 on three maps at age 3, on four at age 4), a 4 x 120 population brawl, two full maps
///   --perf-pop [2,4,8] [--pop N] [--maps galaxy] [--portals 6]   tick cost of N population per player (the cap by default) on the Earth, the orbit, the system and the galaxy (or only the --maps given), with that many Portals each in the galaxy
///   --nations usa,usa                                 nations (default usa,china repeated; nations have different bonuses), turned over the seats: from one seed to the next (--bots), every other game (--series)
///   --peaceful                                        skirmish bots never attack: long matches that show the economy once the map runs dry
/// Every mode follows --max-age and --scenario (see Program).
/// </summary>
internal static class SkirmishTools
{
    public static bool Handles(Dictionary<string, string> opts) =>
        opts.ContainsKey("bots") || opts.ContainsKey("series") || opts.ContainsKey("bench") || opts.ContainsKey("bench-solar") || opts.ContainsKey("bench-tiers") || opts.ContainsKey("bench-galaxy") || opts.ContainsKey("defense") || opts.ContainsKey("fight") || opts.ContainsKey("perf") || opts.ContainsKey("perf-pop");

    public static void Run(Dictionary<string, string> opts)
    {
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "45"));
        int size = int.Parse(opts.GetValueOrDefault("size", "96"));
        int games = int.Parse(opts.GetValueOrDefault("games", "1"));
        var bots = opts.GetValueOrDefault("bots", "normal,normal").Split(',');
        if (opts.TryGetValue("nations", out var nations)) MatchRunner.Nations = MatchRunner.ParseNations(nations);
        MatchRunner.Peaceful = opts.ContainsKey("peaceful");
        if (opts.TryGetValue("fight", out var fightSpec)) { BenchMode.Sweep(fightSpec); return; }
        if (opts.ContainsKey("bench-solar")) { SolarBench.Run(); return; }
        if (opts.ContainsKey("bench-tiers")) { TierBench.Run(); return; }
        if (opts.ContainsKey("bench-galaxy")) { SolarBench.RunGalaxy(); return; }
        if (opts.ContainsKey("defense")) { DefenseBench.Run(int.Parse(opts.GetValueOrDefault("army", "50"))); return; }
        if (opts.ContainsKey("bench")) { BenchMode.Run(int.Parse(opts.GetValueOrDefault("budget", "1500"))); return; }
        if (opts.TryGetValue("perf-pop", out var seats)) { PopulationBench.Run(seed, seats, opts.TryGetValue("pop", out var pop) ? int.Parse(pop) : null, opts.GetValueOrDefault("maps"),
            opts.TryGetValue("portals", out var portals) ? int.Parse(portals) : 6); return; }
        if (opts.ContainsKey("perf")) { PerfMode.Run(seed, minutes, Enum.Parse<MapType>(opts.GetValueOrDefault("map", "continent"), ignoreCase: true)); return; }
        if (opts.TryGetValue("series", out var levels)) { SeriesMode.Run(levels.Split(','), seed, games, minutes, size); return; }

        if (games == 1)
        {
            var r = MatchRunner.Run(seed, minutes, size, bots, MatchRunner.PrintStatus);
            SeriesMode.PrintMatch(r);
            if (r.MapNames.Length > 3 && r.WinningTeam < 0) Console.WriteLine(GalaxyReport.CapNotice(minutes));
            Console.WriteLine($"perf: {r.AvgTickMs:0.000} ms/tick avg, worst {r.WorstTickMs:0.00} ms, ticks > 5 ms: {r.SlowTicks}, peak entities {r.PeakEntities}");
            return;
        }
        var results = SeriesMode.RunMany(Enumerable.Range(0, games).Select(g => (seed + (ulong)g, bots, g)).ToList(), minutes, size);
        foreach (var r in results) SeriesMode.PrintMatch(r);
        var wins = new int[bots.Length];
        int draws = 0;
        foreach (var r in results) if (r.WinningTeam >= 0) wins[r.WinningTeam]++; else draws++;
        Console.WriteLine($"wins {string.Join(" ", wins.Select((w, i) => $"p{i}({bots[i]})={w}"))} draws={draws} " +
                          $"avg duration {results.Average(r => r.Ticks) / Simulation.TicksPerSecond / 60:0.0} min");
        // The nations turn over the seats from one seed to the next; the seats only compare when they all play the same level.
        if (bots.Distinct().Count() == 1) { SeatReport.PrintHeader(); SeatReport.Print("toutes", results); }
        Console.WriteLine();
        SeriesMode.PrintSystems(bots.Distinct(), results);
        Console.WriteLine();
        SeriesMode.PrintArmies(bots.Distinct(), results);
        Console.WriteLine();
        SeriesMode.PrintMaterials(bots.Distinct(), results);
        if (!SystemReport.HasSystem(results)) return;
        Console.WriteLine();
        SystemReport.PrintLevels(bots.Distinct(), results);
        Console.WriteLine();
        WonderReport.Print(results);
        Console.WriteLine();
        SystemReport.PrintCurtain(results);
        if (!GalaxyReport.HasGalaxy(results)) return;
        Console.WriteLine();
        GalaxyReport.PrintLevels(bots.Distinct(), results);
        Console.WriteLine();
        GalaxyReport.PrintCap(results, minutes);
    }
}
