using System.Collections.Generic;

namespace Kardashev.Sim.World;

/// <summary>A rectangle of tiles: X and Y are its top-left tile.</summary>
public readonly record struct TileRect(int X, int Y, int Width, int Height)
{
    public bool Overlaps(int x, int y, int size) =>
        x < X + Width && x + size > X && y < Y + Height && y + size > Y;
}

/// <summary>
/// A player's start area on a map: its anchor building goes at (AnchorX, AnchorY), and no other player may
/// build inside <see cref="Area"/>, so the first one to arrive cannot wall in the start of the other.
/// </summary>
public readonly record struct StartZone(TileRect Area, int AnchorX, int AnchorY);

public enum SiteKind : byte
{
    /// <summary>A slot of the geostationary ring: the only places for orbital solar plants (lot 6a).</summary>
    Geostationary,
    /// <summary>The middle of L1, on the Earth-Moon axis: the sunshade (lot 6c).</summary>
    LagrangeCentre,
    /// <summary>One per player at L1, on its side of the axis: the First Petal yard (lot 6c).</summary>
    LagrangePetal,
    /// <summary>A slot of the solar system's capture ring, marked for one seat: the only places for its Swarm segments (age 3).</summary>
    SwarmSegment,
    /// <summary>One per seat on the capture ring, at the edge of its arc facing an enemy: the Great Beam yard (age 3).</summary>
    GreatBeam,
}

/// <summary>A marked building slot of a map. <see cref="Seat"/> is the player it is meant for, -1 when open to all.</summary>
public readonly record struct TheatreSite(SiteKind Kind, int TileX, int TileY, int Size, int Seat = -1);

/// <summary>A resource node to spawn on a generated map.</summary>
public readonly record struct NodeSpot(string NodeKey, int X, int Y);

/// <summary>
/// Everything a map generator gives: terrain, resources, start zones (one per player, in player order), marked
/// sites, and the tile at the centre of its main body (the globe of the orbit), around which debris gather.
/// </summary>
public sealed record TheatreLayout(
    Map Map,
    IReadOnlyList<NodeSpot> Nodes,
    IReadOnlyList<StartZone> StartZones,
    IReadOnlyList<TheatreSite> Sites,
    (int X, int Y) Hub);
