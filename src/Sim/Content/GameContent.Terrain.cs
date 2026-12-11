namespace Kardashev.Sim.Content;

/// <summary>
/// Rules of the Earth's relief and weather (docs/design/rapport-biomes.md, in the session folder until it is merged into
/// the GDD). Heights are in <see cref="World.Relief"/> units; a tile of a flat map never triggers any of them.
/// </summary>
public sealed partial class GameContent
{
    /// <summary>Difference of elevation from which a shot counts as from above (or from below): about one metre as drawn.</summary>
    public int HighGroundStep { get; init; } = 8;
    /// <summary>Damage bonus of a shot from above, and malus of a shot from below, in percent.</summary>
    public int HighGroundDamagePercent { get; init; } = 25;
    /// <summary>A ranged shooter (range of 2 tiles or more) this many steps above its target reaches one tile further.</summary>
    public int HighGroundRangeSteps { get; init; } = 2;
    /// <summary>Speed lost per unit of elevation climbed from one tile to the next, in percent (a step of 6 costs 42 %).</summary>
    public int UphillSlowPercentPerUnit { get; init; } = 7;
    /// <summary>Percent of its speed a unit keeps while wading a ford.</summary>
    public int FordSpeedPercent { get; init; } = 50;
    /// <summary>Damage malus of a unit shooting from a ford, in percent: bad footing, no cover.</summary>
    public int FordDamagePercent { get; init; } = 25;

    /// <summary>Length of a year of the seasons (tundra and mixed maps), in ticks: summer, then winter.</summary>
    public int YearTicks { get; init; } = 7 * 60 * TicksPerSecond;
    /// <summary>Winter, at the end of each year: freezing water becomes walkable ice until the thaw.</summary>
    public int WinterTicks { get; init; } = 150 * TicksPerSecond;
    /// <summary>Warning given before a thaw, so that armies get off the ice.</summary>
    public int ThawWarningTicks { get; init; } = 20 * TicksPerSecond;
    /// <summary>From this warming (nano-degrees above pre-industrial), lakes no longer freeze: the climate ends the winter roads.</summary>
    public long NoFreezeAboveNanoDeg { get; init; } = 2_000_000_000;
    /// <summary>Percent of its speed a unit keeps on ice.</summary>
    public int IceSpeedPercent { get; init; } = 85;

    /// <summary>Radius of a sandstorm, in tiles.</summary>
    public int StormRadius { get; init; } = 9;
    /// <summary>Inside a storm, or looking into one, nobody sees nor shoots further than this, in tiles.</summary>
    public int StormSightTiles { get; init; } = 3;
    /// <summary>Percent of its speed a unit keeps inside a storm.</summary>
    public int StormSpeedPercent { get; init; } = 80;
    /// <summary>Time a storm takes to go once around the middle of the map, in ticks.</summary>
    public int StormTurnTicks { get; init; } = 6 * 60 * TicksPerSecond;
}
