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
    /// <summary>A nation above this rate wins too often (the guard, NationBalanceTests, and the tables of Headless).</summary>
    public const double Threshold = 0.60;
    /// <summary>The guard fails only past this gap from chance too, in standard deviations: a short series is noisy.</summary>
    public const double Sigmas = 2.0;

    /// <summary>
    /// Every unordered pair of <paramref name="nations"/> (only those with <paramref name="focus"/> when given), <paramref name="games"/>
    /// seeds each from <paramref name="seed"/>, seats swapped each game.
    /// </summary>
    public static List<NationDuel> RoundRobin(IReadOnlyList<string> nations, BotLevel level, ulong seed, int games, int minutes, int mapSize = 96, string? focus = null)
    {
        var plan = new List<(string A, string B, ulong Seed, bool ASeat0)>();
        for (int i = 0; i < nations.Count; i++)
            for (int j = i + 1; j < nations.Count; j++)
            {
                if (focus != null && nations[i] != focus && nations[j] != focus) continue;
                for (int g = 0; g < games; g++) plan.Add((nations[i], nations[j], seed + (ulong)g, g % 2 == 0));
            }
        return PlayAll(plan, level, minutes, mapSize);
    }

    /// <summary>
    /// A schedule whose cost grows with the nations, not with their pairs: <paramref name="gamesPerNation"/> games for each
    /// nation (rounded up to an even count), in rounds where every nation meets the one k places after it, k turning from
    /// round to round, once at each seat. The guard test (NationBalanceTests) plays it; the full table is RoundRobin.
    /// </summary>
    public static List<NationDuel> Rotation(IReadOnlyList<string> nations, BotLevel level, ulong seed, int gamesPerNation, int minutes, int mapSize = 96)
    {
        int n = nations.Count, rounds = (gamesPerNation + 1) / 2;
        var plan = new List<(string A, string B, ulong Seed, bool ASeat0)>();
        for (int r = 0; r < rounds; r++)
        {
            int k = 1 + r % (n - 1);
            for (int i = 0; i < n; i++)
            {
                // Two nations: one game a round each way round, so that the pair is not played twice on the same seed.
                if (n == 2 && i == 1) { plan.Add((nations[1], nations[0], seed + (ulong)(r * n + i), true)); continue; }
                plan.Add((nations[i], nations[(i + k) % n], seed + (ulong)(r * n + i), true));
            }
        }
        return PlayAll(plan, level, minutes, mapSize);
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
