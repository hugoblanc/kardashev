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
/// A save holds the orders and a snapshot of the state: reloading starts from the snapshot; without it (another build) it
/// replays the whole match, whose time grows with the match. Both are measured.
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
        string replayOnly = Path.ChangeExtension(path, ".ordres.kdsave");
        sw.Restart();
        var snapshot = StateSnapshot.Take(sim);
        double takeMs = sw.Elapsed.TotalMilliseconds;
        var save = new SaveGame { Replay = recorder.Snapshot(sim), Snapshots = [snapshot] };
        sw.Restart();
        save.Save(path);
        double writeMs = sw.Elapsed.TotalMilliseconds;
        new SaveGame { Replay = save.Replay }.Save(replayOnly);
        // The first take pays the JIT; an autosave every 30 s pays the warm cost, on the game's main thread.
        sw.Restart();
        byte[] raw = sim.SaveState();
        double stateMs = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        sim.ComputeHash();
        double hashMs = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        StateSnapshot.Take(sim);
        double warmMs = sw.Elapsed.TotalMilliseconds;
        Console.WriteLine($"sauvegarde : {new FileInfo(path).Length / 1024.0:0.0} Kio, dont l'instantané {snapshot.Compressed.Length / 1024.0:0.0} Kio " +
                          $"({raw.Length / 1024.0:0} Kio bruts, pris en {takeMs:0} ms la première fois, {warmMs:0.0} ms ensuite : " +
                          $"état {stateMs:0.0} ms, hash {hashMs:0.0} ms, compression {warmMs - stateMs - hashMs:0.0} ms) et les ordres {new FileInfo(replayOnly).Length / 1024.0:0.0} Kio ({save.Replay.Frames.Count} ticks avec ordres), écrite en {writeMs:0} ms");

        int failures = 0;
        double slowest = 0, slowestCpu = 0;
        // From the snapshot with and without the bots (their first thought after the load is part of a resume), then
        // the way back when the snapshot cannot be used: every order replayed from tick 0 (--save-bench-full for the bots too).
        var runs = new List<(string Label, string File, bool Bots)> { ("depuis l'instantané, avec les bots", path, true), ("depuis l'instantané, sans les bots", path, false) };
        if (!opts.ContainsKey("no-full")) runs.Add(("sans instantané (tous les ordres rejoués), sans les bots", replayOnly, false));
        foreach (var (label, file, withBots) in runs)
        {
            // Processor time too: on a machine shared with other work, the wall clock measures the load as much as the reload.
            var cpu = Process.GetCurrentProcess().TotalProcessorTime;
            sw.Restart();
            var loaded = SaveGame.Load(file);
            var fresh = withBots ? NewBots() : null;
            var reloaded = loaded.Restore(content, fresh);
            if (fresh != null) foreach (var bot in fresh) bot.Think(reloaded);
            double seconds = sw.Elapsed.TotalSeconds;
            double cpuSeconds = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds;
            if (file == path)
            {
                slowest = Math.Max(slowest, seconds);
                slowestCpu = Math.Max(slowestCpu, cpuSeconds);
            }
            bool same = reloaded.ComputeHash() == sim.ComputeHash() && (file != path || loaded.ResumedFromTick == sim.Tick);
            if (!same) failures++;
            Console.WriteLine($"rechargement {label} : {seconds:0.00} s, processeur {cpuSeconds:0.00} s, " +
                              $"empreinte {(same ? "identique" : "DIFFÉRENTE")}" + (loaded.SnapshotRefused is { } why ? $" ({why})" : ""));
        }
        var fromSnapshot = SaveGame.Load(path);
        var goingOn = fromSnapshot.Restore(content);
        if (fromSnapshot.ResumedFromTick != sim.Tick) { Console.WriteLine("suite de la partie rechargée : l'instantané n'a pas servi"); failures++; }
        failures += GoOn(sim, goingOn, bots, minutes: 1);
        File.Delete(replayOnly);
        File.Delete(path);
        if (sim.Theatres.Count > 3)
        {
            // The target is about a 90 minute match: a shorter bench says nothing about it.
            if (sim.Tick >= TargetMinutes * 60 * Simulation.TicksPerSecond)
                Console.WriteLine($"cible du lot 8 (âge 4) : reprise en moins de {TargetSeconds} s : {(slowest < TargetSeconds ? "atteinte" : "NON atteinte")} " +
                                  $"({slowest:0.0} s au pire depuis l'instantané, {slowestCpu:0.0} s de processeur)");
            else
                Console.WriteLine($"cible du lot 8 (âge 4) non mesurée : elle porte sur {TargetMinutes} min de jeu (--minutes {TargetMinutes})");
            Console.WriteLine("   les bots ne jouent pas la galaxie avant le lot 7b : la galaxie de cette partie reste presque vide.");
        }
        return failures == 0 ? 0 : 1;
    }

    /// <summary>
    /// The saved match and the one reloaded from its snapshot go on side by side for <paramref name="minutes"/>, with the
    /// orders of the original's bots: their hashes must stay equal at every tick. Returns the number of failures (0 or 1).
    /// </summary>
    private static int GoOn(Simulation original, Simulation reloaded, IBot[] bots, int minutes)
    {
        int end = original.Tick + minutes * 60 * Simulation.TicksPerSecond;
        while (original.Tick < end && !original.IsOver)
        {
            var commands = bots.SelectMany(b => b.Think(original)).ToList();
            byte[] wire = Command.Serialize(commands);
            original.Step(commands);
            reloaded.Step(Command.Deserialize(wire));
            if (original.ComputeHash() == reloaded.ComputeHash()) continue;
            Console.WriteLine($"suite de la partie rechargée : empreinte DIFFÉRENTE au tick {original.Tick}");
            return 1;
        }
        Console.WriteLine($"suite de la partie rechargée : {minutes} min jouée à côté de l'originale, empreinte identique à chaque tick");
        return 0;
    }
}
