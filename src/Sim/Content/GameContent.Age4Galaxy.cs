using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Content;

/// <summary>
/// The galaxy's first content (lot 3 of plan-technique-age4.md; design-age4-galactique.md, sections 1 to 5): the Citadel,
/// anchor of the map, a trickle of Flux and guns that fire on their own like a Forum of Age of Empires (decision 79); the
/// Replicator, its worker, paid in Flux alone so that a lone Citadel always starts again; the Stellar collector, anywhere in
/// a star's disk; the galactic Probe; the Exotic matter of the dead stars and of the accretion disk. Prices of the design
/// (section 4.1), kept as final by lot 6a. Registered after every other definition, so that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    public const string CitadelKey = "citadel";
    public const string ReplicatorKey = "replicator";
    public const string StellarCollectorKey = "stellar_collector";
    /// <summary>The galaxy's scout: cheap, fast and far-sighted, unarmed, on B at the Citadel like the other probes.</summary>
    public const string GalacticProbeKey = "galactic_probe";
    /// <summary>The way back to a lost galaxy, trained at the Forge (lot 4 of plan-technique-age4.md).</summary>
    public const string GalacticSeedKey = "galactic_seed";
    /// <summary>The way back from the galaxy to a lost system, trained at the Citadel (lot 4).</summary>
    public const string GalacticReturnKey = "galactic_return";
    public const string DeadStarMatterKey = GalaxyMapGenerator.DeadStarNode;
    public const string AccretionMatterKey = GalaxyMapGenerator.AccretionNode;

    /// <summary>Advanced materials the Vaisseau de retour brings with its Forge (decision 85, lot 6a).</summary>
    public const int GalacticReturnMaterials = 150;

    /// <summary>The Citadel's guns (design, section 2.2): stronger than the Forge's, and reaching over its star's near side.</summary>
    public const int CitadelDamage = 40, CitadelRange = 12;

    /// <summary>
    /// The Type III threshold (design, section 6.1): <c>max(TypeIIIMinPercent, 100 / teams + TypeIIIMarginPercent)</c> percent
    /// of the galaxy's stars; read by the Kardashev index from lot 4, by the victory from lot 6c.
    /// </summary>
    public int TypeIIIMinPercent { get; init; } = 40;
    public int TypeIIIMarginPercent { get; init; } = 10;

    /// <summary>Percent of its speed a unit keeps on a tile of a nebula (design, section 1.1: 30 % slower).</summary>
    public int NebulaSpeedPercent { get; init; } = 70;

    private static void AddAge4Galaxy(GameContent c)
    {
        c.Add(new UnitDef
        {
            // The Essaim's figures: the galaxy's economy is paid in Flux alone (design, section 2.3).
            Key = ReplicatorKey, Name = "Réplicateur", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 60), Hp = 80,
            Armor = ArmorClass.Civilian, Speed = TilesPerSecond(400), Radius = Fix.Cents(45), Damage = 0, CanGather = true, CanBuild = true,
            CarryCapacity = 20, GatherRate = Fix.Ratio(1, 10), TrainTicks = Seconds(15), SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            Key = GalacticProbeKey, Name = "Sonde galactique", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 40), Hp = 50,
            Armor = ArmorClass.Civilian, Speed = TilesPerSecond(800), Radius = Fix.Cents(35), Damage = 0, TrainTicks = Seconds(12), SightTiles = 16,
        });
        c.Add(new BuildingDef
        {
            // Population 10, the Habitat galactique 20 (lot 6a); 30 Flux a minute, like the Forge, so that a
            // lone Citadel always pays its way back (design, section 2.3). The depot of the Exotic matter.
            Key = CitadelKey, Name = "Citadelle", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 1000, ExoticMatter: 300), Hp = 7000, Size = GalaxyMapGenerator.CitadelSize, BuildTicks = Seconds(120),
            PopProvided = 10, FluxPerMinute = 30, Trains = [ReplicatorKey, GalacticProbeKey, GalacticReturnKey], DropOff = [ResourceKind.ExoticMatter], SightTiles = 14,
            Damage = CitadelDamage, Range = Fix.FromInt(CitadelRange), AttackCooldownTicks = AnchorCooldownTicks,
        });
        c.Add(new BuildingDef
        {
            // Few hit points: a raid on the Collectors breaks a hold on a star (design, section 6.1). Anywhere in a star's disk,
            // more Flux nearer the star and around a bigger star (Simulation.Capture.cs).
            Key = StellarCollectorKey, Name = "Collecteur stellaire", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 200), Hp = 250, Size = 2, BuildTicks = Seconds(20), FluxPerMinute = 60, SightTiles = 5,
        });
        // Design, section 3.2: three deposits of 1,000 at each dead star, shared with the neighbour, two of 1,500 per seat in the accretion disk.
        c.Add(new ResourceNodeDef { Key = DeadStarMatterKey, Name = "Matière d'étoile morte", Kind = NodeKind.Ore, Gives = ResourceKind.ExoticMatter, Amount = 1000, MaxGatherers = 3 });
        c.Add(new ResourceNodeDef { Key = AccretionMatterKey, Name = "Matière du disque d'accrétion", Kind = NodeKind.Ore, Gives = ResourceKind.ExoticMatter, Amount = 1500, MaxGatherers = 3 });
    }

    /// <summary>
    /// The ways back between the system and the galaxy (lot 4 of plan-technique-age4.md; design-age4-galactique.md, section
    /// 2.3), on the model of the Swarm seed and the Return shuttle: the Seed is paid in what the older maps make, the Return in
    /// Flux alone, which a lone Citadel makes forever (decision 51: no return hangs on a deposit that runs out).
    /// Immobile: each becomes an anchor on the other map at the end of its production. Registered after the galaxy's first
    /// content (lot 3), so that none of its indices moves.
    /// </summary>
    private static void AddAge4Returns(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = GalacticSeedKey, Name = "Graine galactique", Theatre = SolarTheatre, Cost = new(0, 0, 0, Compute: 300, AdvancedMaterials: 600, Flux: 800),
            Hp = 1, Armor = ArmorClass.Civilian, Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(120), Delivers = Delivery.GalacticSeed,
        });
        c.Add(new UnitDef
        {
            // 200 Flux: under seven minutes of a lone Citadel. Decision 85: it brings 150 Advanced materials, a second Essaim
            // at once and most of a Segment, so the system starts again in a few minutes; less than its price at the one for one
            // of the prices (lot 10 of age 3), so that losing the Forge on purpose and coming back never pays.
            Key = GalacticReturnKey, Name = "Vaisseau de retour", Theatre = GalaxyTheatre, Cost = new(0, 0, 0, Flux: 200),
            Hp = 1, Armor = ArmorClass.Civilian, Speed = Fix.Zero, Pop = 0, TrainTicks = Seconds(60), Delivers = Delivery.GalacticReturn,
            SupplyStock = new(0, 0, 0, AdvancedMaterials: GalacticReturnMaterials),
        });
    }
}
