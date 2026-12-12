namespace Kardashev.Sim.Content;

/// <summary>
/// A number a modifier changes. Unless stated otherwise the value is a percentage added to 100
/// (-30 means 30% less). Modifiers of the same stat add up.
/// </summary>
public enum Stat : byte
{
    GatherRate,
    FarmYield,
    BusinessIncome,
    /// <summary>Flat income in hundredths of a credit per second.</summary>
    CreditsCentiPerSecond,
    RenewableCost,
    RenewableOutput,
    FossilOutput,
    Emissions,
    UnitProductionSpeed,
    ResearchSpeed,
    BuildSpeed,
    VehicleUpkeep,
    LaunchCost,
    PlanetaryCost,
    /// <summary>Points added to the cohesion target (flat, not a percentage).</summary>
    CohesionTarget,
    /// <summary>Share of the climate farm penalties avoided, in percent.</summary>
    ClimateFarmResilience,
    /// <summary>Units near their own headquarters deal this much more damage and take this much less (max 50).</summary>
    HomeDefense,
    /// <summary>Materials gathered by workers (forests and ore).</summary>
    MaterialsGather,
    /// <summary>Fuel burnt by fossil plants.</summary>
    FossilFuel,
    FusionOutput,
    /// <summary>Training speed of combat units only (not workers).</summary>
    MilitaryProductionSpeed,
    /// <summary>Damage taken by infantry is reduced by this percent (max 50).</summary>
    InfantryArmor,
    /// <summary>Damage taken by vehicles is reduced by this percent (max 50).</summary>
    VehicleArmor,
    /// <summary>Scoped to a building (<see cref="Modifier.Building"/>): MW added to each one's energy balance (+1 = consumes 1 MW less).</summary>
    BuildingEnergy,
    /// <summary>Scoped to a building: population capacity added to each one.</summary>
    BuildingPop,
    /// <summary>Resources gathered by the units of the orbit (Cargos), on top of <see cref="GatherRate"/>.</summary>
    OrbitalGather,
    /// <summary>Scoped to a building: what each one makes, stocks per minute and MW of a plant (age 2 upgrades).</summary>
    BuildingOutput,
    /// <summary>Scoped to a building: what each one consumes per minute, its inputs or its fuel.</summary>
    BuildingInput,
    /// <summary>Flux made by every building of the player that makes it (<see cref="BuildingDef.FluxPerMinute"/>): the Segment upgrades and the Light curtain's shade (age 3).</summary>
    FluxYield,
    /// <summary>Price of the units; scoped to a unit (<see cref="Modifier.Unit"/>) or all of them (lot 6p).</summary>
    UnitCost,
    /// <summary>Price of the buildings, on top of <see cref="RenewableCost"/>; scoped to a building or all of them.</summary>
    BuildingCost,
    /// <summary>Hit points of the units trained from now on; scoped to a unit or all of them.</summary>
    UnitHealth,
    /// <summary>Scoped to a building: range of its defense (the Lance-faisceau's Optique adaptative).</summary>
    BuildingRange,
    /// <summary>Scoped to a building, against one armour class (<see cref="Modifier.Against"/>): damage of its defense.</summary>
    BuildingDamage,
    /// <summary>Helium-3 the player's gatherers take out of the deposits, not what they bring back (Quotas d'écopage).</summary>
    Helium3Depletion,
    /// <summary>
    /// Scoped to a building: points added to the cohesion target per <see cref="SystemRules.CohesionBuildingsPerStep"/>
    /// complete buildings of that type, at most <see cref="SystemRules.CohesionFromBuildingsMax"/> (flat, not a percentage).
    /// </summary>
    CohesionPerBuildings,
    /// <summary>
    /// Added to the <see cref="FluxYield"/> of every other player holding the solar system, the strongest only, never
    /// cumulated (the Light curtain's shade, age 3, lot 6c): one curtain is enough, two do not darken twice.
    /// </summary>
    OthersFluxYield,
    /// <summary>Helium-3 the player's gatherers bring back from a deposit (the Station d'écopage's upgrades, age 3).</summary>
    Helium3Gather,
    // Numbers reserved for the lots of manques-genre.md (section 4), so that lots developed in parallel never pick the same one.
    /// <summary>Scoped to a unit: its damage, in percent, on top of every other bonus (the army tiers, M8).</summary>
    UnitDamage,
    /// <summary>Reserved: range of the units, in hundredths of a tile added (flat). Read by nothing yet.</summary>
    UnitRange,
    /// <summary>
    /// Scoped to a unit: damage it takes, reduced by this percent (the army tiers, M8), added to <see cref="InfantryArmor"/>
    /// or <see cref="VehicleArmor"/> under one cap of 50.
    /// </summary>
    UnitArmor,
    /// <summary>Reserved, lot B (garrison): damage of a building per unit sheltered inside.</summary>
    GarrisonDamage,
    /// <summary>
    /// Points added to the market's commission (<see cref="MarketRules.CommissionPercent"/>, flat, not a percentage): -10
    /// makes it 20 % instead of 30 %. Never below <see cref="MarketRules.MinCommissionPercent"/>, so a round trip always loses.
    /// </summary>
    TradeFee,
    /// <summary>
    /// Damage the climate disasters deal to the player's buildings and forests, and chance that an exposed worker dies in a
    /// heatwave, in percent, on top of the countermeasures (multiplied with them).
    /// </summary>
    DisasterDamage,
    /// <summary>Credits the player receives each time a disaster strikes the Earth, wherever it falls (flat).</summary>
    DisasterIncome,
    /// <summary>
    /// The cohesion penalties of the predatory decrees and technologies (<see cref="EthicsTag.Predatory"/>) are this much
    /// stronger, in percent (+50: Paradis fiscal -15 gives -22).
    /// </summary>
    PredatoryCohesion,
    /// <summary>
    /// Added to the <see cref="Emissions"/> of every player still in the match, its owner included, the strongest only,
    /// never cumulated (the Brazilian genius' Sommet de la forêt debout, brazil.md): one summit is enough, two do not count twice.
    /// </summary>
    AllEmissions,
    // Age 4 upgrades (lot 6e of plan-technique-age4.md).
    /// <summary>
    /// Scoped to a building: hit points of every building of that type, those standing included (Coques nues, Blindage
    /// stellaire), as <see cref="UnitHealth"/> reaches the units already out.
    /// </summary>
    BuildingHealth,
    /// <summary>Exotic matter the player's gatherers bring back from a deposit (the Raffinerie exotique's upgrades).</summary>
    ExoticMatterGather,
    /// <summary>Exotic matter the player's gatherers take out of the deposits, not what they bring back (Extraction raisonnée).</summary>
    ExoticMatterDepletion,
    /// <summary>Time a unit spends inside the player's Portals, in percent (Transit rapide: -40, 5 s to 3 s).</summary>
    PortalTransit,
    /// <summary>
    /// Points added to the cohesion target per <see cref="SystemRules.CohesionBuildingsPerStep"/> stars of the galaxy held
    /// by the player's team, at most <see cref="SystemRules.CohesionFromBuildingsMax"/> with the buildings' (Étoiles préservées).
    /// </summary>
    CohesionPerHeldStars,
}

/// <summary>
/// Adds <see cref="Value"/> to a stat. With <see cref="PerMinute"/> the value drifts by that amount
/// each minute since the source became active, capped at <see cref="Cap"/> (soil depletion, social strain).
/// With <see cref="Building"/> (a building key) it only applies to the buildings of that type, with <see cref="Unit"/>
/// (a unit key) to the units of that type; <see cref="Against"/> is the armour class a <see cref="Stat.BuildingDamage"/> targets.
/// </summary>
public readonly record struct Modifier(Stat Stat, int Value, int PerMinute = 0, int Cap = 0, string? Building = null,
    string? Unit = null, ArmorClass? Against = null);

public enum EthicsTag : byte { Neutral, Virtuous, Predatory }

public enum EnergySource : byte { Grid, Fossil, Renewable, Fusion }

public sealed class TechDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required Cost Cost { get; init; }
    public required int ResearchTicks { get; init; }
    /// <summary>Building key where it is researched ("hq" doubles as the University in the MVP).</summary>
    public required string Building { get; init; }
    public EthicsTag Tag { get; init; }
    public Modifier[] Modifiers { get; init; } = [];
    /// <summary>A repeatable project (satellite launch) instead of a one-time technology.</summary>
    public bool Repeatable { get; init; }
    public bool IsLaunch { get; init; }
    /// <summary>A building upgrade (Age of Empires style): bought on the building, it stays on its grid once acquired.</summary>
    public bool IsUpgrade { get; init; }
    /// <summary>Technology that must be researched first.</summary>
    public string? Requires { get; init; }
    /// <summary>Technology that rules this one out (both ways): a building's virtuous and predatory upgrades exclude each other.</summary>
    public string? Excludes { get; init; }
    /// <summary>Age that unlocks it, like <see cref="BuildingDef.Age"/>; an age 2 technology stays out of an age 1 match's hash.</summary>
    public int Age { get; init; } = 1;
    /// <summary>Key of the only nation that researches it (a civilisation's unique technology); null for a common one.</summary>
    [FingerprintSkipsDefault] public string? Nation { get; init; }
    /// <summary>
    /// Rank of an army tier (M8) in its line, 1 to 3, the next one requiring this one; 0 for any other technology.
    /// Army tiers are neither building upgrades nor plain research: the client shows only the next tier of each line.
    /// </summary>
    [FingerprintSkipsDefault] public int Tier { get; init; }
    /// <summary>A complete building of this key the player must have when the research starts (the Centre spatial for the last tiers).</summary>
    [FingerprintSkipsDefault] public string? RequiresBuilding { get; init; }
    /// <summary>
    /// Climate tiers the shared climate must have crossed before it can be researched (<see cref="Simulation.ClimateTier"/>:
    /// 1 is Canicules, 2 Dérèglement); 0 for none. A technology that profits from the warming its owner helped cause.
    /// </summary>
    [FingerprintSkipsDefault] public int RequiresClimateTier { get; init; }
    /// <summary>
    /// The nation's genius and this technology exclude each other: refused while the genius is hosted, and once researched
    /// (or queued) the genius can no longer be hosted (Brazil's Front pionnier, brazil.md section 4).
    /// </summary>
    [FingerprintSkipsDefault] public bool ExcludesGenius { get; init; }
    /// <summary>Level of the player's AI programme it needs (Simulation.ArtificialIntelligence.cs); 0: none.</summary>
    [FingerprintSkipsDefault] public int RequiresAiLevel { get; init; }

    public int Index { get; internal set; }
}

public sealed class DecreeOption
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public EthicsTag Tag { get; init; }
    public Modifier[] Modifiers { get; init; } = [];
}

/// <summary>A reversible national law. Option 0 is the status quo, active at the start.</summary>
public sealed class DecreeDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required DecreeOption[] Options { get; init; }
    public required int CooldownTicks { get; init; }

    public int Index { get; internal set; }
}

/// <summary>
/// What doubles a genius' emergence. <see cref="Buildings"/> and <see cref="Workers"/> read their numbers on the genius
/// (<see cref="GeniusDef.AcceleratorCount"/>, <see cref="GeniusDef.AcceleratorBuilding"/>, <see cref="GeniusDef.AcceleratorSource"/>).
/// </summary>
public enum GeniusCondition : byte
{
    None, HasSpaceport, ThreeRenewableParks,
    /// <summary>Three complete Mines (SystemRules.MineKey), the Nigeria's; the same as Buildings with "mine" and 3.</summary>
    ThreeMines,
    /// <summary>At least AcceleratorCount complete buildings of the key AcceleratorBuilding, or else of the energy source AcceleratorSource.</summary>
    Buildings,
    /// <summary>At least AcceleratorCount living workers on the Earth.</summary>
    Workers,
    /// <summary>
    /// At least AcceleratorCount percent of the trees that stood within AcceleratorRadiusTiles of the player's Centre de
    /// gouvernement when first counted are still standing (Brazil's, brazil.md): a share, so fair on a desert as in a jungle.
    /// </summary>
    ForestStanding,
}

public sealed class GeniusDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Title { get; init; }
    public required string Inspiration { get; init; }
    public required string Description { get; init; }
    public required Cost HostCost { get; init; }
    /// <summary>Doubles the emergence speed while true.</summary>
    public GeniusCondition Accelerator { get; init; }
    /// <summary>The threshold of <see cref="GeniusCondition.Buildings"/> and <see cref="GeniusCondition.Workers"/>.</summary>
    [FingerprintSkipsDefault] public int AcceleratorCount { get; init; }
    /// <summary>The building key <see cref="GeniusCondition.Buildings"/> counts (null: by <see cref="AcceleratorSource"/>).</summary>
    [FingerprintSkipsDefault] public string? AcceleratorBuilding { get; init; }
    /// <summary>The energy source <see cref="GeniusCondition.Buildings"/> counts when no building key is given (power plants).</summary>
    [FingerprintSkipsDefault] public EnergySource AcceleratorSource { get; init; }
    /// <summary>The radius, in tiles around the Centre de gouvernement, of <see cref="GeniusCondition.ForestStanding"/>.</summary>
    [FingerprintSkipsDefault] public int AcceleratorRadiusTiles { get; init; }
    /// <summary>Passive effects while hosted.</summary>
    public Modifier[] Modifiers { get; init; } = [];
    /// <summary>Satellite launches needed to complete the genius' signature project (0 = none).</summary>
    public int SignatureLaunches { get; init; }
    /// <summary>Age from which the signature is in service without any launch (0 = none).</summary>
    public int SignatureAge { get; init; }
    /// <summary>
    /// Living workers on the Earth the player must have reached once (<see cref="Entities.PlayerState.PeakWorkers"/>) for
    /// the signature to be in service; it stays in service after (0 = none).
    /// </summary>
    [FingerprintSkipsDefault] public int SignatureWorkers { get; init; }
    /// <summary>Technology whose research puts the signature in service (null = none).</summary>
    [FingerprintSkipsDefault] public string? SignatureTech { get; init; }
    public Modifier[] SignatureModifiers { get; init; } = [];
    /// <summary>
    /// Effects of a hosted genius once the player reached age 3 (design-age3-stellaire.md, section 8), set by the age 3
    /// content after the age 1 definition, as the Chinese genius gained its age 2 signature.
    /// </summary>
    public Modifier[] Age3Modifiers { get; internal set; } = [];
    /// <summary>The sentence of <see cref="Age3Modifiers"/>, shown only in a game that opens age 3.</summary>
    public string Age3Description { get; internal set; } = "";
    /// <summary>
    /// Effects of a hosted genius once the player reached age 4 (design-age4-galactique.md, section 9), set by the age 4
    /// content (GameContent.Age4Techs.cs), as <see cref="Age3Modifiers"/>.
    /// </summary>
    public Modifier[] Age4Modifiers { get; internal set; } = [];
    /// <summary>The sentence of <see cref="Age4Modifiers"/>, shown only in a game that opens age 4.</summary>
    public string Age4Description { get; internal set; } = "";

    /// <summary>
    /// Whether the signature effects apply to a hosted genius: enough launches, the age reached, the workers reached once
    /// or the technology researched.
    /// </summary>
    public bool SignatureInService(Entities.PlayerState p, GameContent content) =>
        (SignatureLaunches > 0 && p.Launches >= SignatureLaunches) || (SignatureAge > 0 && p.Age >= SignatureAge)
        || (SignatureWorkers > 0 && p.PeakWorkers >= SignatureWorkers)
        || (SignatureTech != null && p.HasTech(content.Techs.IndexOf(SignatureTech)));

    public int Index { get; internal set; }
}

/// <summary>
/// A civilisation (docs/design/civilisations/GABARIT.md): its bonuses, its genius, its unique units, and how its bots play.
/// Each one lives in its own file, GameContent.Nation.&lt;Name&gt;.cs, listed once in GameContent.Nations.cs.
/// </summary>
public sealed class NationDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    /// <summary>Its bonuses, in a sentence with their figures.</summary>
    public required string Description { get; init; }
    public Modifier[] Modifiers { get; init; } = [];
    public int ExtraStartingWorkers { get; init; }
    public required string Genius { get; init; }
    /// <summary>How it plays, in one sentence, for the menu.</summary>
    public string Identity { get; init; } = "";
    /// <summary>The units only it trains, each at one building, in place of a common unit or beside the common ones.</summary>
    public NationUnit[] UniqueUnits { get; init; } = [];
    /// <summary>How its bots play: read on the bot's own machine only, never by the simulation.</summary>
    public NationAi Ai { get; init; } = new();
    /// <summary>
    /// Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses: the Compute it puts into its
    /// AI programme counts this much more toward capacity and toward alignment, in percent (light levers, 20 at most).
    /// </summary>
    [FingerprintSkipsDefault] public int AiCapacityPercent { get; init; }
    [FingerprintSkipsDefault] public int AiAlignmentPercent { get; init; }
    /// <summary>The sentence of those two levers, for the menu and the AI panel.</summary>
    [FingerprintSkipsDefault] public string? AiRace { get; init; }

    public int Index { get; internal set; }
}

/// <summary>
/// A unique unit of a nation, trained at <paramref name="Building"/>. <paramref name="Replaces"/>: from its age on, it takes the
/// place of its <see cref="UnitDef.BaseUnit"/> in that building (the common unit is no longer offered); otherwise it is
/// offered beside the common units, greyed until its age.
/// </summary>
public readonly record struct NationUnit(string Unit, string Building, bool Replaces);

/// <summary>
/// The bots of a nation: each weight multiplies, in percent, the chance its level gives a strategy (rush, harassment, big
/// timing attack, economy first), and <see cref="UniqueSharePercent"/> is the share of its base type's production that goes
/// to a unique unit offered beside the common one. 100 everywhere plays like a nation without a profile.
/// </summary>
public sealed record NationAi(int Rush = 100, int Harass = 100, int Timing = 100, int Boom = 100, int UniqueSharePercent = 50);

/// <summary>Thresholds of the shared climate, in nano-degrees above pre-industrial.</summary>
public sealed class ClimateTierDef
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required long ThresholdNanoDeg { get; init; }
    /// <summary>Applied to every player.</summary>
    public Modifier[] Modifiers { get; init; } = [];
    /// <summary>Farm yield penalty in percent (positive), reduced by ClimateFarmResilience.</summary>
    public int FarmPenalty { get; init; }
}

/// <summary>Numbers of the cohesion, genius and planetary project rules.</summary>
public sealed class SystemRules
{
    public int CohesionBase { get; init; } = 60;
    /// <summary>Cohesion moves toward its target by this many points per minute.</summary>
    public int CohesionPointsPerMinute { get; init; } = 5;
    public int CohesionBonusAbove { get; init; } = 70;
    public int CohesionBonusPercent { get; init; } = 10;
    /// <summary>
    /// High cohesion also gives this defense bonus to units fighting near their headquarters. At 35 the
    /// force at home doubled and the predator beat the menu's Balanced bot 5 times in 39 (critique-gameplay-age1.md).
    /// </summary>
    public int CohesionDefensePercent { get; init; } = 25;
    public int HomeRadiusTiles { get; init; } = 24;
    /// <summary>Complete buildings per step of <see cref="Stat.CohesionPerBuildings"/> (Orbites inclinées : +1 per 5 Segments).</summary>
    public int CohesionBuildingsPerStep { get; init; } = 5;
    /// <summary>Cap of the cohesion points that <see cref="Stat.CohesionPerBuildings"/> gives a player (+4 at most).</summary>
    public int CohesionFromBuildingsMax { get; init; } = 4;
    /// <summary>Under this cohesion, production, research and gathering slow down by CohesionMalusPercent.</summary>
    public int CohesionMalusBelow { get; init; } = 40;
    public int CohesionMalusPercent { get; init; } = 10;
    public int StrikesBelow { get; init; } = 30;
    public int RiotsBelow { get; init; } = 15;
    public int StrikeCheckTicks { get; init; } = 10 * GameContent.TicksPerSecond;
    /// <summary>Strike chance per check = (StrikesBelow - cohesion) * this, in percent.</summary>
    public int StrikeChancePerPoint { get; init; } = 6;
    public int StrikeTicks { get; init; } = 30 * GameContent.TicksPerSecond;

    public int GeniusGaugeMax { get; init; } = 100;
    /// <summary>Gauge points gained per University (the HQ in the MVP) every 10 seconds.</summary>
    public int GeniusTicksPerPoint { get; init; } = 10 * GameContent.TicksPerSecond;
    public int GeniusBlockedBelowCohesion { get; init; } = 30;

    public string SpaceportKey { get; init; } = "spaceport";
    /// <summary>The building counted by <see cref="GeniusCondition.ThreeMines"/>.</summary>
    public string MineKey { get; init; } = "mine";
    public string RequiredTech { get; init; } = "reusable_launchers";
    public int RequiredLaunches { get; init; } = 3;
    /// <summary>Kardashev index 0.80 (see KardashevScale).</summary>
    public int RequiredMegawatts { get; init; } = 400;
    public int TransitionCleanPercent { get; init; } = 70;
    public Cost TransitionCost { get; init; } = new(0, 1500, 1500);
    public Cost PowerCost { get; init; } = new(0, 2500, 2500);
    public int PlanetaryTicks { get; init; } = 180 * GameContent.TicksPerSecond;
}
