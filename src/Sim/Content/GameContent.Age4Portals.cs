namespace Kardashev.Sim.Content;

/// <summary>
/// The Portal of the galaxy (lot 6d of plan-technique-age4.md; design-age4-galactique.md, sections 4.1 and 5.3): every
/// complete Portal of a player on the galaxy is linked to the others, and a far order goes through them by itself
/// (Simulation.Portals.cs, decision 111). Paid in Exotic matter like all the war (design, section 3.1). Registered last, so
/// that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    public const string PortalKey = "portal";

    /// <summary>Seconds a ship spends inside the network, out of the world (design, section 5.3).</summary>
    public int PortalTransitSeconds { get; init; } = 5;

    private static void AddAge4Portals(GameContent c)
    {
        c.Add(new BuildingDef
        {
            // Six at most (design, section 4.1): at most 30 pairs for each order to weigh.
            Key = PortalKey, Name = "Portail", Theatre = GalaxyTheatre, Age = 4,
            Cost = new(0, 0, 0, Flux: 200, ExoticMatter: 250), Hp = 2000, Size = 3, BuildTicks = Seconds(90), SightTiles = 8,
            MaxPerPlayer = 6,
        });
    }
}
