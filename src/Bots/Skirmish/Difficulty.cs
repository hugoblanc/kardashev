namespace Kardashev.Bots.Skirmish;

/// <summary>The five levels, weakest first (Hugo, 2026-12-11): VeryEasy is the Easy of before, Easy sits between it and Normal.</summary>
public enum BotDifficulty { VeryEasy, Easy, Normal, Hard, Extreme }

/// <summary>
/// Everything that separates the difficulty levels. No level gets extra resources nor extra knowledge: every level sees
/// only what its units see (<see cref="Intel"/>); a harder bot only reacts faster and decides better (economy size,
/// counters, micro, scouting). Easy plays a sound economy and climbs the ages (Hugo's 2026-12-09 match: an Easy bot that
/// hoards its Credits and never reaches space feels like playing alone); it is easy only through its army: small, late,
/// uncoordinated, slow to react. The calendar of attacks is not here: it comes from the strategy each bot draws
/// (<see cref="StrategyPlan"/>); the level sets their intensity.
/// </summary>
public sealed record DifficultyProfile
{
    public required BotDifficulty Level { get; init; }
    /// <summary>Ticks between two decisions (20 ticks = 1 s): the economy's pace.</summary>
    public required int ThinkInterval { get; init; }
    /// <summary>Ticks between two looks at the Earth army's fights, at the first decision past it (0 = every decision): the reaction time.</summary>
    public int TacticsInterval { get; init; }
    /// <summary>Buildings rising at once on the Earth (one more once committed to the Planetary project).</summary>
    public required int ConstructionSites { get; init; }
    /// <summary>Workers on a long building site (30 s and more).</summary>
    public int BuildersPerBigSite { get; init; } = 2;
    public required int MaxWorkers { get; init; }
    public int WorkerQueue { get; init; } = 1;
    public int UnitQueue { get; init; } = 1;
    public required int MaxBarracks { get; init; }
    public required int MaxFactories { get; init; }
    public required int MaxBusiness { get; init; }
    /// <summary>
    /// Seconds between two lots the bot trades at the market (<see cref="MarketModule"/>), 0 = never: the
    /// beginner levels leave the market to the player. The prices and the commission are the player's.
    /// </summary>
    public int MarketIntervalSeconds { get; init; }
    /// <summary>Centres de recyclage once the Materials near the base run out (see <see cref="EconomyModule.RecyclersWanted"/>).</summary>
    public int MaxRecyclers { get; init; } = 3;
    /// <summary>0 = fixed army mix, 1 = full counter of the enemy composition.</summary>
    public required double CounterStrength { get; init; }
    /// <summary>How often the bot looks at the enemy army to update its composition.</summary>
    public required int CompositionRefreshSeconds { get; init; }
    /// <summary>No attack before this minute, whatever the strategy or the enemy seen.</summary>
    public required int EarliestAttackMinute { get; init; }
    /// <summary>Population a probe needs; it sends two more at most.</summary>
    public required int ProbePop { get; init; }
    /// <summary>Population the rush waits for (it goes with less once a minute and a half late).</summary>
    public int RushPop { get; init; } = 10;
    /// <summary>Second of the first scouting trip, and seconds between two trips (sooner when an attack wants a fresh look).</summary>
    public required int FirstScoutSecond { get; init; }
    public required int ScoutIntervalSeconds { get; init; }
    /// <summary>Army value (food + materials + credits) needed to launch an attack, at minute 0 and per minute.</summary>
    public required int AttackValueBase { get; init; }
    public required int AttackValuePerMinute { get; init; }
    /// <summary>Required ratio of own to enemy army strength, as seen lately, before a main attack (0 = ignore the enemy).</summary>
    public required double AttackAdvantage { get; init; }
    /// <summary>Retreat when local strength falls below this share of the enemy's (0 = fight to the death).</summary>
    public required double RetreatRatio { get; init; }
    /// <summary>Spare population kept ahead when planning houses.</summary>
    public required int HouseMargin { get; init; }
    public required bool Regroup { get; init; }
    public required bool FocusFire { get; init; }
    public required bool WoundedRetreat { get; init; }
    /// <summary>Raids on the workers from minute 7 whatever the strategy (the harassing strategy raids at every level).</summary>
    public required bool Harass { get; init; }
    public required bool BuildMines { get; init; }
    public required bool RecallToDefend { get; init; }
    /// <summary>Population of the squad sent to take the neutral objectives (M18, <see cref="ObjectivesModule"/>), 0 for none.</summary>
    public int ObjectiveSquadPop { get; init; }
    /// <summary>First minute a squad may leave for an objective.</summary>
    public int ObjectiveFromMinute { get; init; }
    /// <summary>Army population that must stay home once the squad has left.</summary>
    public int ObjectiveArmyLeftPop { get; init; }
    /// <summary>Army population the bot stops producing at (beginner levels keep a small army).</summary>
    public int MaxArmyPop { get; init; } = 1000;
    /// <summary>
    /// Army population allowed per minute past <see cref="ArmyRampFromMinute"/>, up to <see cref="MaxArmyPop"/> (0 = no ramp):
    /// an army that grows at a human's pace (Hugo's 2026-12-11 match: Easy had 42 units at minute 10, he had 13). Facing an
    /// army that may be bigger, the bot skips the ramp (see <see cref="ArmyModule"/>).
    /// </summary>
    public int ArmyRampPerMinute { get; init; }
    public int ArmyRampFromMinute { get; init; }

    /// <summary>Army population the bot trains up to at this minute when left in peace.</summary>
    public int ArmyCeiling(int minute) =>
        ArmyRampPerMinute > 0 ? System.Math.Min(MaxArmyPop, ArmyRampPerMinute * System.Math.Max(0, minute - ArmyRampFromMinute)) : MaxArmyPop;
    /// <summary>
    /// Army population on the Earth the bot stops at unless the enemy's army there is bigger: what the old ceiling of 120
    /// left it beside its workers. Beyond, the credits go to the genius, the launches, the Nanofabriques and the fleet
    /// (lot E3: with a ceiling of 500, the bots raised Earth armies of 180, hosted their genius less and no longer played
    /// the orbit). An arms race still goes up to the ceiling.
    /// </summary>
    public int SteadyArmyPop { get; init; } = 90;
    /// <summary>Population sent by the first attack, plus one per minute after it; the rest stays home (0 = the whole army as the strategy decides).</summary>
    public int MaxWavePop { get; init; }
    /// <summary>Minimum time between two attack launches.</summary>
    public int WaveIntervalSeconds { get; init; }
    /// <summary>
    /// From this minute, an attack beaten off at home is answered at once if the army is still
    /// stronger than the attacker's (-1 = never counter-attack).
    /// </summary>
    public int CounterAttackMinute { get; init; } = -1;

    /// <summary>Last army tier the bot buys in each line (0 = none: the beginner levels leave them to the player; see <see cref="ArmyTierModule"/>).</summary>
    public int ArmyTierMax { get; init; }
    /// <summary>Minute from which the bot may buy an army tier.</summary>
    public int ArmyTierFromMinute { get; init; }

    // Age 1 systems (see SystemsModule and PlanetaryPlan) ------------------------------------------
    /// <summary>Minute from which the bot sets decrees and researches technologies.</summary>
    public required int SystemsFromMinute { get; init; }
    /// <summary>Seconds between two reviews of the decrees.</summary>
    public required int SystemsReviewSeconds { get; init; }
    /// <summary>A technology is bought when it pays back its cost within this many minutes.</summary>
    public required double ResearchHorizonMinutes { get; init; }
    /// <summary>Minute from which the bot builds its spaceport, researches the required technology and launches satellites (see <see cref="PlanetaryVictoryDelayMinutes"/>).</summary>
    public required int PlanetaryPrepMinute { get; init; }
    /// <summary>Minute from which the bot may commit to the Planetary victory (-1 = never; see <see cref="PlanetaryVictoryDelayMinutes"/>).</summary>
    public required int PlanetaryCommitMinute { get; init; }
    /// <summary>
    /// Minutes added to the two above when the Planetary project wins the match (a match whose last age is 1): there it is
    /// a race to victory, beyond it only opens the orbit.
    /// </summary>
    public int PlanetaryVictoryDelayMinutes { get; init; }
    /// <summary>Commit only when the Planetary victory looks faster than a conquest (otherwise commit at the minute).</summary>
    public required bool PlanetaryRace { get; init; }
    /// <summary>How the bot plays the orbit once it is open (see <see cref="OrbitModule"/>).</summary>
    public required OrbitProfile Orbit { get; init; }
    /// <summary>How the bot plays the solar system once its Petal opened it (see <see cref="SolarModule"/>).</summary>
    public required SolarProfile Solar { get; init; }
    /// <summary>How the bot plays the galaxy once its Grand Faisceau opened it (see <see cref="GalaxyModule"/>).</summary>
    public required GalaxyProfile Galaxy { get; init; }

    public static DifficultyProfile For(BotDifficulty level) => level switch
    {
        BotDifficulty.VeryEasy => new DifficultyProfile
        {
            // Economy close to Normal's: a beginner sees it grow and reach space.
            Level = level, ThinkInterval = 20, TacticsInterval = 60, ConstructionSites = 2, BuildersPerBigSite = 1,
            MaxWorkers = 24, MaxBarracks = 1, MaxFactories = 1, MaxBusiness = 2, MaxRecyclers = 3, BuildMines = true, HouseMargin = 3,
            SystemsFromMinute = 3, SystemsReviewSeconds = 45, ResearchHorizonMinutes = 9,
            PlanetaryPrepMinute = 13, PlanetaryCommitMinute = 18, PlanetaryVictoryDelayMinutes = 11, PlanetaryRace = false,
            // Army: small, late, sent in small blind waves, no micro, slow to react.
            MaxArmyPop = 40, MaxWavePop = 12, WaveIntervalSeconds = 240,
            ObjectiveSquadPop = 4, ObjectiveFromMinute = 9, ObjectiveArmyLeftPop = 8,
            CounterStrength = 0, CompositionRefreshSeconds = 120, EarliestAttackMinute = 9, ProbePop = 5,
            FirstScoutSecond = 150, ScoutIntervalSeconds = 300,
            AttackValueBase = 1200, AttackValuePerMinute = 40, AttackAdvantage = 0, RetreatRatio = 0,
            Regroup = false, FocusFire = false, WoundedRetreat = false, Harass = false, RecallToDefend = false,
            Orbit = OrbitProfile.Easy,
            Solar = SolarProfile.Easy,
            Galaxy = GalaxyProfile.VeryEasy,
        },
        BotDifficulty.Easy => new DifficultyProfile
        {
            // Between Very easy and Normal: Very easy's economy with a second barracks, an army that regroups, falls back
            // from a lost fight and comes back to defend, in waves of medium size; no counters, no micro.
            Level = level, ThinkInterval = 20, TacticsInterval = 40, ConstructionSites = 2, BuildersPerBigSite = 1,
            MaxWorkers = 26, MaxBarracks = 2, MaxFactories = 1, MaxBusiness = 2, MaxRecyclers = 3, BuildMines = true, HouseMargin = 3,
            SystemsFromMinute = 3, SystemsReviewSeconds = 40, ResearchHorizonMinutes = 9,
            PlanetaryPrepMinute = 13, PlanetaryCommitMinute = 18, PlanetaryVictoryDelayMinutes = 9, PlanetaryRace = false,
            MaxArmyPop = 50, ArmyRampPerMinute = 4, ArmyRampFromMinute = 3, MaxWavePop = 16, WaveIntervalSeconds = 240, CounterAttackMinute = 14,
            ObjectiveSquadPop = 5, ObjectiveFromMinute = 7, ObjectiveArmyLeftPop = 8,
            CounterStrength = 0.3, CompositionRefreshSeconds = 75, EarliestAttackMinute = 8, ProbePop = 5, RushPop = 8,
            FirstScoutSecond = 120, ScoutIntervalSeconds = 200,
            AttackValueBase = 1300, AttackValuePerMinute = 60, AttackAdvantage = 0, RetreatRatio = 0.4,
            Regroup = true, FocusFire = false, WoundedRetreat = false, Harass = false, RecallToDefend = true,
            Orbit = OrbitProfile.Easy,
            Solar = SolarProfile.Easy,
            Galaxy = GalaxyProfile.Easy,
        },
        BotDifficulty.Normal => new DifficultyProfile
        {
            // Decision 123 (Hugo's match of 14 December: a first Normal soldier at 1:18, 8 units against his 1 at 5:00, 79
            // against 13 at 13:00): the army of a bot left in peace grows at a ramp from minute 4, above Easy's from minute 9
            // and without its ceiling; facing an army that may be bigger, it trains as before (ArmyModule).
            Level = level, ThinkInterval = 20, ConstructionSites = 2, MaxWorkers = 28, UnitQueue = 2, MaxBarracks = 2, MaxFactories = 2, MaxBusiness = 2,
            MarketIntervalSeconds = 30, CounterAttackMinute = 10, ArmyTierMax = 2, ArmyTierFromMinute = 8,
            ArmyRampPerMinute = 5, ArmyRampFromMinute = 4,
            ObjectiveSquadPop = 6, ObjectiveFromMinute = 5, ObjectiveArmyLeftPop = 10,
            CounterStrength = 0.6, CompositionRefreshSeconds = 45, EarliestAttackMinute = 7, ProbePop = 6, RushPop = 9,
            FirstScoutSecond = 90, ScoutIntervalSeconds = 150,
            AttackValueBase = 1500, AttackValuePerMinute = 80, AttackAdvantage = 1.1, RetreatRatio = 0.55, HouseMargin = 4,
            Regroup = true, FocusFire = false, WoundedRetreat = false, Harass = false, BuildMines = true, RecallToDefend = true,
            SystemsFromMinute = 3, SystemsReviewSeconds = 30, ResearchHorizonMinutes = 9,
            PlanetaryPrepMinute = 13, PlanetaryCommitMinute = 18, PlanetaryRace = true,
            Orbit = OrbitProfile.Normal,
            Solar = SolarProfile.Normal,
            Galaxy = GalaxyProfile.Normal,
        },
        BotDifficulty.Extreme => new DifficultyProfile
        {
            // Hard, sharper: faster eyes and hands, a fuller counter of what it saw, earlier and more frequent scouting, a few more
            // workers, and the one advantage it may have, a gathering bonus (BotLevels.GatherBonusPercent), shown in its tooltip.
            Level = level, ThinkInterval = 5, ConstructionSites = 3, MaxWorkers = 40, WorkerQueue = 2, UnitQueue = 2, MaxBarracks = 3, MaxFactories = 3, MaxBusiness = 3, MaxRecyclers = 4,
            MarketIntervalSeconds = 15, CounterAttackMinute = 0, ArmyTierMax = 3, ArmyTierFromMinute = 6,
            ObjectiveSquadPop = 8, ObjectiveFromMinute = 4, ObjectiveArmyLeftPop = 10,
            CounterStrength = 1.4, CompositionRefreshSeconds = 5, EarliestAttackMinute = 5, ProbePop = 8, RushPop = 11,
            FirstScoutSecond = 50, ScoutIntervalSeconds = 70,
            AttackValueBase = 1400, AttackValuePerMinute = 90, AttackAdvantage = 1.25, RetreatRatio = 0.8, HouseMargin = 7,
            Regroup = true, FocusFire = true, WoundedRetreat = true, Harass = true, BuildMines = true, RecallToDefend = true,
            SystemsFromMinute = 2, SystemsReviewSeconds = 10, ResearchHorizonMinutes = 12,
            PlanetaryPrepMinute = 12, PlanetaryCommitMinute = 16, PlanetaryRace = true,
            Orbit = OrbitProfile.Hard,
            Solar = SolarProfile.Hard,
            Galaxy = GalaxyProfile.Hard,
        },
        _ => new DifficultyProfile
        {
            Level = level, ThinkInterval = 8, ConstructionSites = 3, MaxWorkers = 36, WorkerQueue = 2, UnitQueue = 2, MaxBarracks = 3, MaxFactories = 3, MaxBusiness = 3, MaxRecyclers = 4,
            MarketIntervalSeconds = 20, CounterAttackMinute = 0, ArmyTierMax = 3, ArmyTierFromMinute = 7,
            ObjectiveSquadPop = 8, ObjectiveFromMinute = 4, ObjectiveArmyLeftPop = 10,
            CounterStrength = 1.2, CompositionRefreshSeconds = 10, EarliestAttackMinute = 5, ProbePop = 8, RushPop = 11,
            FirstScoutSecond = 60, ScoutIntervalSeconds = 100,
            AttackValueBase = 1400, AttackValuePerMinute = 90, AttackAdvantage = 1.25, RetreatRatio = 0.75, HouseMargin = 6,
            Regroup = true, FocusFire = true, WoundedRetreat = true, Harass = true, BuildMines = true, RecallToDefend = true,
            SystemsFromMinute = 2, SystemsReviewSeconds = 10, ResearchHorizonMinutes = 12,
            PlanetaryPrepMinute = 12, PlanetaryCommitMinute = 16, PlanetaryRace = true,
            Orbit = OrbitProfile.Hard,
            Solar = SolarProfile.Hard,
            Galaxy = GalaxyProfile.Hard,
        },
    };
}
