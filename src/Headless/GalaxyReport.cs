using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>One player's galaxy (age 4), at the end of the match or at the last second before its defeat (lot 8 of plan-technique-age4.md).</summary>
internal sealed class GalaxyStats
{
    /// <summary>Stars its team held at the end, and at most at once; the Type III threshold of the match.</summary>
    public int Stars, PeakStars, Threshold;
    /// <summary>Second its team first held a star (-1 = never).</summary>
    public int FirstStar = -1;
    /// <summary>Exotic matter in stock at the end.</summary>
    public int ExoticMatter;
    /// <summary>Finished buildings and units in the galaxy at the end; OtherUnits: every unit but the Replicators (probes, ships).</summary>
    public int Citadels, Collectors, Replicators, OtherUnits;
    /// <summary>The galaxy's theatre index in this match.</summary>
    public int Theatre;
}

/// <summary>Reads the galaxy of every player once a second, in matches with four maps; never touches the simulation.</summary>
internal static class GalaxyObserver
{
    public static void Observe(Simulation sim, PlayerStats[] stats, int second)
    {
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        if (galaxy < 0) return;
        var holders = sim.StarHolders(galaxy);
        var citadels = new int[stats.Length];
        var collectors = new int[stats.Length];
        var replicators = new int[stats.Length];
        var ships = new int[stats.Length];
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Theatre != galaxy || e.Owner < 0 || e.Owner >= stats.Length) continue;
            if (e.Kind == EntityKind.Building && e.IsComplete)
            {
                string key = sim.BuildingDef(e).Key;
                if (key == GameContent.CitadelKey) citadels[e.Owner]++;
                else if (key == GameContent.StellarCollectorKey) collectors[e.Owner]++;
            }
            else if (e.Kind == EntityKind.Unit)
            {
                if (sim.UnitDef(e).Key == GameContent.ReplicatorKey) replicators[e.Owner]++; else ships[e.Owner]++;
            }
        }
        int threshold = sim.TypeIIIThreshold;
        for (int p = 0; p < stats.Length; p++)
        {
            var player = sim.Players[p];
            if (player.Defeated) continue;
            var g = stats[p].Galaxy ??= new GalaxyStats();
            g.Stars = holders.Count(h => h == player.Team);
            g.PeakStars = Math.Max(g.PeakStars, g.Stars);
            if (g.FirstStar < 0 && g.Stars > 0) g.FirstStar = second;
            g.Threshold = threshold;
            g.Theatre = galaxy;
            g.ExoticMatter = player.ExoticMatter.ToIntFloor();
            (g.Citadels, g.Collectors, g.Replicators, g.OtherUnits) = (citadels[p], collectors[p], replicators[p], ships[p]);
        }
    }
}

/// <summary>The galaxy's tables in --series, --bots and --teams: printed only when the matches have four maps.</summary>
internal static class GalaxyReport
{
    /// <summary>
    /// Default --minutes of a bot match at age 4 that starts with the system or the galaxy open: none ends by a galactic
    /// victory before lots 6c (victories) and 7b (bots in the galaxy).
    /// </summary>
    public const int CappedMinutes = 30;

    /// <summary>
    /// --minutes is capped for the bot match modes only (--series, --bots, --teams, --players, --arrivals, --perf), at
    /// age 4, from the "systeme" or "galaxie" start, and when --minutes is not given. Fairness plays nothing.
    /// </summary>
    public static bool CapsDefaultLength(Dictionary<string, string> opts)
    {
        if (MatchRunner.MaxAge < 4 || opts.ContainsKey("minutes") || opts.ContainsKey("fairness")) return false;
        if ((Kardashev.Sim.Scenarios.ScenarioCatalog.Find(MatchRunner.Scenario)?.MinAge ?? 1) < 3) return false;
        string[] modes = ["series", "bots", "teams", "players", "arrivals", "perf"];
        return modes.Any(opts.ContainsKey);
    }

    public static bool HasGalaxy(IEnumerable<MatchResult> results) => results.Any(r => r.MapNames.Length > 3);

    /// <summary>What every age 4 output says with its results: matches stopped by the time limit, whose length is no measure.</summary>
    public static string CapNotice(int minutes) =>
        $"âge 4 : parties arrêtées à {minutes} min ; aucune ne finit par une victoire galactique avant les lots 6c (victoires) et 7b (bots dans la galaxie), " +
        "une durée égale à cette limite n'est donc pas une durée de partie";

    /// <summary>By level: arrival, stars held against the Type III threshold, Exotic matter and what stands in the galaxy at the end.</summary>
    public static void PrintLevels(IEnumerable<string> levels, List<MatchResult> results)
    {
        if (results.SelectMany(r => r.Players).Select(p => p.Galaxy).OfType<GalaxyStats>().FirstOrDefault() is not { } any) return;
        int galaxy = any.Theatre;
        Console.WriteLine("== Galaxie par niveau (moyennes par joueur ; à la fin, ou juste avant la défaite ; étoiles : celles de son équipe)");
        string[] header = ["niveau", "galaxie ouverte (joueurs / heure moy.)", "1re étoile tenue", "étoiles pic / fin / seuil", "Matière exotique stock / rapportée",
            "Citadelles / Collecteurs / Réplicateurs / autres unités"];
        int[] widths = header.Select(h => h.Length).ToArray();
        widths[0] = 17;
        Console.WriteLine(Row(header, widths));
        foreach (var level in levels)
        {
            var players = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            var ps = players.Select(p => p.Galaxy).OfType<GalaxyStats>().ToList();
            if (ps.Count == 0) continue;
            // Every player of the level, like the arrival column: brought back to a Citadel on the galaxy, whatever the kind
            // (only the Exotic matter is gathered there today).
            var brought = players.Select(p => p.GatheredOn.ElementAtOrDefault(galaxy)).ToList();
            string arrived = When(players.Select(p => p.ArrivedOn(galaxy)).ToList());
            string first = When(ps.Select(g => g.FirstStar).ToList());
            Console.WriteLine(Row([level, arrived, first,
                $"{ps.Average(g => g.PeakStars):0.0} / {ps.Average(g => g.Stars):0.0} / {ps.Average(g => g.Threshold):0}",
                $"{ps.Average(g => g.ExoticMatter):0} / {brought.Average():0}",
                $"{ps.Average(g => g.Citadels):0.0} / {ps.Average(g => g.Collectors):0.0} / {ps.Average(g => g.Replicators):0.0} / {ps.Average(g => g.OtherUnits):0.0}"], widths));
        }
        if (results.SelectMany(r => r.Players).All(p => p.Galaxy is not { PeakStars: > 0 }))
            Console.WriteLine("   aucune étoile tenue dans ces parties : les bots ne jouent pas encore la galaxie (lot 7b), seuls le départ et le Grand Faisceau y posent quelque chose.");
    }

    /// <summary>Matches stopped by --minutes when the galaxy was open: said once, under the tables, with how many.</summary>
    public static void PrintCap(List<MatchResult> results, int minutes)
    {
        int open = results.Count(r => r.MapNames.Length > 3 && r.WinningTeam < 0);
        if (open == 0) return;
        Console.WriteLine($"== {CapNotice(minutes)} : {open} parties sur {results.Count} arrêtées par la limite");
    }

    /// <summary>One line per player under PrintMatch, in matches with four maps.</summary>
    public static void PrintPlayer(PlayerStats p)
    {
        if (p.Galaxy is not { } g) return;
        Console.WriteLine($"      galaxie : ouverte {MatchRunner.Clock(p.ArrivedOn(g.Theatre)).Trim()}, étoiles {g.Stars} (pic {g.PeakStars}, seuil {g.Threshold}, 1re {MatchRunner.Clock(g.FirstStar).Trim()}), " +
                          $"Matière exotique {g.ExoticMatter}, Citadelles {g.Citadels}, Collecteurs {g.Collectors}, Réplicateurs {g.Replicators}, autres unités {g.OtherUnits}");
    }

    /// <summary>The minute line of a player in a match with four maps (--bots): what it holds in the galaxy.</summary>
    public static void PrintStatus(Simulation sim, PlayerState p)
    {
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        int citadels = 0, collectors = 0, replicators = 0;
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != p.Index || e.Theatre != galaxy) continue;
            // Finished buildings only, like GalaxyObserver: the two lines of a match agree.
            if (e.Kind == EntityKind.Building && e.IsComplete)
            {
                string key = sim.BuildingDef(e).Key;
                if (key == GameContent.CitadelKey) citadels++;
                else if (key == GameContent.StellarCollectorKey) collectors++;
            }
            else if (e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.ReplicatorKey) replicators++;
        }
        string open = p.InTheatre(galaxy) ? "ouverte" : p.GreatBeamDone ? "perdue" : "fermée";
        Console.WriteLine($"      âge 4 : galaxie {open}, étoiles {sim.StarsHeld(p.Index)}/{sim.TypeIIIThreshold}, Matière exotique {p.ExoticMatter.ToIntFloor()}, " +
                          $"Citadelles {citadels}, Collecteurs {collectors}, Réplicateurs {replicators}");
    }

    private static string When(List<int> seconds)
    {
        var v = seconds.Where(s => s >= 0).ToList();
        return v.Count == 0 ? $"0/{seconds.Count}" : $"{v.Count}/{seconds.Count} {MatchRunner.Clock((int)v.Average()).Trim()}";
    }

    private static string Row(string[] cells, int[] widths) =>
        string.Join("  ", cells.Select((c, i) => c.PadRight(widths[i]))).TrimEnd();
}
