using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// One level of a player's AI programme (<see cref="AiRules.Levels"/>): reached once enough Compute went to its capacity.
/// </summary>
/// <param name="Threshold">Compute invested in capacity to reach it, cumulated.</param>
/// <param name="Modifiers">Effects while the level is reached, on top of the levels below.</param>
public sealed record AiLevelDef(string Name, int Threshold, string Description, Modifier[] Modifiers);

/// <summary>
/// The artificial intelligence as an actor of the match (design-age2-planetaire.md, section 7; Hugo's decisions of
/// 12 December 2026, phase 1). A player's AI programme is fed in Compute, which is spent: each minute the programme takes
/// up to the pace the player chose (<see cref="PacesPerMinute"/>) out of the stock, and splits it between capacity (the
/// levels) and alignment (the gauge) by the player's slider (<see cref="CapacitySteps"/>). Four levels, each with its
/// effects; at the third, the choice between the aligned AI (virtuous) and the unbridled AI (predatory), two
/// technologies of the Centre de données. The alignment gauge reads the share of the Compute that went to safety: it
/// costs Cohesion when it falls under <see cref="ConcernBelow"/> (the public fears its AI), and the unbridled AI drifts into
/// a hostile faction while it stays under <see cref="DriftSafeAlignment"/> (phase 2, Simulation.AiDrift.cs).
/// </summary>
public sealed class AiRules
{
    /// <summary>Paces of the programme the player picks from, in Compute per minute; the first stops it.</summary>
    public int[] PacesPerMinute { get; init; } = [0, 30, 60, 120, 240];
    /// <summary>Shares of the Compute that go to capacity, in percent, the rest to alignment; the slider's steps.</summary>
    public int[] CapacitySteps { get; init; } = [0, 25, 50, 75, 100];
    /// <summary>Slider step at the start of a match: three quarters to capacity.</summary>
    public int DefaultCapacityStep { get; init; } = 3;

    /// <summary>
    /// The levels, in order (level 1 is the first). Thresholds against one Centre de données (60 Compute a minute, all of
    /// it to capacity): Outils after about 2 min 30, Agents 10, IA générale 25, Superintelligence 58; each one more halves that.
    /// </summary>
    public AiLevelDef[] Levels { get; init; } =
    [
        new("Outils", 150,
            "Assistants de bureau et de programmation : recherche +10 %, Centres d'affaires +10 %.",
            [new(Stat.ResearchSpeed, 10), new(Stat.BusinessIncome, 10)]),
        new("Agents", 600,
            "Des agents qui agissent seuls : les ouvriers inactifs se remettent au travail d'eux-mêmes, collecte +5 %. Débloque l'Essaim de drones autonomes.",
            [new(Stat.GatherRate, 5)]),
        new("IA générale", 1500,
            "Une intelligence aussi polyvalente qu'un humain : recherche +20 %, construction +15 %. Débloque le Robot de combat et le choix entre IA alignée et IA débridée.",
            [new(Stat.ResearchSpeed, 20), new(Stat.BuildSpeed, 15)]),
        new("Superintelligence", 3500,
            "Une intelligence qui dépasse ses créateurs. Alignée (et Alignement d'au moins 50) : un conseiller bienveillant, prix des unités et des bâtiments -10 %, Cohésion +5. Débridée : production des unités +25 %, recherche +20 %, Cohésion -5.",
            []),
    ];

    /// <summary>Level from which the AI's choice can be researched, and without which the last level stays closed.</summary>
    public int ChoiceLevel { get; init; } = 3;
    public string AlignedTech { get; init; } = GameContent.AlignedAiKey;
    public string UnbridledTech { get; init; } = GameContent.UnbridledAiKey;

    /// <summary>The aligned superintelligence's effects, while the gauge holds <see cref="BenevolentAlignment"/>.</summary>
    public Modifier[] AlignedSuperModifiers { get; init; } =
        [new(Stat.UnitCost, -10), new(Stat.BuildingCost, -10), new(Stat.CohesionTarget, 5)];
    public int BenevolentAlignment { get; init; } = 50;
    /// <summary>The unbridled superintelligence's effects.</summary>
    public Modifier[] UnbridledSuperModifiers { get; init; } =
        [new(Stat.UnitProductionSpeed, 25), new(Stat.ResearchSpeed, 20), new(Stat.CohesionTarget, -5)];

    /// <summary>
    /// Weight of a Compute put into alignment against one into capacity, in the gauge: 2, or 4 with the aligned AI. The
    /// gauge is 100 x weight x alignment / (capacity + weight x alignment): a quarter of the Compute to safety gives 40,
    /// a half 67 (57 and 80 aligned).
    /// </summary>
    public int AlignmentWeight { get; init; } = 2;
    public int AlignedAlignmentWeight { get; init; } = 4;
    /// <summary>The unbridled AI: the gauge never goes above this, and its capacity grows this much faster, in percent.</summary>
    public int UnbridledAlignmentCap { get; init; } = 40;
    public int UnbridledCapacityPercent { get; init; } = 150;

    /// <summary>
    /// From level <see cref="ConcernFromLevel"/>, under this alignment the public fears its AI: one Cohesion point lost
    /// per <see cref="ConcernPointsPerCohesion"/> points missing (4 at most, at an alignment of 0). The default slider
    /// (three quarters to capacity) holds the gauge at 40: only a player who leans further fears.
    /// </summary>
    public int ConcernBelow { get; init; } = 40;
    public int ConcernFromLevel { get; init; } = 2;
    public int ConcernPointsPerCohesion { get; init; } = 10;

    /// <summary>Level from which idle workers go back to work on their own, and how often they are looked at.</summary>
    public int AutomationLevel { get; init; } = 2;
    public int AutomationIntervalTicks { get; init; } = 5 * GameContent.TicksPerSecond;
    /// <summary>How far an idle worker looks for a site to help or a resource to gather, in tiles.</summary>
    public int AutomationRadiusTiles { get; init; } = 16;

    /// <summary>Jamming (Simulation.Jamming.cs): share of its full health a jammed flying autonomous unit loses each second.</summary>
    public int JamCrashPercentPerSecond { get; init; } = 25;
    /// <summary>Damage a jammed autonomous ground unit still deals, in percent: it fights on in a degraded mode.</summary>
    public int JamDamagePercent { get; init; } = 30;

    // The drift (phase 2, Simulation.AiDrift.cs) ---------------------------------------------------------------------

    /// <summary>
    /// The unbridled AI drifts when its alignment stays low. Each second, while the player holds a complete Centre de
    /// données, the risk grows by one point (in hundredths of a percent) per point the gauge misses under this, twice
    /// as fast with the superintelligence. An unbridled gauge holds 40 at most, so half the Compute to safety keeps it
    /// clear; all of it to capacity brings a drift in about 5 minutes, the default slider in more than half an hour.
    /// </summary>
    public int DriftSafeAlignment { get; init; } = 35;
    public int DriftSuperMultiplier { get; init; } = 2;
    /// <summary>The risk at which the AI breaks free, in hundredths of a percent (100 %).</summary>
    public int DriftRiskFull { get; init; } = 10_000;
    /// <summary>The risk at which the player is warned, in hundredths of a percent.</summary>
    public int DriftRiskWarning { get; init; } = 5_000;
    /// <summary>What the risk loses each second while it does not grow (alignment clear, or no Centre de données).</summary>
    public int DriftDecayPerSecond { get; init; } = 20;
    /// <summary>Share of the creator's autonomous units that turn, in percent, every other one in Id order.</summary>
    public int DriftTakenPercent { get; init; } = 50;
    /// <summary>
    /// What breaks out of each of the creator's complete Centres de données, the first <see cref="DriftCentres"/> in Id
    /// order: Essaims, and Robots once the AI is a superintelligence.
    /// </summary>
    public int DriftSwarmsPerCentre { get; init; } = 4;
    public int DriftRobotsPerSuperCentre { get; init; } = 1;
    public int DriftCentres { get; init; } = 3;
    /// <summary>How often an idle rogue unit looks for its next target.</summary>
    public int RogueRetargetTicks { get; init; } = 2 * GameContent.TicksPerSecond;
}

/// <summary>
/// The artificial intelligence's content: its rules, the two technologies of the AI's choice and the two units it unlocks,
/// which change the war (Hugo, 12 December 2026). The Essaim de drones autonomes takes no population but dies under
/// jamming; the Robot de combat is a heavy machine without morale nor medic, that workers repair. Both are trained at
/// the Complexe industriel, take its army tiers, and are countered (the bench of 12 December 2026, CombatModel.cs): the
/// Batterie antiaérienne jams them, the Essaim falls to it, to infantry and to scout cars, the Robot to the attack drones.
/// Registered before the army tiers (which read what the Complexe industriel trains) and the civilisations.
/// </summary>
public sealed partial class GameContent
{
    public const string AutonomousSwarmKey = "autonomous_swarm";
    public const string CombatRobotKey = "combat_robot";
    public const string AlignedAiKey = "ai_aligned";
    public const string UnbridledAiKey = "ai_unbridled";

    public AiRules Ai { get; init; } = new();

    private static void AddArtificialIntelligence(GameContent c)
    {
        c.Add(new UnitDef
        {
            // A cloud of small armed quadcopters flown by one model: no crew, but one population so that it stays bounded.
            // Shreds workers, marksmen, drones and guns; folds against infantry, scout cars, anti-air and any jammer.
            Key = AutonomousSwarmKey, Name = "Essaim de drones autonomes", Cost = new(0, 30, 20, Compute: 10), Hp = 45, Armor = ArmorClass.Air,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(35), Damage = 6, Range = Fix.Cents(250), AttackCooldownTicks = 14,
            Bonuses = [new(ArmorClass.Civilian, 150), new(ArmorClass.Infantry, 80), new(ArmorClass.Siege, 50), new(ArmorClass.Vehicle, -60),
                       new(ArmorClass.Air, -30), new(ArmorClass.Building, -70)],
            Flying = true, Pop = 1, TrainTicks = Seconds(9), EnergyUpkeep = 1, SightTiles = 8,
            AiLevel = 2, Autonomous = true,
            Description = "Essaim de petits drones pilotés par une IA : rapide et bon marché, redoutable contre les ouvriers, les tireurs d'élite, les drones et l'artillerie. L'infanterie et les éclaireurs l'abattent ; il tombe sous le brouillage des Batteries antiaériennes.",
        });
        c.Add(new UnitDef
        {
            // A walking machine with guns and no one inside: heavy, tireless, beats infantry and holds against tanks.
            Key = CombatRobotKey, Name = "Robot de combat", Cost = new(0, 180, 100, Compute: 50), Hp = 450, Armor = ArmorClass.Vehicle,
            Speed = TilesPerSecond(160), Radius = Fix.Cents(55), Damage = 18, Range = Fix.Cents(450), AttackCooldownTicks = 24,
            Bonuses = [new(ArmorClass.Infantry, 100), new(ArmorClass.Civilian, 100), new(ArmorClass.Vehicle, 50), new(ArmorClass.Air, -60),
                       new(ArmorClass.Building, -20)],
            Pop = 2, TrainTicks = Seconds(28), EnergyUpkeep = 3, SightTiles = 8,
            AiLevel = 3, Autonomous = true,
            Description = "Robot de combat sans équipage, armé et autonome : lourd, sans moral à soutenir ni blessé à soigner, réparé par les ouvriers. Brouillé, il ne tire plus qu'au tiers ; les drones d'attaque le contrent.",
        });

        var rules = c.Ai;
        c.Add(new TechDef
        {
            Key = AlignedAiKey, Name = "IA alignée", Tag = EthicsTag.Virtuous, Building = DataCenterKey,
            Description = "Des garde-fous et des contrôles indépendants : le Calcul mis dans l'alignement compte deux fois plus, Cohésion +3. La superintelligence devient un conseiller bienveillant.",
            Cost = new(0, 0, 300, Compute: 200), ResearchTicks = Seconds(60), RequiresAiLevel = rules.ChoiceLevel, Excludes = UnbridledAiKey,
            Modifiers = [new(Stat.CohesionTarget, 3)],
        });
        c.Add(new TechDef
        {
            Key = UnbridledAiKey, Name = "IA débridée", Tag = EthicsTag.Predatory, Building = DataCenterKey,
            Description = $"Pas de frein, pas de validation humaine : capacité +50 %, drones et robots autonomes +15 % de dégâts, Cohésion -4. L'Alignement ne dépasse plus 40 ; sous {rules.DriftSafeAlignment}, l'IA risque de dériver : elle retourne une partie de vos drones et robots contre vous.",
            Cost = new(0, 0, 200), ResearchTicks = Seconds(30), RequiresAiLevel = rules.ChoiceLevel,
            Modifiers = [new(Stat.CohesionTarget, -4), new(Stat.UnitDamage, 15, Unit: AutonomousSwarmKey), new(Stat.UnitDamage, 15, Unit: CombatRobotKey)],
        });
    }
}
