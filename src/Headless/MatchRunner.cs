using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>Per-player milestones of one match, in seconds (-1 = never).</summary>
internal sealed class PlayerStats
{
    public string Bot = "";
    public int Workers20 = -1, FirstArmy = -1, FirstBuildingHit = -1;
    public int LowCreditsSeconds, Seconds;
    public int PeakArmyPop, PeakWorkers, Attacks;
    public int UnitsKilled, UnitsLost;
    public int Gathered;
}

internal sealed record MatchResult(ulong Seed, int WinningTeam, int Ticks, ulong Hash, PlayerStats[] Players,
                                   double AvgTickMs, double WorstTickMs, long SlowTicks, int PeakEntities);

/// <summary>Runs one bot match to the end (or the time limit), collecting balance milestones.</summary>
internal static class MatchRunner
{
    public static IBot CreateBot(string spec, int player, ulong seed) => spec.ToLowerInvariant() switch
    {
        "basic" => new BasicBot(player),
        "easy" => new SkirmishBot(player, BotDifficulty.Easy, seed),
        "normal" => new SkirmishBot(player, BotDifficulty.Normal, seed),
        "hard" => new SkirmishBot(player, BotDifficulty.Hard, seed),
        _ => throw new ArgumentException($"unknown bot '{spec}' (basic, easy, normal, hard)"),
    };

    public static MatchResult Run(ulong seed, int minutes, int size, string[] botSpecs, Action<Simulation, IBot[]>? perMinute = null)
    {
        var players = new List<PlayerSetup>();
        string[] nations = ["usa", "china", "india", "eu"];
        for (int p = 0; p < botSpecs.Length; p++) players.Add(new PlayerSetup(nations[p % 4], p));
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = size, Players = players });
        var bots = new IBot[botSpecs.Length];
        var stats = new PlayerStats[botSpecs.Length];
        for (int p = 0; p < bots.Length; p++) { bots[p] = CreateBot(botSpecs[p], p, seed); stats[p] = new PlayerStats { Bot = botSpecs[p] }; }

        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        var sw = new Stopwatch();
        long worst = 0, total = 0, slow = 0;
        long slowThreshold = Stopwatch.Frequency * 5 / 1000;
        int peakEntities = 0;
        while (!sim.IsOver && sim.Tick < maxTicks)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sw.Restart();
            sim.Step(commands);
            long el = sw.ElapsedTicks;
            total += el;
            worst = Math.Max(worst, el);
            if (el > slowThreshold) slow++;
            peakEntities = Math.Max(peakEntities, sim.Entities.Count);
            Observe(sim, stats);
            if (perMinute != null && sim.Tick % (60 * Simulation.TicksPerSecond) == 0) perMinute(sim, bots);
        }
        for (int p = 0; p < bots.Length; p++)
        {
            var ps = sim.Players[p];
            stats[p].UnitsKilled = ps.UnitsKilled;
            stats[p].UnitsLost = ps.UnitsLost;
            stats[p].Gathered = ps.TotalGathered.ToIntFloor();
            if (bots[p] is SkirmishBot sb) stats[p].Attacks = sb.Attacks;
        }
        double toMs = 1000.0 / Stopwatch.Frequency;
        return new MatchResult(seed, sim.WinningTeam, sim.Tick, sim.ComputeHash(), stats,
            total * toMs / Math.Max(1, sim.Tick), worst * toMs, slow, peakEntities);
    }

    private static void Observe(Simulation sim, PlayerStats[] stats)
    {
        int second = sim.Tick / Simulation.TicksPerSecond;
        foreach (var ev in sim.Events)
        {
            if (ev.Type != SimEventType.Attack) continue;
            var attacker = sim.Get(ev.A);
            var target = sim.Get(ev.B);
            if (attacker == null || target == null || attacker.Kind != EntityKind.Unit || target.Kind != EntityKind.Building) continue;
            var s = stats[attacker.Owner];
            if (s.FirstBuildingHit < 0) s.FirstBuildingHit = second;
        }
        if (sim.Tick % Simulation.TicksPerSecond != 0) return;
        var workers = new int[stats.Length];
        var armyPop = new int[stats.Length];
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || e.Owner < 0) continue;
            var def = sim.UnitDef(e);
            if (def.CanGather) workers[e.Owner]++; else armyPop[e.Owner] += def.Pop;
        }
        for (int p = 0; p < stats.Length; p++)
        {
            var s = stats[p];
            if (sim.Players[p].Defeated) continue;
            s.Seconds = second;
            if (s.Workers20 < 0 && workers[p] >= 20) s.Workers20 = second;
            if (s.FirstArmy < 0 && armyPop[p] >= 10) s.FirstArmy = second;
            if (sim.Players[p].Credits.ToIntFloor() < 30) s.LowCreditsSeconds++;
            s.PeakArmyPop = Math.Max(s.PeakArmyPop, armyPop[p]);
            s.PeakWorkers = Math.Max(s.PeakWorkers, workers[p]);
        }
    }

    public static void PrintStatus(Simulation sim, IBot[] bots)
    {
        Console.WriteLine($"-- t={sim.Tick / Simulation.TicksPerSecond / 60}m climate=+{sim.ClimateDeg}°C");
        foreach (var p in sim.Players)
        {
            int workers = 0, army = 0, blds = 0;
            foreach (var e in sim.Entities)
            {
                if (!e.Alive || e.Owner != p.Index) continue;
                if (e.Kind == EntityKind.Building) blds++;
                else if (e.Kind == EntityKind.Unit) { if (sim.UnitDef(e).CanGather) workers++; else army++; }
            }
            string phase = bots[p.Index] is SkirmishBot sb ? $" {sb.Phase}" : "";
            Console.WriteLine($"   p{p.Index} {p.Nation,-6} F={p.Food.ToIntFloor(),5} M={p.Materials.ToIntFloor(),5} C={p.Credits.ToIntFloor(),5} " +
                              $"pop={p.PopUsed}/{p.PopCap} MW={p.EnergyProduced}/{p.EnergyConsumed} workers={workers} army={army} bld={blds} " +
                              $"kills={p.UnitsKilled} lost={p.UnitsLost}{phase}{(p.Defeated ? " DEFEATED" : "")}");
        }
    }

    public static string Clock(int seconds) => seconds < 0 ? "  -  " : $"{seconds / 60,2}m{seconds % 60:00}";
}
