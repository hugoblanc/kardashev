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

    public bool CanPlace(int x, int y, int size)
    {
        for (int dy = 0; dy < size; dy++)
            for (int dx = 0; dx < size; dx++)
                if (!IsWalkable(x + dx, y + dy)) return false;
        return true;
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
                    SetOccupant(x + dx, y + dy, 0);
    }
}
