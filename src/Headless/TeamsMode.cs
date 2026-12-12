using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Headless;

/// <summary>
/// Matches of 2 to 8 bots, alone or in teams, on any map size and type, and a check of the starts' fairness.
///   --teams 2v2|3v3|1v1v1v1|ffa [--players N]   teams by size ("ffa" with --players N: everyone alone; default ffa, 4 players)
///   --map continent|lakes|highlands|desert|tundra|jungle|savanna|archipelago|pangaea   map type (default continent)
///   --size small|medium|large|huge|N              map size (default: the smallest one that fits the players)
///   --bots normal | easy,hard,...                 one level for every seat, or one per seat
///   --games G --seed N --minutes M               G matches on seeds N..N+G-1
///   --nations usa,china,...                       nations (default usa,china repeated), turned over the seats from one seed to the next
///   --fairness                                    only the start check, on G seeds, without playing (orbit, system and galaxy too with --max-age)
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
            // The nations turn over the seats from one seed to the next, so a nation's edge never reads as a seat's (SeatReport).
            Players = teams.Select((t, p) => new PlayerSetup(MatchRunner.Nations[(p + (int)(s - seed)) % MatchRunner.Nations.Length], t)).ToList(),
        };

        Console.WriteLine($"== {teams.Count} joueurs, équipes {string.Join(" ", teams)}, carte {type} {size}x{size}");
        for (int g = 0; g < games; g++) PrintFairness(Simulation.Create(SetupFor(seed + (ulong)g)));
        foreach (var map in FairnessSpreads.GroupBy(s => s.Map))
            Console.WriteLine($"== {map.Key} : écart le plus grand entre départs sur {games} graines : {map.Max(s => s.Spread)} " +
                              (map.Key.StartsWith("départ") ? $"(moyenne des pires {map.Average(s => s.Spread):0.0})"
                                  : $"(cases, ou gisements pour « à 30 », hors « ennemi » en équipes ; moyenne des pires {map.Average(s => s.Spread):0.0})"));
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
        var list = results.ToList();
        // The levels stay on their seats: the seats only compare when they all play the same level.
        if (bots.Distinct().Count() == 1) { SeatReport.PrintHeader(); SeatReport.Print("toutes", list); }
        if (results.Any(r => r.MapNames.Length > 1)) { Console.WriteLine(); RaceReport.Print(list); }
        if (!SystemReport.HasSystem(results)) return;
        Console.WriteLine();
        SystemReport.PrintLevels(bots.Distinct(), list);
        Console.WriteLine();
        WonderReport.Print(list);
        Console.WriteLine();
        SystemReport.PrintCurtain(list);
        if (!GalaxyReport.HasGalaxy(list)) return;
        Console.WriteLine();
        GalaxyReport.PrintLevels(bots.Distinct(), list);
        Console.WriteLine();
        GalaxyReport.PrintCap(list, minutes);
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
        Console.WriteLine($"-- graine {sim.Setup.Seed} : départs (minerai, forêt à 20 cases ; marche au minerai et à la forêt les plus proches, " +
                          "vers le centre, vers l'ennemi le plus proche, en cases de plat : une montée ou un gué comptent le temps qu'ils coûtent)");
        var rows = new List<int[]>();
        foreach (var p in sim.Players)
        {
            var hq = sim.Entities.First(e => e.Owner == p.Index && e.Kind == EntityKind.Building);
            int ore = 0, forest = 0;
            foreach (var e in sim.Entities)
            {
                // Only the Earth's: the other maps' deposits share its tile coordinates.
                if (e.Kind != EntityKind.ResourceNode || e.Theatre != Simulation.Ground || FixDist2(e, hq) > 20 * 20) continue;
                if (sim.NodeDef(e).Key == "ore") ore++; else forest++;
            }
            var dist = Walk(sim, Simulation.Ground, hq.TileX, hq.TileY, sim.BuildingDef(hq).Size);
            int centre = ToCentre(sim.Theatres[Simulation.Ground].Map, dist);
            int Nearest(bool enemies) => sim.Players.Where(o => o.Index != p.Index && sim.AreEnemies(p.Index, o.Index) == enemies)
                .Select(o => sim.Entities.First(e => e.Owner == o.Index && e.Kind == EntityKind.Building))
                .Select(e => NearestTo(sim, Simulation.Ground, dist, e.Position.TileX, e.Position.TileY)).DefaultIfEmpty(-1).Min();
            int ally = Nearest(false);
            int toOre = NextTo(sim, dist, "ore"), toForest = NextTo(sim, dist, "forest");
            // From the metal nearest the base to the nearest enemy HQ: how exposed the start kit's metal is.
            var metal = NearestDeposit(sim, dist, "ore");
            var fromMetal = Walk(sim, Simulation.Ground, metal.TileX, metal.TileY, 1);
            int metalToEnemy = sim.Players.Where(o => sim.AreEnemies(p.Index, o.Index))
                .Select(o => sim.Entities.First(e => e.Owner == o.Index && e.Kind == EntityKind.Building))
                .Select(e => NearestTo(sim, Simulation.Ground, fromMetal, e.Position.TileX, e.Position.TileY)).DefaultIfEmpty(-1).Min();
            // The walk to the nearest neutral objective of each kind (M18), "∞" when the map has none of it.
            var objectives = Enum.GetValues<ObjectiveKind>().Select(k => sim.Objectives.Where(o => o.Kind == k)
                .Select(o => NearestTo(sim, Simulation.Ground, dist, o.TileX, o.TileY)).DefaultIfEmpty(int.MaxValue).Min()).ToArray();
            rows.Add([ore, forest, toOre, toForest, centre, .. objectives, Nearest(true), metalToEnemy]);
            Console.WriteLine($"   p{p.Index} équipe {p.Team} QG ({hq.TileX},{hq.TileY})  minerai {ore,3}  forêt {forest,3}  -> minerai {Text(toOre),3}  -> forêt {Text(toForest),3}" +
                              $"  centre {Text(centre),4}  -> gisement {Text(objectives[0]),3}  -> relais {Text(objectives[1]),3}  -> dépôt {Text(objectives[2]),3}" +
                              $"  ennemi {Text(Nearest(true)),4}  minerai->ennemi {Text(metalToEnemy),4}" + (ally < 0 ? "" : $"  allié {Text(ally),4}"));
        }
        // In teams, a seat between two allies is farther from the enemy by design: the columns measured to the enemy do not count there.
        bool teams = sim.Players.GroupBy(p => p.Team).Any(g => g.Count() > 1);
        var spread = Enumerable.Range(0, teams ? 8 : 10).Select(i => rows.Max(r => r[i]) == rows.Min(r => r[i]) ? 0 : rows.Max(r => r[i]) - rows.Min(r => r[i])).ToArray();
        Console.WriteLine($"   écart  minerai {spread[0]}  forêt {spread[1]}  -> minerai {Text(spread[2])}  -> forêt {Text(spread[3])}  centre {Text(spread[4])}" +
                          $"  -> gisement {Text(spread[5])}  -> relais {Text(spread[6])}  -> dépôt {Text(spread[7])}" +
                          (teams ? "" : $"  ennemi {Text(spread[8])}  minerai->ennemi {Text(spread[9])}"));
        FairnessSpreads.Add(($"terre ({sim.Setup.MapType})", spread.Max()));
        if (sim.TheatreIndex(GameContent.OrbitTheatre) >= 0) PrintOrbitFairness(sim);
        if (sim.TheatreIndex(GameContent.SolarTheatre) >= 0) PrintSystemFairness(sim);
        if (sim.TheatreIndex(GameContent.GalaxyTheatre) >= 0) PrintGalaxyFairness(sim);
        if (sim.Scenario.Key != Kardashev.Sim.Scenarios.ScenarioCatalog.Default) PrintStartFairness(sim);
    }

    /// <summary>
    /// What an advanced start (--scenario, --start-age) gave each player on each map: its buildings, its units, how far its
    /// buildings stand from its anchor on average (tenths of a tile), and its technologies. The units are each nation's
    /// versions, so only their count compares; equal columns mean the same base for every seat.
    /// </summary>
    private static void PrintStartFairness(Simulation sim)
    {
        var maps = sim.Theatres.Where(t => sim.Players.Any(p => p.InTheatre(t.Index))).ToList();
        Console.WriteLine($"   départ {sim.Scenario.Key} : par carte, bâtiments, unités, distance moyenne des bâtiments à l'ancre (dixièmes de case) ; technologies");
        var rows = new List<int[]>();
        foreach (var p in sim.Players)
        {
            var figures = new List<int>();
            foreach (var t in maps)
            {
                var mine = sim.Entities.Where(e => e.Alive && e.Owner == p.Index && e.Theatre == t.Index && e.Kind != EntityKind.ResourceNode).ToList();
                var buildings = mine.Where(e => e.Kind == EntityKind.Building).ToList();
                var anchor = buildings.FirstOrDefault(e => sim.BuildingDef(e).Key == t.Def.AnchorBuilding || sim.BuildingDef(e).IsHeadquarters) ?? buildings.FirstOrDefault();
                double spread = anchor == null || buildings.Count < 2 ? 0 : buildings.Where(b => b != anchor).Average(b =>
                    Math.Sqrt(Math.Pow((b.Position.X - anchor.Position.X).Raw / (double)Kardashev.Sim.Math.Fix.OneRaw, 2) + Math.Pow((b.Position.Y - anchor.Position.Y).Raw / (double)Kardashev.Sim.Math.Fix.OneRaw, 2)));
                figures.AddRange([buildings.Count, mine.Count - buildings.Count, (int)Math.Round(spread * 10)]);
            }
            figures.Add(sim.Content.Techs.All.Count(t => p.HasTech(t.Index)));
            rows.Add([.. figures]);
            Console.WriteLine($"   p{p.Index} {p.Nation,-13}" + string.Concat(maps.Select((t, i) => $"  {t.Def.Key} {figures[3 * i]}/{figures[3 * i + 1]}/{figures[3 * i + 2]}")) + $"  technologies {figures[^1]}");
        }
        var gap = Enumerable.Range(0, rows[0].Length).Select(i => rows.Max(r => r[i]) - rows.Min(r => r[i])).ToArray();
        Console.WriteLine($"   écart        " + string.Concat(maps.Select((t, i) => $"  {t.Def.Key} {gap[3 * i]}/{gap[3 * i + 1]}/{gap[3 * i + 2]}")) + $"  technologies {gap[^1]}");
        // Counts must match exactly; the mean distance is in tenths of a tile, rounded from seats turned in fixed point.
        FairnessSpreads.Add(("départ (bâtiments, unités, technologies)", gap.Where((_, i) => i == gap.Length - 1 || i % 3 != 2).Max()));
        FairnessSpreads.Add(("départ (distance moyenne à l'ancre, dixièmes)", gap.Where((_, i) => i < gap.Length - 1 && i % 3 == 2).Max()));
    }

    /// <summary>
    /// The orbit's starts (lot E1): from each Dock, the walk to the nearest asteroid and regolith, the resources within 30
    /// tiles on foot, the walk to its Petal slot, to the globe's edge and to the nearest enemy Dock. Equal columns mean fair starts.
    /// </summary>
    private static void PrintOrbitFairness(Simulation sim)
    {
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var theatre = sim.Theatres[orbit];
        Console.WriteLine($"   orbite {theatre.Map.Width}x{theatre.Map.Height} : marche du Dock à l'astéroïde et au régolithe le plus proche, gisements à 30 cases, " +
                          "au Pétale, au globe, au Dock ennemi le plus proche");
        PrintRows(sim, "orbite", orbit, OrbitMapGenerator.DockSize, ["astéroïde", "régolithe", "à 30", "Pétale", "globe", "ennemi"], (p, dist) =>
        {
            var petal = sim.PetalSite(p)!.Value;
            return
            [
                Deposit(sim, orbit, dist, "asteroid"), Deposit(sim, orbit, dist, "regolith"), Within(sim, orbit, dist, 30),
                NearestTo(sim, orbit, dist, petal.TileX + 1, petal.TileY + 1), ToDisk(theatre, dist, OrbitMapGenerator.EarthRadius + 2),
                EnemyAnchor(sim, orbit, p, dist, OrbitMapGenerator.DockSize),
            ];
        });
    }

    /// <summary>
    /// The solar system's starts (lot E1): from each Forge, the walk to the nearest deposit of each kind, the deposits within
    /// 30 tiles on foot, the walk to the capture disk and to the nearest enemy Forge. Equal columns mean fair starts.
    /// </summary>
    private static void PrintSystemFairness(Simulation sim)
    {
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        var theatre = sim.Theatres[solar];
        var disk = theatre.Solar!;
        Console.WriteLine($"   système {theatre.Map.Width}x{theatre.Map.Height}, disque de captage {disk.CaptureInner}-{disk.CaptureOuter} : marche de la Forge " +
                          "au gisement le plus proche (ceinture, planète, hélium), gisements à 30 cases, au disque, à la Forge ennemie la plus proche");
        PrintRows(sim, "système", solar, SolarMapGenerator.ForgeSize, ["ceinture", "planète", "hélium", "à 30", "disque", "ennemi"], (p, dist) =>
        [
            Deposit(sim, solar, dist, SolarMapGenerator.BeltNode), Deposit(sim, solar, dist, SolarMapGenerator.PlanetNode),
            Deposit(sim, solar, dist, SolarMapGenerator.HeliumNode), Within(sim, solar, dist, 30),
            ToDisk(theatre, dist, disk.CaptureOuter), EnemyAnchor(sim, solar, p, dist, SolarMapGenerator.ForgeSize),
        ]);
    }

    /// <summary>
    /// The galaxy's wormhole exits (decision 84; lot 3 of plan-technique-age4.md, design-age4-galactique.md, section 1.2): from
    /// each exit's Citadel spot, the walk to the farthest of its three stars, to the nearest blue giant, to the nearest deposit
    /// of the dead stars and of the accretion disk, to the nearest ruin of no exit and to the accretion disk. The exits are
    /// drawn when the players arrive, so the enemy column is no measure here: an exit's neighbours are whoever comes out there.
    /// </summary>
    private static void PrintGalaxyFairness(Simulation sim)
    {
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        var theatre = sim.Theatres[galaxy];
        Console.WriteLine($"   galaxie {theatre.Map.Width}x{theatre.Map.Height}, {theatre.Stars.Count} étoiles, {theatre.Exits.Count} sorties du trou de ver : marche de " +
                          "chaque sortie à la plus lointaine de ses trois étoiles, à la géante bleue, à la matière d'étoile morte et du disque d'accrétion, " +
                          "à la ruine libre, au disque d'accrétion, les plus proches");
        string[] columns = ["étoiles", "géante", "morte", "accrétion", "ruine", "centre"];
        var rows = new List<int[]>();
        for (int exit = 0; exit < theatre.Exits.Count; exit++)
        {
            var zone = theatre.Exits[exit];
            var dist = Walk(sim, galaxy, zone.AnchorX, zone.AnchorY, GalaxyMapGenerator.CitadelSize);
            int[] figures =
            [
                theatre.StarsByExit.Where(s => s.Seat == exit).Max(s => ToStar(theatre, dist, s)),
                theatre.StarsByExit.Where(s => s.Kind == StarKind.BlueGiant).Min(s => ToStar(theatre, dist, s)),
                Deposit(sim, galaxy, dist, GalaxyMapGenerator.DeadStarNode), Deposit(sim, galaxy, dist, GalaxyMapGenerator.AccretionNode),
                theatre.SitesByExit.Where(s => s.Kind == SiteKind.Ruin && s.Seat < 0).Min(s => NearestTo(sim, galaxy, dist, s.TileX + 1, s.TileY + 1)),
                ToDisk(theatre, dist, GalaxyMapGenerator.AccretionOuter),
            ];
            rows.Add(figures);
            Console.WriteLine($"   sortie {exit} ({zone.AnchorX},{zone.AnchorY})  " + string.Join("  ", columns.Select((c, i) => $"{c} {Text(figures[i]),3}")));
        }
        var spread = columns.Select((_, i) => rows.Max(r => r[i]) - rows.Min(r => r[i])).ToArray();
        Console.WriteLine("   écart  " + string.Join("  ", columns.Select((c, i) => $"{c} {spread[i],3}")));
        FairnessSpreads.Add(("galaxie", spread.Max()));
    }

    /// <summary>Walk to the nearest tile of a star's disk.</summary>
    private static int ToStar(Theatre theatre, int[] dist, StarDisk star)
    {
        int best = int.MaxValue, w = theatre.Map.Width, cx = star.Centre.X.ToIntFloor(), cy = star.Centre.Y.ToIntFloor();
        for (int y = cy - star.Outer - 1; y <= cy + star.Outer + 1; y++)
            for (int x = cx - star.Outer - 1; x <= cx + star.Outer + 1; x++)
                if (theatre.Map.InBounds(x, y) && new TileDisk(star.Centre, star.Outer).Covers(x, y)) best = Math.Min(best, dist[y * w + x]);
        return best;
    }

    /// <summary>One row of figures per player, walked from its start zone's anchor, then the spread of each column (max - min).</summary>
    private static void PrintRows(Simulation sim, string map, int theatre, int anchorSize, string[] columns, Func<int, int[], int[]> row)
    {
        var rows = new List<int[]>();
        foreach (var p in sim.Players)
        {
            var zone = sim.Theatres[theatre].StartZones[p.Index];
            var figures = row(p.Index, Walk(sim, theatre, zone.AnchorX, zone.AnchorY, anchorSize));
            rows.Add(figures);
            Console.WriteLine($"   p{p.Index} ({zone.AnchorX},{zone.AnchorY})  " + string.Join("  ", columns.Select((c, i) => $"{c} {Text(figures[i]),3}")));
        }
        var spread = columns.Select((_, i) => rows.Max(r => r[i]) - rows.Min(r => r[i])).ToArray();
        Console.WriteLine("   écart  " + string.Join("  ", columns.Select((c, i) => $"{c} {spread[i],3}")));
        // In teams, a seat between two allies is farther from the enemy by design (allies side by side): that column is no measure of fairness there.
        bool teams = sim.Players.GroupBy(p => p.Team).Any(g => g.Count() > 1);
        FairnessSpreads.Add((map, spread.Where((_, i) => !(teams && columns[i] == "ennemi")).Max()));
    }

    /// <summary>Largest spread of every table printed by this run: the line that sums up the fairness of all seeds.</summary>
    private static readonly List<(string Map, int Spread)> FairnessSpreads = new();

    private static int Deposit(Simulation sim, int theatre, int[] dist, string key) =>
        sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && e.Theatre == theatre && sim.NodeDef(e).Key == key)
            .Select(e => NearestTo(sim, theatre, dist, e.TileX, e.TileY)).DefaultIfEmpty(int.MaxValue).Min();

    /// <summary>Walk to the nearest tile beside an Earth deposit of this kind: where a worker stands to gather it.</summary>
    private static int NextTo(Simulation sim, int[] dist, string key) => Beside(sim, dist, NearestDeposit(sim, dist, key));

    /// <summary>The Earth deposit of this kind nearest on foot.</summary>
    private static Entity NearestDeposit(Simulation sim, int[] dist, string key) =>
        sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && e.Theatre == Simulation.Ground && sim.NodeDef(e).Key == key)
            .MinBy(e => Beside(sim, dist, e))!;

    private static int Beside(Simulation sim, int[] dist, Entity e)
    {
        var map = sim.Theatres[Simulation.Ground].Map;
        int best = int.MaxValue;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (map.InBounds(e.TileX + dx, e.TileY + dy)) best = Math.Min(best, dist[(e.TileY + dy) * map.Width + e.TileX + dx]);
        return best;
    }

    private static int Within(Simulation sim, int theatre, int[] dist, int tiles) =>
        sim.Entities.Count(e => e.Kind == EntityKind.ResourceNode && e.Theatre == theatre && NearestTo(sim, theatre, dist, e.TileX, e.TileY) <= tiles);

    private static int EnemyAnchor(Simulation sim, int theatre, int player, int[] dist, int size) =>
        sim.Players.Where(o => sim.AreEnemies(player, o.Index)).Select(o => sim.Theatres[theatre].StartZones[o.Index])
            .Select(z => NearestTo(sim, theatre, dist, z.AnchorX + size / 2, z.AnchorY + size / 2)).DefaultIfEmpty(int.MaxValue).Min();

    /// <summary>Walk to the nearest tile whose centre lies within <paramref name="radius"/> of the map's hub (the capture disk, the globe's edge).</summary>
    private static int ToDisk(Theatre theatre, int[] dist, int radius)
    {
        int best = int.MaxValue, w = theatre.Map.Width;
        for (int y = 0; y < theatre.Map.Height; y++)
            for (int x = 0; x < w; x++)
            {
                long dx = 2 * (x - theatre.Hub.X) + 1, dy = 2 * (y - theatre.Hub.Y) + 1;
                if (dx * dx + dy * dy <= 4L * radius * radius) best = Math.Min(best, dist[y * w + x]);
            }
        return best;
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
    private static int[] Walk(Simulation sim, int theatre, int tileX, int tileY, int size)
    {
        var map = sim.Theatres[theatre].Map;
        int w = map.Width;
        var c0 = sim.Content;
        // The Earth's slopes and fords slow the walk as they slow a unit (Pathfinder): the table counts time, in tiles of flat.
        var terrain = theatre == Simulation.Ground && (map.HasRelief || map.HasFeatures)
            ? new TerrainCosts(c0.UphillSlowPercentPerUnit, c0.FordSpeedPercent, c0.IceSpeedPercent) : null;
        var cost = Enumerable.Repeat(int.MaxValue, w * map.Height).ToArray();
        var queue = new PriorityQueue<(int X, int Y), int>();
        for (int y = tileY - 1; y <= tileY + size; y++)
            for (int x = tileX - 1; x <= tileX + size; x++)
                if (map.IsWalkable(x, y)) { cost[y * w + x] = 0; queue.Enqueue((x, y), 0); }
        while (queue.TryDequeue(out var t, out int c))
        {
            if (c > cost[t.Y * w + t.X]) continue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = t.X + dx, ny = t.Y + dy;
                    if ((dx == 0 && dy == 0) || !map.IsWalkable(nx, ny)) continue;
                    int step = dx != 0 && dy != 0 ? 14 : 10;
                    int nc = c + (terrain == null ? step : step * 100 / terrain.StepPercent(map, t.X, t.Y, nx, ny));
                    if (nc >= cost[ny * w + nx]) continue;
                    cost[ny * w + nx] = nc;
                    queue.Enqueue((nx, ny), nc);
                }
        }
        return cost.Select(c => c == int.MaxValue ? c : c / 10).ToArray();
    }

    /// <summary>
    /// Walk to the middle of the Earth: to the nearest tile within two tiles of the shore of whatever fills the middle
    /// (a lake, a massif), so that every seat aims at the same ring rather than at the one bay that comes within 4 tiles.
    /// </summary>
    private static int ToCentre(Map map, int[] dist)
    {
        // In half tiles around the true middle, (size - 1) / 2: the map is symmetric about it, not about size / 2.
        int w = map.Width - 1, h = map.Height - 1, r = 4;
        bool Inside(int x, int y, int radius) => (2 * x - w) * (2 * x - w) + (2 * y - h) * (2 * y - h) <= 4 * radius * radius;
        bool Open(int radius)
        {
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    if (Inside(x, y, radius) && map.IsWalkable(x, y)) return true;
            return false;
        }
        while (r < map.Width / 4 && !Open(r)) r++;
        r += 2;
        int best = int.MaxValue;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (Inside(x, y, r)) best = Math.Min(best, dist[y * map.Width + x]);
        return best;
    }

    /// <summary>Smallest distance among the reached tiles within 4 tiles of (x, y): the target itself may be blocked.</summary>
    private static int NearestTo(Simulation sim, int theatre, int[] dist, int x, int y)
    {
        var map = sim.Theatres[theatre].Map;
        int best = int.MaxValue;
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
                if (map.InBounds(x + dx, y + dy)) best = Math.Min(best, dist[(y + dy) * map.Width + x + dx]);
        return best;
    }
}
