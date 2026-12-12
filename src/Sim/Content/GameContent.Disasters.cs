namespace Kardashev.Sim.Content;

/// <summary>
/// Climate disasters of the Earth (biomes v2, rapport-biomes-v2.md): one kind per great biome, announced before it strikes,
/// more frequent and more severe as the shared climate warms, each with its countermeasure. Part of the content, hence of
/// the protocol.
/// </summary>
public sealed partial class GameContent
{
    public const string DikeKey = "dike";
    public const string CoolingKey = "cooling";
    public const string FirebreakTechKey = "firebreaks";
    public const string FoundationsTechKey = "foundations";

    public Registry<DisasterDef> Disasters { get; } = new();
    /// <summary>Settable so that a headless measurement can play the same match without disasters (A/B on one seed).</summary>
    public DisasterRules DisasterRules { get; set; } = new();

    public void Add(DisasterDef def) => def.Index = Disasters.Add(def.Key, def);

    private static void AddDisasters(GameContent c)
    {
        c.Add(new BuildingDef
        {
            Key = DikeKey, Name = "Digue", Cost = new(0, 120, 0), Hp = 1200, Size = 2, BuildTicks = Seconds(20), SightTiles = 5,
        });
        c.Add(new BuildingDef
        {
            Key = CoolingKey, Name = "Réseau de froid", Cost = new(0, 100, 60), Hp = 500, Size = 2, BuildTicks = Seconds(25),
            EnergyDelta = -3, SightTiles = 6,
        });
        c.Add(new TechDef
        {
            Key = FirebreakTechKey, Name = "Pare-feu et débroussaillage",
            Description = "Incendies de forêt : vos bâtiments subissent 75 % de dégâts en moins et vos forêts brûlent 75 % moins.",
            Cost = new(0, 100, 80), ResearchTicks = Seconds(30), Building = "hq",
        });
        c.Add(new TechDef
        {
            Key = FoundationsTechKey, Name = "Fondations renforcées",
            Description = "Dégel et tempêtes : vos bâtiments subissent 75 % de dégâts en moins.",
            Cost = new(0, 150, 100), ResearchTicks = Seconds(40), Building = "hq",
        });

        c.Add(new DisasterDef
        {
            Key = "flood", Kind = DisasterKind.Flood, Name = "Inondation",
            Description = "L'eau monte autour d'un lac ou d'une rivière : les bâtiments de la zone prennent l'eau, les unités pataugent.",
            RadiusTiles = 8, DurationTicks = Seconds(30), BuildingDamagePercent = 60, SpeedPercent = 50,
            CounterBuilding = DikeKey, CounterRadiusTiles = 10,
            Maps = [MapType.Lakes, MapType.Jungle, MapType.Archipelago, MapType.Pangaea],
        });
        c.Add(new DisasterDef
        {
            Key = "heatwave", Kind = DisasterKind.Heatwave, Name = "Canicule",
            Description = "Chaleur extrême : les ouvriers exposés travaillent au ralenti et certains meurent ; les troupes avancent moins vite.",
            RadiusTiles = 10, DurationTicks = Seconds(40), DeathChancePercent = 3, SpeedPercent = 80, GatherPercent = 60,
            CounterBuilding = CoolingKey, CounterRadiusTiles = 10,
            Maps = [MapType.Desert, MapType.Savanna, MapType.Pangaea],
        });
        c.Add(new DisasterDef
        {
            Key = "thaw", Kind = DisasterKind.Thaw, Name = "Dégel du sol",
            Description = "Le pergélisol fond : le sol s'affaisse sous les bâtiments, les unités s'embourbent.",
            RadiusTiles = 8, DurationTicks = Seconds(30), BuildingDamagePercent = 50, SpeedPercent = 60,
            CounterTech = FoundationsTechKey, CounterTechPercent = 75,
            Maps = [MapType.Tundra, MapType.Highlands, MapType.Pangaea],
        });
        c.Add(new DisasterDef
        {
            Key = "wildfire", Kind = DisasterKind.Wildfire, Name = "Incendie de forêt",
            Description = "Un feu part d'une forêt sèche : il brûle le bois et les bâtiments voisins.",
            RadiusTiles = 7, DurationTicks = Seconds(30), BuildingDamagePercent = 40, ForestBurnPercent = 60, SpeedPercent = 70,
            CounterTech = FirebreakTechKey, CounterTechPercent = 75,
            Maps = [MapType.Continent, MapType.Jungle, MapType.Savanna, MapType.Pangaea],
        });
        c.Add(new DisasterDef
        {
            Key = "storm", Kind = DisasterKind.Storm, Name = "Tempête",
            Description = "Vents violents : toitures arrachées, unités ralenties.",
            RadiusTiles = 10, DurationTicks = Seconds(20), BuildingDamagePercent = 35, SpeedPercent = 60,
            CounterTech = FoundationsTechKey, CounterTechPercent = 75,
            Maps = [MapType.Continent, MapType.Lakes, MapType.Highlands, MapType.Archipelago],
        });
    }
}

public enum DisasterKind : byte { Flood, Heatwave, Thaw, Wildfire, Storm }

/// <summary>One kind of disaster. Damages are percents of a building's hit points at a severity of 100.</summary>
public sealed class DisasterDef
{
    public required string Key { get; init; }
    public required DisasterKind Kind { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required int RadiusTiles { get; init; }
    public required int DurationTicks { get; init; }
    /// <summary>Hit points a building of the zone loses over the whole disaster, in percent of its maximum.</summary>
    public int BuildingDamagePercent { get; init; }
    /// <summary>Chance, at each pulse, that an exposed worker or foot soldier of the zone dies (heatwave).</summary>
    public int DeathChancePercent { get; init; }
    /// <summary>Percent of its speed a ground unit keeps in the zone while it strikes.</summary>
    public int SpeedPercent { get; init; } = 100;
    /// <summary>Percent of its gathering an exposed worker keeps in the zone while it strikes.</summary>
    public int GatherPercent { get; init; } = 100;
    /// <summary>Wood a forest of the zone loses over the whole disaster, in percent of the wood it started with.</summary>
    public int ForestBurnPercent { get; init; }
    /// <summary>Building that shields its owner's buildings and units within <see cref="CounterRadiusTiles"/> completely.</summary>
    public string? CounterBuilding { get; init; }
    public int CounterRadiusTiles { get; init; }
    /// <summary>Technology that cuts the damage of this disaster to its owner by <see cref="CounterTechPercent"/>.</summary>
    public string? CounterTech { get; init; }
    public int CounterTechPercent { get; init; }
    /// <summary>Map types where it strikes.</summary>
    public required MapType[] Maps { get; init; }

    public int Index { get; internal set; }
}

/// <summary>How often and how hard the disasters strike, by climate tier (index 0 below the first tier, +1.3 °C at the start).</summary>
public sealed class DisasterRules
{
    public bool Enabled { get; init; } = true;
    /// <summary>Time between the warning and the strike: the time to react.</summary>
    public int WarningTicks { get; init; } = 30 * GameContent.TicksPerSecond;
    /// <summary>Effects are applied in this many even pulses over a disaster's duration.</summary>
    public int PulseTicks { get; init; } = 2 * GameContent.TicksPerSecond;
    /// <summary>Heat deaths are drawn once per this many ticks (so that the toll does not depend on the pulse).</summary>
    public int DeathPulseTicks { get; init; } = 4 * GameContent.TicksPerSecond;
    /// <summary>Time from the end of one disaster (or the start of the match) to the next warning, per climate tier.</summary>
    public int[] IntervalTicks { get; init; } = [Minutes(9), Minutes(6), Minutes(4), Minutes(3)];
    /// <summary>Damage and death chances in percent of the definition's, per climate tier: benign at first, grave at the top.</summary>
    public int[] SeverityPercent { get; init; } = [50, 100, 150, 200];
    /// <summary>
    /// Percent of a disaster's harm a player who emitted nothing takes, the biggest emitter taking 100 (the polluter pays,
    /// <see cref="Simulation.DisasterLiabilityPercent"/>): polluting the planet harms the polluter most.
    /// </summary>
    public int CleanDamagePercent { get; init; } = 50;
    /// <summary>A zone is drawn this many tiles around a building of the player at most (water, forest).</summary>
    public int SourceSearchTiles { get; init; } = 8;

    private static int Minutes(int m) => m * 60 * GameContent.TicksPerSecond;

    public int Interval(int tier) => IntervalTicks[System.Math.Min(System.Math.Max(tier, 0), IntervalTicks.Length - 1)];
    public int Severity(int tier) => SeverityPercent[System.Math.Min(System.Math.Max(tier, 0), SeverityPercent.Length - 1)];
    /// <summary>A zone is drawn on a building at most this many tiles from the player's Centre de gouvernement: a forward building never brings the player's disaster onto an opponent.</summary>
    public int AnchorReachTiles { get; init; } = 16;
}
