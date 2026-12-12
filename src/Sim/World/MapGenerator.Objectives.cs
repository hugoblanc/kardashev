using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>A neutral objective as the generator lays it: its kind, its centre tile, and the slot of the ring it follows.</summary>
public readonly record struct ObjectiveSite(ObjectiveKind Kind, int X, int Y, int Slot);

/// <summary>
/// The neutral objectives of the Earth (M18). Each kind stands between every two neighbouring seats of the ring: on the line
/// halfway between them, or, where that line is a ridge, a river or a lake (the biomes draw their barriers there), as a
/// pair turned the same angle to each side of it. Every copy of a kind lies at the same distance from the centre, so each
/// seat has the same objectives at the same walk from its base: fair by construction, like the start kit. The generator
/// keeps the first placement, from the line itself and the kind's preferred distance outward, where every copy falls on
/// ground that the bases reach; a map with none has no objective of that kind. On a flat map (continent, lakes), whose
/// ponds and rocks are drawn at random, a zone half on reached land is cleared to grass; on a map with relief or fords,
/// a zone must be open already, so that no cliff or river is cut. Resources in a zone are removed.
/// </summary>
internal static partial class MapGenerator
{
    /// <summary>
    /// Radius kept open around each objective: the zone of the rules (GameContent.ObjectiveZoneTiles), which the generator
    /// does not read, checked equal by a test.
    /// </summary>
    internal const int ObjectiveZoneTiles = 4;
    /// <summary>Tiles around the centre that must all be open ground on a shaped map: where the units stand to take it.</summary>
    private const int ObjectiveCoreTiles = 2;
    /// <summary>Percent of the zone that must be open and reached: on a shaped map, and before clearing on a flat one.</summary>
    private const int ShapedOpenPercent = 75, FlatOpenPercent = 50;
    /// <summary>Nearest distance tried off the centre, in percent of the ring: closer, the copies of a kind crowd each other.</summary>
    private const int ObjectiveNearest = 26;

    /// <summary>
    /// Per kind, in percent of the ring's radius from the centre: preferred distance, then the range searched. A range from 0
    /// tries <see cref="ObjectiveNearest"/> up, then the map centre alone (the island in the middle of an archipelago).
    /// </summary>
    private static readonly (ObjectiveKind Kind, int Percent, int Low, int High)[] ObjectiveRings =
    [
        (ObjectiveKind.Deposit, 38, 0, 52),
        (ObjectiveKind.Relay, 62, 50, 74),
        (ObjectiveKind.Depot, 86, 74, 98),
    ];

    /// <summary>Turns tried to each side of the line between two seats, in thousandths of a degree; 0 is a single copy on the line.</summary>
    private static readonly long[] ObjectiveTurns = [0, 6_000, 10_000, 14_000, 18_000, 22_000, 26_000, 30_000, 35_000, 40_000, 45_000];

    private static List<ObjectiveSite> PlaceObjectives(Map map, List<NodePlacement> nodes, List<(int X, int Y)> ring, long first)
    {
        int n = ring.Count;
        var slots = SlotAngles(n, first);
        var radius = RingRadius(map.Width, slots);
        bool flat = !map.HasRelief && !map.HasFeatures;
        // Where the bases walk, trees aside: a zone is cleared of its resources below.
        var reach = Reachable(map, new List<NodePlacement>(), ring[0]);
        var sites = new List<ObjectiveSite>();
        foreach (var (kind, preferred, low, high) in ObjectiveRings)
            if (FirstFit(map, reach, flat, ring, slots, radius, sites, kind, preferred, low, high) is { } copies) sites.AddRange(copies);
        foreach (var s in sites)
            if (flat) ClearZone(map, s);
        nodes.RemoveAll(node => sites.Exists(s => InZone(s, node.X, node.Y, ObjectiveZoneTiles + 1)));
        return sites;
    }

    private static List<ObjectiveSite>? FirstFit(Map map, bool[] reach, bool flat, List<(int X, int Y)> ring, long[] slots, Fix radius,
        List<ObjectiveSite> placed, ObjectiveKind kind, int preferred, int low, int high)
    {
        int n = slots.Length;
        long narrowest = FullTurn;
        for (int k = 0; k < n; k++) narrowest = System.Math.Min(narrowest, Next(slots, k) - slots[k]);
        foreach (long turn in ObjectiveTurns)
        {
            // A pair stays well inside its two seats' share of the ring.
            if (turn > narrowest * 3 / 10) break;
            foreach (int percent in SearchOrder(preferred, low, high))
            {
                var copies = new List<ObjectiveSite>(2 * n);
                var distance = radius * percent / 100;
                for (int k = 0; k < n; k++)
                {
                    long mid = (slots[k] + Next(slots, k)) / 2;
                    copies.Add(At(kind, mid - turn, distance, map.Width, k));
                    if (turn > 0) copies.Add(At(kind, mid + turn, distance, map.Width, k));
                }
                // At the centre every copy is the same place: one objective, shared alike by every seat.
                if (percent == 0) copies.RemoveRange(1, copies.Count - 1);
                var all = new List<ObjectiveSite>(placed);
                bool fits = true;
                foreach (var c in copies)
                {
                    if (!FitsObjective(map, reach, flat, ring, all, c.X, c.Y)) { fits = false; break; }
                    all.Add(c);
                }
                if (fits) return copies;
            }
        }
        return null;
    }

    /// <summary>The angle of the next slot around the ring, a full turn on for the last one.</summary>
    private static long Next(long[] slots, int k) => k + 1 < slots.Length ? slots[k + 1] : slots[0] + FullTurn;

    private static ObjectiveSite At(ObjectiveKind kind, long angle, Fix distance, int size, int slot)
    {
        var centre = Fix.Ratio(size - 1, 2);
        return new ObjectiveSite(kind, (centre + distance * FixTrig.Cos(angle)).ToIntRound(), (centre + distance * FixTrig.Sin(angle)).ToIntRound(), slot);
    }

    /// <summary>The preferred percent, then two steps on each side in turn, within the range; a range from 0 ends at the map centre.</summary>
    private static IEnumerable<int> SearchOrder(int preferred, int low, int high)
    {
        if (low == 0)
        {
            foreach (int p in SearchOrder(preferred, ObjectiveNearest, high)) yield return p;
            yield return 0;
            yield break;
        }
        yield return preferred;
        for (int step = 2; preferred - step >= low || preferred + step <= high; step += 2)
        {
            if (preferred + step <= high) yield return preferred + step;
            if (preferred - step >= low) yield return preferred - step;
        }
    }

    /// <summary>
    /// A zone that the bases reach and where units can stand, away from the starts and from every other zone. On a shaped
    /// map: its core open ground no steeper than a climb, three quarters of it open. On a flat map: half of it on reached
    /// land, the rest cleared after.
    /// </summary>
    private static bool FitsObjective(Map map, bool[] reach, bool flat, List<(int X, int Y)> starts, List<ObjectiveSite> placed, int cx, int cy)
    {
        int r = ObjectiveZoneTiles;
        if (cx - r < 2 || cy - r < 2 || cx + r >= map.Width - 2 || cy + r >= map.Height - 2) return false;
        if (NearAnyStart(starts, cx, cy, ClearRadius + r)) return false;
        foreach (var s in placed)
            if ((s.X - cx) * (s.X - cx) + (s.Y - cy) * (s.Y - cy) < (2 * r + 3) * (2 * r + 3)) return false;
        var here = new ObjectiveSite(default, cx, cy, 0);
        int tiles = 0, open = 0, low = int.MaxValue, high = int.MinValue;
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (!InZone(here, x, y, r)) continue;
                tiles++;
                bool walkable = map.GetTerrain(x, y) == Terrain.Grass && reach[y * map.Width + x];
                if (walkable) open++;
                if (flat || !InZone(here, x, y, ObjectiveCoreTiles)) continue;
                if (!walkable) return false;
                // The ground under the model itself: a hillside is fine for the units around it.
                if (!InZone(here, x, y, 1)) continue;
                low = System.Math.Min(low, map.Elevation(x, y));
                high = System.Math.Max(high, map.Elevation(x, y));
            }
        return open * 100 >= tiles * (flat ? FlatOpenPercent : ShapedOpenPercent) && high - low <= Relief.MaxClimb;
    }

    /// <summary>Grass over the whole zone of a flat map: the half already reached joins the rest.</summary>
    private static void ClearZone(Map map, ObjectiveSite s)
    {
        int r = ObjectiveZoneTiles;
        for (int y = s.Y - r; y <= s.Y + r; y++)
            for (int x = s.X - r; x <= s.X + r; x++)
                if (InZone(s, x, y, r) && map.GetTerrain(x, y) != Terrain.Grass) map.SetTerrain(x, y, Terrain.Grass);
    }

    /// <summary>Whether the tile lies within <paramref name="radius"/> tiles of the objective's centre tile (the same disk as the rules').</summary>
    internal static bool InZone(ObjectiveSite s, int x, int y, int radius) =>
        (x - s.X) * (x - s.X) + (y - s.Y) * (y - s.Y) <= radius * radius + radius;
}
