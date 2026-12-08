using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>
/// One player's solar system, at the end of the match (or at the last second before its defeat): Segments, Flux
/// made and stocks, and the anchors it holds on each map (plan-technique-age3.md, lot 8).
/// </summary>
internal sealed class SystemStats
{
    /// <summary>Second the first Segment was finished (-1 = never), most Segments held at once, Segments at the end.</summary>
    public int FirstSegment = -1, PeakSegments, Segments;
    /// <summary>Flux paid by the Forges and the Segments over the match, whatever was spent of it.</summary>
    public Fix FluxMade;
    /// <summary>Stocks at the end, by the map that makes them: the Earth (Food, Materials, Credits), the orbit, the system.</summary>
    public int Food, Materials, Credits, Compute, AdvancedMaterials, OrbitalMass, Helium3, Flux;
    /// <summary>Anchors standing at the end, finished or not like for CheckVictory, by map (the HQ, the Dock, the Forge).</summary>
    public int[] Anchors = [];
}

/// <summary>Reads the solar system of every player once a second, in matches with three maps; never touches the simulation.</summary>
internal static class SystemObserver
{
    public static void Observe(Simulation sim, PlayerStats[] stats, int second)
    {
        int maps = sim.Theatres.Count;
        var anchors = new int[stats.Length, maps];
        var segments = new int[stats.Length];
        var flux = new Fix[stats.Length];
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Building || e.Owner < 0 || e.Owner >= stats.Length) continue;
            var def = sim.BuildingDef(e);
            // Like CheckVictory, a standing anchor holds its map even unfinished; only finished buildings make Flux or count as Segments.
            if (def.Key == sim.Theatres[e.Theatre].Def.AnchorBuilding) anchors[e.Owner, e.Theatre]++;
            if (!e.IsComplete) continue;
            if (def.Key == GameContent.SwarmSegmentKey) segments[e.Owner]++;
            // The same rule as Simulation.UpdateBuildings: a building on strike makes nothing.
            if (def.FluxPerMinute > 0 && !e.IsOnStrike(sim.Tick)) flux[e.Owner] += Simulation.FluxPerSecond(sim.Players[e.Owner], def);
        }
        for (int p = 0; p < stats.Length; p++)
        {
            var player = sim.Players[p];
            if (player.Defeated) continue;
            var s = stats[p].System ??= new SystemStats();
            s.Segments = segments[p];
            s.PeakSegments = Math.Max(s.PeakSegments, segments[p]);
            if (s.FirstSegment < 0 && segments[p] > 0) s.FirstSegment = second;
            s.FluxMade += flux[p];
            s.Food = player.Food.ToIntFloor();
            s.Materials = player.Materials.ToIntFloor();
            s.Credits = player.Credits.ToIntFloor();
            s.Compute = player.Compute.ToIntFloor();
            s.AdvancedMaterials = player.AdvancedMaterials.ToIntFloor();
            s.OrbitalMass = player.OrbitalMass.ToIntFloor();
            s.Helium3 = player.Helium3.ToIntFloor();
            s.Flux = player.Flux.ToIntFloor();
            s.Anchors = Enumerable.Range(0, maps).Select(t => anchors[p, t]).ToArray();
        }
    }
}

/// <summary>The tables of the solar system in --series and --bots: printed only when the matches have three maps.</summary>
internal static class SystemReport
{
    public static bool HasSystem(IEnumerable<MatchResult> results) => results.Any(r => r.MapNames.Length > 2);

    /// <summary>
    /// By level: Segments, Flux made and stocks at the end, grouped by the map that makes them. A level whose bots
    /// never raise a Segment shows 0 here, said in words below the table: nothing is hidden.
    /// </summary>
    public static void PrintLevels(IEnumerable<string> levels, List<MatchResult> results)
    {
        Console.WriteLine("== Système solaire par niveau (moyennes par joueur ; stocks à la fin, ou juste avant la défaite)");
        string[] header = ["niveau", "1er Segment (joueurs / heure moy.)", "Segments pic / fin", "Flux produit",
            "Terre : Nourr. / Matér. / Crédits", "Orbite : Calcul / Mat.av / Masse / He3", "Système : Flux"];
        int[] widths = header.Select(h => h.Length).ToArray();
        widths[0] = 17;
        Console.WriteLine(Row(header, widths));
        foreach (var level in levels)
        {
            var ps = Players(results, level);
            if (ps.Count == 0) continue;
            var first = ps.Where(s => s.FirstSegment >= 0).Select(s => s.FirstSegment).ToList();
            string firstText = first.Count == 0 ? $"0/{ps.Count}" : $"{first.Count}/{ps.Count} {MatchRunner.Clock((int)first.Average()).Trim()}";
            string Avg(Func<SystemStats, int> f) => $"{ps.Average(f):0}";
            Console.WriteLine(Row([level, firstText, $"{ps.Average(s => s.PeakSegments):0.0} / {ps.Average(s => s.Segments):0.0}", Avg(s => s.FluxMade.ToIntFloor()),
                $"{Avg(s => s.Food)} / {Avg(s => s.Materials)} / {Avg(s => s.Credits)}",
                $"{Avg(s => s.Compute)} / {Avg(s => s.AdvancedMaterials)} / {Avg(s => s.OrbitalMass)} / {Avg(s => s.Helium3)}",
                Avg(s => s.Flux)], widths));
        }
        if (results.SelectMany(r => r.Players).All(p => p.System is not { PeakSegments: > 0 }))
            Console.WriteLine("   aucun Segment posé dans ces parties : les bots ne construisent pas encore dans le système solaire, seuls la Forge et le départ y travaillent.");
    }

    /// <summary>
    /// By pairing and by map: the anchors held at the end (average per player) and how many players still hold one.
    /// A map lost by everybody reads 0.0 (0/N).
    /// </summary>
    public static void PrintAnchors(List<(string A, string B)> pairings, int games, List<MatchResult> results)
    {
        var names = results.First(r => r.MapNames.Length > 2).MapNames;
        Console.WriteLine("== Ancres tenues par carte à la fin (moyenne par joueur, joueurs qui en tiennent au moins une ; vaincu : juste avant sa défaite)");
        var widths = new[] { 19 }.Concat(names.Select(n => Math.Max(n.Length, 14))).ToArray();
        Console.WriteLine(Row(["affrontement", .. names], widths));
        int k = 0;
        foreach (var (a, b) in pairings)
        {
            var ps = results.Skip(k).Take(games).SelectMany(r => r.Players).Select(p => p.System).OfType<SystemStats>().ToList();
            k += games;
            var cells = names.Select((_, t) =>
            {
                var held = ps.Select(s => t < s.Anchors.Length ? s.Anchors[t] : 0).ToList();
                return $"{(held.Count == 0 ? 0 : held.Average()):0.0} ({held.Count(n => n > 0)}/{held.Count})";
            });
            Console.WriteLine(Row([$"{a} vs {b}", .. cells], widths));
        }
    }

    /// <summary>One line per player under PrintMatch, in matches with three maps.</summary>
    public static void PrintPlayer(PlayerStats p, string[] mapNames)
    {
        if (p.System is not { } s) return;
        string anchors = string.Join(" ", mapNames.Select((n, t) => $"{n} {(t < s.Anchors.Length ? s.Anchors[t] : 0)}"));
        Console.WriteLine($"      système : Segments {s.Segments} (pic {s.PeakSegments}, 1er {MatchRunner.Clock(s.FirstSegment).Trim()}), Flux produit {s.FluxMade.ToIntFloor()}, " +
                          $"stocks Flux {s.Flux} mat.av {s.AdvancedMaterials} masse {s.OrbitalMass} he3 {s.Helium3} calcul {s.Compute} ; ancres {anchors}");
    }

    /// <summary>The minute line of a player in a match with three maps (--bots): Flux, Segments, and what stands in the system.</summary>
    public static void PrintStatus(Simulation sim, PlayerState p)
    {
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        int segments = 0, forges = 0, swarms = 0, ships = 0;
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != p.Index || e.Theatre != solar) continue;
            if (e.Kind == EntityKind.Building)
            {
                string key = sim.BuildingDef(e).Key;
                if (key == GameContent.SwarmSegmentKey) segments++;
                else if (key == GameContent.StellarForgeKey) forges++;
            }
            else if (e.Kind == EntityKind.Unit)
            {
                if (sim.UnitDef(e).CanGather) swarms++; else ships++;
            }
        }
        string open = p.InTheatre(solar) ? "ouvert" : p.PetalDone ? "perdu" : "fermé";
        Console.WriteLine($"      âge 3 : système {open}, Flux {p.Flux.ToIntFloor()}, Segments {segments}, Forges {forges}, Essaims {swarms}, vaisseaux {ships}");
    }

    private static string Row(string[] cells, int[] widths) =>
        string.Join("  ", cells.Select((c, i) => c.PadRight(widths[i]))).TrimEnd();

    private static List<SystemStats> Players(List<MatchResult> results, string level) =>
        results.SelectMany(r => r.Players).Where(p => p.Bot == level).Select(p => p.System).OfType<SystemStats>().ToList();
}
