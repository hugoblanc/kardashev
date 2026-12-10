using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// Checks a generated layout as it is laid, tile by tile: start zones and sites on open space without overlapping, and
/// resources on free open tiles, outside every start zone but their own seat's and clear of its anchor. A generator whose
/// kit fails here draws another one, so that no turned copy silently loses a resource that the others keep.
/// </summary>
internal sealed class LayoutCheck
{
    private readonly Map _map;
    /// <summary>0 free, k + 1 inside the start zone of slot k, -1 under a site.</summary>
    private readonly int[] _claim;
    private readonly bool[] _node;

    public LayoutCheck(Map map)
    {
        _map = map;
        _claim = new int[map.Width * map.Height];
        _node = new bool[map.Width * map.Height];
    }

    /// <summary>Claims a rectangle for slot k's start zone (<paramref name="slot"/> -1 for a site); false if it is not all free open space.</summary>
    public bool Claim(int x, int y, int width, int height, int slot)
    {
        for (int ty = y; ty < y + height; ty++)
            for (int tx = x; tx < x + width; tx++)
            {
                if (!Open(tx, ty, 1) || _claim[ty * _map.Width + tx] != 0) return false;
                _claim[ty * _map.Width + tx] = slot < 0 ? -1 : slot + 1;
            }
        return true;
    }

    /// <summary>
    /// Claims the open tiles of a disk for slot k (-1 for a shared place): false if it reaches the map's edge, or a tile is
    /// already claimed by another slot (a slot may claim its own tiles again: a start zone made of several disks). Solid
    /// tiles inside it (a star's body) stay unclaimed.
    /// </summary>
    public bool ClaimDisk(TileDisk disk, int slot)
    {
        int value = slot < 0 ? -1 : slot + 1, cx = disk.Centre.X.ToIntFloor(), cy = disk.Centre.Y.ToIntFloor(), r = disk.Radius + 1;
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (!disk.Covers(x, y)) continue;
                if (x < 1 || y < 1 || x >= _map.Width - 1 || y >= _map.Height - 1) return false;
                int i = y * _map.Width + x;
                if (_map.GetTerrain(x, y) != Terrain.Grass) continue;
                if (_claim[i] != 0 && (_claim[i] != value || slot < 0)) return false;
                _claim[i] = value;
            }
        return true;
    }

    /// <summary>
    /// A resource at (x, y): free open space, not already a resource, outside every claim but the start zone of
    /// <paramref name="homeSlot"/> (-1 for a shared resource), and not touching the anchor footprint at (ax, ay).
    /// </summary>
    public bool Node(int x, int y, int homeSlot, int ax, int ay, int anchorSize)
    {
        if (!Open(x, y, 2)) return false;
        int i = y * _map.Width + x;
        if (_node[i] || (_claim[i] != 0 && _claim[i] != homeSlot + 1)) return false;
        if (x >= ax - 2 && x < ax + anchorSize + 2 && y >= ay - 2 && y < ay + anchorSize + 2) return false;
        _node[i] = true;
        return true;
    }

    /// <summary>Whether a disk of open space of this radius around the tile centre is clear of every claim and resource so far.</summary>
    public bool Clear(FixVec2 centre, int radius)
    {
        int cx = centre.X.ToIntFloor(), cy = centre.Y.ToIntFloor();
        for (int y = cy - radius - 1; y <= cy + radius + 1; y++)
            for (int x = cx - radius - 1; x <= cx + radius + 1; x++)
                if (_map.InBounds(x, y) && SeatRotation.InDisk(x, y, centre, radius) && (_claim[y * _map.Width + x] != 0 || _node[y * _map.Width + x])) return false;
        return true;
    }

    /// <summary>Open space at least <paramref name="margin"/> tiles inside the map's edge.</summary>
    private bool Open(int x, int y, int margin) =>
        x >= margin && y >= margin && x < _map.Width - margin && y < _map.Height - margin && _map.GetTerrain(x, y) == Terrain.Grass;
}
