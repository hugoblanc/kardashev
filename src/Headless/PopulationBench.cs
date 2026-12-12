using System.Diagnostics;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>
/// --perf-pop [2,4,8] [--pop N]: tick cost of armies at the population cap (decision 80), for each count of players
/// and on each map (the Earth, the orbit, the solar system, the galaxy). Every player gets N population of fighting units (the
/// content's PopulationHardCap by default) in front of its start, and the armies attack-move across the map to the
/// opposite seat, so they meet and fight in the middle. Spawning bypasses the cap: the bench measures the load the
/// cap allows, not whether the economy reaches it (that is --series and --perf).
/// On the galaxy, each player has --portals N Portals (6, the most, by default; lot 6d of plan-technique-age4.md) from its
/// start to the opposite seat, so that the whole-army order goes through them: the bench then also times the choice of
/// the pair, once per order.
/// </summary>
internal static class PopulationBench
{
    private const int Seconds = 120;

    // Before Armies, which reads it: static fields are initialized in the order they are written.
    private static readonly string[] SolarFleet =
        [GameContent.CorvetteKey, GameContent.DroneSwarmKey, GameContent.StellarFrigateKey, GameContent.SolarSailKey, GameContent.TugKey];

    private static readonly (string Map, string[] Pattern)[] Armies =
    [
        (GameContent.GroundTheatre, ["infantry", "infantry", "tank", "drone", "drone", "artillery"]),
        (GameContent.OrbitTheatre, [GameContent.FighterKey, GameContent.FighterKey, GameContent.FrigateKey, GameContent.TorpedoKey]),
        (GameContent.SolarTheatre, SolarFleet),
        // The galaxy's own fleet since lot 6b of plan-technique-age4.md (lot 8 measured the system's in its place).
        (GameContent.GalaxyTheatre, [GameContent.SentinelKey, GameContent.SentinelKey, GameContent.HullBreakerKey, GameContent.WorldShipKey, GameContent.RelativisticLauncherKey]),
    ];

    /// <param name="maps">--maps ground,orbit,solar,galaxy: only these maps (all of them, and the flood, by default).</param>
    public static void Run(ulong seed, string seatsArg, int? pop, string? maps = null, int portals = MaxPortals)
    {
        var seatCounts = seatsArg == "true" ? [2, 4, 8] : seatsArg.Split(',').Select(int.Parse).ToArray();
        int budget = pop ?? GameContent.CreateDefault().PopulationHardCap;
        var chosen = maps?.Split(',') ?? Armies.Select(a => a.Map).ToArray();
        if (chosen.FirstOrDefault(m => Armies.All(a => a.Map != m)) is { } unknown)
        {
            Console.Error.WriteLine($"--maps : carte inconnue « {unknown} » (clés des cartes : {string.Join(", ", Armies.Select(a => a.Map))})");
            Environment.ExitCode = 2;
            return;
        }
        var armies = Armies.Where(a => chosen.Contains(a.Map)).ToList();
        // Warm-up, not reported: the first ticks of a process run the JIT, a third of a second on the whole-army order.
        var quiet = Console.Out;
        Console.SetOut(TextWriter.Null);
        foreach (var (map, pattern) in armies) Fight(seed, 2, map, pattern, 100, portals, ticks: 400);
        Console.SetOut(quiet);
        foreach (var (map, pattern) in armies)
            foreach (int seats in seatCounts)
            {
                string network = map == GameContent.GalaxyTheatre ? $", {portals} Portails par joueur" : "";
                Console.WriteLine($"== {seats} armées de {budget} de population, carte {map}{network}, {Seconds} s");
                Fight(seed, seats, map, pattern, budget, portals);
            }
        if (maps == null || chosen.Contains(GameContent.GroundTheatre)) Flood(seed, budget);
    }

    /// <summary>
    /// The worst a hostile peer can impose: every tick, two orders to its whole army of infantry (the command budget),
    /// so one path search per unit and per order on every machine.
    /// </summary>
    private static void Flood(ulong seed, int budget)
    {
        Console.WriteLine($"== Inondation : un joueur réordonne ses {budget} fantassins deux fois par tick, {FloodTicks} ticks, carte ground");
        var sim = Simulation.CreateSandbox(2, MapSizes.MinFor(2), seed: seed);
        var starts = Starts(sim, Simulation.Ground, 2);
        var ids = Spawn(sim, Simulation.Ground, 0, starts[0], ["infantry"], budget).ToArray();
        var times = new List<double>();
        var sw = new Stopwatch();
        long searches = sim.PathStats.Searches;
        for (int t = 0; t < FloodTicks; t++)
        {
            var orders = new List<Command> { Command.Move(0, ids, starts[1]), Command.Move(0, ids, starts[t % 2 == 0 ? 0 : 1]) };
            sw.Restart();
            sim.Step(orders);
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        PerfMode.Report("simulation", times);
        Console.WriteLine($"   A* : {(sim.PathStats.Searches - searches) / FloodTicks} recherches par tick (budget d'ordres {Simulation.CommandBudgetPerTick} points)");
    }

    private const int FloodTicks = 200;

    private const int MaxPortals = 6;

    private static void Fight(ulong seed, int seats, string mapKey, string[] pattern, int budget, int portals, int ticks = Seconds * Simulation.TicksPerSecond)
    {
        var sim = Simulation.CreateSandbox(seats, MapSizes.MinFor(seats), seed: seed);
        int theatre = mapKey switch
        {
            GameContent.OrbitTheatre => sim.SandboxAddOrbit(cargos: 0),
            GameContent.SolarTheatre => sim.SandboxAddSolar(swarms: 0),
            GameContent.GalaxyTheatre => sim.SandboxAddGalaxy(replicators: 0),
            _ => Simulation.Ground,
        };
        var starts = Starts(sim, theatre, seats);
        if (mapKey == GameContent.GalaxyTheatre)
        {
            for (int p = 0; p < seats; p++) PlacePortals(sim, theatre, p, starts[p], starts[(p + seats / 2) % seats], portals);
            if (portals > 0) ReportRoute(sim, theatre, starts, seats);
        }
        var commands = new List<Command>();
        int units = 0;
        for (int p = 0; p < seats; p++)
        {
            var ids = Spawn(sim, theatre, p, starts[p], pattern, budget);
            units += ids.Count;
            commands.Add(Command.AttackMove(p, ids.ToArray(), starts[(p + seats / 2) % seats]));
        }
        var times = new List<double>();
        var fighting = new List<double>();
        var sw = new Stopwatch();
        long searches = sim.PathStats.Searches, expanded = sim.PathStats.Expanded, firstSearches = 0, firstExpanded = 0;
        int Alive() => sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.Unit && e.Theatre == theatre);
        for (int t = 0; t < ticks; t++)
        {
            int before = Alive();
            sw.Restart();
            sim.Step(t == 0 ? commands : []);
            times.Add(sw.Elapsed.TotalMilliseconds);
            if (t > 0 && Alive() < before) fighting.Add(times[^1]);
            if (t == 0) (firstSearches, firstExpanded) = (sim.PathStats.Searches - searches, sim.PathStats.Expanded - expanded);
        }
        Console.WriteLine($"   ordre à toute l'armée (premier tick) : {times[0]:0.0} ms, {firstSearches} recherches A*, {firstExpanded / System.Math.Max(1, firstSearches)} cases explorées en moyenne");
        PerfMode.Report("simulation", times);
        if (fighting.Count > 0) PerfMode.Report("en combat", fighting);
        int alive = sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.Unit && e.Theatre == theatre);
        Console.WriteLine($"   {units} unités au départ, {alive} après {Seconds} s ; A* : {sim.PathStats.Searches - searches} recherches ; hash={sim.ComputeHash():x16}");
    }

    /// <summary>
    /// <paramref name="count"/> Portals of the player on the line from its start to its target: the first behind its army,
    /// the second beyond the target, the others between, each on the first free site of a small spiral.
    /// </summary>
    private static void PlacePortals(Simulation sim, int theatre, int player, FixVec2 from, FixVec2 to, int count)
    {
        var way = to - from;
        for (int i = 0; i < count; i++)
        {
            var at = i switch { 0 => from - way * Fix.Ratio(1, 10), 1 => to + way * Fix.Ratio(1, 10), _ => from + way * Fix.Ratio(i - 1, count - 1) };
            var sites = Enumerable.Range(0, 12).SelectMany(r => Enumerable.Range(0, r == 0 ? 1 : 8 * r).Select(k => Ring(at, r, k)));
            foreach (var (x, y) in sites)
                if (sim.SandboxSpawnBuilding(GameContent.PortalKey, player, x, y, theatre) != null) break;
        }
    }

    /// <summary>The k-th tile of the square ring of radius r around a point (the point itself for r = 0).</summary>
    private static (int X, int Y) Ring(FixVec2 at, int r, int k)
    {
        if (r == 0) return (at.TileX, at.TileY);
        int side = k / (2 * r), step = k % (2 * r);
        return side switch
        {
            0 => (at.TileX - r + step, at.TileY - r),
            1 => (at.TileX + r, at.TileY - r + step),
            2 => (at.TileX + r - step, at.TileY + r),
            _ => (at.TileX - r, at.TileY + r - step),
        };
    }

    /// <summary>The cost of one choice of Portals, as an order pays it once; and how many units were routed.</summary>
    private static void ReportRoute(Simulation sim, int theatre, FixVec2[] starts, int seats)
    {
        const int calls = 2000;
        var sw = Stopwatch.StartNew();
        int found = 0;
        for (int i = 0; i < calls; i++)
            if (sim.ChooseRoute(i % seats, theatre, starts[i % seats], starts[(i % seats + seats / 2) % seats], Fix.Cents(10)) != null) found++;
        double us = sw.Elapsed.TotalMilliseconds * 1000 / calls;
        int open = Enumerable.Range(0, seats).Sum(p => sim.OpenPortals(p, theatre).Count);
        Console.WriteLine($"   choix des Portails : {us:0.0} µs par ordre ({open} Portails ouverts en tout, {found * 100 / calls} % des choix passent par eux)");
    }

    /// <summary>Where each army starts: the anchors of the orbit and the system, a ring around the centre of the Earth.</summary>
    private static FixVec2[] Starts(Simulation sim, int theatre, int seats)
    {
        var starts = new FixVec2[seats];
        var map = sim.Theatres[theatre].Map;
        var centre = new FixVec2(Fix.FromInt(map.Width / 2), Fix.FromInt(map.Height / 2));
        for (int p = 0; p < seats; p++)
        {
            if (theatre != Simulation.Ground)
            {
                var zone = sim.Theatres[theatre].StartZones[p];
                var anchor = new FixVec2(Fix.FromInt(zone.AnchorX), Fix.FromInt(zone.AnchorY));
                starts[p] = anchor + (centre - anchor) * Fix.Ratio(1, 5); // in front of the anchor, toward the middle
                continue;
            }
            long milliDegrees = 360_000L * p / seats;
            starts[p] = centre + new FixVec2(FixTrig.Cos(milliDegrees), FixTrig.Sin(milliDegrees)) * Fix.FromInt(map.Width * 3 / 8);
        }
        return starts;
    }

    /// <summary>The army on free walkable tiles, one unit per tile, spiralling out from <paramref name="at"/>.</summary>
    private static List<int> Spawn(Simulation sim, int theatre, int player, FixVec2 at, string[] pattern, int budget)
    {
        var map = sim.Theatres[theatre].Map;
        var ids = new List<int>();
        int pop = 0, x = at.TileX, y = at.TileY, dx = 1, dy = 0, leg = 1, step = 0, turns = 0;
        for (int i = 0; ; i++)
        {
            var def = sim.Content.Units[pattern[i % pattern.Length]];
            if (pop + def.Pop > budget) break;
            while (!map.IsWalkable(x, y)) Next();
            ids.Add(sim.SandboxSpawnUnit(def.Key, player, new FixVec2(Fix.FromInt(x) + Fix.Half, Fix.FromInt(y) + Fix.Half), theatre).Id);
            pop += def.Pop;
            Next();
        }
        return ids;

        void Next()
        {
            x += dx; y += dy;
            if (++step < leg) return;
            step = 0;
            (dx, dy) = (-dy, dx);
            if (++turns % 2 == 0) leg++;
        }
    }
}
