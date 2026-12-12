using System.Collections.Generic;
using System.Threading.Tasks;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Bots.Balance;

/// <summary>One match between two nations played by bots of the same level. <see cref="Winner"/>: +1 A, -1 B, 0 draw.</summary>
public sealed record NationDuel(ulong Seed, string NationA, string NationB, bool ASeat0, int Winner, int Ticks);

/// <summary>A nation's record over a series: its wins, losses and draws, against every other nation.</summary>
public sealed record NationRecord(string Nation, int Wins, int Losses, int Draws)
{
    public int Decided => Wins + Losses;
    /// <summary>Share of its decided matches it won, 0 to 1 (0.5 with none decided).</summary>
    public double Rate => Decided == 0 ? 0.5 : Wins / (double)Decided;
    /// <summary>Distance from an even split, in standard deviations of chance.</summary>
    public double Sigma => Decided == 0 ? 0 : System.Math.Abs(Wins - Decided / 2.0) / (System.Math.Sqrt(Decided) / 2);
}

/// <summary>
/// The balance of the civilisations (docs/design/civilisations/GABARIT.md): every pair of nations played by bots of the
/// same level, the nations swapping seats from one game to the next so that the seat never decides (rapport-biais-siege.md).
/// Used by the headless table (--nation-table) and by the guard test of the nations.
/// </summary>
public static class NationBalance
{
    /// <summary>
    /// The band around an even split, for the wide measure (--nation-table, --nation-check): above this rate or below 1 - it,
    /// a nation is out of balance.
    /// </summary>
    public const double Threshold = 0.60;
    /// <summary>
    /// The wider band of the guard (NationBalanceTests): at 144 games a nation, the band of the wide measure would fail about
    /// one change of simulation in six on nations that only drift by chance around 45 or 55 % (review of 12/12).
    /// </summary>
    public const double GuardThreshold = 0.65;
    /// <summary>A verdict also needs this gap from chance, in standard deviations: a series of bot games is noisy.</summary>
    public const double Sigmas = 3.0;

    /// <summary>Out of the band from 1 - <paramref name="threshold"/> to <paramref name="threshold"/>, and far enough from chance not to be noise.</summary>
    public static bool IsImbalanced(NationRecord r, double threshold = Threshold) =>
        (r.Rate > threshold || r.Rate < 1 - threshold) && r.Sigma > Sigmas;

    /// <summary>
    /// Every unordered pair of <paramref name="nations"/> (only those with <paramref name="focus"/> when given), <paramref name="games"/>
    /// games each (rounded up to an even count): every seed played twice, once with each nation at each seat, so that
    /// neither the map nor the seat favours one side of the pair. Each pair and level has its own seeds (<see cref="PairSeed"/>):
    /// a map that suits one nation counts in one pair only, and adding a nation adds its games and changes none of the others.
    /// </summary>
    public static List<NationDuel> RoundRobin(IReadOnlyList<string> nations, BotLevel level, ulong seed, int games, int minutes, int mapSize = 96, string? focus = null)
    {
        var plan = new List<(string A, string B, ulong Seed, bool ASeat0)>();
        for (int i = 0; i < nations.Count; i++)
            for (int j = i + 1; j < nations.Count; j++)
            {
                if (focus != null && nations[i] != focus && nations[j] != focus) continue;
                ulong first = PairSeed(seed, nations[i], nations[j], level);
                for (int g = 0; g < (games + 1) / 2 * 2; g++) plan.Add((nations[i], nations[j], first + (ulong)(g / 2), g % 2 == 0));
            }
        return PlayAll(plan, level, minutes, mapSize);
    }

    /// <summary>
    /// The first seed of a pair at a level: <paramref name="seed"/> mixed with both keys (in either order) and the level, by
    /// FNV-1a, so that it is the same on every machine and run (string.GetHashCode is not).
    /// </summary>
    public static ulong PairSeed(ulong seed, string a, string b, BotLevel level)
    {
        string key = string.CompareOrdinal(a, b) < 0 ? $"{a}|{b}|{(int)level}" : $"{b}|{a}|{(int)level}";
        ulong h = 14695981039346656037UL ^ seed;
        foreach (char c in key) h = (h ^ c) * 1099511628211UL;
        return h % 1_000_000_000UL;
    }

    private static List<NationDuel> PlayAll(List<(string A, string B, ulong Seed, bool ASeat0)> plan, BotLevel level, int minutes, int mapSize)
    {
        var duels = new NationDuel[plan.Count];
        Parallel.For(0, plan.Count, k => duels[k] = Play(plan[k].A, plan[k].B, plan[k].ASeat0, level, plan[k].Seed, minutes, mapSize));
        return [.. duels];
    }

    public static NationDuel Play(string a, string b, bool aSeat0, BotLevel level, ulong seed, int minutes, int mapSize = 96)
    {
        string first = aSeat0 ? a : b, second = aSeat0 ? b : a;
        int bonus = BotLevels.GatherBonusPercent(level);
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = seed, MapSize = mapSize, Players = [new(first, 0, bonus), new(second, 1, bonus)],
        });
        var bots = new[] { BotFactory.CreateBot(level, 0, seed: seed), BotFactory.CreateBot(level, 1, seed: seed) };
        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < maxTicks)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
        }
        int seatWon = sim.WinningTeam;
        int winner = seatWon < 0 ? 0 : (seatWon == 0) == aSeat0 ? 1 : -1;
        return new NationDuel(seed, a, b, aSeat0, winner, sim.Tick);
    }

    /// <summary>Each nation's record over the duels, in the order of <paramref name="nations"/>.</summary>
    public static List<NationRecord> Records(IReadOnlyList<string> nations, IEnumerable<NationDuel> duels)
    {
        var wins = new int[nations.Count];
        var losses = new int[nations.Count];
        var draws = new int[nations.Count];
        foreach (var d in duels)
        {
            int a = IndexOf(nations, d.NationA), b = IndexOf(nations, d.NationB);
            if (d.Winner == 0) { draws[a]++; draws[b]++; }
            else if (d.Winner > 0) { wins[a]++; losses[b]++; }
            else { wins[b]++; losses[a]++; }
        }
        var records = new List<NationRecord>();
        for (int i = 0; i < nations.Count; i++) records.Add(new NationRecord(nations[i], wins[i], losses[i], draws[i]));
        return records;
    }

    private static int IndexOf(IReadOnlyList<string> nations, string key)
    {
        for (int i = 0; i < nations.Count; i++) if (nations[i] == key) return i;
        throw new System.ArgumentException($"nation {key} absente de la liste");
    }
}
