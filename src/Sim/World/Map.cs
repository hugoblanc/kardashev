using System;

namespace Kardashev.Sim.World;

public enum Terrain : byte { Grass = 0, Water = 1, Rock = 2 }

/// <summary>
/// Tile grid of one battlefield. A match owns its map instance: later ages will run
/// several maps (a planet becomes one tile of a solar-system map), so nothing here is global.
/// </summary>
public sealed class Map
{
    public int Width { get; }
    public int Height { get; }
    private readonly Terrain[] _terrain;
    /// <summary>Entity id of the building or resource node standing on each tile, 0 when free.</summary>
    private readonly int[] _occupant;

    public Map(int width, int height)
    {
        Width = width;
        Height = height;
        _terrain = new Terrain[width * height];
        _occupant = new int[width * height];
    }

    /// <summary>Tiles of the galaxy's nebulae, where ships go slower (Simulation.SpeedOf); null on a map without any.</summary>
    private bool[]? _slow;

    public bool IsSlow(int x, int y) => _slow != null && InBounds(x, y) && _slow[y * Width + x];
    internal void SetSlow(int x, int y) => (_slow ??= new bool[Width * Height])[y * Width + x] = true;

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public Terrain GetTerrain(int x, int y) => _terrain[y * Width + x];
    internal void SetTerrain(int x, int y, Terrain t) { _terrain[y * Width + x] = t; Version++; }
    public int GetOccupant(int x, int y) => _occupant[y * Width + x];
    internal void SetOccupant(int x, int y, int entityId) { _occupant[y * Width + x] = entityId; Version++; }

    /// <summary>Counts every change of a tile's terrain or occupant: what the pathfinder derives from the grid is stale once it moves.</summary>
    public int Version { get; private set; }

    /// <summary>Ground units can stand on this tile.</summary>
    public bool IsWalkable(int x, int y) =>
        InBounds(x, y) && _terrain[y * Width + x] == Terrain.Grass && _occupant[y * Width + x] == 0;

    /// <summary>
    /// A building fits there: walkable tiles, no ford nor ice, and ground flat enough (elevations within
    /// <see cref="Relief.BuildSpan"/> of each other).
    /// </summary>
    public bool CanPlace(int x, int y, int size)
    {
        int low = int.MaxValue, high = int.MinValue;
        for (int dy = 0; dy < size; dy++)
            for (int dx = 0; dx < size; dx++)
            {
                if (!IsWalkable(x + dx, y + dy) || (FeatureAt(x + dx, y + dy) & NoBuild) != 0) return false;
                int h = Elevation(x + dx, y + dy);
                if (h < low) low = h;
                if (h > high) high = h;
            }
        return high - low <= Relief.BuildSpan;
    }

    private const TileFeature NoBuild = TileFeature.Ford | TileFeature.Ice;

    // Relief, biomes and features: the Earth only, and each layer stays null on a flat temperate map ------------------

    private short[]? _elevation;
    private Biome[]? _biome;
    private TileFeature[]? _feature;

    /// <summary>The map has elevations: the relief rules apply (line of sight, slopes, high ground).</summary>
    public bool HasRelief => _elevation != null;
    /// <summary>The map has fords, ice or freezing water.</summary>
    public bool HasFeatures => _feature != null;

    /// <summary>Height of the ground, in <see cref="Relief"/> units; 0 on a flat map and outside it.</summary>
    public int Elevation(int x, int y) => _elevation != null && InBounds(x, y) ? _elevation[y * Width + x] : 0;
    internal void SetElevation(int x, int y, int h) => (_elevation ??= new short[Width * Height])[y * Width + x] = (short)h;

    public Biome BiomeAt(int x, int y) => _biome != null && InBounds(x, y) ? _biome[y * Width + x] : Biome.Temperate;
    internal void SetBiome(int x, int y, Biome b) => (_biome ??= new Biome[Width * Height])[y * Width + x] = b;

    public TileFeature FeatureAt(int x, int y) => _feature != null && InBounds(x, y) ? _feature[y * Width + x] : TileFeature.None;
    public bool Has(int x, int y, TileFeature f) => (FeatureAt(x, y) & f) != 0;

    internal void SetFeature(int x, int y, TileFeature f)
    {
        (_feature ??= new TileFeature[Width * Height])[y * Width + x] = f;
        Version++;
    }

    /// <summary>
    /// Whether an eye standing on tile 0 sees tile 1 over the relief: no tile strictly between them rises above the higher
    /// of the two by more than <see cref="Relief.EyeHeight"/>. A ridge hides what lies behind it; a cliff does not hide the
    /// plateau it holds up. Always true on a flat map. Integer steps from centre to centre, the same on every machine.
    /// </summary>
    public bool LineOfSight(int x0, int y0, int x1, int y1)
    {
        if (_elevation == null) return true;
        int dx = x1 - x0, dy = y1 - y0;
        int steps = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy));
        if (steps <= 1) return true;
        int eye = System.Math.Max(Elevation(x0, y0), Elevation(x1, y1)) + Relief.EyeHeight;
        for (int i = 1; i < steps; i++)
            if (Elevation(x0 + RoundDiv(dx * i, steps), y0 + RoundDiv(dy * i, steps)) > eye) return false;
        return true;
    }

    private static int RoundDiv(int a, int b) => a >= 0 ? (2 * a + b) / (2 * b) : -((-2 * a + b) / (2 * b));

    // State snapshot (Simulation.Snapshot.cs): every layer, since the seasons change the terrain and the features ----

    private static readonly int AllFeatures = Core.StateReader.AllBits<TileFeature>();

    internal void WriteState(Core.StateWriter w)
    {
        int n = Width * Height;
        var terrain = new byte[n];
        for (int i = 0; i < n; i++) terrain[i] = (byte)_terrain[i];
        w.Bytes(terrain);
        w.Ints(_occupant);
        w.Bool(_slow != null);
        if (_slow != null) w.Bytes(System.Array.ConvertAll(_slow, b => b ? (byte)1 : (byte)0));
        w.Bool(_elevation != null);
        if (_elevation != null) w.Shorts(_elevation);
        w.Bool(_biome != null);
        if (_biome != null) w.Bytes(System.Array.ConvertAll(_biome, b => (byte)b));
        w.Bool(_feature != null);
        if (_feature != null) w.Bytes(System.Array.ConvertAll(_feature, f => (byte)f));
    }

    /// <param name="isEntity">Whether an id is an entity of the snapshot: an occupant is one of them, or 0.</param>
    internal void ReadState(Core.StateReader r, System.Func<int, bool> isEntity)
    {
        int n = Width * Height;
        var terrain = r.Bytes(n);
        for (int i = 0; i < n; i++)
            _terrain[i] = System.Enum.IsDefined((Terrain)terrain[i]) ? (Terrain)terrain[i] : throw Core.StateReader.Bad($"terrain {terrain[i]}");
        r.Ints(_occupant);
        foreach (int id in _occupant)
            if (id != 0 && !isEntity(id)) throw Core.StateReader.Bad($"occupant {id}");
        _slow = r.Bool() ? System.Array.ConvertAll(r.Bytes(n), b => b switch { 0 => false, 1 => true, _ => throw Core.StateReader.Bad("slow tile") }) : null;
        _elevation = r.Bool() ? r.Shorts(n) : null;
        _biome = r.Bool() ? System.Array.ConvertAll(r.Bytes(n), b => System.Enum.IsDefined((Biome)b) ? (Biome)b : throw Core.StateReader.Bad($"biome {b}")) : null;
        _feature = r.Bool() ? System.Array.ConvertAll(r.Bytes(n), b => (b & ~AllFeatures) == 0 ? (TileFeature)b : throw Core.StateReader.Bad($"feature {b}")) : null;
        // Whatever the pathfinder derived from the grid is stale now; the walls and gates are rebuilt from their entities.
        Version++;
        ClearFortifications();
    }

    internal void Occupy(int x, int y, int size, int entityId)
    {
        for (int dy = 0; dy < size; dy++)
            for (int dx = 0; dx < size; dx++)
                if (InBounds(x + dx, y + dy)) SetOccupant(x + dx, y + dy, entityId);
    }

    internal void Free(int x, int y, int size, int entityId)
    {
        for (int dy = 0; dy < size; dy++)
            for (int dx = 0; dx < size; dx++)
                if (InBounds(x + dx, y + dy) && GetOccupant(x + dx, y + dy) == entityId)
                {
                    SetOccupant(x + dx, y + dy, 0);
                    if (_fort != null && _fort[(y + dy) * Width + x + dx] != 0) SetFortification(x + dx, y + dy, 0);
                }
    }

    // Walls and gates (Simulation.Fortifications.cs) ------------------------------------------------------------------
    // Derived from the wall and gate entities, rebuilt after a load: one int per tile, 0 where none stands. The low bits
    // are the players on the building's side (MatchSetup.MaxPlayers at most), who pass its gate even closed.

    internal const int FortSides = (1 << MatchSetup.MaxPlayers) - 1;
    internal const int FortBit = 1 << 16;
    internal const int GateBit = 1 << 17;
    internal const int OpenBit = 1 << 18;
    private int[]? _fort;

    /// <summary>Counts every change of a wall or gate (built, opened, closed, gone): the pathfinder's gate links are stale once it moves.</summary>
    public int GateVersion { get; private set; }
    public bool HasFortifications => _fort != null;

    internal void SetFortification(int x, int y, int value)
    {
        if (_fort == null && value == 0) return;
        var fort = _fort ??= new int[Width * Height];
        int old = fort[y * Width + x];
        fort[y * Width + x] = value;
        GateVersion++;
        // A wall or gate built or gone changes the regions too (a gate is none): the pathfinder floods them again, as
        // after a load. Only opening and closing keeps them.
        if ((old & ~OpenBit) != (value & ~OpenBit)) Version++;
    }

    internal void ClearFortifications()
    {
        _fort = null;
        GateVersion++;
    }

    private int Fort(int x, int y) => _fort != null && InBounds(x, y) ? _fort[y * Width + x] : 0;

    /// <summary>A wall or a gate (or its site) stands on this tile.</summary>
    public bool IsFortification(int x, int y) => (Fort(x, y) & FortBit) != 0;
    /// <summary>A finished gate stands on this tile.</summary>
    public bool IsGate(int x, int y) => (Fort(x, y) & GateBit) != 0;
    public bool IsGateOpen(int x, int y) => (Fort(x, y) & (GateBit | OpenBit)) == (GateBit | OpenBit);

    /// <summary>The player is on the side of the wall or gate on this tile.</summary>
    public bool FortificationAllows(int x, int y, int player) =>
        player >= 0 && player < MatchSetup.MaxPlayers && (Fort(x, y) & (1 << player)) != 0;

    /// <summary>A wall or gate of the other side: one the player's units would have to break.</summary>
    public bool IsHostileFortification(int x, int y, int player) => IsFortification(x, y) && !FortificationAllows(x, y, player);

    /// <summary>A gate the player's units walk through: one of their side's, open or closed, or anyone's while it is open.</summary>
    public bool GatePasses(int x, int y, int player)
    {
        int f = Fort(x, y);
        return (f & GateBit) != 0 && ((f & OpenBit) != 0 || player >= 0 && player < MatchSetup.MaxPlayers && (f & (1 << player)) != 0);
    }

    /// <summary>A ground unit of this player can stand on the tile: walkable, or a gate it passes.</summary>
    public bool CanStand(int x, int y, int player) => IsWalkable(x, y) || _fort != null && GatePasses(x, y, player);
}
