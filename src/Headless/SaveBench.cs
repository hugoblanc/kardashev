using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Headless;

/// <summary>
/// --save-bench [--minutes 30] [--seed N] [--level easy] [--players 2]: plays a bot match while recording it like the
/// client, saves it, then measures how long a reload takes (replay without rendering, bots thinking or not).
/// A save holds the orders, not the state: reloading replays the whole match, so its time grows with the match.
/// Lot 8 of plan-technique-age4.md: a 90 minute match on four maps (--max-age 4 --scenario galaxie --minutes 90) must
/// reload in less than <see cref="TargetSeconds"/> s.
/// </summary>
internal static class SaveBench
{
    public const int TargetSeconds = 60, TargetMinutes = 90;

    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("save-bench");

    public static int Run(Dictionary<string, string> opts)
    {
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "30"));
        int players = int.Parse(opts.GetValueOrDefault("players", "2"));
        // Easy bots by default: their matches last the whole 30 minutes, the worst case for a reload. "hard", "normal:predator"...
        string level = opts.GetValueOrDefault("level", "easy");
        var content = GameContent.CreateDefault();
        var seats = Enumerable.Range(0, players).Select(p => new PlayerSetup(MatchRunner.Nations[p % MatchRunner.Nations.Length], p)).ToList();
        var setup = MatchRunner.WithBonuses(new MatchSetup { Seed = seed, MapSize = MapSizes.MinFor(players), Players = seats, Scenario = MatchRunner.Scenario, MaxAge = MatchRunner.MaxAge },
            Enumerable.Repeat(level, players).ToList());
        IBot[] NewBots() => Enumerable.Range(0, players).Select(p => MatchRunner.CreateBot(level, p, seed)).ToArray();

        var sim = Simulation.Create(setup, content);
        var bots = NewBots();
        var recorder = new ReplayRecorder(setup, content);
        var commands = new List<Command>();
        var sw = Stopwatch.StartNew();
        while (sim.Tick < minutes * 60 * Simulation.TicksPerSecond && !sim.IsOver)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            recorder.Record(sim.Tick, commands);
            sim.Step(commands);
        }
        Console.WriteLine($"partie jouée : {players} joueurs {level}, {sim.Theatres.Count} cartes, départ {MatchRunner.Scenario}, " +
                          $"{sim.Tick / Simulation.TicksPerSecond / 60} min {sim.Tick / Simulation.TicksPerSecond % 60} s de jeu en {sw.Elapsed.TotalSeconds:0.00} s" +
                          (sim.IsOver ? " (terminée avant la limite)" : "") + $", {sim.Entities.Count} entités à la fin");

        string path = Path.Combine(Path.GetTempPath(), $"kardashev-save-bench-{Environment.ProcessId}.kdsave");
        var save = new SaveGame { Replay = recorder.Snapshot(sim) };
        sw.Restart();
        save.Save(path);
        Console.WriteLine($"sauvegarde : {new FileInfo(path).Length / 1024.0:0.0} Kio, {save.Replay.Frames.Count} ticks avec ordres, écrite en {sw.Elapsed.TotalMilliseconds:0} ms");

        int failures = 0;
        double slowest = 0, slowestCpu = 0;
        foreach (bool withBots in new[] { true, false })
        {
            // Processor time too: on a machine shared with other work, the wall clock measures the load as much as the reload.
            var cpu = Process.GetCurrentProcess().TotalProcessorTime;
            sw.Restart();
            var loaded = SaveGame.Load(path);
            var reloaded = loaded.Restore(content, withBots ? NewBots() : null);
            double seconds = sw.Elapsed.TotalSeconds;
            double cpuSeconds = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds;
            slowest = Math.Max(slowest, seconds);
            slowestCpu = Math.Max(slowestCpu, cpuSeconds);
            bool same = reloaded.ComputeHash() == sim.ComputeHash();
            if (!same) failures++;
            Console.WriteLine($"rechargement {(withBots ? "avec" : "sans")} la réflexion des bots : {seconds:0.00} s, processeur {cpuSeconds:0.00} s " +
                              $"({seconds * 1000 / Math.Max(1, sim.Tick / (60 * Simulation.TicksPerSecond)):0} ms par minute de jeu), empreinte {(same ? "identique" : "DIFFÉRENTE")}");
        }
        File.Delete(path);
        if (sim.Theatres.Count > 3)
        {
            // The target is about a 90 minute match: a shorter bench says nothing about it.
            if (sim.Tick >= TargetMinutes * 60 * Simulation.TicksPerSecond)
                Console.WriteLine($"cible du lot 8 (âge 4) : reprise en moins de {TargetSeconds} s : {(slowest < TargetSeconds ? "atteinte" : "NON atteinte")} " +
                                  $"({slowest:0.0} s au pire, {slowestCpu:0.0} s de processeur)");
            else
                Console.WriteLine($"cible du lot 8 (âge 4) non mesurée : elle porte sur {TargetMinutes} min de jeu (--minutes {TargetMinutes})");
            Console.WriteLine("   les bots ne jouent pas la galaxie avant le lot 7b : la galaxie de cette partie reste presque vide.");
        }
        return failures == 0 ? 0 : 1;
    }
}
