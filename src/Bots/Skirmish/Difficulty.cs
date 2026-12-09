namespace Kardashev.Bots.Skirmish;

public enum BotDifficulty { Easy, Normal, Hard }

/// <summary>
/// Everything that separates the difficulty levels. No level gets extra resources: a harder bot
/// only reacts faster and decides better (economy size, counters, micro).
/// </summary>
public sealed record DifficultyProfile
{
    public required BotDifficulty Level { get; init; }
    /// <summary>Ticks between two decisions (20 ticks = 1 s): the reaction time.</summary>
    public required int ThinkInterval { get; init; }
    public required int MaxWorkers { get; init; }
    public int WorkerQueue { get; init; } = 1;
    public int UnitQueue { get; init; } = 1;
    public required int MaxBarracks { get; init; }
    public required int MaxFactories { get; init; }
    public required int MaxBusiness { get; init; }
    /// <summary>Centres de recyclage once the Materials near the base run out (see <see cref="EconomyModule.RecyclersWanted"/>).</summary>
    public int MaxRecyclers { get; init; } = 3;
    /// <summary>0 = fixed army mix, 1 = full counter of the enemy composition.</summary>
    public required double CounterStrength { get; init; }
    /// <summary>How often the bot looks at the enemy army to update its composition.</summary>
    public required int CompositionRefreshSeconds { get; init; }
    public required int FirstAttackMinute { get; init; }
    /// <summary>Army value (food + materials + credits) needed to launch an attack, at minute 0 and per minute.</summary>
    public required int AttackValueBase { get; init; }
    public required int AttackValuePerMinute { get; init; }
    /// <summary>Required ratio of own to enemy army strength before attacking (0 = ignore the enemy).</summary>
    public required double AttackAdvantage { get; init; }
    /// <summary>Retreat when local strength falls below this share of the enemy's (0 = fight to the death).</summary>
    public required double RetreatRatio { get; init; }
    /// <summary>Spare population kept ahead when planning houses.</summary>
    public required int HouseMargin { get; init; }
    public required bool Regroup { get; init; }
    public required bool FocusFire { get; init; }
    public required bool WoundedRetreat { get; init; }
    public required bool Harass { get; init; }
    public required bool BuildMines { get; init; }
    public required bool RecallToDefend { get; init; }
    /// <summary>Army population the bot stops producing at (beginner levels keep a small army).</summary>
    public int MaxArmyPop { get; init; } = 1000;
    /// <summary>
    /// Army population on the Earth the bot stops at unless the enemy's army there is bigger: what the old ceiling of 120
    /// left it beside its workers. Beyond, the credits go to the genius, the launches, the Nanofabriques and the fleet
    /// (lot E3: with a ceiling of 500, the bots raised Earth armies of 180, hosted their genius less and no longer played
    /// the orbit). An arms race still goes up to the ceiling.
    /// </summary>
    public int SteadyArmyPop { get; init; } = 90;
    /// <summary>Population sent by the first attack, plus one per minute after it; the rest stays home (0 = the whole army).</summary>
    public int MaxWavePop { get; init; }
    /// <summary>Minimum time between two attack launches.</summary>
    public int WaveIntervalSeconds { get; init; }
    /// <summary>
    /// From this minute, an attack beaten off at home is answered at once if the army is still
    /// stronger than the attacker's (-1 = never counter-attack).
    /// </summary>
    public int CounterAttackMinute { get; init; } = -1;

    // Age 1 systems (see SystemsModule and PlanetaryPlan) ------------------------------------------
    /// <summary>Minute from which the bot sets decrees and researches technologies.</summary>
    public required int SystemsFromMinute { get; init; }
    /// <summary>Seconds between two reviews of the decrees.</summary>
    public required int SystemsReviewSeconds { get; init; }
    /// <summary>A technology is bought when it pays back its cost within this many minutes.</summary>
    public required double ResearchHorizonMinutes { get; init; }
    /// <summary>Minute from which the bot builds its spaceport, researches the required technology and launches satellites.</summary>
    public required int PlanetaryPrepMinute { get; init; }
    /// <summary>Minute from which the bot may commit to the Planetary victory (-1 = never).</summary>
    public required int PlanetaryCommitMinute { get; init; }
    /// <summary>Commit only when the Planetary victory looks faster than a conquest (otherwise commit at the minute).</summary>
    public required bool PlanetaryRace { get; init; }
    /// <summary>How the bot plays the orbit once it is open (see <see cref="OrbitModule"/>).</summary>
    public required OrbitProfile Orbit { get; init; }
    /// <summary>How the bot plays the solar system once its Petal opened it (see <see cref="SolarModule"/>).</summary>
    public required SolarProfile Solar { get; init; }

    public static DifficultyProfile For(BotDifficulty level) => level switch
    {
        BotDifficulty.Easy => new DifficultyProfile
        {
            Level = level, ThinkInterval = 40, MaxWorkers = 14, MaxBarracks = 1, MaxFactories = 1, MaxBusiness = 2, MaxRecyclers = 1,
            MaxArmyPop = 40, MaxWavePop = 12, WaveIntervalSeconds = 240,
            CounterStrength = 0, CompositionRefreshSeconds = 120, FirstAttackMinute = 12,
            AttackValueBase = 1200, AttackValuePerMinute = 40, AttackAdvantage = 0, RetreatRatio = 0, HouseMargin = 2,
            Regroup = false, FocusFire = false, WoundedRetreat = false, Harass = false, BuildMines = false, RecallToDefend = false,
            SystemsFromMinute = 6, SystemsReviewSeconds = 120, ResearchHorizonMinutes = 6,
            PlanetaryPrepMinute = 18, PlanetaryCommitMinute = 24, PlanetaryRace = false,
            Orbit = OrbitProfile.Easy,
            Solar = SolarProfile.Easy,
        },
        BotDifficulty.Normal => new DifficultyProfile
        {
            Level = level, ThinkInterval = 20, MaxWorkers = 28, UnitQueue = 2, MaxBarracks = 2, MaxFactories = 2, MaxBusiness = 2,
            CounterAttackMinute = 10,
            CounterStrength = 0.6, CompositionRefreshSeconds = 45, FirstAttackMinute = 13,
            AttackValueBase = 1500, AttackValuePerMinute = 80, AttackAdvantage = 1.1, RetreatRatio = 0.55, HouseMargin = 4,
            Regroup = true, FocusFire = false, WoundedRetreat = false, Harass = false, BuildMines = true, RecallToDefend = true,
            SystemsFromMinute = 3, SystemsReviewSeconds = 30, ResearchHorizonMinutes = 9,
            PlanetaryPrepMinute = 13, PlanetaryCommitMinute = 18, PlanetaryRace = true,
            Orbit = OrbitProfile.Normal,
            Solar = SolarProfile.Normal,
        },
        _ => new DifficultyProfile
        {
            Level = level, ThinkInterval = 8, MaxWorkers = 36, WorkerQueue = 2, UnitQueue = 2, MaxBarracks = 3, MaxFactories = 3, MaxBusiness = 3, MaxRecyclers = 4,
            CounterAttackMinute = 0,
            CounterStrength = 1.2, CompositionRefreshSeconds = 10, FirstAttackMinute = 11,
            AttackValueBase = 1400, AttackValuePerMinute = 90, AttackAdvantage = 1.25, RetreatRatio = 0.75, HouseMargin = 6,
            Regroup = true, FocusFire = true, WoundedRetreat = true, Harass = true, BuildMines = true, RecallToDefend = true,
            SystemsFromMinute = 2, SystemsReviewSeconds = 10, ResearchHorizonMinutes = 12,
            PlanetaryPrepMinute = 12, PlanetaryCommitMinute = 16, PlanetaryRace = true,
            Orbit = OrbitProfile.Hard,
            Solar = SolarProfile.Hard,
        },
    };
}
