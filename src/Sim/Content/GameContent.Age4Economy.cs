namespace Kardashev.Sim.Content;

/// <summary>
/// The galaxy's economy beyond the Citadel and the Collectors (lot 6a of plan-technique-age4.md; design-age4-galactique.md,
/// sections 3 and 4): the Raffinerie exotique, a depot of Exotic matter near the dead stars and the accretion disk; the
/// Condenseur, which turns the Flux in excess into Exotic matter at a poor rate, two at most so that the system's Flux does
/// not buy the galaxy (decision of the review, I2); the Habitat galactique; the rules of the ruins (Simulation.Ruins.cs).
/// Everything is paid in Flux alone (design, section 2.3): a player whose deposits are empty is slow, never stuck.
/// Registered after the ways to and from the galaxy, so that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    public const string ExoticRefineryKey = "exotic_refinery";
    public const string CondenserKey = "condenser";
    public const string GalacticHabitatKey = "galactic_habitat";

    /// <summary>Seconds a Replicator stands at a ruin to study it, and to plunder it (design, section 4.3).</summary>
    public int RuinStudySeconds { get; init; } = 60;
    public int RuinPillageSeconds { get; init; } = 10;
    /// <summary>A study pays this much Exotic matter a minute for <see cref="RuinStudyMinutes"/>, while the ruin stands (300 in all).</summary>
    public int RuinStudyPerMinute { get; init; } = 20;
    public int RuinStudyMinutes { get; init; } = 15;
    /// <summary>Exotic matter of a plunder, at once; the ruin is gone for everyone.</summary>
    public int RuinPillageAmount { get; init; } = 400;
    /// <summary>
    /// Cohesion target while a study pays, and for <see cref="RuinStudyMinutes"/> after a plunder: the ethics of the age in
    /// small, knowledge shared against a quick haul.
    /// </summary>
    public int RuinStudyCohesion { get; init; } = 2;
    public int RuinPillageCohesion { get; init; } = -3;
    /// <summary>Tiles beyond the edge of a ruin's footprint within which a Replicator works on it.</summary>
    public int RuinReachTiles { get; init; } = 2;

    private static void AddAge4Economy(GameContent c)
    {
        c.Add(new BuildingDef
        {
            // A depot of Exotic matter only: the Flux needs no carrying, and the Citadel stays the depot of everything.
            Key = ExoticRefineryKey, Name = "Raffinerie exotique", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 250), Hp = 1500, Size = 3, BuildTicks = Seconds(40), SightTiles = 8,
            DropOff = [ResourceKind.ExoticMatter],
        });
        c.Add(new BuildingDef
        {
            // Ten Flux for one Exotic matter (design, section 3.1): two give 60 a minute, less than one Replicator at a deposit
            // beside a Raffinerie (lot 1's gather rate, about 120 a minute at the door; the design counted 25 with the trips).
            Key = CondenserKey, Name = "Condenseur", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 400), Hp = 1000, Size = 3, BuildTicks = Seconds(45), SightTiles = 6, MaxPerPlayer = 2,
            ConsumesPerMinute = new(0, 0, 0, Flux: 300), ProducesPerMinute = new(0, 0, 0, ExoticMatter: 30),
        });
        c.Add(new BuildingDef
        {
            // Twice the Citadel's population, like the habitats of the orbit and the system; on the galaxy's grid only.
            Key = GalacticHabitatKey, Name = "Habitat galactique", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 300), Hp = 1000, Size = 3, BuildTicks = Seconds(30), PopProvided = 20, SightTiles = 6,
        });
    }
}
