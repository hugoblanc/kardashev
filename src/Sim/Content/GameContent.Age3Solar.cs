using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Content;

/// <summary>
/// The solar system's first content (plan-technique-age3.md, lot 3; design-age3-stellaire.md, sections 2 to 5): the
/// Stellar Forge, anchor of the map and a renewable trickle of Flux; the Construction swarm, its worker, paid without
/// Flux so that a player whose Segments fell can always start again; the Swarm segment, on its seat's slots of the
/// capture ring only; the deposits of the belt, the rocky planets and the gas giants; two test ships that lot 6b
/// replaces by the real fleet. Costs settled by lot 6a: the design's (section 4) for the Forge, the Segment and the
/// Essaim, which the age 2 economy already pays at its pace (a Dock is 400 Advanced materials and 600 Orbital mass);
/// lot 10 measures them in headless once the bots play the system.
/// </summary>
public sealed partial class GameContent
{
    public const string StellarForgeKey = "stellar_forge";
    public const string ConstructionSwarmKey = "construction_swarm";
    public const string SwarmSegmentKey = "swarm_segment";
    /// <summary>The wonder of age 3 (lot 6c); its slots exist from lot 3, and no other building may cover them.</summary>
    public const string GreatBeamKey = "great_beam";
    public const string TestCorvetteKey = "test_corvette";
    public const string TestFrigateKey = "test_frigate";
    /// <summary>The way back to a lost solar system, trained at the Dock (lot 4).</summary>
    public const string SwarmSeedKey = "swarm_seed";
    /// <summary>The way back from the solar system to a lost orbit, trained at the Forge (lot 4).</summary>
    public const string ReturnShuttleKey = "return_shuttle";

    private static void AddAge3Solar(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = ConstructionSwarmKey, Name = "Essaim de construction", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 60), Hp = 80,
            Armor = ArmorClass.Civilian, Speed = TilesPerSecond(400), Radius = Fix.Cents(45), Damage = 0, CanGather = true, CanBuild = true,
            CarryCapacity = 20, GatherRate = Fix.Ratio(1, 10), TrainTicks = Seconds(15), SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            Key = TestCorvetteKey, Name = "Corvette d'essai", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 80, Flux: 60), Hp = 90,
            Armor = ArmorClass.Fighter, Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            TrainTicks = Seconds(18), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            Key = TestFrigateKey, Name = "Frégate d'essai", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 150, Helium3: 60), Hp = 320,
            Armor = ArmorClass.Ship, Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            TrainTicks = Seconds(30), Pop = 2, SightTiles = 10,
        });

        c.Add(new BuildingDef
        {
            // The only source of population of the map, like the Dock in orbit; 30 Flux a minute, like the Centre de
            // gouvernement's credit a second, so that a lone Forge always pays its way back (design, section 2.2).
            Key = StellarForgeKey, Name = "Forge stellaire", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 600, Flux: 400), Hp = 6000, Size = SolarMapGenerator.ForgeSize, BuildTicks = Seconds(90),
            PopProvided = 10, FluxPerMinute = 30, Trains = [ConstructionSwarmKey, TestCorvetteKey, TestFrigateKey, ReturnShuttleKey],
            DropOff = [ResourceKind.AdvancedMaterials, ResourceKind.Helium3], SightTiles = 12,
        });
        c.Add(new BuildingDef
        {
            // Few hit points: the Segments are what raiders go for (design, section 5).
            Key = SwarmSegmentKey, Name = "Segment d'essaim", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 150), Hp = 250, Size = SolarMapGenerator.SegmentSiteSize, BuildTicks = Seconds(20),
            FluxPerMinute = 60, SightTiles = 5,
        });

        AddAge3Returns(c);

        c.Add(new ResourceNodeDef { Key = SolarMapGenerator.BeltNode, Name = "Astéroïde de la ceinture", Kind = NodeKind.Ore, Gives = ResourceKind.AdvancedMaterials, Amount = 500, MaxGatherers = 2 });
        c.Add(new ResourceNodeDef { Key = SolarMapGenerator.PlanetNode, Name = "Gisement planétaire", Kind = NodeKind.Ore, Gives = ResourceKind.AdvancedMaterials, Amount = 1500, MaxGatherers = 3 });
        c.Add(new ResourceNodeDef { Key = SolarMapGenerator.HeliumNode, Name = "Hélium-3 d'une géante", Kind = NodeKind.Ore, Gives = ResourceKind.Helium3, Amount = 1000, MaxGatherers = 3 });
    }

    /// <summary>
    /// The ways back between the orbit and the solar system (plan-technique-age3.md, section 3.2; design, section 2.2).
    /// The Seed is paid in what the Earth and the orbit make (Advanced materials, Orbital mass, Compute); the Shuttle in
    /// Flux alone, which a lone Forge makes forever: no return of the system hangs on a deposit that runs out.
    /// Immobile like the Module and the Capsule: they become an anchor on the other map at the end of their production.
    /// The Seed costs about two thirds of what it brings back (a Forge, two Essaims and its stock: 920 Advanced
    /// materials and 550 Flux), as the Module de station costs 700 for a 1,000 Dock; 300 Advanced materials and 300
    /// Orbital mass, the figure of lot 4, made a return cheaper than the Module that brings back a mere Dock.
    /// </summary>
    private static void AddAge3Returns(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = SwarmSeedKey, Name = "Graine d'essaim", Theatre = OrbitTheatre, Cost = new(0, 0, 0, Compute: 200, AdvancedMaterials: 400, OrbitalMass: 400),
            Hp = 1, Armor = ArmorClass.Civilian, Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(120), Delivers = Delivery.SwarmSeed,
        });
        c.Add(new UnitDef
        {
            // 150 Flux: five minutes of a lone Forge.
            Key = ReturnShuttleKey, Name = "Navette de retour", Theatre = SolarTheatre, Cost = new(0, 0, 0, Flux: 150),
            Hp = 1, Armor = ArmorClass.Civilian, Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(60), Delivers = Delivery.ReturnShuttle,
        });
    }
}
