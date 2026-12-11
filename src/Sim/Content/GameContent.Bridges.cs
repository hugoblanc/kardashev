using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The economy of the maps beyond the Earth (lot E2, conception-pont-terre-orbite.md and conception-cartes-age2-age3.md):
/// what each map builds is paid mostly with what is gathered there (Orbital mass in orbit, Advanced materials and Flux in
/// the system), and the map before only helps to start, through a supply launch that is dear and one at a time per
/// building. The age 1 stocks (Food above all) find their use in it; the system's Flux, which lay unused, turns into
/// Advanced materials at the Fonderie solaire, at a poor rate. The habitats give the orbit and the system the population
/// of bigger fleets, under the national cap. Last in the content, so that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    public const string OrbitSupplyKey = "orbit_supply";
    public const string SolarSupplyKey = "solar_supply";
    public const string GalacticSupplyKey = "galactic_supply";
    public const string OrbitalHabitatKey = "orbital_habitat";
    public const string SolarHabitatKey = "solar_habitat";
    public const string SolarFoundryKey = "solar_foundry";
    public const string MetalAsteroidKey = World.OrbitMapGenerator.MetalNode;
    public const string MetalCoreKey = World.SolarMapGenerator.CoreNode;

    private static void AddBridges(GameContent c)
    {
        // The crew eats: Food, the stock that lies unused at the end of age 1, and the Credits of the launch; no Materials,
        // which the Earth runs short of by then. About four times what it brings, so that the Earth helps the orbit start
        // but a Cargo at work there pays better.
        c.Add(new UnitDef
        {
            Key = OrbitSupplyKey, Name = "Ravitaillement orbital", Cost = new(500, 0, 300), Hp = 1, Armor = ArmorClass.Civilian,
            Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(45), Delivers = Delivery.OrbitSupply,
            SupplyUnit = CargoKey, SupplyStock = new(0, 0, 0, OrbitalMass: 150),
        });
        // From the Dock to the system: Food again, and the Orbital mass the Cargos gather, for an Essaim and Advanced materials at the Forge.
        c.Add(new UnitDef
        {
            Key = SolarSupplyKey, Name = "Ravitaillement du système", Theatre = OrbitTheatre, Cost = new(300, 0, 0, OrbitalMass: 250), Hp = 1,
            Armor = ArmorClass.Civilian, Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(60), Delivers = Delivery.SolarSupply,
            SupplyUnit = ConstructionSwarmKey, SupplyStock = new(0, 0, 0, AdvancedMaterials: 150),
        });

        // Twice a Dock's population for a fraction of its price, paid in what each map gathers.
        c.Add(new BuildingDef
        {
            Key = OrbitalHabitatKey, Name = "Habitat orbital", Theatre = OrbitTheatre, Age = 2,
            Cost = new(0, 0, 0, AdvancedMaterials: 40, OrbitalMass: 160), Hp = 800, Size = 3, BuildTicks = Seconds(30), PopProvided = 20, SightTiles = 6,
        });
        c.Add(new BuildingDef
        {
            Key = SolarHabitatKey, Name = "Anneau d'habitat", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 40, Flux: 160), Hp = 800, Size = 3, BuildTicks = Seconds(30), PopProvided = 20, SightTiles = 6,
        });
        // Decision 75: three Flux for one Advanced material, worse than mining the belt, so that a deposit stays worth taking.
        c.Add(new BuildingDef
        {
            Key = SolarFoundryKey, Name = "Fonderie solaire", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 100, Flux: 250), Hp = 1000, Size = 3, BuildTicks = Seconds(45), SightTiles = 6,
            ConsumesPerMinute = new(0, 0, 0, Flux: 120), ProducesPerMinute = new(0, 0, 0, AdvancedMaterials: 40),
        });

        // The rich deposits toward the centre of each map, to dispute (conception-cartes-age2-age3.md, section 4): in orbit
        // the only Advanced materials not made on the Earth, in the system the richest of them.
        c.Add(new ResourceNodeDef { Key = MetalAsteroidKey, Name = "Astéroïde métallique", Kind = NodeKind.Ore, Gives = ResourceKind.AdvancedMaterials, Amount = 800, MaxGatherers = 3 });
        c.Add(new ResourceNodeDef { Key = MetalCoreKey, Name = "Noyau métallique", Kind = NodeKind.Ore, Gives = ResourceKind.AdvancedMaterials, Amount = 1200, MaxGatherers = 3 });
    }

    /// <summary>
    /// The bridge from the system to the galaxy (lot 4 of plan-technique-age4.md; design-age4-galactique.md, section 2.4):
    /// the Advanced materials and the Helium-3 that lie unused at the end of age 3 become two Replicators and a little Exotic
    /// matter at the Citadel. About four times less than its price, like the supplies of lot E2. After the galaxy's content.
    /// </summary>
    private static void AddGalacticSupply(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = GalacticSupplyKey, Name = "Ravitaillement galactique", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 300, Helium3: 150), Hp = 1,
            Armor = ArmorClass.Civilian, Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(60), Delivers = Delivery.GalacticSupply,
            SupplyUnit = ReplicatorKey, SupplyUnitCount = 2, SupplyStock = new(0, 0, 0, ExoticMatter: 80),
        });
    }
}
