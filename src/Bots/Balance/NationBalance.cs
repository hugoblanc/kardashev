using System.Collections.Generic;
using System.Threading.Tasks;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Bots.Balance;

/// <summary>
/// One match between two nations played by bots of the same level. <see cref="Winner"/>: +1 A, -1 B, 0 draw.
/// <see cref="OnPoints"/>: no victory before the time limit, the winner is the side that held clearly more (<see cref="NationBalance.Adjudicate"/>).
/// </summary>
public sealed record NationDuel(ulong Seed, string NationA, string NationB, bool ASeat0, int Winner, int Ticks, bool OnPoints = false,
    VictoryKind Victory = VictoryKind.None);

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
    /// <param name="startAge">
    /// Age the matches start in (<see cref="ScenarioCatalog.ForAge"/>) and end with: from 2 on, every player starts with the
    /// same developed base and the match's last age is this one, so its own victory (Petal, Grand Faisceau) ends it.
    /// </param>
    /// <param name="onPoints">A match still running at the time limit is decided by <see cref="Adjudicate"/> instead of a draw.</param>
    public static List<NationDuel> RoundRobin(IReadOnlyList<string> nations, BotLevel level, ulong seed, int games, int minutes, int mapSize = 96, string? focus = null,
        int startAge = MatchSetup.FirstAge, bool onPoints = false)
    {
        var plan = new List<(string A, string B, ulong Seed, bool ASeat0)>();
        for (int i = 0; i < nations.Count; i++)
            for (int j = i + 1; j < nations.Count; j++)
            {
                if (focus != null && nations[i] != focus && nations[j] != focus) continue;
                ulong first = PairSeed(seed, nations[i], nations[j], level, startAge);
                for (int g = 0; g < (games + 1) / 2 * 2; g++) plan.Add((nations[i], nations[j], first + (ulong)(g / 2), g % 2 == 0));
            }
        return PlayAll(plan, level, minutes, mapSize, startAge, onPoints);
    }

    /// <summary>
    /// The first seed of a pair at a level: <paramref name="seed"/> mixed with both keys (in either order) and the level, by
    /// FNV-1a, so that it is the same on every machine and run (string.GetHashCode is not).
    /// </summary>
    public static ulong PairSeed(ulong seed, string a, string b, BotLevel level, int startAge = MatchSetup.FirstAge)
    {
        string key = string.CompareOrdinal(a, b) < 0 ? $"{a}|{b}|{(int)level}" : $"{b}|{a}|{(int)level}";
        // The age 1 seeds stay those of the guard and of every measure before the age starts; a later age gets its own.
        if (startAge > MatchSetup.FirstAge) key += $"|age{startAge}";
        ulong h = 14695981039346656037UL ^ seed;
        foreach (char c in key) h = (h ^ c) * 1099511628211UL;
        return h % 1_000_000_000UL;
    }

    private static List<NationDuel> PlayAll(List<(string A, string B, ulong Seed, bool ASeat0)> plan, BotLevel level, int minutes, int mapSize, int startAge, bool onPoints)
    {
        var duels = new NationDuel[plan.Count];
        Parallel.For(0, plan.Count, k => duels[k] = Play(plan[k].A, plan[k].B, plan[k].ASeat0, level, plan[k].Seed, minutes, mapSize, startAge, onPoints));
        return [.. duels];
    }

    public static NationDuel Play(string a, string b, bool aSeat0, BotLevel level, ulong seed, int minutes, int mapSize = 96,
        int startAge = MatchSetup.FirstAge, bool onPoints = false)
    {
        string first = aSeat0 ? a : b, second = aSeat0 ? b : a;
        int bonus = BotLevels.GatherBonusPercent(level);
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = seed, MapSize = mapSize, Players = [new(first, 0, bonus), new(second, 1, bonus)],
            Scenario = ScenarioCatalog.ForAge(startAge).Key, MaxAge = startAge,
        });
        var bots = new[] { BotFactory.CreateBot(level, 0, seed: seed), BotFactory.CreateBot(level, 1, seed: seed) };
        var start = Held(sim);
        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < maxTicks)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
        }
        int seatWon = sim.WinningTeam;
        bool points = false;
        if (seatWon < 0 && onPoints) { seatWon = Adjudicate(sim, start); points = seatWon >= 0; }
        int winner = seatWon < 0 ? 0 : (seatWon == 0) == aSeat0 ? 1 : -1;
        return new NationDuel(seed, a, b, aSeat0, winner, sim.Tick, points, sim.Victory);
    }

    /// <summary>A side wins on points when it gained this share of the starting holdings more than the other, in percent.</summary>
    public const int PointsMarginPercent = 10;

    /// <summary>
    /// The seat (team) of a two-player match still running at its time limit that came out clearly ahead: what each seat
    /// holds (<see cref="Held"/>) minus what it held at the start, the start of age given to both; a seat wins when its gain
    /// beats the other's by <see cref="PointsMarginPercent"/> % of the mean starting holdings, else -1. Counting from the
    /// start leaves out the base both got, and the dearer own units some nations start with. The age 4 matches needed it
    /// before the bots played the galaxy (lot 7b); since, it decides only the few still running at the limit.
    /// </summary>
    public static int Adjudicate(Simulation sim, long[] start)
    {
        var now = Held(sim);
        long gap = (now[0] - start[0]) - (now[1] - start[1]);
        long margin = (start[0] + start[1]) / 2 * PointsMarginPercent / 100;
        if (gap >= margin) return sim.Players[0].Team;
        if (-gap >= margin) return sim.Players[1].Team;
        return -1;
    }

    /// <summary>
    /// The price of each seat's buildings and units standing on every map, all resources summed alike: a rough worth, which
    /// only has to tell a seat that lost a map from one that held it.
    /// </summary>
    public static long[] Held(Simulation sim)
    {
        var held = new long[2];
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner is < 0 or > 1 || e.Kind == EntityKind.ResourceNode) continue;
            var cost = e.Kind == EntityKind.Unit ? sim.UnitDef(e).Cost : sim.BuildingDef(e).Cost;
            foreach (var kind in Cost.Kinds) held[e.Owner] += cost[kind];
        }
        return held;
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
