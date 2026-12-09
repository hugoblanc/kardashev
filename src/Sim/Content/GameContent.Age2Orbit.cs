using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The orbit's first content (plan-technique-age2.md, lots 3 and 4): the Dock, anchor of the map, the Cargo (the
/// warships are in GameContent.Age2Fleet.cs), the Constellation and the ways back to a lost map. Costs are paid in the age 2 stocks (lot 6a): Orbital
/// mass and Advanced materials for what is built in orbit, Helium-3 for the capsule.
/// The Dock gives no MW yet: the bots' power planner
/// (EnergyPlanner.PowerPlant) takes any building that produces MW for a power plant. The Planetary project opens
/// the orbit in a match whose MaxAge is 2 or more.
/// </summary>
public sealed partial class GameContent
{
    public const string OrbitalDockKey = "orbital_dock";
    public const string CargoKey = "cargo";
    /// <summary>The orbit's scout (lot E1): cheap, fast and far-sighted, unarmed.</summary>
    public const string OrbitalProbeKey = "orbital_probe";
    public const string ConstellationKey = "constellation";
    public const string LaunchPadKey = "launch_pad";
    public const string StationModuleKey = "station_module";
    public const string ReturnCapsuleKey = "return_capsule";

    /// <summary>
    /// The arrival base's guns, the Dock's and the Forge's (decision 79): 30 a second within 11 tiles of its edge, which
    /// a raid of light ships does not survive (a Chasseur lasts 3 seconds), while the Torpilleur and the Remorqueur,
    /// made to break buildings, outlast it in numbers.
    /// </summary>
    public const int AnchorDamage = 30, AnchorRange = 11, AnchorCooldownTicks = TicksPerSecond;

    /// <summary>Workers that land with a Return capsule, beside its Centre de gouvernement site.</summary>
    public int CapsuleWorkers { get; init; } = 3;

    private static void AddAge2Orbit(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = CargoKey, Name = "Cargo", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 30, OrbitalMass: 40), Hp = 120, Armor = ArmorClass.Civilian,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(45), Damage = 0, CanGather = true, CanBuild = true,
            CarryCapacity = 20, GatherRate = Fix.Ratio(1, 10), TrainTicks = Seconds(15), SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            Key = OrbitalProbeKey, Name = "Sonde orbitale", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 30), Hp = 50, Armor = ArmorClass.Civilian,
            Speed = TilesPerSecond(800), Radius = Fix.Cents(35), Damage = 0, TrainTicks = Seconds(12), SightTiles = 14,
        });
        AddAge2Fleet(c);

        // The anchor shoots at enemies in reach, like an Age of Empires town centre (decision 79): a player who
        // arrives first can no longer camp the start zone of the others with a light fleet.
        c.Add(new BuildingDef
        {
            Key = OrbitalDockKey, Name = "Dock orbital", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 400, OrbitalMass: 600), Hp = 4000,
            Size = World.OrbitMapGenerator.DockSize, BuildTicks = Seconds(90), PopProvided = 10,
            Trains = [CargoKey, OrbitalProbeKey, FighterKey, FrigateKey, TorpedoKey, ReturnCapsuleKey, SwarmSeedKey], DropOff = [ResourceKind.AdvancedMaterials, ResourceKind.Helium3], SightTiles = 12,
            Damage = AnchorDamage, Range = Fix.FromInt(AnchorRange), AttackCooldownTicks = AnchorCooldownTicks,
        });

        c.Add(new ResourceNodeDef { Key = "regolith", Name = "Régolithe lunaire", Kind = NodeKind.Ore, Gives = ResourceKind.Helium3, Amount = 800, MaxGatherers = 3 });
        c.Add(new ResourceNodeDef { Key = "asteroid", Name = "Astéroïde", Kind = NodeKind.Ore, Gives = ResourceKind.AdvancedMaterials, Amount = 400, MaxGatherers = 2 });
        AddReturns(c);
    }

    /// <summary>
    /// The ways back to a lost map (plan-technique-age2.md, section 3.7), and the satellites that the launch of
    /// age 1 now puts in orbit. Expensive and slow, so that coming back stays a gamble. The Module is paid in what the
    /// Earth makes (Orbital mass), the Capsule in what the orbit gathers (Advanced materials, Helium-3): a player who
    /// holds a single map can always pay its way back. The Pas de tir also turns Advanced materials into Orbital mass.
    /// </summary>
    private static void AddReturns(GameContent c)
    {
        c.Add(new UnitDef
        {
            // Immobile in low orbit: speed zero, and flying so that passing ships do not push it around.
            Key = ConstellationKey, Name = "Constellation", Theatre = OrbitTheatre, Cost = Cost.None, Hp = 80, Armor = ArmorClass.Civilian,
            Speed = Fix.Zero, Flying = true, Pop = 0, TrainTicks = 1, SightTiles = 8,
        });
        c.Add(new UnitDef
        {
            Key = StationModuleKey, Name = "Module de station", Cost = new(0, 0, 0, AdvancedMaterials: 300, OrbitalMass: 400), Hp = 1, Armor = ArmorClass.Civilian,
            Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(120), Delivers = Delivery.StationModule,
        });
        c.Add(new UnitDef
        {
            Key = ReturnCapsuleKey, Name = "Capsule de retour", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 400, Helium3: 100), Hp = 1, Armor = ArmorClass.Civilian,
            Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(90), Delivers = Delivery.ReturnCapsule,
        });
        c.Add(new BuildingDef
        {
            Key = LaunchPadKey, Name = "Pas de tir", Cost = new(0, 0, 300, AdvancedMaterials: 300), Hp = 1500, Size = 3, BuildTicks = Seconds(75),
            RequiresBuildings = ["spaceport"], Trains = [StationModuleKey], Age = 2, EnergyDelta = -20,
            ConsumesPerMinute = new(0, 0, 0, AdvancedMaterials: LaunchPadMassPerMinute), ProducesPerMinute = new(0, 0, 0, OrbitalMass: LaunchPadMassPerMinute),
        });
    }
}
