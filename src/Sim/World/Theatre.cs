using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// One playable map inside a <see cref="Simulation"/>: its grid, its path search and its spatial index.
/// Entities stay in the simulation's single list, in global Id order, and carry the index of their theatre.
/// Nothing here is in the state hash: the terrain comes from the setup, occupancy and homes from the entities.
/// </summary>
public sealed class Theatre
{
    public int Index { get; }
    public TheatreDef Def { get; }
    public Map Map { get; }
    internal Pathfinder Pathfinder { get; }
    /// <summary>First unit of each tile (index in the entity list, -1 when none), rebuilt every tick.</summary>
    internal int[] CellHead = [];
    /// <summary>Each player's anchor building on this map, recomputed every tick; null when it has none here.</summary>
    internal FixVec2?[] Homes = [];
    /// <summary>Building def index of <see cref="TheatreDef.AnchorBuilding"/>, -1 when the content has none.</summary>
    internal int AnchorDef { get; }

    internal Theatre(int index, TheatreDef def, Map map, int anchorDef)
    {
        Index = index;
        Def = def;
        Map = map;
        AnchorDef = anchorDef;
        Pathfinder = new Pathfinder(map);
    }

    /// <summary>The nearest point at least one tile inside the edges of this map.</summary>
    public FixVec2 Clamp(FixVec2 p) => new(
        Fix.Clamp(p.X, Fix.One, Fix.FromInt(Map.Width - 1)),
        Fix.Clamp(p.Y, Fix.One, Fix.FromInt(Map.Height - 1)));
}
