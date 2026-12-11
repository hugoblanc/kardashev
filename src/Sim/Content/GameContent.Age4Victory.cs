namespace Kardashev.Sim.Content;

/// <summary>
/// The victories of the galaxy (lot 6c of plan-technique-age4.md; design-age4-galactique.md, section 6): the Type III, held
/// stars kept for a countdown, and the Transcendance, the Cerveau en couches raised in the disk of a held star. Both wait for
/// the enemies as the Grand Faisceau does (<see cref="GreatBeamGraceTicks"/> and <see cref="GreatBeamRivalWaitTicks"/>, the
/// one rule of the design's question 5 for the three construction victories). Registered after every other definition, so
/// that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    public const string LayeredBrainKey = "layered_brain";

    /// <summary>Countdown of the Type III once the team holds the threshold, seen by every player (design, section 6.1).</summary>
    public int TypeIIICountdownTicks { get; init; } = Seconds(300);
    /// <summary>Countdown of a complete Cerveau en couches, seen by every player (design, section 6.2).</summary>
    public int LayeredBrainCountdownTicks { get; init; } = Seconds(300);
    /// <summary>Stars the team must hold to lay the Cerveau en couches.</summary>
    public int LayeredBrainStars { get; init; } = 3;
    /// <summary>The Choir path (the cheaper one) needs at least this Cohesion, and no ruin plundered.</summary>
    public int LayeredBrainChoirCohesion { get; init; } = 50;
    /// <summary>Price of the Swallower path, in percent of the Choir's.</summary>
    public int LayeredBrainSwallowerPercent { get; init; } = 150;

    /// <summary>
    /// The Choir's price (design, section 6.2): the Calcul of the old maps finds its end-of-match use here. Three minutes, one
    /// at a time, sites included, so that a destroyed one is raised again at full price.
    /// </summary>
    private static void AddAge4Victory(GameContent c) =>
        c.Add(new BuildingDef
        {
            Key = LayeredBrainKey, Name = "Cerveau en couches", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Compute: 1500, Flux: 3000, ExoticMatter: 1200), Hp = 6000, Size = 4, BuildTicks = Seconds(180),
            SightTiles = 10, MaxPerPlayer = 1,
        });
}
