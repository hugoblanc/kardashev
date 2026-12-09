using System.Linq;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Places on the maps beyond the Earth, read from their generated layout (lot E1): the tests no longer know where the
/// globe, the Moons or the Sun stand, since every seed lays them out anew.
/// </summary>
internal static class SpaceTestUtil
{
    /// <summary>
    /// What a turn of the board cannot change: every deposit's distance to the middle, sorted. Two seeds whose shapes
    /// differ lay really different maps, not the same one turned.
    /// </summary>
    public static string Shape(TheatreLayout layout) => string.Join(",", layout.Nodes
        .Select(n => (n.X - layout.Hub.X) * (n.X - layout.Hub.X) + (n.Y - layout.Hub.Y) * (n.Y - layout.Hub.Y)).OrderBy(d => d));

    /// <summary>The map's hub (the globe's centre, the Sun's) as a point.</summary>
    public static FixVec2 Hub(this Simulation sim, int theatre) =>
        FixVec2.FromInts(sim.Theatres[theatre].Hub.X, sim.Theatres[theatre].Hub.Y);

    /// <summary>
    /// The centre tile, nearest to (<paramref name="x"/>, <paramref name="y"/>) ring by ring, of a free square of open space
    /// <paramref name="half"/> tiles around, outside every marked site and out of reach of every start zone's anchor
    /// (the Dock and the Forge shoot, decision 79).
    /// </summary>
    public static (int X, int Y) OpenSpot(Simulation sim, int theatre, int half, int x, int y)
    {
        var t = sim.Theatres[theatre];
        for (int ring = 0; ring < t.Map.Width; ring++)
            for (int ty = y - ring; ty <= y + ring; ty++)
                for (int tx = x - ring; tx <= x + ring; tx++)
                    if (System.Math.Max(System.Math.Abs(tx - x), System.Math.Abs(ty - y)) == ring && Free(t, tx - half, ty - half, 2 * half + 1)) return (tx, ty);
        throw new System.InvalidOperationException($"No open square of {2 * half + 1} tiles on {t.Def.Key}.");
    }

    /// <summary>
    /// The free spot of the solar system's capture disk where this player may raise this building (a Segment, the Great
    /// Beam), the nearest its own start zone first: its side of the Sun.
    /// </summary>
    public static (int TileX, int TileY) CaptureSpot(this Simulation sim, int player, string key)
    {
        int solar = sim.TheatreIndex(Content.GameContent.SolarTheatre);
        var t = sim.Theatres[solar];
        var disk = t.Solar!;
        int def = sim.Content.Buildings.IndexOf(key), r = disk.CaptureOuter + 1;
        var zone = t.StartZones[player];
        (int, int)? best = null;
        long bestD = long.MaxValue;
        for (int y = t.Hub.Y - r; y <= t.Hub.Y + r; y++)
            for (int x = t.Hub.X - r; x <= t.Hub.X + r; x++)
            {
                long dx = x - zone.AnchorX, dy = y - zone.AnchorY, d = dx * dx + dy * dy;
                if (d < bestD && sim.CanBuildAt(player, solar, def, x, y)) { bestD = d; best = (x, y); }
            }
        return best ?? throw new System.InvalidOperationException($"No room left in the capture disk for player {player}'s {key}.");
    }

    /// <summary>Complete Segments of the player in the capture disk, on its side of the Sun, until <paramref name="count"/> stand.</summary>
    public static void RaiseSegments(this Simulation sim, int player, int count)
    {
        int solar = sim.TheatreIndex(Content.GameContent.SolarTheatre), def = sim.Content.Buildings.IndexOf(Content.GameContent.SwarmSegmentKey);
        while (sim.StandingSegments(player) < count)
        {
            var (x, y) = sim.CaptureSpot(player, Content.GameContent.SwarmSegmentKey);
            sim.SpawnBuilding(def, player, x, y, complete: true, solar);
        }
    }

    private static bool Free(Theatre t, int x, int y, int size)
    {
        if (!t.Map.CanPlace(x, y, size)) return false;
        int reach = Content.GameContent.AnchorRange + 2;
        foreach (var z in t.StartZones)
            if (z.Area.Overlaps(x, y, size) || new TileRect(z.AnchorX - reach, z.AnchorY - reach, 2 * reach + 5, 2 * reach + 5).Overlaps(x, y, size)) return false;
        foreach (var s in t.Sites) if (new TileRect(s.TileX, s.TileY, s.Size, s.Size).Overlaps(x, y, size)) return false;
        return true;
    }
}
