namespace Kardashev.Headless;

/// <summary>
/// The race to each map beyond the Earth (lot 0 of plan-technique-age4.md): does the team of the first player to arrive
/// win? Told apart for the matches where every player arrived and those where one never did, since the rule of lot 0
/// only aims at the first ones; with the mean length of the decided matches.
/// </summary>
internal static class RaceReport
{
    public static void Print(List<MatchResult> results)
    {
        Console.WriteLine("== Course aux cartes : le premier arrivé (son équipe) gagne-t-il ?");
        // One line per map beyond the Earth, in theatre order, read from the match with the most maps.
        var names = results.Select(r => r.MapNames).MaxBy(n => n.Length) ?? [];
        for (int t = 1; t < names.Length; t++)
        {
            int theatre = t;
            Print(results, names[t], p => p.ArrivedOn(theatre));
        }
        var decided = results.Where(r => r.WinningTeam >= 0).ToList();
        string length = decided.Count == 0 ? "-" : $"{decided.Average(r => r.Ticks) / (double)Kardashev.Sim.Simulation.TicksPerSecond / 60:0.0} min";
        Console.WriteLine($"   parties décidées {decided.Count} sur {results.Count}, durée moyenne des parties décidées {length}");
        var beams = decided.Where(r => r.Victory == Kardashev.Sim.VictoryKind.GreatBeam).ToList();
        if (beams.Count > 0)
            Console.WriteLine($"   Grand Faisceau vainqueur : attente des adversaires {beams.Average(r => r.Players.Where((_, i) => r.Teams[i] == r.WinningTeam).Max(p => p.BeamWaitSeconds)) / 60:0.0} min en moyenne ({beams.Count} parties)");
        Console.WriteLine($"   Grand Faisceau achevé détruit : {results.Sum(r => r.Players.Sum(p => p.BeamsLostWaiting))} pendant l'attente des adversaires, "
            + $"{results.Sum(r => r.Players.Sum(p => p.BeamsLostCounting))} pendant le décompte");
    }

    /// <summary>Whose complete Grand Faisceau waits for its enemies, before a step: a loss in that step is a loss during the wait.</summary>
    public static bool[] BeamsWaiting(Kardashev.Sim.Simulation sim) => sim.Players.Select(p => sim.GreatBeamWaiting(p.Index)).ToArray();

    /// <summary>Counts each complete Grand Faisceau destroyed in the last step, by whether it was waiting (lot 0) or counting down.</summary>
    public static void CountBeamLosses(Kardashev.Sim.Simulation sim, bool[] waiting, PlayerStats[] stats)
    {
        foreach (var ev in sim.Events)
        {
            if (ev.Type != Kardashev.Sim.SimEventType.GreatBeamCancelled || ev.B < 0 || ev.B >= stats.Length) continue;
            if (waiting[ev.B]) stats[ev.B].BeamsLostWaiting++;
            else stats[ev.B].BeamsLostCounting++;
        }
    }

    private static void Print(List<MatchResult> results, string map, Func<PlayerStats, int> arrival)
    {
        var all = new Tally();
        var missing = new Tally();
        int together = 0;
        foreach (var r in results)
        {
            var seconds = r.Players.Select(arrival).ToArray();
            var arrived = seconds.Where(s => s >= 0).ToList();
            // Every player starts there (a starting point beyond the map's age): no race to measure.
            if (arrived.Count == 0 || arrived.All(s => s == 0)) continue;
            int first = Array.IndexOf(seconds, arrived.Min());
            if (seconds.Count(s => s == seconds[first]) > 1) { together++; continue; }
            var tally = arrived.Count == seconds.Length ? all : missing;
            tally.Add(r, first, arrived.Count == seconds.Length ? arrived.Max() - seconds[first] : -1);
        }
        Console.WriteLine($"   {map,-17} tous arrivés : {all} ; un joueur jamais arrivé : {missing} ; arrivés à la même seconde : {together}");
    }

    private sealed class Tally
    {
        private int _games, _decided, _firstWon;
        private readonly List<int> _gaps = new();

        public void Add(MatchResult r, int first, int gap)
        {
            _games++;
            if (gap >= 0) _gaps.Add(gap);
            if (r.WinningTeam < 0) return;
            _decided++;
            if (r.Teams[first] == r.WinningTeam) _firstWon++;
        }

        public override string ToString()
        {
            string share = _decided == 0 ? "-" : $"{_firstWon * 100 / _decided} %";
            string gap = _gaps.Count == 0 ? "" : $", écart moyen {_gaps.Average() / 60:0.0} min";
            return $"{_games} parties, le premier gagne {_firstWon} décidées sur {_decided} ({share}){gap}";
        }
    }
}
