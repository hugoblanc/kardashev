using System.Collections.Generic;
using Kardashev.Sim.Core;

namespace Kardashev.Bots.Skirmish;

/// <summary>The plan a bot draws at the start of a match (Hugo's 2026-12-11 match: the Normal bot always came at minute 18).</summary>
public enum StrategyKind
{
    /// <summary>A small attack between minutes 6 and 9, earlier barracks; turns to <see cref="Timing"/> if it fails.</summary>
    Rush,
    /// <summary>Raids of scout cars or drones on the workers from minute 5, then a medium attack.</summary>
    Harass,
    /// <summary>One big prepared attack between minutes 10 and 13 ("coup de boutoir").</summary>
    Timing,
    /// <summary>Few attacks, a probe to see, and a race to the Planetary project ("développement").</summary>
    Boom,
}

/// <summary>What a wave is for: it decides its size and when it turns back.</summary>
internal enum WaveKind
{
    /// <summary>A few units that feel the defence and come back as soon as they lose.</summary>
    Probe,
    /// <summary>The early attack of <see cref="StrategyKind.Rush"/>: whatever the army is.</summary>
    Rush,
    /// <summary>The army.</summary>
    Main,
}

/// <summary>
/// The strategy of one bot and its calendar of attacks. Drawn from the match seed and the seat, so a match replays the
/// same and a player cannot know it beforehand; each date is drawn within a window, so it moves from match to match.
/// The level sets the intensity (how big the waves, how often, how soon it reacts), not the calendar. What the bot
/// sees changes the plan: it attacks sooner a player seen weak, turns to the economy and the project facing one too
/// strong, and gives up a failed rush.
/// Not part of the simulation: bots run on their seat's machine only, their commands are what the others receive.
/// </summary>
internal sealed class StrategyPlan
{
    private readonly DetRandom _rng;
    private readonly BotDifficulty _level;

    public StrategyKind Drawn { get; }
    public StrategyKind Current { get; private set; }
    /// <summary>Second from which the next attack may go.</summary>
    public int NextAttackSecond { get; private set; }
    public WaveKind NextKind { get; private set; }
    /// <summary>Second the next attack was first due, before any wait for a better balance of armies.</summary>
    public int DueSince { get; private set; }
    /// <summary>Tactics want a fresh look at the enemy before an attack: the scout goes out at once.</summary>
    public bool ScoutRequested;
    /// <summary>Times the next attack waited for a better balance of armies since it was planned.</summary>
    public int Postponed { get; private set; }
    /// <summary>Every change of plan, with its second, for match summaries and the spectator.</summary>
    public readonly List<(int Second, string What)> Changes = new();

    /// <param name="nation">The seat's nation profile (NationDef.Ai): it weighs the level's strategies; null plays them as they are.</param>
    public StrategyPlan(ulong seed, int player, BotDifficulty level, Kardashev.Sim.Content.NationAi? nation = null)
    {
        _level = level;
        _rng = new DetRandom(seed * 0x9E3779B97F4A7C15UL ^ (ulong)(player + 1) * 0xC2B2AE3D27D4EB4FUL ^ 0x5157A7E6UL);
        Drawn = Current = Draw(_rng, Weighted(Weights(level), nation));
        ScheduleFirst();
    }

    /// <summary>Strategy weights per level, in the order of <see cref="StrategyKind"/>: Very easy never rushes, Easy seldom.</summary>
    private static int[] Weights(BotDifficulty level) => level switch
    {
        BotDifficulty.VeryEasy => [0, 30, 35, 35],
        BotDifficulty.Easy => [10, 30, 35, 25],
        BotDifficulty.Normal => [25, 25, 30, 20],
        BotDifficulty.Hard => [25, 30, 30, 15],
        _ => [15, 25, 50, 10],
    };

    /// <summary>The level's weights times the nation's, in percent: a strategy the level never plays stays out.</summary>
    internal static int[] Weighted(int[] level, Kardashev.Sim.Content.NationAi? nation)
    {
        if (nation == null) return level;
        int[] factor = [nation.Rush, nation.Harass, nation.Timing, nation.Boom];
        var w = new int[level.Length];
        for (int i = 0; i < w.Length; i++) w[i] = level[i] * System.Math.Max(0, factor[i]) / 100;
        return w;
    }

    private static StrategyKind Draw(DetRandom rng, int[] w)
    {
        int total = 0;
        foreach (int x in w) total += x;
        if (total <= 0) return StrategyKind.Timing;
        int roll = rng.Next(total);
        for (int i = 0; i < w.Length; i++)
        {
            if (roll < w[i]) return (StrategyKind)i;
            roll -= w[i];
        }
        return StrategyKind.Timing;
    }

    /// <summary>Very easy comes two minutes later than Normal, Easy one, still before minute 14.</summary>
    private int EasyDelay => _level switch { BotDifficulty.VeryEasy => 120, BotDifficulty.Easy => 60, _ => 0 };

    private void ScheduleFirst()
    {
        switch (Current)
        {
            // No earlier than the level's first minute of attack (Normal: 7 since decision 123, Easy: 8), counted from there.
            case StrategyKind.Rush: Plan(System.Math.Max(Between(6 * 60, 9 * 60), DifficultyProfile.For(_level).EarliestAttackMinute * 60), WaveKind.Rush); break;
            case StrategyKind.Harass: Plan(Between(9 * 60, 12 * 60) + EasyDelay, WaveKind.Main); break;
            case StrategyKind.Timing: Plan(System.Math.Min(Between(10 * 60, 13 * 60) + EasyDelay, 14 * 60 - 1), WaveKind.Main); break;
            default: Plan(Between(10 * 60, 14 * 60), WaveKind.Probe); break;
        }
    }

    private int Between(int from, int to) => _rng.Range(from, to);

    private void Plan(int second, WaveKind kind)
    {
        NextAttackSecond = DueSince = second;
        NextKind = kind;
        Postponed = 0;
    }

    /// <summary>Seconds between two attacks of the army, by level.</summary>
    private (int From, int To) Interval => _level switch
    {
        BotDifficulty.VeryEasy => (240, 330),
        BotDifficulty.Easy => (240, 330),
        BotDifficulty.Normal => (150, 240),
        BotDifficulty.Hard => (105, 180),
        _ => (90, 150),
    };

    /// <summary>
    /// A wave is over. <paramref name="won"/>: it killed at least as many units as it lost. A failed rush turns to a
    /// prepared attack, or to the economy facing an enemy seen much stronger; an army beaten hard turns to the economy too.
    /// </summary>
    public void WaveOver(int second, WaveKind kind, bool won, bool beatenHard, bool enemyStronger)
    {
        if (kind == WaveKind.Rush && !won && Current == StrategyKind.Rush)
            Switch(second, enemyStronger ? StrategyKind.Boom : StrategyKind.Timing, "la ruée a échoué");
        else if (kind == WaveKind.Main && beatenHard && enemyStronger && Current != StrategyKind.Boom)
            Switch(second, StrategyKind.Boom, "l'attaque a été repoussée");
        var (from, to) = Interval;
        if (Current == StrategyKind.Rush && won) Plan(second + Between(120, 210), WaveKind.Rush);
        else if (Current == StrategyKind.Boom) Plan(second + Between(300, 480), _rng.Chance(50) ? WaveKind.Probe : WaveKind.Main);
        // Now and then a probe before the next attack, to feel the defence.
        else if (_rng.Chance(25)) Plan(second + Between(from / 2, to / 2), WaveKind.Probe);
        else Plan(second + Between(from, to), WaveKind.Main);
    }

    /// <summary>The enemy looked too strong at the date: wait a little; after a few times, the economy goes first.</summary>
    public void Postpone(int second, int seconds)
    {
        NextAttackSecond = second + seconds;
        Postponed++;
        if (Postponed == 3 && Current is StrategyKind.Timing or StrategyKind.Harass)
            Switch(second, StrategyKind.Boom, "l'ennemi est retranché");
    }

    /// <summary>The enemy was seen weak before the date: go now.</summary>
    public void Advance(int second)
    {
        if (NextAttackSecond <= second) return;
        Changes.Add((second, "ennemi vu faible : attaque avancée"));
        NextAttackSecond = DueSince = second;
        if (NextKind == WaveKind.Probe) NextKind = WaveKind.Main;
    }

    private void Switch(int second, StrategyKind to, string why)
    {
        Changes.Add((second, $"{Name(Current)} -> {Name(to)} ({why})"));
        Current = to;
    }

    public static string Name(StrategyKind kind) => kind switch
    {
        StrategyKind.Rush => "ruée",
        StrategyKind.Harass => "harcèlement",
        StrategyKind.Timing => "coup de boutoir",
        _ => "développement",
    };

    /// <summary>Raids on the workers: the Harass strategy from minute 5 (never at Very easy, which has no tactics), Hard and Extreme always from minute 7.</summary>
    public bool Raids(DifficultyProfile p, int minute) =>
        Current == StrategyKind.Harass ? minute >= 5 && p.Level != BotDifficulty.VeryEasy : p.Harass && minute >= 7;

    /// <summary>The Planetary project comes early: the Boom strategy, or a bot that gave up attacking.</summary>
    public bool Eager => Current == StrategyKind.Boom;
}
