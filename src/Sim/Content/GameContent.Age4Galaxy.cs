using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Content;

/// <summary>
/// The galaxy's first content (lot 3 of plan-technique-age4.md; design-age4-galactique.md, sections 1 to 5): the Citadel,
/// anchor of the map, a trickle of Flux and guns that fire on their own like a Forum of Age of Empires (decision 79); the
/// Replicator, its worker, paid in Flux alone so that a lone Citadel always starts again; the Stellar collector, anywhere in
/// a star's disk; the galactic Probe; the Exotic matter of the dead stars and of the accretion disk. Prices of the design,
/// provisional until lot 6a sets them. Registered after every other definition, so that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    public const string CitadelKey = "citadel";
    public const string ReplicatorKey = "replicator";
    public const string StellarCollectorKey = "stellar_collector";
    /// <summary>The galaxy's scout: cheap, fast and far-sighted, unarmed, on B at the Citadel like the other probes.</summary>
    public const string GalacticProbeKey = "galactic_probe";
    public const string DeadStarMatterKey = GalaxyMapGenerator.DeadStarNode;
    public const string AccretionMatterKey = GalaxyMapGenerator.AccretionNode;

    /// <summary>The Citadel's guns (design, section 2.2): stronger than the Forge's, and reaching over its star's near side.</summary>
    public const int CitadelDamage = 40, CitadelRange = 12;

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
            // The only source of population of the map until the Habitat (lot 6a); 30 Flux a minute, like the Forge, so that a
            // lone Citadel always pays its way back (design, section 2.3). The depot of the Exotic matter.
            Key = CitadelKey, Name = "Citadelle", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 1000, ExoticMatter: 300), Hp = 7000, Size = GalaxyMapGenerator.CitadelSize, BuildTicks = Seconds(120),
            PopProvided = 10, FluxPerMinute = 30, Trains = [ReplicatorKey, GalacticProbeKey], DropOff = [ResourceKind.ExoticMatter], SightTiles = 14,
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
}
