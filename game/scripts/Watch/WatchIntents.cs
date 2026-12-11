using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Client.Match;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Watch;

/// <summary>What one AI is after, in a few words: its army (how big, where, gathering or attacking) and its goal.</summary>
public readonly record struct Intent(int Player, int Age, int Army, string ArmyMap, string Stance, string Goal, bool Out);

/// <summary>
/// Reads what each AI is doing from the simulation and the bot's own state (its attack phase, its Planetary plan), the
/// same figures the headless commentary prints every minute. Reads only: no effect on the match.
/// </summary>
public static class WatchIntents
{
    public static List<Intent> Read(Simulation sim, IReadOnlyList<IBot> bots)
    {
        int n = sim.Players.Count;
        var army = new int[n, sim.Theatres.Count];
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner >= 0 && e.Kind == EntityKind.Unit && MatchStats.IsMilitary(sim.UnitDef(e))) army[e.Owner, e.Theatre]++;
        var list = new List<Intent>();
        foreach (var p in sim.Players)
        {
            int total = 0, where = Simulation.Ground;
            for (int t = 0; t < sim.Theatres.Count; t++)
            {
                total += army[p.Index, t];
                if (army[p.Index, t] > army[p.Index, where]) where = t;
            }
            var bot = bots.OfType<SkirmishBot>().FirstOrDefault(b => b.Player == p.Index);
            list.Add(new Intent(p.Index, p.Age, total, sim.Theatres[where].Def.Name, Stance(bot, total), Goal(sim, p, bot), p.Defeated));
        }
        return list;
    }

    private static string Stance(SkirmishBot? bot, int army) => bot?.Phase switch
    {
        _ when army == 0 => "pas d'armée",
        "Attack" => "attaque",
        "Retreat" => "se replie",
        "Gather" => "rassemble",
        _ => "",
    };

    /// <summary>The furthest thing the player is building toward, from the end of the match backwards.</summary>
    private static string Goal(Simulation sim, PlayerState p, SkirmishBot? bot)
    {
        if (p.Rioting) return "émeutes : plus aucune unité formée";
        if (p.GreatBeamActive) return $"Grand Faisceau : décompte {sim.GreatBeamProgressPercent(p.Index)} %";
        if (sim.FindGreatBeam(p.Index) is { } beam) return $"Grand Faisceau en chantier {Built(sim, beam)} %";
        if (p.Age >= 3) return $"Segments d'essaim : {sim.StandingSegments(p.Index)} sur {sim.Content.GreatBeamSegments}";
        if (p.PetalActive) return $"Premier Pétale : décompte {sim.PetalProgressPercent(p.Index)} %";
        if (sim.FindPetal(p.Index) is { } petal) return $"Premier Pétale en chantier {Built(sim, petal)} %";
        if (p.Age == 2) return "développe l'orbite";
        if (p.PlanetaryActive) return $"Projet planétaire : {sim.PlanetaryProgressPercent(p.Index)} %";
        if (bot?.PlanetaryCommitted == true) return "prépare le Projet planétaire";
        if (!p.GeniusHosted && p.GeniusGauge.ToIntFloor() >= sim.Content.Rules.GeniusGaugeMax) return "accueille son génie";
        return "développe son économie";
    }

    private static int Built(Simulation sim, Entity site) =>
        site.IsComplete ? 100 : System.Math.Clamp(site.BuildProgress.ToIntFloor() * 100 / System.Math.Max(1, sim.BuildingDef(site).BuildTicks), 0, 99);
}
