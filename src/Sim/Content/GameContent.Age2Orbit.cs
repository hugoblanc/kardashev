using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The orbit's first content (plan-technique-age2.md, lots 3 and 4): the Dock, anchor of the map, three test
/// ships, the Constellation and the ways back to a lost map. Costs are provisional and paid in Materials and
/// Credits until the age 2 resources exist (lot 6a). The Dock gives no MW yet: the bots' power planner
/// (EnergyPlanner.PowerPlant) takes any building that produces MW for a power plant. The Planetary project opens
/// the orbit in a match whose MaxAge is 2 or more.
/// </summary>
public sealed partial class GameContent
{
    public const string OrbitalDockKey = "orbital_dock";
    public const string CargoKey = "cargo";
    public const string ConstellationKey = "constellation";
    public const string LaunchPadKey = "launch_pad";

    /// <summary>Cargos beside the Dock that the Planetary project opens (design-age2-planetaire.md, section 0).</summary>
    public int OrbitArrivalCargos { get; init; } = 2;
    /// <summary>Stock given with the Dock: 200 Orbital mass in the design, Materials until lot 6a.</summary>
    public int OrbitArrivalMaterials { get; init; } = 200;
    /// <summary>Workers that land with a Return capsule, beside its Centre de gouvernement site.</summary>
    public int CapsuleWorkers { get; init; } = 3;

    private static void AddAge2Orbit(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = CargoKey, Name = "Cargo", Theatre = OrbitTheatre, Cost = new(0, 70, 0), Hp = 120, Armor = ArmorClass.Civilian,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(45), Damage = 0, CanGather = true, CanBuild = true,
            CarryCapacity = 20, GatherRate = Fix.Ratio(1, 10), TrainTicks = Seconds(15), SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            Key = "fighter", Name = "Chasseur orbital", Theatre = OrbitTheatre, Cost = new(0, 60, 60), Hp = 90, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Civilian, 100)], TrainTicks = Seconds(18), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            Key = "frigate", Name = "Frégate laser", Theatre = OrbitTheatre, Cost = new(0, 120, 120), Hp = 320, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            TrainTicks = Seconds(30), Pop = 2, SightTiles = 10,
        });

        c.Add(new BuildingDef
        {
            Key = OrbitalDockKey, Name = "Dock orbital", Theatre = OrbitTheatre, Cost = new(0, 600, 400), Hp = 4000,
            Size = World.OrbitMapGenerator.DockSize, BuildTicks = Seconds(90), PopProvided = 10,
            Trains = [CargoKey, "fighter", "frigate", "return_capsule"], DropOff = [ResourceKind.Materials], SightTiles = 12,
        });

        c.Add(new ResourceNodeDef { Key = "regolith", Name = "Régolithe lunaire", Kind = NodeKind.Ore, Gives = ResourceKind.Materials, Amount = 800, MaxGatherers = 3 });
        c.Add(new ResourceNodeDef { Key = "asteroid", Name = "Astéroïde", Kind = NodeKind.Ore, Gives = ResourceKind.Materials, Amount = 400, MaxGatherers = 2 });
        AddReturns(c);
    }

    /// <summary>
    /// The ways back to a lost map (plan-technique-age2.md, section 3.7), and the satellites that the launch of
    /// age 1 now puts in orbit. Expensive and slow, so that coming back stays a gamble; costs provisional (lot 6a).
    /// The Pas de tir stands for the launch pad of lot 6a, which will also make the Orbital mass.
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
            Key = "station_module", Name = "Module de station", Cost = new(0, 800, 600), Hp = 1, Armor = ArmorClass.Civilian,
            Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(120), Delivers = Delivery.StationModule,
        });
        c.Add(new UnitDef
        {
            Key = "return_capsule", Name = "Capsule de retour", Theatre = OrbitTheatre, Cost = new(0, 600, 400), Hp = 1, Armor = ArmorClass.Civilian,
            Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(90), Delivers = Delivery.ReturnCapsule,
        });
        c.Add(new BuildingDef
        {
            Key = LaunchPadKey, Name = "Pas de tir", Cost = new(0, 400, 400), Hp = 1500, Size = 3, BuildTicks = Seconds(75),
            RequiresBuildings = ["spaceport"], Trains = ["station_module"],
        });
    }
}
