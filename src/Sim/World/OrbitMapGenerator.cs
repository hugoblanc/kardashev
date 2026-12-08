using System.Collections.Generic;

namespace Kardashev.Sim.World;

/// <summary>
/// The Earth's orbit, the map of age 2 (docs/design/design-age2-planetaire.md, section 0): the globe to the
/// west, the Moon to the east, the Earth-Moon axis across the middle. Fixed and without randomness, so it
/// draws nothing from the match's generator and an age 1 match consumes exactly the draws it always did.
/// Player 0 holds the north half, player 1 its mirror image across the axis (tile row y becomes Height - 1 - y).
/// Terrain is read in space terms: Grass is open space, Rock is the globe, the Moon and the map's edge.
/// The rings are zones, not terrain: being in one will give an effect (slots, debris), not a trajectory.
/// All figures are provisional, to tune once ships fly on it (lots 6a to 6c).
/// </summary>
public static class OrbitMapGenerator
{
    public const int Width = 220;
    public const int Height = 200;
    /// <summary>The Earth-Moon axis runs between tile rows AxisY - 1 and AxisY.</summary>
    public const int AxisY = Height / 2;

    /// <summary>Centre of the globe, on the axis, in tiles (a tile corner).</summary>
    public const int EarthX = 70;
    public const int EarthRadius = 20;
    public const int LowOrbitRadius = 31;
    public const int MediumOrbitRadius = 43;
    public const int GeostationaryRadius = 56;
    public const int MoonX = 186;
    public const int MoonRadius = 8;
    /// <summary>L1, between the Earth and the Moon, on the axis.</summary>
    public const int L1X = 150;

    public const int DockSize = 5;
    public const int GeostationarySiteSize = 3;
    public const int SunshadeSiteSize = 4;
    public const int PetalSiteSize = 3;

    public static TheatreLayout Generate()
    {
        var map = new Map(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (IsSolid(x, y)) map.SetTerrain(x, y, Terrain.Rock);

        var nodes = new List<NodeSpot>();
        foreach (var (key, x, y) in NorthNodes)
        {
            nodes.Add(new NodeSpot(key, x, y));
            nodes.Add(new NodeSpot(key, x, MirrorY(y, 1)));
        }
        foreach (var (x, y) in FarSideRegolith) nodes.Add(new NodeSpot("regolith", x, y));

        return new TheatreLayout(map, nodes, StartZones(), Sites());
    }

    /// <summary>Row of the top-left tile of a footprint of <paramref name="size"/> mirrored across the axis.</summary>
    public static int MirrorY(int y, int size) => Height - y - size;

    /// <summary>Globe, Moon, and a border of one tile so that nothing leaves the map.</summary>
    private static bool IsSolid(int x, int y) =>
        x == 0 || y == 0 || x == Width - 1 || y == Height - 1
        || InDisk(x, y, EarthX, EarthRadius) || InDisk(x, y, MoonX, MoonRadius);

    /// <summary>
    /// Is the centre of tile (x, y) inside the disk centred on the axis at column cx? Computed in half tiles,
    /// integers only, so the disk is exactly symmetric across the axis.
    /// </summary>
    private static bool InDisk(int x, int y, int cx, int radius)
    {
        long dx = 2 * x + 1 - 2 * cx, dy = 2 * y + 1 - 2 * AxisY;
        return dx * dx + dy * dy <= 4L * radius * radius;
    }

    /// <summary>Docks in the low orbit, above each player's region of the globe; the zone around keeps room to build.</summary>
    private static List<StartZone> StartZones()
    {
        const int dockX = EarthX - DockSize / 2, dockY = AxisY - LowOrbitRadius - DockSize / 2 - 1;
        var area = new TileRect(EarthX - 11, dockY - 6, 22, 18);
        return
        [
            new StartZone(area, dockX, dockY),
            new StartZone(area with { Y = MirrorY(area.Y, area.Height) }, dockX, MirrorY(dockY, DockSize)),
        ];
    }

    private static List<TheatreSite> Sites()
    {
        var sites = new List<TheatreSite>();
        // Eight geostationary slots, at 22.5 + 45 k degrees around the globe: (52, 21) and (21, 52) tiles
        // from its centre are 56 tiles away, the ring's radius. The four of the north half, then their mirrors.
        (int Dx, int Dy)[] north = [(-52, -21), (-21, -52), (21, -52), (52, -21)];
        foreach (var (dx, dy) in north)
        {
            int x = EarthX + dx - GeostationarySiteSize / 2, y = AxisY + dy - GeostationarySiteSize / 2;
            sites.Add(new TheatreSite(SiteKind.Geostationary, x, y, GeostationarySiteSize));
            sites.Add(new TheatreSite(SiteKind.Geostationary, x, MirrorY(y, GeostationarySiteSize), GeostationarySiteSize));
        }
        sites.Add(new TheatreSite(SiteKind.LagrangeCentre, L1X - SunshadeSiteSize / 2, AxisY - SunshadeSiteSize / 2, SunshadeSiteSize));
        int petalX = L1X - PetalSiteSize / 2, petalY = AxisY - 10;
        sites.Add(new TheatreSite(SiteKind.LagrangePetal, petalX, petalY, PetalSiteSize, Seat: 0));
        sites.Add(new TheatreSite(SiteKind.LagrangePetal, petalX, MirrorY(petalY, PetalSiteSize), PetalSiteSize, Seat: 1));
        return sites;
    }

    /// <summary>
    /// Resources of the north half, mirrored for the south: a regolith field on the Moon's face turned to
    /// the player, and small asteroids in the two corners of its half.
    /// </summary>
    private static readonly (string Key, int X, int Y)[] NorthNodes =
    [
        ("regolith", 177, 88), ("regolith", 179, 87), ("regolith", 181, 88), ("regolith", 178, 90), ("regolith", 180, 90),
        ("asteroid", 10, 12), ("asteroid", 12, 10), ("asteroid", 13, 13),
        ("asteroid", 207, 10), ("asteroid", 209, 12), ("asteroid", 206, 13),
    ];

    /// <summary>The richer field on the far side of the Moon, at the end of the axis: shared, so symmetric by itself.</summary>
    private static readonly (int X, int Y)[] FarSideRegolith =
    [
        (197, 99), (197, 100), (199, 97), (199, 102), (200, 99), (200, 100),
    ];
}
