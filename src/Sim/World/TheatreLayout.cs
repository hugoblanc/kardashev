using System.Collections.Generic;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>A rectangle of tiles: X and Y are its top-left tile.</summary>
public readonly record struct TileRect(int X, int Y, int Width, int Height)
{
    public bool Overlaps(int x, int y, int size) =>
        x < X + Width && x + size > X && y < Y + Height && y + size > Y;
}

/// <summary>The tiles whose centre lies within <see cref="Radius"/> of <see cref="Centre"/> (unrounded, in tiles).</summary>
public readonly record struct TileDisk(FixVec2 Centre, int Radius)
{
    public bool Covers(int x, int y) => SeatRotation.InDisk(x, y, Centre, Radius);

    /// <summary>Whether a tile of the footprint of <paramref name="size"/> at (x, y) lies in the disk: the footprint's tile centre nearest to the disk's.</summary>
    public bool Touches(int x, int y, int size)
    {
        var nearest = new FixVec2(
            Fix.Clamp(Centre.X, Fix.FromInt(x) + Fix.Half, Fix.FromInt(x + size) - Fix.Half),
            Fix.Clamp(Centre.Y, Fix.FromInt(y) + Fix.Half, Fix.FromInt(y + size) - Fix.Half));
        return FixVec2.DistanceSquared(nearest, Centre) <= Fix.FromInt(Radius * Radius);
    }
}

/// <summary>
/// A player's start area on a map: its anchor building goes at (AnchorX, AnchorY), and no other player may
/// build inside <see cref="Area"/>, so the first one to arrive cannot wall in the start of the other. The galaxy adds
/// <see cref="Disks"/> to it (lot 3 of plan-technique-age4.md): its home star, its two near stars and its ruin.
/// </summary>
public readonly record struct StartZone(TileRect Area, int AnchorX, int AnchorY, IReadOnlyList<TileDisk>? Disks = null)
{
    /// <summary>The zone of a player who has none on this map yet (the galaxy before its wormhole has drawn an exit): it covers nothing.</summary>
    public static readonly StartZone None = new(default, -1, -1);

    public bool IsNone => AnchorX < 0;

    /// <summary>Whether a footprint of <paramref name="size"/> at (x, y) stands in this zone, on a tile of its area or of one of its disks.</summary>
    public bool Overlaps(int x, int y, int size)
    {
        if (Area.Overlaps(x, y, size)) return true;
        if (Disks == null) return false;
        foreach (var d in Disks)
            if (d.Touches(x, y, size)) return true;
        return false;
    }
}

public enum SiteKind : byte
{
    /// <summary>A slot of the geostationary ring: the only places for orbital solar plants (lot 6a).</summary>
    Geostationary,
    /// <summary>The middle of L1, on the Earth-Moon axis: the sunshade (lot 6c).</summary>
    LagrangeCentre,
    /// <summary>One per player at L1, on its side of the axis: the First Petal yard (lot 6c).</summary>
    LagrangePetal,
    /// <summary>A ruin of the galaxy (lot 3 of plan-technique-age4.md): its place only, its rule comes with lot 6a. Nothing is built on it.</summary>
    Ruin,
}

/// <summary>A marked building slot of a map. <see cref="Seat"/> is the player it is meant for, -1 when open to all.</summary>
public readonly record struct TheatreSite(SiteKind Kind, int TileX, int TileY, int Size, int Seat = -1);

/// <summary>A resource node to spawn on a generated map.</summary>
public readonly record struct NodeSpot(string NodeKey, int X, int Y);

/// <summary>
/// Everything a map generator gives: terrain, resources, start zones (one per player, in player order), marked
/// sites, and the tile at the centre of its main body (the globe of the orbit, the Sun), around which debris gather.
/// The solar system adds its <see cref="SolarGeometry"/>, the galaxy its <see cref="GalaxyGeometry"/>; both have
/// <see cref="Stars"/>, the disks where Flux is captured (the Sun's alone in the system). On a map that
/// <see cref="DrawsExits"/> (the galaxy), the start zones are wormhole exits, more than players, and the <c>Seat</c> of a star
/// or a site is the exit whose kit holds it; the theatre gives each exit to a player when it comes out of it.
/// </summary>
public sealed record TheatreLayout(
    Map Map,
    IReadOnlyList<NodeSpot> Nodes,
    IReadOnlyList<StartZone> StartZones,
    IReadOnlyList<TheatreSite> Sites,
    (int X, int Y) Hub,
    SolarGeometry? Solar = null,
    IReadOnlyList<StarDisk>? Stars = null,
    GalaxyGeometry? Galaxy = null,
    bool DrawsExits = false);

public enum StarKind : byte { Sun, RedDwarf, YellowDwarf, BlueGiant }

/// <summary>
/// The disk of a star where Flux is captured (lot 3 of plan-technique-age4.md, section 3.2): a building that captures
/// stands with its footprint's centre between <see cref="Inner"/> and <see cref="Outer"/> tiles from <see cref="Centre"/>,
/// and yields <see cref="YieldPercent"/> of the capture disk's yield there (Simulation.Capture.cs). <see cref="Body"/> is the
/// radius of the star itself, solid. <see cref="Seat"/> is the player whose start zone holds it, -1 when it is open to all.
/// </summary>
public readonly record struct StarDisk(StarKind Kind, FixVec2 Centre, int Body, int Inner, int Outer, int YieldPercent, int Seat = -1);

/// <summary>
/// The galaxy's scenery beyond its stars (lot 3 of plan-technique-age4.md): the black hole in the middle and its accretion
/// disk (where its deposits lie), the dead stars of the gaps (solid, with their deposits around), and the nebulae, open
/// space that slows ships (<see cref="Map.IsSlow"/>).
/// </summary>
public sealed record GalaxyGeometry(int BlackHoleRadius, int AccretionInner, int AccretionOuter, IReadOnlyList<TileDisk> DeadStars, IReadOnlyList<TileDisk> Nebulae);

/// <summary>
/// The solar system's shape (lot E1): its bodies, and the capture disk around the Sun where the Swarm segments and the
/// Great Beam stand, between <see cref="CaptureInner"/> and <see cref="CaptureOuter"/> tiles from the Sun's centre.
/// <see cref="BeltRadius"/> is the middle of the asteroid belt, drawn as scenery; its deposits are entities.
/// </summary>
public sealed record SolarGeometry(IReadOnlyList<SolarBody> Bodies, int CaptureInner, int CaptureOuter, int BeltRadius);
