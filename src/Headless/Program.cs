using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

// Headless bot-vs-bot matches: the fast feedback loop for engine, balance and AI work.
// Usage: dotnet run --project src/Headless -c Release -- [--seed N] [--minutes M] [--size S] [--games G] [--quiet]
// Network, replay and desync tools: see NetPlay (--host, --join, --replay, --diff).
var opts = new Dictionary<string, string>();
for (int i = 0; i < args.Length; i++)
{
    if (!args[i].StartsWith("--")) continue;
    opts[args[i][2..]] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
}
if (Kardashev.Headless.NetPlay.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.NetPlay.Run(opts, args);
    return;
}
ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
int minutes = int.Parse(opts.GetValueOrDefault("minutes", "40"));
int size = int.Parse(opts.GetValueOrDefault("size", "96"));
int games = int.Parse(opts.GetValueOrDefault("games", "1"));
bool quiet = opts.ContainsKey("quiet");

var wins = new int[2];
int draws = 0;
for (int g = 0; g < games; g++)
{
    var result = RunMatch(seed + (ulong)g, minutes, size, quiet || games > 1);
    if (result.WinningTeam >= 0) wins[result.WinningTeam]++; else draws++;
    Console.WriteLine($"game {g} seed={seed + (ulong)g} winner={(result.WinningTeam >= 0 ? "team " + result.WinningTeam : "none")} " +
                      $"time={result.Tick / Simulation.TicksPerSecond / 60}m{result.Tick / Simulation.TicksPerSecond % 60:00}s hash={result.ComputeHash():x16}");
}
if (games > 1) Console.WriteLine($"wins team0={wins[0]} team1={wins[1]} draws={draws}");

static Simulation RunMatch(ulong seed, int minutes, int size, bool quiet)
{
    var sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = size });
    var bots = new IBot[] { new BasicBot(0), new BasicBot(1) };
    var commands = new List<Command>();
    int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
    var sw = Stopwatch.StartNew();
    long worstTickTicks = 0;
    while (!sim.IsOver && sim.Tick < maxTicks)
    {
        commands.Clear();
        foreach (var bot in bots) commands.AddRange(bot.Think(sim));
        long t0 = sw.ElapsedTicks;
        sim.Step(commands);
        worstTickTicks = Math.Max(worstTickTicks, sw.ElapsedTicks - t0);
        if (!quiet && sim.Tick % (60 * Simulation.TicksPerSecond) == 0) PrintStatus(sim);
    }
    if (!quiet)
    {
        PrintStatus(sim);
        if (Environment.GetEnvironmentVariable("KD_DUMP") == "1")
            foreach (var e in sim.Entities.Where(e => e.Owner == 0))
                Console.WriteLine($"   {e} order={e.Order} target={e.TargetId} carry={e.CarryAmount} complete={e.IsComplete} build={e.BuildProgress} path={e.Position}");
        Console.WriteLine($"perf: {sw.Elapsed.TotalMilliseconds / Math.Max(1, sim.Tick):0.000} ms/tick avg, worst {worstTickTicks * 1000.0 / Stopwatch.Frequency:0.00} ms, entities={sim.Entities.Count}");
    }
    return sim;
}

static void PrintStatus(Simulation sim)
{
    Console.WriteLine($"-- t={sim.Tick / Simulation.TicksPerSecond / 60}m climate=+{sim.ClimateDeg}°C");
    foreach (var p in sim.Players)
    {
        int units = sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == Kardashev.Sim.Entities.EntityKind.Unit);
        int blds = sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == Kardashev.Sim.Entities.EntityKind.Building);
        Console.WriteLine($"   p{p.Index} {p.Nation,-6} F={p.Food.ToIntFloor(),5} M={p.Materials.ToIntFloor(),5} C={p.Credits.ToIntFloor(),5} " +
                          $"pop={p.PopUsed}/{p.PopCap} MW={p.EnergyProduced}/{p.EnergyConsumed} units={units} bld={blds} " +
                          $"gathered={p.TotalGathered.ToIntFloor()} kills={p.UnitsKilled} lost={p.UnitsLost}{(p.Defeated ? " DEFEATED" : "")}");
    }
}
