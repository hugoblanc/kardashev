using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The war in the solar system (plan-technique-age3.md, lot 6b; design-age3-stellaire.md, sections 4 and 5): the
/// Chantier stellaire and its ships, the triangle Corvette > Nuée > Frégate > Corvette with the gaps kept at age 2
/// (decision 45), the Voile photonique that rides the light near the Sun to raze the fragile Segments, the Remorqueur
/// that ends a game by breaking the Forges, and the Lance-faisceau, a long-range turret that pays each shot in Flux.
/// The Corvette and the Frégate wear the orbit's Fighter and Ship classes (no bonus reaches from one map to the other);
/// the Nuée has its own Drone class, the Remorqueur the Siege class, the Voile the light Fighter hull.
/// Population comes from the Forges alone. Prices of lot 10: about half the Advanced materials of lot 6b moved to Flux,
/// at the same total price, so that the Flux of the Segments pays the war (it lay unused, 21 000 to 27 000 at the end
/// of a match) and the Advanced materials stay for the Segments, the Essaims and the Forges. Lot 10 measured the triangle (--bench-solar): one unit of a counter's price
/// beats 1.5 to 1.9 units of its victim's, the design's x1.5 to x2 (the Nuée and the Frégate were at 1.4, the Corvette at 2.1).
/// </summary>
public sealed partial class GameContent
{
    public const string StellarYardKey = "stellar_yard";
    public const string CorvetteKey = "corvette";
    public const string DroneSwarmKey = "drone_swarm";
    public const string StellarFrigateKey = "stellar_frigate";
    public const string SolarSailKey = "solar_sail";
    public const string TugKey = "tug";
    public const string BeamLanceKey = "beam_lance";

    private static void AddAge3Fleet(GameContent c)
    {
        c.Add(new UnitDef
        {
            // Fast and light: shreds the drones, and catches the slow Remorqueur.
            Key = CorvetteKey, Name = "Corvette à laser", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 40, Flux: 100), Hp = 130,
            Armor = ArmorClass.Fighter, Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 10, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Drone, 85), new(ArmorClass.Siege, 100)], TrainTicks = Seconds(18), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // Saturation: one swarm on screen that swallows the big hulls, but misses the nimble Corvettes, whose lasers sweep it.
            Key = DroneSwarmKey, Name = "Nuée de drones", Theatre = SolarTheatre, Cost = new(0, 0, 0, Compute: 40, AdvancedMaterials: 30, Flux: 30), Hp = 100,
            Armor = ArmorClass.Drone, Speed = TilesPerSecond(450), Radius = Fix.Cents(55), Damage = 10, Range = Fix.FromInt(3), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Ship, 125), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(22), Pop = 2, SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            // The line of battle: an ice shield that holds, and close defence that burns the light hulls.
            Key = StellarFrigateKey, Name = "Frégate à bouclier de glace", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 90, Helium3: 60, Flux: 60), Hp = 300,
            Armor = ArmorClass.Ship, Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 16, Range = Fix.FromInt(5), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 110)], TrainTicks = Seconds(30), Pop = 2, SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // The raider: half again as fast inside the rocky planets' orbit, where the Segments and the Forges are. No
            // bonus against buildings (plan, section 4): the Segments are fragile, that is enough; any warship beats it.
            Key = SolarSailKey, Name = "Voile photonique", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 25, Flux: 105), Hp = 70,
            Armor = ArmorClass.Fighter, Speed = TilesPerSecond(550), Radius = Fix.Cents(40), Damage = 12, Range = Fix.FromInt(3), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Civilian, 100), new(ArmorClass.Fighter, -50), new(ArmorClass.Ship, -50), new(ArmorClass.Drone, -50), new(ArmorClass.Siege, -50)],
            FastNearHubTiles = 60, FastNearHubPercent = 50, TrainTicks = Seconds(16), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // Siege: slow, throws asteroids from afar, breaks a Forge that the line ships only nibble; helpless up close.
            Key = TugKey, Name = "Remorqueur d'astéroïdes", Theatre = SolarTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 120, Helium3: 100, Flux: 80), Hp = 300,
            Armor = ArmorClass.Siege, Speed = TilesPerSecond(180), Radius = Fix.Cents(65), Damage = 50, Range = Fix.FromInt(9), AttackCooldownTicks = 60,
            Bonuses = [new(ArmorClass.Building, 200), new(ArmorClass.Fighter, -50), new(ArmorClass.Drone, -50)], TrainTicks = Seconds(35), Pop = 3, SightTiles = 11,
        });

        c.Add(new BuildingDef
        {
            Key = StellarYardKey, Name = "Chantier stellaire", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 150, Flux: 350), Hp = 2500, Size = 4, BuildTicks = Seconds(60), SightTiles = 9,
            Trains = [CorvetteKey, DroneSwarmKey, StellarFrigateKey, SolarSailKey, TugKey],
        });
        c.Add(new BuildingDef
        {
            // Outranges every ship, the Remorqueur included, but each shot burns a unit of Flux: no light, no defence.
            Key = BeamLanceKey, Name = "Lance-faisceau", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 125, Flux: 275), Hp = 1400, Size = 2, BuildTicks = Seconds(40),
            Damage = 30, Range = Fix.FromInt(14), AttackCooldownTicks = 30, FluxPerShot = 1, SightTiles = 15,
        });
    }
}
