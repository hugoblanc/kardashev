using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// All game data for one version of the game. Every machine in a lockstep match must run
/// the exact same content: the indexes below are part of the network protocol.
/// Values come from docs/design (age 1, contemporary era) and are tuning starting points.
/// </summary>
public sealed partial class GameContent
{
    public const int TicksPerSecond = 20;
    public const string WorkerKey = "worker";

    public Registry<UnitDef> Units { get; } = new();
    public Registry<BuildingDef> Buildings { get; } = new();
    public Registry<ResourceNodeDef> Nodes { get; } = new();

    public int StartingWorkers { get; init; } = 5;
    public Cost StartingResources { get; init; } = new(300, 300, 200);
    /// <summary>
    /// Population ceiling of each player on each map, whatever the housing (decision 80: 500 from the start). Measured
    /// with --perf-pop and --perf (Headless) and --perf-units (client); the command budget and the network bounds are sized from it.
    /// </summary>
    public const int DefaultPopulationHardCap = 500;
    public int PopulationHardCap { get; init; } = DefaultPopulationHardCap;

    public void Add(UnitDef def) { def.Index = Units.Add(def.Key, def); ForgetNationTables(); }
    public void Add(BuildingDef def) { def.Index = Buildings.Add(def.Key, def); ForgetNationTables(); }
    public void Add(ResourceNodeDef def) => def.Index = Nodes.Add(def.Key, def);

    private static Fix TilesPerSecond(int hundredths) => Fix.Ratio(hundredths, 100 * TicksPerSecond);
    private static int Seconds(int s) => s * TicksPerSecond;

    /// <param name="startingResources">Other starting stocks for both players (client test matches, --rich); null keeps the default.</param>
    public static GameContent CreateDefault(Cost? startingResources = null)
    {
        var c = startingResources is { } stocks ? new GameContent { StartingResources = stocks } : new GameContent();

        // Units -------------------------------------------------------------------------
        c.Add(new UnitDef
        {
            Key = WorkerKey, Name = "Ouvrier", Cost = new(50, 0, 0), Hp = 30, Armor = ArmorClass.Civilian,
            Speed = TilesPerSecond(220), Damage = 2, Range = Fix.Cents(60), AttackCooldownTicks = 30,
            CanGather = true, CanBuild = true, TrainTicks = Seconds(13), SightTiles = 6,
        });
        c.Add(new UnitDef
        {
            Key = "infantry", Name = "Fantassin", Cost = new(50, 0, 20), Hp = 60, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(220), Damage = 6, Range = Fix.FromInt(4), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Air, 100), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(15),
        });
        // Every crewed vehicle (Blindé, Drone, Artillerie, Éclaireur, Batterie antiaérienne and their national versions) pays
        // its crew in Food, about a third of what was its Materials, at the same total (decision 123: in Hugo's match of
        // 14 December, 3 400 Food lay idle while Materials capped his tanks). The AI's machines have no crew: Materials only.
        c.Add(new UnitDef
        {
            Key = "tank", Name = "Blindé", Cost = new(40, 80, 60), Hp = 250, Armor = ArmorClass.Vehicle,
            Speed = TilesPerSecond(170), Radius = Fix.Cents(55), Damage = 14, Range = Fix.FromInt(5), AttackCooldownTicks = 30,
            Bonuses = [new(ArmorClass.Infantry, 150), new(ArmorClass.Civilian, 100), new(ArmorClass.Air, -60), new(ArmorClass.Building, -25)], TrainTicks = Seconds(24), Pop = 2, EnergyUpkeep = 3,
        });
        c.Add(new UnitDef
        {
            Key = "drone", Name = "Drone d'attaque", Cost = new(20, 40, 50), Hp = 40, Armor = ArmorClass.Air,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(35), Damage = 8, Range = Fix.FromInt(3), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Vehicle, 300), new(ArmorClass.Siege, 100), new(ArmorClass.Building, -50)], Flying = true, TrainTicks = Seconds(17), EnergyUpkeep = 1, SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            Key = "artillery", Name = "Artillerie", Cost = new(50, 100, 80), Hp = 100, Armor = ArmorClass.Siege,
            Speed = TilesPerSecond(120), Radius = Fix.Cents(55), Damage = 30, Range = Fix.FromInt(11), AttackCooldownTicks = 70,
            Bonuses = [new(ArmorClass.Building, 300)], TrainTicks = Seconds(30), Pop = 2, SightTiles = 9,
            // A shell that lands where its target stood, over a small blast: it breaks a packed army and the buildings, misses
            // what keeps moving, and cannot fire at whatever reaches it (Simulation.Shells.cs).
            MinRange = Fix.FromInt(3), SplashRadius = Fix.Cents(100), SplashEdgePercent = 25, ShellSpeed = TilesPerSecond(600),
        });

        // Buildings ---------------------------------------------------------------------
        c.Add(new BuildingDef
        {
            Key = "hq", Name = "Centre de gouvernement", Cost = new(0, 400, 300), Hp = 5000, Size = 4, BuildTicks = Seconds(90),
            EnergyDelta = 20, PopProvided = 10, Trains = ["worker"], CreditsPerSecond = 1,
            DropOff = [ResourceKind.Food, ResourceKind.Materials], IsHeadquarters = true,
            Damage = 12, Range = Fix.FromInt(7), AttackCooldownTicks = 20, SightTiles = 10,
        });
        c.Add(new BuildingDef
        {
            Key = "housing", Name = "Quartier résidentiel", Cost = new(0, 100, 0), Hp = 500, Size = 2, BuildTicks = Seconds(20),
            EnergyDelta = -2, PopProvided = 10,
        });
        c.Add(new BuildingDef
        {
            Key = "farm", Name = "Ferme", Cost = new(0, 60, 0), Hp = 300, Size = 3, BuildTicks = Seconds(15),
            EnergyDelta = -1, IsFarm = true, FarmWorkerSlots = 3, DropOff = [ResourceKind.Food],
        });
        c.Add(new BuildingDef
        {
            Key = "mine", Name = "Mine", Cost = new(0, 100, 0), Hp = 600, Size = 2, BuildTicks = Seconds(25),
            EnergyDelta = -3, DropOff = [ResourceKind.Materials],
        });
        c.Add(new BuildingDef
        {
            Key = "thermal", Name = "Centrale thermique", Cost = new(0, 150, 0), Hp = 800, Size = 3, BuildTicks = Seconds(30),
            EnergyDelta = 40, EmissionsMilliDegPerMinute = 10,
        });
        c.Add(new BuildingDef
        {
            Key = "solar", Name = "Parc solaire", Cost = new(0, 120, 60), Hp = 400, Size = 3, BuildTicks = Seconds(30),
            EnergyDelta = 15,
        });
        c.Add(new BuildingDef
        {
            Key = "business", Name = "Centre d'affaires", Cost = new(0, 200, 0), Hp = 800, Size = 3, BuildTicks = Seconds(40),
            EnergyDelta = -5, CreditsPerSecond = 3,
        });
        c.Add(new BuildingDef
        {
            Key = "barracks", Name = "Base militaire", Cost = new(0, 150, 0), Hp = 1200, Size = 3, BuildTicks = Seconds(35),
            EnergyDelta = -4, Trains = ["infantry", SniperKey, MedicKey],
        });
        c.Add(new BuildingDef
        {
            Key = "factory", Name = "Complexe industriel", Cost = new(0, 250, 100), Hp = 1400, Size = 4, BuildTicks = Seconds(50),
            EnergyDelta = -15, Trains = ["tank", "drone", "artillery", ReconKey, AntiAirKey, AutonomousSwarmKey, CombatRobotKey], RequiresBuildings = ["barracks"],
        });
        c.Add(new BuildingDef
        {
            Key = "spaceport", Name = "Centre spatial", Cost = new(0, 500, 400), Hp = 2000, Size = 4, BuildTicks = Seconds(80),
            EnergyDelta = -20, RequiresBuildings = ["factory"], Trains = [OrbitSupplyKey],
        });

        // Resource nodes ----------------------------------------------------------------
        c.Add(new ResourceNodeDef { Key = "forest", Name = "Forêt", Kind = NodeKind.Forest, Gives = ResourceKind.Materials, Amount = 150, MaxGatherers = 2 });
        c.Add(new ResourceNodeDef { Key = "ore", Name = "Gisement de métaux", Kind = NodeKind.Ore, Gives = ResourceKind.Materials, Amount = 600, MaxGatherers = 3 });

        AddAge1Systems(c);
        // Last, so that every age 1 definition keeps its index.
        AddAge2Orbit(c);
        AddAge2Economy(c);
        AddAge2Techs(c);
        // Ground units added on 8 December 2026: after everything else, so that no older index moves.
        AddGroundUnits(c);
        AddRecycling(c);
        // Age 3 (plan-technique-age3.md, lot 3): last again, so that no index of ages 1 and 2 moves.
        AddAge3Solar(c);
        AddAge3Economy(c);
        AddAge3Fleet(c);
        // Lot 6c: after every other definition, the fleet of lot 6b included, whose keys it reads.
        AddAge3Techs(c);
        // Lot E1: the scouts of the orbit and the system, last so that no older index moves (saves, replays).
        AddScouts(c);
        // Lot E2: the supply launches, the habitats, the Fonderie solaire and the rich deposits, last again.
        AddBridges(c);
        // Age 4 (lot 3 of plan-technique-age4.md): after everything else, so that no index of ages 1 to 3 moves.
        AddAge4Galaxy(c);
        // Lot 4 of plan-technique-age4.md: the ways to and from the galaxy, after its first content.
        AddAge4Returns(c);
        AddGalacticSupply(c);
        // Lot 6a of plan-technique-age4.md: the galaxy's economy, last again.
        AddAge4Economy(c);
        // Lot 6c of plan-technique-age4.md: the Cerveau en couches, last again.
        AddAge4Victory(c);
        // Lot 6b of plan-technique-age4.md: the galaxy's fleet and its Bastion, last again.
        AddAge4Fleet(c);
        // Biomes v2: the climate disasters and their countermeasures, last so that no older index moves.
        AddDisasters(c);
        // Defences of age 1 (the Tourelle, the shelter of the Centre de gouvernement): last again, so that no index moves.
        AddDefenses(c);
        // Artificial intelligence (phase 1): its units and the AI's choice, before the army tiers, which read what the
        // Complexe industriel trains (the tiers and the civilisations' indexes move: the reference replays were re-recorded).
        AddArtificialIntelligence(c);
        // Army tiers (M8): last again, so that no index moves.
        AddArmyTiers(c);
        // The civilisations' unique units, buildings and technologies (GameContent.Nations.cs): last, so that no index moves.
        AddNationContent(c);
        // Walls and gates (M2): last again, so that no index moves.
        AddFortifications(c);
        // Lot 6d of plan-technique-age4.md: the galaxy's Portal, last again.
        AddAge4Portals(c);
        // Lot 6e: the galaxy's upgrades, the Siphon's deposit and the geniuses' age 4 effects, last again.
        AddAge4Techs(c);
        return c;
    }

    /// <summary>A cheap, fast, unarmed probe that sees far, trained at the Dock and the Forge (lot E1).</summary>
    private static void AddScouts(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = OrbitalProbeKey, Name = "Sonde orbitale", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 30), Hp = 50, Armor = ArmorClass.Civilian,
            Speed = TilesPerSecond(800), Radius = Fix.Cents(35), Damage = 0, TrainTicks = Seconds(12), SightTiles = 14,
        });
        c.Add(new UnitDef
        {
            Key = SolarProbeKey, Name = "Sonde solaire", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 20, Flux: 20), Hp = 50,
            Armor = ArmorClass.Civilian, Speed = TilesPerSecond(800), Radius = Fix.Cents(35), Damage = 0, TrainTicks = Seconds(12), SightTiles = 14,
        });
    }
}
