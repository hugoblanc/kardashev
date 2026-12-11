using System.Collections.Generic;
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
    /// <summary>Start area of each seat (index = player), reserved against the other players; empty on the Earth.</summary>
    public IReadOnlyList<StartZone> StartZones { get; }
    /// <summary>Marked building slots (geostationary ring, L1); empty on the Earth.</summary>
    public IReadOnlyList<TheatreSite> Sites { get; }
    /// <summary>Centre tile of the map's main body (the orbit's globe, the Sun), where debris are densest; (0, 0) on the Earth.</summary>
    public (int X, int Y) Hub { get; }
    /// <summary>The solar system's bodies and capture disk; null on every other map.</summary>
    public SolarGeometry? Solar { get; }
    /// <summary>The disks where Flux is captured, in layout order: the Sun's in the system, every star's in the galaxy; empty elsewhere.</summary>
    public IReadOnlyList<StarDisk> Stars { get; }
    /// <summary>The galaxy's black hole, dead stars and nebulae; null on every other map.</summary>
    public GalaxyGeometry? Galaxy { get; }

    internal Theatre(int index, TheatreDef def, Map map, int anchorDef, TheatreLayout? layout = null, TerrainCosts? costs = null)
    {
        Index = index;
        Def = def;
        Map = map;
        AnchorDef = anchorDef;
        StartZones = layout?.StartZones ?? [];
        Sites = layout?.Sites ?? [];
        Hub = layout?.Hub ?? (0, 0);
        Solar = layout?.Solar;
        Stars = layout?.Stars ?? [];
        Galaxy = layout?.Galaxy;
        Pathfinder = new Pathfinder(map, SearchBudget(def, map), def.BlockedGoalRings, costs);
    }

    /// <summary>
    /// The theatre's path search budget, grown with the map past the 240 x 240 tiles it was measured on (lot 10): the maps
    /// beyond the Earth follow the size chosen in the menu since lot E1, and a longer way around a body expands more nodes.
    /// </summary>
    public static int SearchBudget(TheatreDef def, Map map)
    {
        const long measured = 240 * 240;
        long area = (long)map.Width * map.Height;
        return area <= measured ? def.PathSearchBudget : (int)(def.PathSearchBudget * area / measured);
    }

    /// <summary>True when a building of <paramref name="size"/> at (x, y) would stand in the start zone of another seat than <paramref name="player"/>.</summary>
    public bool InOtherStartZone(int player, int x, int y, int size)
    {
        for (int seat = 0; seat < StartZones.Count; seat++)
            if (seat != player && StartZones[seat].Overlaps(x, y, size)) return true;
        return false;
    }

    /// <summary>The nearest point at least one tile inside the edges of this map.</summary>
    public FixVec2 Clamp(FixVec2 p) => new(
        Fix.Clamp(p.X, Fix.One, Fix.FromInt(Map.Width - 1)),
        Fix.Clamp(p.Y, Fix.One, Fix.FromInt(Map.Height - 1)));
}
