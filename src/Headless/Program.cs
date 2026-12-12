using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

// Headless bot-vs-bot matches: the fast feedback loop for engine, balance and AI work.
// Usage: dotnet run --project src/Headless -c Release -- [--seed N] [--minutes M] [--size S] [--games G] [--quiet]
//        [--profiles virtuous,predator] (balanced, virtuous or predator; sides swap every other game) [--nations usa,china]
//        [--scenario debut|eco|militaire|spatial|fin-age1|orbite|systeme|galaxie] (starting point, also read by SkirmishTools)
//        [--start-age N] (age 1 to 4: the menu's « Âge de départ », the age start scenario, and --max-age N unless given)
//        [--max-age N] (last age of the match, 1 to 4; --scenario orbite needs 2 and starts in orbit, systeme needs 3 and starts in the solar system,
//        galaxie needs 4 and starts with the galaxy open; at age 4, --minutes defaults to GalaxyReport.CappedMinutes)
// Save and reload timing: --save-bench [--minutes 30] (see SaveBench).
// Network, replay and desync tools: see NetPlay (--host, --join, --replay, --diff); latency of the online server: RelayPing (--relay-ping URL).
// Skirmish AI, balance and performance tools: see SkirmishTools (--bots, --series, --bench, --fight, --perf).
// 2 to 8 players, teams, map types and start fairness: see TeamsMode (--teams 2v2, --players 4, --map lakes, --fairness).
// --identity: protocol, content fingerprint, version and build number as JSON (release workflow).
// Who arrives first on the orbit and the system, and does it win: see ArrivalReport (--arrivals).
// The map governor alone on a seat against a bot: see GovernorMode (--governor ground [--trains] [--budget 200]).
// --research tech@player,tech@all: those players also research these technologies as soon as they can (see ForcedResearch).
var opts = new Dictionary<string, string>();
for (int i = 0; i < args.Length; i++)
{
    if (!args[i].StartsWith("--")) continue;
    opts[args[i][2..]] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
}
if (opts.TryGetValue("scenario", out var scenarioKey))
{
    if (Kardashev.Sim.Scenarios.ScenarioCatalog.Find(scenarioKey) == null)
    {
        Console.Error.WriteLine($"--scenario {scenarioKey} inconnu ({Kardashev.Sim.Scenarios.ScenarioCatalog.Keys})");
        Environment.ExitCode = 2;
        return;
    }
    Kardashev.Headless.MatchRunner.Scenario = scenarioKey;
}
if (opts.TryGetValue("start-age", out var startAgeArg))
{
    // The age start of the menu (« Âge de départ »): its starting point, and a match that goes at least that far.
    if (!int.TryParse(startAgeArg, out int startAge) || startAge < MatchSetup.FirstAge || startAge > MatchSetup.MaxSupportedAge)
    {
        Console.Error.WriteLine($"--start-age {startAgeArg} non pris en charge (âges : {MatchSetup.FirstAge} à {MatchSetup.MaxSupportedAge})");
        Environment.ExitCode = 2;
        return;
    }
    if (opts.ContainsKey("scenario"))
    {
        Console.Error.WriteLine("--start-age et --scenario choisissent tous deux le point de départ : n'en donner qu'un");
        Environment.ExitCode = 2;
        return;
    }
    Kardashev.Headless.MatchRunner.Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.ForAge(startAge).Key;
    if (!opts.ContainsKey("max-age")) Kardashev.Headless.MatchRunner.MaxAge = startAge;
}
if (opts.TryGetValue("max-age", out var maxAgeArg))
{
    if (Kardashev.Headless.MatchRunner.ParseMaxAge(maxAgeArg, out var maxAgeError) is not int maxAge)
    {
        Console.Error.WriteLine(maxAgeError);
        Environment.ExitCode = 2;
        return;
    }
    Kardashev.Headless.MatchRunner.MaxAge = maxAge;
    if (Kardashev.Headless.MatchRunner.MissingMapsWarning(maxAge) is { } warning) Console.Error.WriteLine(warning);
}
if (Kardashev.Sim.Scenarios.ScenarioCatalog.Find(Kardashev.Headless.MatchRunner.Scenario) is { } start && start.MinAge > Kardashev.Headless.MatchRunner.MaxAge)
{
    Console.Error.WriteLine($"--scenario {start.Key} demande --max-age {start.MinAge}");
    Environment.ExitCode = 2;
    return;
}
// No match that reaches the galaxy ends by a galactic victory before lots 6c and 7b of plan-technique-age4.md: the bot
// match modes stop at a capped length when the start already opens the system or the galaxy, unless --minutes says
// otherwise, and say so with their results (GalaxyReport.CapNotice). From an earlier start the system alone takes
// longer than the cap, so those keep their own default; the other modes (network, governor, save bench) too.
if (Kardashev.Headless.GalaxyReport.CapsDefaultLength(opts)) opts["minutes"] = Kardashev.Headless.GalaxyReport.CappedMinutes.ToString();
if (opts.TryGetValue("research", out var research)) Kardashev.Headless.ForcedResearch.Parse(research, 8);
if (Kardashev.Headless.Identity.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.Identity.Run();
    return;
}
if (Kardashev.Headless.SaveInspect.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.SaveInspect.Run(opts);
    return;
}
if (Kardashev.Headless.SaveBench.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.SaveBench.Run(opts);
    return;
}
if (Kardashev.Headless.RelayPing.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.RelayPing.Run(opts);
    return;
}
if (Kardashev.Headless.NetPlay.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.NetPlay.Run(opts, args);
    return;
}
if (Kardashev.Headless.MapDump.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.MapDump.Run(opts);
    return;
}
if (Kardashev.Headless.DisasterReport.Handles(opts))
{
    Kardashev.Headless.DisasterReport.Report(opts);
    return;
}
if (Kardashev.Headless.CheckpointProbe.Handles(opts))
{
    Kardashev.Headless.CheckpointProbe.Run(opts);
    return;
}
if (Kardashev.Headless.NationTable.Handles(opts))
{
    Kardashev.Headless.NationTable.Run(opts);
    return;
}
if (Kardashev.Headless.TeamsMode.Handles(opts))
{
    Kardashev.Headless.TeamsMode.Run(opts);
    return;
}
if (Kardashev.Headless.ArrivalReport.Handles(opts))
{
    Kardashev.Headless.ArrivalReport.Run(opts);
    return;
}
if (Kardashev.Headless.GovernorMode.Handles(opts))
{
    Environment.ExitCode = Kardashev.Headless.GovernorMode.Run(opts);
    return;
}
if (Kardashev.Headless.SkirmishTools.Handles(opts))
{
    Kardashev.Headless.SkirmishTools.Run(opts);
    return;
}
ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
int minutes = int.Parse(opts.GetValueOrDefault("minutes", "40"));
int size = int.Parse(opts.GetValueOrDefault("size", "96"));
int games = int.Parse(opts.GetValueOrDefault("games", "1"));
bool quiet = opts.ContainsKey("quiet");
var profiles = opts.GetValueOrDefault("profiles", "virtuous,predator").Split(',')
    .Select(s => Enum.Parse<BotProfile>(s, ignoreCase: true)).ToArray();

var nations = opts.GetValueOrDefault("nations", "usa,china").Split(',');
var winsByProfile = new SortedDictionary<string, int>();
var winsByKind = new SortedDictionary<string, int>();
int draws = 0;
long totalTicks = 0;
// Minute -> income ratio of the second profile over the first, over the previous 5 minutes.
var curve = new SortedDictionary<int, List<double>>();
for (int g = 0; g < games; g++)
{
    var seats = g % 2 == 1 ? new[] { profiles[1], profiles[0] } : profiles;
    var result = RunMatch(seed + (ulong)g, minutes, size, quiet || games > 1, seats, nations, curve, g % 2 == 1);
    totalTicks += result.Tick;
    string winner = result.WinningTeam >= 0 ? seats[result.WinningTeam].ToString() : "none";
    string winnerNation = result.WinningTeam >= 0 ? result.Players[result.WinningTeam].Nation : "-";
    if (result.WinningTeam >= 0)
    {
        winsByProfile[winner] = winsByProfile.GetValueOrDefault(winner) + 1;
        winsByKind[$"{winner}/{result.Victory}"] = winsByKind.GetValueOrDefault($"{winner}/{result.Victory}") + 1;
    }
    else draws++;
    Console.WriteLine($"game {g} seed={seed + (ulong)g} p0={seats[0]}({result.Players[0].Nation}) p1={seats[1]}({result.Players[1].Nation}) " +
                      $"winner={winner}({winnerNation}) by={result.Victory} time={result.Tick / Simulation.TicksPerSecond / 60}m{result.Tick / Simulation.TicksPerSecond % 60:00}s hash={result.ComputeHash():x16}");
}
if (games > 1)
{
    Console.WriteLine($"wins {string.Join(" ", winsByProfile.Select(k => $"{k.Key}={k.Value}"))} draws={draws}");
    Console.WriteLine($"by kind {string.Join(" ", winsByKind.Select(k => $"{k.Key}={k.Value}"))}");
    Console.WriteLine($"average length {totalTicks / (double)games / Simulation.TicksPerSecond / 60:0.0} min");
    Console.WriteLine($"income {profiles[1]}/{profiles[0]} over the last 5 min (games still running): " +
                      string.Join(" ", curve.Select(k => $"{k.Key}m={k.Value.Average():0.00}(n={k.Value.Count})")));
}

static Simulation RunMatch(ulong seed, int minutes, int size, bool quiet, BotProfile[] profiles, string[] nations,
    SortedDictionary<int, List<double>> curve, bool swapped)
{
    int window = 5 * 60 * Simulation.TicksPerSecond;
    var lastGathered = new long[2];
    var sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = size, Players = [new(nations[0], 0), new(nations[1], 1)], Scenario = Kardashev.Headless.MatchRunner.Scenario, MaxAge = Kardashev.Headless.MatchRunner.MaxAge });
    var bots = new IBot[] { new BasicBot(0, profiles[0]), new BasicBot(1, profiles[1]) };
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
        if (sim.Tick % window == 0 && !sim.IsOver) SampleIncome(sim, curve, lastGathered, swapped);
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

static void SampleIncome(Simulation sim, SortedDictionary<int, List<double>> curve, long[] last, bool swapped)
{
    var delta = new long[2];
    for (int p = 0; p < 2; p++)
    {
        long now = sim.Players[p].TotalGathered.ToIntFloor();
        delta[p] = now - last[p];
        last[p] = now;
    }
    long first = swapped ? delta[1] : delta[0], second = swapped ? delta[0] : delta[1];
    if (first <= 0) return;
    int minute = sim.Tick / Simulation.TicksPerSecond / 60;
    if (!curve.TryGetValue(minute, out var list)) curve[minute] = list = new List<double>();
    list.Add(second / (double)first);
}

static void PrintStatus(Simulation sim)
{
    Console.WriteLine($"-- t={sim.Tick / Simulation.TicksPerSecond / 60}m climate=+{sim.ClimateDeg}°C tier={sim.ClimateTier}");
    foreach (var p in sim.Players)
    {
        int units = sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == Kardashev.Sim.Entities.EntityKind.Unit);
        int blds = sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == Kardashev.Sim.Entities.EntityKind.Building);
        Console.WriteLine($"   p{p.Index} {p.Nation,-6} F={p.Food.ToIntFloor(),5} M={p.Materials.ToIntFloor(),5} C={p.Credits.ToIntFloor(),5} " +
                          $"pop={p.PopUsed}/{p.PopCap} MW={p.EnergyProduced}/{p.EnergyConsumed} units={units} bld={blds} " +
                          $"gathered={p.TotalGathered.ToIntFloor()} kills={p.UnitsKilled} lost={p.UnitsLost}{(p.Defeated ? " DEFEATED" : "")}");
        Console.WriteLine($"      cohesion={p.Cohesion.ToIntFloor()}/{p.CohesionTarget.ToIntFloor()} K={sim.KardashevIndex(p.Index)} genius={p.GeniusGauge.ToIntFloor()}{(p.GeniusHosted ? "+" : "")} " +
                          $"launches={p.Launches} blame={sim.ClimateResponsibilityPercent(p.Index)}% project={(p.PlanetaryActive ? sim.PlanetaryProgressPercent(p.Index) + "%" : sim.PlanetaryBlocker(p.Index) ?? "prêt")}");
        if (p.AiSpent.Raw != 0)
        {
            int swarms = sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == Kardashev.Sim.Entities.EntityKind.Unit && sim.UnitDef(e).Key == Kardashev.Sim.Content.GameContent.AutonomousSwarmKey);
            int robots = sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == Kardashev.Sim.Entities.EntityKind.Unit && sim.UnitDef(e).Key == Kardashev.Sim.Content.GameContent.CombatRobotKey);
            Console.WriteLine($"      ia: niveau={p.AiLevel} capacité={p.AiCapacity.ToIntFloor()} alignement={sim.AiAlignment(p.Index)} choix={sim.AiChoiceOf(p.Index)} risque={p.AiDriftRisk / 100}% dérives={p.AiDrifts} " +
                              $"calcul={p.Compute.ToIntFloor()} essaims={swarms} robots={robots}");
        }
        if (p.Age >= 2)
            Console.WriteLine($"      age2: calcul={p.Compute.ToIntFloor()} matav={p.AdvancedMaterials.ToIntFloor()} masse={p.OrbitalMass.ToIntFloor()} he3={p.Helium3.ToIntFloor()} " +
                              $"thermal={sim.ThermalLoad(p.Index)}m°/min maps={p.EnteredTheatres}");
        if (sim.TheatreIndex(Kardashev.Sim.Content.GameContent.SolarTheatre) >= 0) Kardashev.Headless.SystemReport.PrintStatus(sim, p);
    }
}
