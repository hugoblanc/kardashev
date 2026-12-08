using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>Where to put buildings: rings around a centre, keeping lanes free around buildings and resources.</summary>
internal sealed class Placement
{
    private bool[] _nearNode = [];
    private int _maskTick = -1;

    /// <summary>
    /// First free spot, ring by ring from the centre. <paramref name="gap"/> tiles stay free around
    /// the footprint; <paramref name="avoidResources"/> also keeps 2 tiles away from resource nodes,
    /// so gathering lanes are never walled off.
    /// </summary>
    public (int X, int Y)? Find(BotContext c, int size, FixVec2 center, int minR, int maxR, int gap, bool avoidResources)
    {
        if (avoidResources) BuildMask(c);
        var map = c.Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map;
        // Scan in the bot's own frame, mirrored for the far corners, so that bots in opposite
        // corners make mirrored choices: a fixed scan order would favour one corner.
        bool flipX = center.X > Fix.FromInt(map.Width / 2), flipY = center.Y > Fix.FromInt(map.Height / 2);
        int bx = LocalAnchor(center.X, map.Width, size, flipX), by = LocalAnchor(center.Y, map.Height, size, flipY);
        for (int r = minR; r <= maxR; r++)
            for (int dy = r; dy >= -r; dy--)
                for (int dx = r; dx >= -r; dx--)
                {
                    if (System.Math.Abs(dx) != r && System.Math.Abs(dy) != r) continue;
                    int x = flipX ? map.Width - size - (bx + dx) : bx + dx;
                    int y = flipY ? map.Height - size - (by + dy) : by + dy;
                    if (x - gap < 1 || y - gap < 1 || x + size + gap >= map.Width - 1 || y + size + gap >= map.Height - 1) continue;
                    if (!map.CanPlace(x - gap, y - gap, size + 2 * gap)) continue;
                    if (avoidResources && TouchesMask(c, x, y, size)) continue;
                    return (x, y);
                }
        return null;
    }

    private static int LocalAnchor(Fix center, int mapSize, int size, bool flip) =>
        ((flip ? Fix.FromInt(mapSize) - center : center) - Fix.Ratio(size, 2)).ToIntFloor();

    private bool TouchesMask(BotContext c, int x, int y, int size)
    {
        int w = c.Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width;
        for (int ty = y; ty < y + size; ty++)
            for (int tx = x; tx < x + size; tx++)
                if (_nearNode[ty * w + tx]) return true;
        return false;
    }

    private void BuildMask(BotContext c)
    {
        if (_maskTick == c.Sim.Tick) return;
        _maskTick = c.Sim.Tick;
        var map = c.Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map;
        if (_nearNode.Length != map.Width * map.Height) _nearNode = new bool[map.Width * map.Height];
        System.Array.Clear(_nearNode);
        foreach (var n in c.Nodes)
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = n.TileX + dx, y = n.TileY + dy;
                    if (map.InBounds(x, y)) _nearNode[y * map.Width + x] = true;
                }
    }
}
