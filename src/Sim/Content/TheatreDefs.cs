namespace Kardashev.Sim.Content;

/// <summary>
/// A playable map of a match (docs/design/plan-technique-age2.md, section 3.1): the Earth at age 1, the
/// orbit at age 2. Every theatre of a match lives in the same simulation, at the same tick.
/// </summary>
public sealed class TheatreDef
{
    public string Key { get; init; } = "";
    /// <summary>Shown to the player (French).</summary>
    public string Name { get; init; } = "";
    /// <summary>The age that opens this theatre.</summary>
    public int Age { get; init; } = 1;
    /// <summary>
    /// Key of the building that holds the theatre; ties between equally near spots go toward it ("home").
    /// Named here rather than read from IsHeadquarters, which carries other effects an orbital dock must not inherit.
    /// </summary>
    public string AnchorBuilding { get; init; } = "";
    public int Index { get; internal set; }
}

public sealed partial class GameContent
{
    public const string GroundTheatre = "ground";

    /// <summary>Theatres in index order. Index 0 is always the Earth, whose size comes from <see cref="MatchSetup.MapSize"/>.</summary>
    public Registry<TheatreDef> Theatres { get; } = DefaultTheatres();

    private static Registry<TheatreDef> DefaultTheatres()
    {
        var r = new Registry<TheatreDef>();
        var ground = new TheatreDef { Key = GroundTheatre, Name = "Terre", Age = 1, AnchorBuilding = "hq" };
        ground.Index = r.Add(ground.Key, ground);
        return r;
    }
}
