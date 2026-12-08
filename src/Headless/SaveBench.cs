using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Headless;

/// <summary>
/// --save-bench [--minutes 30] [--seed N] [--level easy]: plays a bot match while recording it like the client,
/// saves it, then measures how long a reload takes (replay without rendering, bots thinking or not).
/// </summary>
internal static class SaveBench
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("save-bench");

    public static int Run(Dictionary<string, string> opts)
    {
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "30"));
        // Easy bots by default: their matches last the whole 30 minutes, the worst case for a reload.
        var level = Enum.Parse<BotLevel>(opts.GetValueOrDefault("level", "easy"), ignoreCase: true);
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = seed, Scenario = MatchRunner.Scenario, MaxAge = MatchRunner.MaxAge };
        IBot[] NewBots() => [BotFactory.CreateBot(level, 0, BotProfile.Balanced, seed), BotFactory.CreateBot(level, 1, BotProfile.Balanced, seed)];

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
        Console.WriteLine($"partie jouée : {sim.Tick / Simulation.TicksPerSecond / 60} min {sim.Tick / Simulation.TicksPerSecond % 60} s de jeu en {sw.Elapsed.TotalSeconds:0.00} s" + (sim.IsOver ? " (terminée avant la limite)" : ""));

        string path = Path.Combine(Path.GetTempPath(), $"kardashev-save-bench-{Environment.ProcessId}.kdsave");
        var save = new SaveGame { Replay = recorder.Snapshot(sim) };
        sw.Restart();
        save.Save(path);
        Console.WriteLine($"sauvegarde : {new FileInfo(path).Length / 1024.0:0.0} Kio, {save.Replay.Frames.Count} ticks avec ordres, écrite en {sw.Elapsed.TotalMilliseconds:0} ms");

        int failures = 0;
        foreach (bool withBots in new[] { true, false })
        {
            sw.Restart();
            var loaded = SaveGame.Load(path);
            var reloaded = loaded.Restore(content, withBots ? NewBots() : null);
            bool same = reloaded.ComputeHash() == sim.ComputeHash();
            if (!same) failures++;
            Console.WriteLine($"rechargement {(withBots ? "avec" : "sans")} la réflexion des bots : {sw.Elapsed.TotalSeconds:0.00} s, empreinte {(same ? "identique" : "DIFFÉRENTE")}");
        }
        File.Delete(path);
        return failures == 0 ? 0 : 1;
    }
}
