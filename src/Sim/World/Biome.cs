namespace Kardashev.Sim.World;

/// <summary>
/// Climate of one tile of the Earth: its ground, its trees and its rocks as drawn. The rules never read it, only the
/// features a map type lays with it (fords, freezing lakes, storms), so a biome alone never makes a start worse.
/// </summary>
public enum Biome : byte { Temperate, Desert, Tundra, Jungle, Savanna, Alpine, Beach, Oasis }

/// <summary>What a tile holds besides its terrain, for the rules of <see cref="Simulation"/>.</summary>
[System.Flags]
public enum TileFeature : byte
{
    None = 0,
    /// <summary>Shallow water that can be waded: walkable, slow, and nobody builds there.</summary>
    Ford = 1,
    /// <summary>Water that freezes in winter (the tundra's lakes).</summary>
    Freezes = 2,
    /// <summary>A frozen tile of <see cref="Freezes"/> water: walkable until the thaw, and nobody builds there.</summary>
    Ice = 4,
}
