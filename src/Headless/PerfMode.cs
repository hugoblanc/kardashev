using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>
/// --perf: cost of one simulation tick in two worst cases, with the final state hash so that an
/// optimisation can be checked to change nothing.
/// 1. A real match of 4 Hard bots (free for all).
/// 2. A brawl: 4 armies at the population cap (120 each) spawned in the corners of a sandbox,
///    attack-moving to the centre.
/// </summary>
internal static class PerfMode
{
    public static void Run(ulong seed, int minutes)
    {
        Console.WriteLine($"== Match 4 x Difficile, graine {seed}, {minutes} min (carte 96)");
        Match(seed, minutes);
        Console.WriteLine();
        Console.WriteLine("== Mêlée : 4 armées de 120 de population (40 fantassins, 20 blindés, 20 drones) au centre d'une carte 96");
        Brawl(seed);
    }

    private static void Match(ulong seed, int minutes)
    {
        var players = new List<PlayerSetup> { new("usa", 0), new("china", 1), new("usa", 2), new("china", 3) };
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = 96, Players = players, MaxAge = MatchRunner.MaxAge });
        var bots = new IBot[4];
        for (int p = 0; p < 4; p++) bots[p] = MatchRunner.CreateBot("hard", p, seed);
        var times = new List<double>();
        var botTimes = new List<double>();
        var commands = new List<Command>();
        var sw = new Stopwatch();
        int peakUnits = 0;
        var slow = new List<(int Tick, double Ms, int Commands, int Searches, int Expanded)>();
        while (!sim.IsOver && sim.Tick < minutes * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            sw.Restart();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            botTimes.Add(sw.Elapsed.TotalMilliseconds);
            var before = sim.PathStats;
            sw.Restart();
            sim.Step(commands);
            times.Add(sw.Elapsed.TotalMilliseconds);
            var after = sim.PathStats;
            if (sw.Elapsed.TotalMilliseconds > 5)
                slow.Add((sim.Tick, sw.Elapsed.TotalMilliseconds, commands.Count, (int)(after.Searches - before.Searches), (int)(after.Expanded - before.Expanded)));
            if (sim.Tick % 1200 == 0) peakUnits = Math.Max(peakUnits, sim.Entities.Count(e => e.Kind == EntityKind.Unit));
        }
        Report("simulation", times);
        Report("4 bots", botTimes);
        Console.WriteLine($"   A* : {sim.PathStats.Searches} recherches, {sim.PathStats.Expanded / Math.Max(1, sim.PathStats.Searches)} cases explorées en moyenne");
        foreach (var t in slow.OrderByDescending(t => t.Ms).Take(8))
            Console.WriteLine($"   tick lent {t.Tick}: {t.Ms:0.0} ms, {t.Commands} ordres, {t.Searches} recherches A*, {t.Expanded} cases explorées");
        Console.WriteLine($"   fin à {MatchRunner.Clock(sim.Tick / Simulation.TicksPerSecond)}, unités au pic (relevé par minute) {peakUnits}, " +
                          $"population finale {string.Join(" ", sim.Players.Select(p => p.PopUsed))}, hash={sim.ComputeHash():x16}");
    }

    private static void Brawl(ulong seed)
    {
        var sim = Simulation.CreateSandbox(4, 96, seed: seed);
        var center = new FixVec2(Fix.FromInt(48), Fix.FromInt(48));
        var commands = new List<Command>();
        (int X, int Y)[] corners = [(18, 18), (78, 78), (78, 18), (18, 78)];
        for (int p = 0; p < 4; p++)
        {
            var ids = new List<int>();
            int k = 0;
            foreach (var (key, n) in new[] { ("infantry", 40), ("tank", 20), ("drone", 20) })
                for (int i = 0; i < n; i++, k++)
                {
                    var pos = new FixVec2(Fix.FromInt(corners[p].X - 5 + k % 10), Fix.FromInt(corners[p].Y - 4 + k / 10));
                    ids.Add(sim.SandboxSpawnUnit(key, p, pos).Id);
                }
            commands.Add(Command.AttackMove(p, ids.ToArray(), center));
        }
        var times = new List<double>();
        var sw = new Stopwatch();
        sw.Restart();
        sim.Step(commands);
        times.Add(sw.Elapsed.TotalMilliseconds);
        for (int t = 1; t < 90 * Simulation.TicksPerSecond; t++)
        {
            sw.Restart();
            sim.Step([]);
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        Report("simulation", times);
        Console.WriteLine($"   survivants {sim.Entities.Count(e => e.Kind == EntityKind.Unit)} unités après 90 s, hash={sim.ComputeHash():x16}");
    }

    private static void Report(string label, List<double> ms)
    {
        var sorted = ms.OrderBy(x => x).ToList();
        double P(double q) => sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
        Console.WriteLine($"   {label,-11}: moyenne {ms.Average():0.000} ms, médiane {P(0.5):0.000}, p99 {P(0.99):0.00}, max {sorted[^1]:0.00} ms, ticks > 5 ms : {ms.Count(x => x > 5)} sur {ms.Count}");
    }
}
