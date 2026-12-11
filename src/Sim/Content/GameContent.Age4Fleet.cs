using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The war in the galaxy (lot 6b of plan-technique-age4.md; design-age4-galactique.md, sections 4.1 and 5): the Chantier
/// galactique and its ships, the triangle Sentinelle > Brise-coque > Vaisseau-monde > Sentinelle with the marked gaps of
/// ages 2 and 3 (decisions 45 and 64), the Lanceur relativiste that outranges every gun of the galaxy to end a game, and the
/// Bastion, its turret. No new rule and no new armour: the ships wear the Fighter, Torpedo, Ship and Siege classes of the
/// older maps, since no bonus reaches from one map to another. The Exotic matter is in every warship: who holds it holds
/// the size of the fleets (design, section 5.1). Registered after every other definition, so that no older index moves.
/// Measured (--bench-galaxy, eight phases of target acquisition): one unit of a counter's price beats 1.85 (to 2.0) of
/// the Brise-coque's, 1.68 (to 1.8) of the Vaisseau-monde's and 1.8 (to 2.25) of the Sentinelle's, the design's x1.5 to x2
/// (the counter's fleet shrinks a ship at a time, hence an interval); without the bonuses no ship of the triangle sweeps another. Damage is whole, so a
/// bonus acts through the shots it takes to kill: the Sentinelle's 15 break a Brise-coque in 8 shots, the Brise-coque's
/// 108 a Vaisseau-monde in 8, the Vaisseau-monde's 60 a Sentinelle in 3; a bonus between two such steps changes nothing.
/// </summary>
public sealed partial class GameContent
{
    public const string GalacticYardKey = "galactic_yard";
    public const string SentinelKey = "sentinel";
    public const string HullBreakerKey = "hull_breaker";
    public const string WorldShipKey = "world_ship";
    public const string RelativisticLauncherKey = "relativistic_launcher";
    public const string BastionKey = "bastion";

    /// <summary>
    /// The Lanceur's reach (design, section 5.1): beyond the Bastion's 13 and the Citadel's 12, and still beyond the
    /// Citadel's once its Canons stellaires add 2 (lot 6e), like the trebuchet against the towers of Age of Empires.
    /// </summary>
    public const int LauncherRange = 15, BastionRange = 13;

    private static void AddAge4Fleet(GameContent c)
    {
        c.Add(new UnitDef
        {
            // Light and fast: hunts the torpedo boats, the Lanceurs that cannot aim at it and the Replicators; a Vaisseau-monde's
            // close guns burn it.
            Key = SentinelKey, Name = "Sentinelle", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 80, ExoticMatter: 10), Hp = 160,
            Armor = ArmorClass.Fighter, Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 10, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Torpedo, 50), new(ArmorClass.Siege, 150), new(ArmorClass.Civilian, 50), new(ArmorClass.Building, -50)],
            TrainTicks = Seconds(18), SightTiles = 11,
        });
        c.Add(new UnitDef
        {
            // Singularity torpedoes: a slow, heavy shot that cracks the big hulls from mid range; too slow to follow a Sentinelle.
            Key = HullBreakerKey, Name = "Brise-coque", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 60, ExoticMatter: 40), Hp = 110,
            Armor = ArmorClass.Torpedo, Speed = TilesPerSecond(450), Radius = Fix.Cents(50), Damage = 36, Range = Fix.FromInt(6), AttackCooldownTicks = 40,
            Bonuses = [new(ArmorClass.Ship, 200), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(22), Pop = 2, SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // The line of battle: slow, many hit points, close guns that sweep the light hulls (design: 3 minutes across the map).
            Key = WorldShipKey, Name = "Vaisseau-monde", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 200, ExoticMatter: 80), Hp = 850,
            Armor = ArmorClass.Ship, Speed = TilesPerSecond(200), Radius = Fix.Cents(90), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Fighter, 200)], TrainTicks = Seconds(45), Pop = 4, SightTiles = 11,
        });
        c.Add(new UnitDef
        {
            // Siege: a slow shot from beyond every gun, three times as hard on a building; a Sentinelle is too quick to aim at.
            Key = RelativisticLauncherKey, Name = "Lanceur relativiste", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 150, ExoticMatter: 100), Hp = 350,
            Armor = ArmorClass.Siege, Speed = TilesPerSecond(180), Radius = Fix.Cents(70), Damage = 60, Range = Fix.FromInt(LauncherRange), AttackCooldownTicks = 80,
            Bonuses = [new(ArmorClass.Building, 200), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(40), Pop = 3, SightTiles = LauncherRange,
        });

        c.Add(new BuildingDef
        {
            Key = GalacticYardKey, Name = "Chantier galactique", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 400, ExoticMatter: 100), Hp = 3000, Size = 4, BuildTicks = Seconds(60), SightTiles = 9,
            Trains = [SentinelKey, HullBreakerKey, WorldShipKey, RelativisticLauncherKey],
        });
        c.Add(new BuildingDef
        {
            // 25 damage a second (design, section 4.1), beyond every ship's guns but within the Lanceur's reach. 3,000 hit
            // points: a raid of light ships breaks on it, a line of four times its price without a Lanceur breaks it
            // (GalaxyFleetTests), the Citadel (7,000) stays the harder nut.
            Key = BastionKey, Name = "Bastion", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 250, ExoticMatter: 50), Hp = 3000, Size = 2, BuildTicks = Seconds(45), SightTiles = 14,
            Damage = 50, Range = Fix.FromInt(BastionRange), AttackCooldownTicks = 2 * TicksPerSecond,
        });
    }
}
