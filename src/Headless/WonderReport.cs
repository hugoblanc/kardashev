using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>
/// One player at the second a Grand Faisceau site is laid: maps held, army value by map (the base price of every
/// combat unit standing, all stocks added up), Segments standing and Flux made so far.
/// </summary>
internal sealed record PlayerSnapshot(int Player, int Team, int Maps, int[] Army, int Segments, int FluxMade)
{
    public int ArmyTotal => Army.Sum();
}

/// <summary>A Grand Faisceau site laid by <paramref name="Player"/>, and every player at that second.</summary>
internal sealed record WonderSite(int Second, int Player, PlayerSnapshot[] Players);

/// <summary>
/// The wonder of age 3 measured (plan-technique-age3.md, lot 10 and risk « La merveille décide toutes les parties à
/// plusieurs »): how many matches end by the Grand Faisceau, and for each of them whether the player who laid it
/// already led clearly when its site was laid. If so, the wonder only seals a match already won.
/// </summary>
internal static class WonderReport
{
    /// <summary>Army ratio over the strongest enemy above which a lead counts as clear.</summary>
    public const double ClearArmyRatio = 1.5;
    /// <summary>Segments ahead of the best enemy for a clear lead (a quarter of the 20 the Grand Faisceau needs).</summary>
    public const int ClearSegments = 5;

    public static PlayerSnapshot[] Snapshot(Simulation sim, PlayerStats[] stats)
    {
        int maps = sim.Theatres.Count;
        var army = new int[stats.Length, maps];
        var segments = new int[stats.Length];
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner < 0 || e.Owner >= stats.Length) continue;
            if (e.Kind == EntityKind.Unit && sim.UnitDef(e) is { CanGather: false, Damage: > 0 } def)
                army[e.Owner, e.Theatre] += Cost.Kinds.Sum(k => def.Cost[k]);
            else if (e.Kind == EntityKind.Building && e.IsComplete && sim.BuildingDef(e).Key == GameContent.SwarmSegmentKey) segments[e.Owner]++;
        }
        return sim.Players.Take(stats.Length).Select(p => new PlayerSnapshot(p.Index, p.Team,
            p.Defeated ? 0 : System.Numerics.BitOperations.PopCount((uint)p.EnteredTheatres),
            Enumerable.Range(0, maps).Select(t => army[p.Index, t]).ToArray(), segments[p.Index],
            stats[p.Index].System?.FluxMade.ToIntFloor() ?? 0)).ToArray();
    }

    /// <summary>Why the player who laid the site led clearly then (French), or null when it did not.</summary>
    public static string? ClearLead(WonderSite site)
    {
        var me = site.Players[site.Player];
        var enemies = site.Players.Where(p => p.Team != me.Team && p.Maps > 0).ToList();
        if (enemies.Count == 0) return "plus aucun ennemi debout";
        var reasons = new List<string>();
        if (me.Maps > enemies.Max(p => p.Maps)) reasons.Add("plus de cartes");
        int bestArmy = enemies.Max(p => p.ArmyTotal);
        if (me.ArmyTotal >= ClearArmyRatio * Math.Max(1, bestArmy)) reasons.Add($"armée x{me.ArmyTotal / (double)Math.Max(1, bestArmy):0.0}");
        if (me.Segments >= enemies.Max(p => p.Segments) + ClearSegments) reasons.Add("Segments");
        return reasons.Count == 0 ? null : string.Join(", ", reasons);
    }

    /// <summary>
    /// The ends of the matches, then one line per match won by the Grand Faisceau: the winner's last site, against the
    /// strongest enemy at that second, and whether the winner already led clearly.
    /// </summary>
    public static void Print(List<MatchResult> results)
    {
        var finished = results.Where(r => r.WinningTeam >= 0).ToList();
        var byWonder = finished.Where(r => r.Victory == VictoryKind.GreatBeam).ToList();
        Console.WriteLine($"== Grand Faisceau : {byWonder.Count} fins par la merveille sur {finished.Count} parties finies ({results.Count} jouées) ; " +
                          $"fins : {string.Join(" ", finished.GroupBy(r => r.Victory).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"))}");
        int sites = results.Sum(r => r.Wonders.Count), lost = results.Sum(r => r.Wonders.Count - (r.Victory == VictoryKind.GreatBeam ? 1 : 0));
        Console.WriteLine($"   chantiers posés {sites}, dont {lost} sans victoire (détruits, ou partie finie avant) ; " +
                          $"poseurs qui ne gagnent pas : {results.Count(r => r.Wonders.Any(w => r.WinningTeam >= 0 && r.Players.Length > w.Player && Team(r, w.Player) != r.WinningTeam))} parties");
        if (byWonder.Count == 0) return;
        Console.WriteLine($"   graine  gagnant  chantier  cartes (lui / ennemi max)  armée {string.Join("+", byWonder[0].MapNames)} (lui / ennemi max)  Segments (lui / ennemi max)  menait nettement ?");
        int clear = 0;
        foreach (var r in byWonder)
        {
            var site = r.Wonders.Last(w => Team(r, w.Player) == r.WinningTeam);
            var me = site.Players[site.Player];
            var enemies = site.Players.Where(p => p.Team != me.Team).ToList();
            var strongest = enemies.OrderByDescending(p => p.ArmyTotal).First();
            string? lead = ClearLead(site);
            if (lead != null) clear++;
            Console.WriteLine($"   {r.Seed,6}  p{site.Player,-6}  {MatchRunner.Clock(site.Second)}    {me.Maps} / {enemies.Max(p => p.Maps)}                     " +
                              $"{Army(me),-22} / {Army(strongest),-22}  {me.Segments,2} / {enemies.Max(p => p.Segments),2}                   {lead ?? "non"}");
        }
        Console.WriteLine($"   le poseur menait déjà nettement (plus de cartes, armée x{ClearArmyRatio:0.0}, ou {ClearSegments} Segments d'avance) dans {clear} fins par merveille sur {byWonder.Count}");
    }

    private static int Team(MatchResult r, int player) => r.Teams[player];

    private static string Army(PlayerSnapshot p) => $"{p.ArmyTotal} ({string.Join("+", p.Army)})";
}
