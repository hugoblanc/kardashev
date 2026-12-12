namespace Kardashev.Sim.Content;

/// <summary>
/// Walls and gates of age 1 (manques-genre.md, element 2; decision of Hugo, 12/12): a cheap Mur of one tile, laid as a
/// dragged line, and a Porte that opens by itself for its side, like in Age of Empires (Simulation.Fortifications.cs).
/// Both stand a long time against small arms and fall fast to the artillery. Registered after every other definition.
/// </summary>
public sealed partial class GameContent
{
    public const string WallKey = "wall";
    public const string GateKey = "gate";

    /// <summary>Tiles of one dragged wall line at most.</summary>
    public const int MaxWallLine = 40;
    /// <summary>
    /// Share of a shot a wall or gate takes from a weapon without a bonus against buildings (all but the artillery), in
    /// percent: a soldier's shot already halved against a building is halved again.
    /// </summary>
    public const int FortificationSmallArmsPercent = 50;

    private static void AddFortifications(GameContent c)
    {
        c.Add(new BuildingDef
        {
            Key = WallKey, Name = "Mur", Cost = new(0, 12, 0), Hp = 1500, Size = 1, BuildTicks = Seconds(6), SightTiles = 3,
            Fort = FortKind.Wall,
        });
        c.Add(new BuildingDef
        {
            Key = GateKey, Name = "Porte", Cost = new(0, 50, 0), Hp = 2400, Size = 1, BuildTicks = Seconds(15), SightTiles = 4,
            Fort = FortKind.Gate,
        });
    }
}
