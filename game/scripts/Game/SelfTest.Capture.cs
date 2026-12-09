using System.Collections.Generic;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Game;

/// <summary>
/// The capture disk of the solar system (lot E1), for the age 3 checks: no slot is marked any more, a Segment or the
/// Grand Faisceau stands anywhere in the disk, apart from every other Segment. These find a free spot on our side of
/// the Sun, as a player would pick it.
/// </summary>
public sealed partial class SelfTest
{
    /// <summary>Free spots of the disk for this building, nearest the player's own start zone first.</summary>
    private List<(int X, int Y)> CaptureSpots(int solar, int player, string key, int count = 1)
    {
        var t = Sim.Theatres[solar];
        var disk = t.Solar!;
        int def = Sim.Content.Buildings.IndexOf(key), r = disk.CaptureOuter + 1;
        var zone = t.StartZones[player];
        var spots = new List<(int X, int Y, long D)>();
        for (int y = t.Hub.Y - r; y <= t.Hub.Y + r; y++)
            for (int x = t.Hub.X - r; x <= t.Hub.X + r; x++)
                if (Sim.CanBuildAt(player, solar, def, x, y))
                    spots.Add((x, y, (long)(x - zone.AnchorX) * (x - zone.AnchorX) + (long)(y - zone.AnchorY) * (y - zone.AnchorY)));
        spots.Sort((a, b) => a.D.CompareTo(b.D));
        var taken = new List<(int X, int Y)>();
        int size = Sim.Content.Buildings[def].Size, gap = size + Sim.Content.SegmentSpacing;
        foreach (var (x, y, _) in spots)
        {
            if (taken.Count == count) break;
            // Apart from the ones already picked, which are not built yet.
            if (taken.TrueForAll(s => System.Math.Abs(s.X - x) >= gap || System.Math.Abs(s.Y - y) >= gap)) taken.Add((x, y));
        }
        return taken;
    }

    private (int X, int Y) CaptureSpot(int solar, int player, string key) => CaptureSpots(solar, player, key)[0];

    /// <summary>Complete Segments of the player on its side of the disk, through the sandbox, until <paramref name="count"/> stand.</summary>
    private void RaiseSegments(int solar, int player, int count)
    {
        while (Sim.StandingSegments(player) < count)
        {
            var (x, y) = CaptureSpot(solar, player, GameContent.SwarmSegmentKey);
            Sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, player, x, y, solar);
        }
    }
}
