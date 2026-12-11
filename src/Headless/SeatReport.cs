namespace Kardashev.Headless;

/// <summary>
/// Who wins by seat (by team when teams hold several seats) and by nation, against what chance alone would give.
/// The seat must never decide a match: this is the guard measure of rapport-biais-siege.md. Nations are measured apart,
/// so a nation that wins more is not read as a seat that wins more (the first seat used to be always the same nation).
/// A nation that every player of a match shares tells nothing and counts for nothing.
/// </summary>
internal static class SeatReport
{
    /// <summary>
    /// Standard deviations from chance beyond which a line is flagged. A line keeps its worst seat and its worst nation, so
    /// chance alone flags about one line in 30: an alarm on one line is a reason to measure more seeds, not a verdict.
    /// </summary>
    private const double Alarm = 2.5;

    public static void PrintHeader()
    {
        Console.WriteLine($"== Équité des sièges et des pays (victoires, et écart au hasard en écarts types ; « ÉCART » au-delà de {Alarm:0.0})");
    }

    public static void Print(string label, IReadOnlyList<MatchResult> results)
    {
        var decided = results.Where(r => r.WinningTeam >= 0).ToList();
        if (decided.Count == 0) { Console.WriteLine($"{label,-20} aucune partie décidée"); return; }
        var (seats, seatZ) = Seats(decided);
        var (nations, nationZ) = Nations(decided);
        string flag = Math.Max(seatZ, nationZ) >= Alarm ? "   ÉCART" : "";
        string nationText = nations.Length == 0 ? "-" : $"{nations} ({nationZ:0.0} σ)";
        Console.WriteLine($"{label,-20} sièges : {seats} sur {decided.Count} ({seatZ:0.0} σ)   pays : {nationText}{flag}");
    }

    /// <summary>Wins of each team, and the largest gap to its share of the players (a team of two in 1v2 wins more by right).</summary>
    private static (string Text, double Z) Seats(List<MatchResult> decided)
    {
        int teams = decided.Max(r => r.Teams.Max()) + 1;
        bool solo = decided.All(r => r.Teams.Distinct().Count() == r.Teams.Length);
        var wins = new int[teams];
        var expected = new double[teams];
        var variance = new double[teams];
        foreach (var r in decided)
        {
            wins[r.WinningTeam]++;
            for (int t = 0; t < teams; t++)
            {
                double share = r.Teams.Count(x => x == t) / (double)r.Teams.Length;
                expected[t] += share;
                variance[t] += share * (1 - share);
            }
        }
        double z = Enumerable.Range(0, teams).Where(t => variance[t] > 0).Select(t => Math.Abs(wins[t] - expected[t]) / Math.Sqrt(variance[t])).DefaultIfEmpty(0).Max();
        return (string.Join(" / ", wins.Select((w, t) => $"{(solo ? "p" : "équipe ")}{t} {w}")), z);
    }

    /// <summary>
    /// Wins of each nation (a team win split among its players), against its expected share: the part of the players
    /// of the match it had. The largest gap among the nations that did not always play every seat.
    /// </summary>
    private static (string Text, double Z) Nations(List<MatchResult> decided)
    {
        var names = decided.SelectMany(r => r.Players.Select(p => p.Nation)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        var parts = new List<string>();
        double worst = 0;
        foreach (var nation in names)
        {
            double wins = 0, expected = 0, variance = 0;
            foreach (var r in decided)
            {
                var winners = r.Players.Where((_, i) => r.Teams[i] == r.WinningTeam).ToList();
                wins += winners.Count(p => p.Nation == nation) / (double)winners.Count;
                double share = r.Players.Count(p => p.Nation == nation) / (double)r.Players.Length;
                expected += share;
                variance += share * (1 - share);
            }
            if (variance <= 0) continue;
            parts.Add($"{nation} {wins:0.#}");
            worst = Math.Max(worst, Math.Abs(wins - expected) / Math.Sqrt(variance));
        }
        return (string.Join(" / ", parts), worst);
    }
}
