using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Headless;

/// <summary>
/// --perf [--map TYPE]: cost of one simulation tick in two worst cases, with the final state hash so that an
/// optimisation can be checked to change nothing.
/// 1. A real match of 4 Hard bots (free for all), from the --scenario start; with --max-age 2, the duel then
///    8 Hard bots on the ring orbit (orbite opens the orbit from the first tick): the widest age 2 match; with
///    --max-age 3, also 8 Hard bots on three maps (systeme opens the solar system from the first tick), with the
///    entities of each map; with --max-age 4, 8 Hard bots on four maps instead (galaxie opens the galaxy from the first
///    tick), with the cost of one call of the Kardashev index by stars (what the HUD pays at each refresh). Age 4
///    matches are capped (GalaxyReport.CappedMinutes) and say so.
/// 2. A brawl: 4 armies at the population cap (120 each) spawned in the corners of a sandbox,
///    attack-moving to the centre.
/// 3. Two full maps: the same kind of brawl on the Earth and a fleet battle around the globe in orbit, at the
///    same time (plan-technique-age2.md, section 9: target searches walk every entity of both maps).
/// </summary>
internal static class PerfMode
{
    public static void Run(ulong seed, int minutes, MapType map)
    {
        foreach (var (seats, scenario) in Matches())
        {
            string threeMaps = MatchRunner.MaxAge > 2 && scenario == ScenarioCatalog.SolarSystem.Key ? ", trois cartes"
                : MatchRunner.MaxAge > 3 && scenario == ScenarioCatalog.Galaxy.Key ? ", quatre cartes" : "";
            Console.WriteLine($"== Match {seats} x Difficile, graine {seed}, {minutes} min (carte {map} {MapSizes.MinFor(seats)}, âge max {MatchRunner.MaxAge}, départ {scenario}{threeMaps})");
            Match(seed, minutes, seats, scenario, map);
            Console.WriteLine();
        }
        Console.WriteLine("== Mêlée : 4 armées de 120 de population (40 fantassins, 20 blindés, 20 drones) au centre d'une carte 96");
        Brawl(seed);
        Console.WriteLine();
        Console.WriteLine("== Deux cartes pleines : 2 armées de 120 de population sur Terre, 2 flottes de 40 Frégates et 40 Chasseurs en orbite");
        TwoMaps(seed);
    }

    /// <summary>
    /// Seats and start of each measured match. With --max-age 3, the widest case is 8 bots on three maps from the
    /// first tick: when --scenario does not start in the system, that case is added after the two of the scenario.
    /// </summary>
    private static List<(int Seats, string Scenario)> Matches()
    {
        string scenario = MatchRunner.Scenario;
        if (MatchRunner.MaxAge == MatchSetup.FirstAge) return [(4, scenario)];
        var matches = new List<(int, string)> { (2, scenario), (8, scenario) };
        // The widest start of the age: three maps at age 3, four at age 4 (lot 8 of plan-technique-age4.md).
        string widest = MatchRunner.MaxAge >= 4 ? ScenarioCatalog.Galaxy.Key : ScenarioCatalog.SolarSystem.Key;
        if (MatchRunner.MaxAge > 2 && scenario != widest) matches.Add((8, widest));
        return matches;
    }

    private static void Match(ulong seed, int minutes, int seats, string scenario, MapType map)
    {
        var players = new List<PlayerSetup>();
        for (int p = 0; p < seats; p++) players.Add(new(p % 2 == 0 ? "usa" : "china", p));
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = MapSizes.MinFor(seats), MapType = map, Players = players, MaxAge = MatchRunner.MaxAge, Scenario = scenario });
        var peakByMap = new int[sim.Theatres.Count];
        var bots = new IBot[seats];
        for (int p = 0; p < seats; p++) bots[p] = MatchRunner.CreateBot("hard", p, seed);
        var times = new List<double>();
        var botTimes = new List<double>();
        var commands = new List<Command>();
        var sw = new Stopwatch();
        int peakUnits = 0, peakBudget = 0, overBudget = 0;
        var spent = new int[seats];
        var slow = new List<(int Tick, double Ms, int Commands, int Searches, int Expanded)>();
        bool galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre) >= 0;
        var indexCalls = new List<double>();
        while (!sim.IsOver && sim.Tick < minutes * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            sw.Restart();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            botTimes.Add(sw.Elapsed.TotalMilliseconds);
            // What each bot spends of Simulation.CommandBudgetPerTick: beyond it, its orders are dropped.
            System.Array.Clear(spent);
            foreach (var cmd in commands) if (cmd.Type != CommandType.Resign) spent[cmd.Player] += 1 + cmd.Units.Length;
            peakBudget = Math.Max(peakBudget, spent.Max());
            overBudget += spent.Count(s => s > Simulation.CommandBudgetPerTick);
            var before = sim.PathStats;
            sw.Restart();
            sim.Step(commands);
            times.Add(sw.Elapsed.TotalMilliseconds);
            var after = sim.PathStats;
            if (sw.Elapsed.TotalMilliseconds > 5)
                slow.Add((sim.Tick, sw.Elapsed.TotalMilliseconds, commands.Count, (int)(after.Searches - before.Searches), (int)(after.Expanded - before.Expanded)));
            if (galaxy && sim.Tick % Simulation.TicksPerSecond == 0) indexCalls.Add(TimeKardashevIndex(sim, sw));
            if (sim.Tick % 1200 == 0)
            {
                peakUnits = Math.Max(peakUnits, sim.Entities.Count(e => e.Kind == EntityKind.Unit));
                for (int t = 0; t < peakByMap.Length; t++) peakByMap[t] = Math.Max(peakByMap[t], sim.Entities.Count(e => e.Alive && e.Theatre == t));
            }
        }
        Report("simulation", times);
        Report($"{seats} bots", botTimes);
        Console.WriteLine($"   A* : {sim.PathStats.Searches} recherches, {sim.PathStats.Expanded / Math.Max(1, sim.PathStats.Searches)} cases explorées en moyenne");
        Console.WriteLine($"   budget d'ordres : pic {peakBudget} points par bot et par tick (plafond {Simulation.CommandBudgetPerTick}), dépassé {overBudget} fois");
        foreach (var t in slow.OrderByDescending(t => t.Ms).Take(8))
            Console.WriteLine($"   tick lent {t.Tick}: {t.Ms:0.0} ms, {t.Commands} ordres, {t.Searches} recherches A*, {t.Expanded} cases explorées");
        Console.WriteLine($"   fin à {MatchRunner.Clock(sim.Tick / Simulation.TicksPerSecond)}, unités au pic (relevé par minute) {peakUnits}, " +
                          $"population finale {string.Join(" ", sim.Players.Select(p => p.PopUsed))}, hash={sim.ComputeHash():x16}");
        if (sim.TheatreIndex(GameContent.SolarTheatre) >= 0) PrintMaps(sim, peakByMap);
        if (!galaxy) return;
        // The bar of the HUD reads the index of its player at every refresh, MatchStats every player's (lot 4, M13).
        // The first sample runs the JIT: left out.
        var sorted = indexCalls.Skip(1).OrderBy(x => x).ToList();
        if (sorted.Count > 0)
            Console.WriteLine($"   indice de Kardashev par étoiles (un appel, relevé chaque seconde, {sorted.Count} relevés) : moyenne {sorted.Average():0.0} µs, " +
                              $"médiane {sorted[sorted.Count / 2]:0.0} µs, max {sorted[^1]:0.0} µs ; étoiles tenues à la fin " +
                              $"{string.Join(" ", sim.Players.Select(p => sim.StarsHeld(p.Index)))} (seuil {sim.TypeIIIThreshold} sur {sim.GalaxyStars})");
        if (sim.Players.All(p => p.Defeated || !p.InTheatre(sim.TheatreIndex(GameContent.GalaxyTheatre)) || sim.StarsHeld(p.Index) == 0))
            Console.WriteLine("   aucune étoile tenue : les bots ne jouent pas la galaxie avant le lot 7b, la charge de cette carte est celle du départ");
        if (!sim.IsOver) Console.WriteLine($"   {GalaxyReport.CapNotice(minutes)}");
    }

    /// <summary>One call of the Kardashev index per player, in microseconds per call: what the HUD pays at each refresh.</summary>
    private static double TimeKardashevIndex(Simulation sim, Stopwatch sw)
    {
        sw.Restart();
        foreach (var p in sim.Players) sim.KardashevIndex(p.Index);
        return sw.Elapsed.TotalMilliseconds * 1000 / sim.Players.Count;
    }

    /// <summary>
    /// Where the load is in a three-map match: entities by map at their peak (sampled every minute) and at the end,
    /// and what the bots raised in the system. Segments at 0 mean the bots do not play the system yet, not a bug of the measure.
    /// </summary>
    private static void PrintMaps(Simulation sim, int[] peakByMap)
    {
        var maps = sim.Theatres.Select(t => $"{t.Def.Name} {peakByMap[t.Index]} / {sim.Entities.Count(e => e.Alive && e.Theatre == t.Index)}");
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        int segments = sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.Building && e.Theatre == solar && sim.BuildingDef(e).Key == GameContent.SwarmSegmentKey);
        int ships = sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.Unit && e.Theatre == solar && !sim.UnitDef(e).CanGather);
        Console.WriteLine($"   entités par carte (pic / fin) : {string.Join(", ", maps)} ; dans le système à la fin : {segments} Segments, {ships} vaisseaux, " +
                          $"joueurs qui le tiennent {sim.Players.Count(p => !p.Defeated && p.InTheatre(solar))}/{sim.Players.Count}, " +
                          $"dont réduits au système seul {sim.Players.Count(p => !p.Defeated && p.EnteredTheatres == 1 << solar)}");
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

    private static void TwoMaps(ulong seed)
    {
        var sim = Simulation.CreateSandbox(2, 96, seed: seed);
        int orbit = sim.SandboxAddOrbit();
        var commands = new List<Command>();
        (int X, int Y)[] corners = [(18, 18), (78, 78)];
        var docks = sim.Entities.Where(e => e.Kind == EntityKind.Building && e.Theatre == orbit).OrderBy(e => e.Owner).ToList();
        for (int p = 0; p < 2; p++)
        {
            var army = new List<int>();
            int k = 0;
            foreach (var (key, n) in new[] { ("infantry", 40), ("tank", 20), ("drone", 20) })
                for (int i = 0; i < n; i++, k++)
                    army.Add(sim.SandboxSpawnUnit(key, p, new FixVec2(Fix.FromInt(corners[p].X - 5 + k % 10), Fix.FromInt(corners[p].Y - 4 + k / 10))).Id);
            commands.Add(Command.AttackMove(p, army.ToArray(), new FixVec2(Fix.FromInt(48), Fix.FromInt(48))));

            // Each fleet waits beside its Dock, on its side of the globe, and goes for the other Dock around it.
            var fleet = new List<int>();
            var dock = docks[p].Position;
            int side = p == 0 ? -1 : 1;
            k = 0;
            foreach (var (key, n) in new[] { ("frigate", 40), ("fighter", 40) })
                for (int i = 0; i < n; i++, k++)
                    fleet.Add(sim.SandboxSpawnUnit(key, p, new FixVec2(dock.X + Fix.FromInt(k % 16 - 8), dock.Y + Fix.FromInt(side * (4 + k / 16))), orbit).Id);
            commands.Add(Command.AttackMove(p, fleet.ToArray(), docks[1 - p].Position));
        }
        var times = new List<double>();
        var sw = new Stopwatch();
        for (int t = 0; t < 120 * Simulation.TicksPerSecond; t++)
        {
            sw.Restart();
            sim.Step(t == 0 ? commands : []);
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        Report("simulation", times);
        int Units(int theatre) => sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.Unit && e.Theatre == theatre);
        Console.WriteLine($"   survivants après 120 s : {Units(Simulation.Ground)} unités sur Terre, {Units(orbit)} en orbite ; A* : {sim.PathStats.Searches} recherches, " +
                          $"{sim.PathStats.Expanded / Math.Max(1, sim.PathStats.Searches)} cases explorées en moyenne ; hash={sim.ComputeHash():x16}");
    }

    internal static void Report(string label, List<double> ms)
    {
        var sorted = ms.OrderBy(x => x).ToList();
        double P(double q) => sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
        Console.WriteLine($"   {label,-11}: moyenne {ms.Average():0.000} ms, médiane {P(0.5):0.000}, p99 {P(0.99):0.00}, max {sorted[^1]:0.00} ms, ticks > 5 ms : {ms.Count(x => x > 5)} sur {ms.Count}");
    }
}
