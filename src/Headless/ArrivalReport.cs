using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Headless;

/// <summary>
/// Who arrives first on the orbit, in the solar system and in the galaxy, and does it win (decision 79, lot E1; lot 8 of plan-technique-age4.md):
///   --arrivals [--games G] [--seed-from S] [--minutes M] [--bots hard,hard] [--scenario spatial --max-age 3] [--peaceful]
///   --arrivals --max-age 4 --scenario systeme        the race to the galaxy through the Grand Faisceau (age 4 matches are capped, see GalaxyReport)
/// (--peaceful: no army on the Earth, so that the race to space decides, not a conquest on the ground)
/// Duels on seeds S (1 by default) to S + G - 1, sides as given. For each map: the minute the first and the second player arrive, the gap
/// between them, and how often the first one wins the match; a player who never arrives counts as never.
/// </summary>
internal static class ArrivalReport
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("arrivals");

    public static void Run(Dictionary<string, string> opts)
    {
        MatchRunner.Peaceful = opts.ContainsKey("peaceful");
        int games = int.Parse(opts.GetValueOrDefault("games", "10")), firstSeed = int.Parse(opts.GetValueOrDefault("seed-from", "1"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "45"));
        var specs = opts.GetValueOrDefault("bots", "hard,hard").Split(',');
        var rows = new List<(string Map, int First, int Second, bool FirstWon, bool Decided)>();
        var waits = new List<int>();
        int undecided = 0;
        var losses = new PlayerStats[] { new(), new() };
        Console.WriteLine($"== arrivées : {games} duels {string.Join(" contre ", specs)}, départ {MatchRunner.Scenario}, âge max {MatchRunner.MaxAge}, {minutes} min");
        for (int g = 0; g < games; g++)
        {
            ulong seed = (ulong)(g + firstSeed);
            var sim = Simulation.Create(MatchRunner.WithBonuses(new MatchSetup { Seed = seed, Scenario = MatchRunner.Scenario, MaxAge = MatchRunner.MaxAge }, specs));
            var bots = specs.Select((s, p) => MatchRunner.CreateBot(s, p, seed)).ToArray();
            var commands = new List<Command>();
            while (!sim.IsOver && sim.Tick < minutes * 60 * Simulation.TicksPerSecond)
            {
                commands.Clear();
                foreach (var bot in bots) commands.AddRange(bot.Think(sim));
                var waiting = RaceReport.BeamsWaiting(sim);
                sim.Step(commands);
                RaceReport.CountBeamLosses(sim, waiting, losses);
            }
            var line = new List<string>();
            foreach (var theatre in sim.Theatres)
            {
                if (theatre.Index == Simulation.Ground) continue;
                int t = theatre.Index;
                string key = theatre.Def.Key;
                // The simulation's own record of the first arrival: a map open from the start (orbite, systeme, galaxie) reads tick 0.
                var times = Enumerable.Range(0, 2).Select(p => sim.Players[p].ArrivedAt(t) is var at and >= 0 ? at : int.MaxValue).ToArray();
                if (times.All(x => x == int.MaxValue)) { line.Add($"{key} personne"); continue; }
                if (times.All(x => x == 0)) { line.Add($"{key} ouverte au départ"); continue; }
                int first = times[0] <= times[1] ? 0 : 1;
                bool decided = sim.IsOver && sim.WinningTeam >= 0;
                bool won = decided && sim.WinningTeam == sim.Players[first].Team;
                rows.Add((key, times[first], times[1 - first], won, decided));
                line.Add($"{key} p{first} {Minute(times[first])} puis {Minute(times[1 - first])}");
            }
            if (!sim.IsOver) undecided++;
            string end = sim.IsOver ? $"gagnant équipe {sim.WinningTeam} ({sim.Victory}) à {sim.Tick / (60 * Simulation.TicksPerSecond)} min"
                : sim.GreatBeamOpensGalaxy ? "pas de fin (âge 4 plafonné)" : "pas de fin";
            int wait = sim.Players.Max(p => p.GreatBeamWaitTicks);
            if (wait > 0) { end += $", Grand Faisceau en attente {Minute(wait)} min"; waits.Add(wait); }
            Console.WriteLine($"   graine {seed} : {string.Join(" ; ", line)} ; {end}");
        }
        foreach (var key in rows.Select(x => x.Map).Distinct())
        {
            var r = rows.Where(x => x.Map == key).ToList();
            if (r.Count == 0) continue;
            var both = r.Where(x => x.Second != int.MaxValue).ToList();
            var decided = r.Where(x => x.Decided).ToList();
            Console.WriteLine($"== {key} : {r.Count} parties avec une arrivée ; premier arrivé à {Avg(r.Select(x => x.First))} min en moyenne, "
                + $"second à {Avg(both.Select(x => x.Second))} min ({both.Count} parties où les deux arrivent), écart moyen {Avg(both.Select(x => x.Second - x.First))} min ; "
                + $"le premier arrivé gagne {decided.Count(x => x.FirstWon)} parties décidées sur {decided.Count}");
        }
        PrintWaits(waits);
        if (MatchRunner.MaxAge >= 4 && undecided > 0) Console.WriteLine($"== {GalaxyReport.CapNotice(minutes)} : {undecided} parties sur {games} arrêtées par la limite");
        Console.WriteLine($"== Grand Faisceau achevé détruit : {losses.Sum(p => p.BeamsLostWaiting)} pendant l'attente des adversaires, {losses.Sum(p => p.BeamsLostCounting)} pendant le décompte");
    }

    private static void PrintWaits(List<int> waits) =>
        Console.WriteLine($"== Grand Faisceau en attente des adversaires (lot 0) : {waits.Count} parties, {Avg(waits)} min en moyenne");

    private static string Minute(int tick) => tick == int.MaxValue ? "jamais" : $"{tick / (60.0 * Simulation.TicksPerSecond):0.0}";

    private static string Avg(IEnumerable<int> ticks)
    {
        var list = ticks.ToList();
        return list.Count == 0 ? "-" : $"{list.Average() / (60.0 * Simulation.TicksPerSecond):0.0}";
    }
}
