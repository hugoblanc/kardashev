using Kardashev.Sim;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Headless;

/// <summary>
/// Matches of 2 to 8 bots, alone or in teams, on any map size and type, and a check of the starts' fairness.
///   --teams 2v2|3v3|1v1v1v1|ffa [--players N]   teams by size ("ffa" with --players N: everyone alone; default ffa, 4 players)
///   --map continent|lakes|highlands              map type (default continent)
///   --size small|medium|large|huge|N              map size (default: the smallest one that fits the players)
///   --bots normal | easy,hard,...                 one level for every seat, or one per seat
///   --games G --seed N --minutes M               G matches on seeds N..N+G-1
///   --nations usa,china,...                       nation per seat (default usa,china repeated)
///   --fairness                                    only the start check, on G seeds, without playing
/// </summary>
internal static class TeamsMode
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("teams") || opts.ContainsKey("players");

    public static void Run(Dictionary<string, string> opts)
    {
        var teams = ParseTeams(opts.GetValueOrDefault("teams", "ffa"), opts.TryGetValue("players", out var n) ? int.Parse(n) : 4);
        var type = Enum.Parse<MapType>(opts.GetValueOrDefault("map", "continent"), ignoreCase: true);
        int size = ParseSize(opts.GetValueOrDefault("size", ""), teams.Count);
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int games = int.Parse(opts.GetValueOrDefault("games", "1"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "45"));
        var levels = opts.GetValueOrDefault("bots", "normal").Split(',');
        var bots = teams.Select((_, p) => levels[p % levels.Length]).ToArray();
        if (opts.TryGetValue("nations", out var nations)) MatchRunner.Nations = MatchRunner.ParseNations(nations);

        MatchSetup SetupFor(ulong s) => new()
        {
            Seed = s, MapSize = size, MapType = type, MaxAge = MatchRunner.MaxAge, Scenario = MatchRunner.Scenario,
            Players = teams.Select((t, p) => new PlayerSetup(MatchRunner.Nations[p % MatchRunner.Nations.Length], t)).ToList(),
        };

        Console.WriteLine($"== {teams.Count} joueurs, équipes {string.Join(" ", teams)}, carte {type} {size}x{size}");
        for (int g = 0; g < games; g++) PrintFairness(Simulation.Create(SetupFor(seed + (ulong)g)));
        if (opts.ContainsKey("fairness")) return;

        var results = new MatchResult[games];
        var launched = new string[games];
        Parallel.For(0, games, g => results[g] = MatchRunner.Run(SetupFor(seed + (ulong)g), minutes, bots, (sim, b) =>
        {
            if (games == 1) MatchRunner.PrintStatus(sim, b);
            launched[g] = string.Join(" ", sim.Players.Where(p => p.PlanetaryPath != PlanetaryPath.None).Select(p => $"p{p.Index}"));
        }));
        var wins = new SortedDictionary<int, int>();
        int draws = 0;
        for (int g = 0; g < games; g++)
        {
            var r = results[g];
            string winner = r.WinningTeam < 0 ? "aucune" : $"équipe {r.WinningTeam} ({string.Join(", ", Seats(teams, r.WinningTeam).Select(p => $"p{p} {bots[p]}"))})";
            Console.WriteLine($"graine {r.Seed}: gagnante {winner} en {MatchRunner.Clock(r.Ticks / Simulation.TicksPerSecond)} ({r.Victory}), " +
                              $"projet planétaire lancé : {(launched[g] is { Length: > 0 } l ? l : "personne")}, " +
                              $"tués {string.Join("/", r.Players.Select(p => p.UnitsKilled))}, hash={r.Hash:x16}");
            if (r.WinningTeam < 0) draws++; else wins[r.WinningTeam] = wins.GetValueOrDefault(r.WinningTeam) + 1;
        }
        Console.WriteLine($"victoires {string.Join(" ", wins.Select(w => $"équipe {w.Key}={w.Value}"))} nuls={draws} " +
                          $"durée moyenne {results.Average(r => r.Ticks) / Simulation.TicksPerSecond / 60.0:0.0} min, " +
                          $"fins {string.Join(" ", results.Where(r => r.WinningTeam >= 0).GroupBy(r => r.Victory).OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Count()}"))}");
    }

    /// <summary>"2v2" gives teams [0, 0, 1, 1]; "ffa" gives one team per player.</summary>
    public static List<int> ParseTeams(string spec, int players)
    {
        if (spec.Equals("ffa", StringComparison.OrdinalIgnoreCase)) return Enumerable.Range(0, players).ToList();
        var teams = new List<int>();
        var sizes = spec.ToLowerInvariant().Split('v');
        for (int t = 0; t < sizes.Length; t++)
            for (int i = 0; i < int.Parse(sizes[t]); i++) teams.Add(t);
        return teams;
    }

    private static int ParseSize(string s, int players) => s.ToLowerInvariant() switch
    {
        "" => MapSizes.MinFor(players),
        "small" => MapSizes.Small,
        "medium" => MapSizes.Medium,
        "large" => MapSizes.Large,
        "huge" => MapSizes.Huge,
        _ => int.Parse(s),
    };

    private static IEnumerable<int> Seats(List<int> teams, int team) => teams.Select((t, p) => (t, p)).Where(x => x.t == team).Select(x => x.p);

    /// <summary>
    /// Per player: resources within 20 tiles of the headquarters (the start kit), walking distance to
    /// the map centre and to the nearest enemy headquarters. Equal columns mean fair starts.
    /// </summary>
    private static void PrintFairness(Simulation sim)
    {
        Console.WriteLine($"-- graine {sim.Setup.Seed} : départs (minerai, forêt à 20 cases ; marche vers le centre, vers l'ennemi le plus proche)");
        foreach (var p in sim.Players)
        {
            var hq = sim.Entities.First(e => e.Owner == p.Index && e.Kind == EntityKind.Building);
            int ore = 0, forest = 0;
            foreach (var e in sim.Entities)
            {
                if (e.Kind != EntityKind.ResourceNode || FixDist2(e, hq) > 20 * 20) continue;
                if (sim.NodeDef(e).Key == "ore") ore++; else forest++;
            }
            var dist = Walk(sim, hq);
            int centre = NearestTo(sim, dist, sim.Theatres[Simulation.Ground].Map.Width / 2, sim.Theatres[Simulation.Ground].Map.Height / 2);
            int enemy = sim.Players.Where(o => sim.AreEnemies(p.Index, o.Index))
                .Select(o => sim.Entities.First(e => e.Owner == o.Index && e.Kind == EntityKind.Building))
                .Min(e => NearestTo(sim, dist, e.Position.TileX, e.Position.TileY));
            Console.WriteLine($"   p{p.Index} équipe {p.Team} QG ({hq.TileX},{hq.TileY})  minerai {ore,3}  forêt {forest,3}  centre {Text(centre),4}  ennemi {Text(enemy),4}");
        }
    }

    private static string Text(int d) => d == int.MaxValue ? "∞" : d.ToString();

    private static long FixDist2(Entity a, Entity b)
    {
        long dx = a.Position.TileX - b.Position.TileX, dy = a.Position.TileY - b.Position.TileY;
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// Walking distance in tiles from the ring around a building, over walkable tiles: octile metric
    /// (a diagonal step costs 1.4), like the pathfinder, so diagonal starts are not favoured.
    /// </summary>
    private static int[] Walk(Simulation sim, Entity building)
    {
        var map = sim.Theatres[Simulation.Ground].Map;
        int w = map.Width, size = sim.BuildingDef(building).Size;
        var cost = Enumerable.Repeat(int.MaxValue, w * map.Height).ToArray();
        var queue = new PriorityQueue<(int X, int Y), int>();
        for (int y = building.TileY - 1; y <= building.TileY + size; y++)
            for (int x = building.TileX - 1; x <= building.TileX + size; x++)
                if (map.IsWalkable(x, y)) { cost[y * w + x] = 0; queue.Enqueue((x, y), 0); }
        while (queue.TryDequeue(out var t, out int c))
        {
            if (c > cost[t.Y * w + t.X]) continue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = t.X + dx, ny = t.Y + dy, nc = c + (dx != 0 && dy != 0 ? 14 : 10);
                    if ((dx == 0 && dy == 0) || !map.IsWalkable(nx, ny) || nc >= cost[ny * w + nx]) continue;
                    cost[ny * w + nx] = nc;
                    queue.Enqueue((nx, ny), nc);
                }
        }
        return cost.Select(c => c == int.MaxValue ? c : c / 10).ToArray();
    }

    /// <summary>Smallest distance among the reached tiles within 4 tiles of (x, y): the target itself may be blocked.</summary>
    private static int NearestTo(Simulation sim, int[] dist, int x, int y)
    {
        int best = int.MaxValue;
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
                if (sim.Theatres[Simulation.Ground].Map.InBounds(x + dx, y + dy)) best = Math.Min(best, dist[(y + dy) * sim.Theatres[Simulation.Ground].Map.Width + x + dx]);
        return best;
    }
}
