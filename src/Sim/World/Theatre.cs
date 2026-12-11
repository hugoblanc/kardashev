using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// One playable map inside a <see cref="Simulation"/>: its grid, its path search and its spatial index.
/// Entities stay in the simulation's single list, in global Id order, and carry the index of their theatre.
/// Nothing here is in the state hash: the terrain comes from the setup, occupancy and homes from the entities. The one
/// exception is the wormhole exit each player came out of in the galaxy (<see cref="ExitOf"/>), drawn during the match and
/// hashed by the simulation (Simulation.Wormhole.cs).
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
    /// <summary>
    /// Start area of each player (index = player), reserved against the other players; empty on the Earth. In the galaxy, the
    /// zone of the wormhole exit the player came out of, and <see cref="StartZone.None"/> until it has (<see cref="Exits"/>).
    /// </summary>
    public IReadOnlyList<StartZone> StartZones => _startZones;
    /// <summary>
    /// Every start zone the generator laid out: one per seat on the orbit and in the system, where seat k is player k's from
    /// the start; one per wormhole exit in the galaxy, more than players, each drawn by the first player to come out of it.
    /// </summary>
    public IReadOnlyList<StartZone> Exits { get; }
    /// <summary>Whether a player's exit is drawn when it arrives (the galaxy's wormholes, decision 84) rather than given by its seat.</summary>
    public bool DrawsExits { get; }
    /// <summary>Marked building slots (geostationary ring, L1, ruins); empty on the Earth. A ruin of an exit's kit belongs to the player who came out of it.</summary>
    public IReadOnlyList<TheatreSite> Sites => _sites;
    /// <summary>Centre tile of the map's main body (the orbit's globe, the Sun), where debris are densest; (0, 0) on the Earth.</summary>
    public (int X, int Y) Hub { get; }
    /// <summary>The solar system's bodies and capture disk; null on every other map.</summary>
    public SolarGeometry? Solar { get; }
    /// <summary>
    /// The disks where Flux is captured, in layout order: the Sun's in the system, every star's in the galaxy; empty elsewhere.
    /// A star of an exit's kit belongs (<see cref="StarDisk.Seat"/>) to the player who came out of it, to no one until then.
    /// </summary>
    public IReadOnlyList<StarDisk> Stars => _stars;
    /// <summary>The galaxy's black hole, dead stars and nebulae; null on every other map.</summary>
    public GalaxyGeometry? Galaxy { get; }

    private readonly TheatreLayout? _layout;
    /// <summary>The exit of each player, -1 until it has one; the only state of a theatre that changes during a match.</summary>
    private readonly int[] _exitOf;
    private StartZone[] _startZones = [];
    private StarDisk[] _stars = [];
    private TheatreSite[] _sites = [];

    internal Theatre(int index, TheatreDef def, Map map, int anchorDef, TheatreLayout? layout = null, TerrainCosts? costs = null, int players = 0)
    {
        Index = index;
        Def = def;
        Map = map;
        AnchorDef = anchorDef;
        _layout = layout;
        Exits = layout?.StartZones ?? [];
        DrawsExits = layout?.DrawsExits ?? false;
        Hub = layout?.Hub ?? (0, 0);
        Solar = layout?.Solar;
        Galaxy = layout?.Galaxy;
        _exitOf = new int[layout == null ? 0 : players];
        for (int p = 0; p < _exitOf.Length; p++) _exitOf[p] = DrawsExits ? -1 : p;
        Rebuild();
        Pathfinder = new Pathfinder(map, SearchBudget(def, map), def.BlockedGoalRings, costs);
    }

    /// <summary>The stars as the generator laid them, whose <see cref="StarDisk.Seat"/> is the exit whose kit holds them (fairness of the exits).</summary>
    public IReadOnlyList<StarDisk> StarsByExit => _layout?.Stars ?? [];

    /// <summary>The sites as the generator laid them, whose <see cref="TheatreSite.Seat"/> is the exit whose kit holds them.</summary>
    public IReadOnlyList<TheatreSite> SitesByExit => _layout?.Sites ?? [];

    /// <summary>The exit (index in <see cref="Exits"/>) the player came out of, -1 when none yet.</summary>
    public int ExitOf(int player) => player < _exitOf.Length ? _exitOf[player] : -1;

    /// <summary>The player who came out of this exit, -1 when no one has.</summary>
    public int HolderOfExit(int exit)
    {
        for (int p = 0; p < _exitOf.Length; p++)
            if (_exitOf[p] == exit) return p;
        return -1;
    }

    /// <summary>The player now owns this exit's zone, stars and ruin (Simulation.Wormhole.cs draws it).</summary>
    internal void AssignExit(int player, int exit)
    {
        _exitOf[player] = exit;
        Rebuild();
    }

    /// <summary>State snapshot (Simulation.Snapshot.cs): the exits drawn, the homes of the last step, the grid.</summary>
    internal void WriteState(Core.StateWriter w)
    {
        w.Ints(_exitOf);
        w.Int(Homes.Length);
        foreach (var home in Homes) w.OptVec(home);
        Map.WriteState(w);
    }

    internal void ReadState(Core.StateReader r, int players, System.Func<int, bool> isEntity)
    {
        var exits = new int[_exitOf.Length];
        r.Ints(exits);
        for (int p = 0; p < exits.Length; p++)
        {
            bool given = DrawsExits ? exits[p] >= -1 && exits[p] < Exits.Count && (exits[p] < 0 || System.Array.IndexOf(exits, exits[p]) == p)
                                    : exits[p] == _exitOf[p];
            if (!given) throw Core.StateReader.Bad($"exit {exits[p]} of player {p}");
            _exitOf[p] = exits[p];
        }
        Rebuild();
        r.Expect(players, "homes");
        var homes = new FixVec2?[players];
        for (int p = 0; p < homes.Length; p++) homes[p] = r.OptVec();
        Homes = homes;
        Map.ReadState(r, isEntity);
    }

    /// <summary>The views by player of what the layout lists by exit: start zones, the stars and the ruins of each kit.</summary>
    private void Rebuild()
    {
        if (_layout == null) return;
        _startZones = new StartZone[_exitOf.Length];
        for (int p = 0; p < _exitOf.Length; p++)
            _startZones[p] = _exitOf[p] >= 0 && _exitOf[p] < Exits.Count ? Exits[_exitOf[p]] : StartZone.None;
        int Holder(int exit) => !DrawsExits || exit < 0 ? exit : HolderOfExit(exit);
        var stars = _layout.Stars ?? [];
        _stars = new StarDisk[stars.Count];
        for (int i = 0; i < stars.Count; i++) _stars[i] = stars[i] with { Seat = Holder(stars[i].Seat) };
        _sites = new TheatreSite[_layout.Sites.Count];
        for (int i = 0; i < _sites.Length; i++) _sites[i] = _layout.Sites[i] with { Seat = Holder(_layout.Sites[i].Seat) };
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
        // The Citadel's spot of an exit nobody came out of stays clear, so that the wormhole always has room for the next.
        if (DrawsExits)
            for (int e = 0; e < Exits.Count; e++)
                if (HolderOfExit(e) < 0 && Exits[e].Area.Overlaps(x, y, size)) return true;
        return false;
    }

    /// <summary>The nearest point at least one tile inside the edges of this map.</summary>
    public FixVec2 Clamp(FixVec2 p) => new(
        Fix.Clamp(p.X, Fix.One, Fix.FromInt(Map.Width - 1)),
        Fix.Clamp(p.Y, Fix.One, Fix.FromInt(Map.Height - 1)));
}
