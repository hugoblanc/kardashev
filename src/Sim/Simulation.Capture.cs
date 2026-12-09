using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// The capture disk of the solar system (lot E1, retour 13 d'Hugo): the Swarm segments and the Great Beam stand freely
/// anywhere inside it, no longer on marked slots. A Segment yields more Flux the nearer it stands to the Sun, from
/// <see cref="GameContent.SegmentNearYieldPercent"/> on the disk's inner edge to <see cref="GameContent.SegmentFarYieldPercent"/>
/// on its outer edge, and keeps <see cref="GameContent.SegmentSpacing"/> free tiles from any other Segment, whoever owns it:
/// the best places near the Sun are few, and taken first.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Buildings that only stand inside the capture disk.</summary>
    private static bool StandsInCaptureDisk(BuildingDef def) =>
        def.Key == GameContent.SwarmSegmentKey || def.Key == GameContent.GreatBeamKey;

    /// <summary>Whether this building may stand at (x, y) as far as the capture disk goes: always true off the solar system.</summary>
    private bool CaptureAllows(Theatre t, BuildingDef def, int tileX, int tileY)
    {
        if (!StandsInCaptureDisk(def)) return true;
        if (t.Solar is not { } solar || !InCaptureDisk(t, solar, tileX, tileY, def.Size)) return false;
        return def.Key != GameContent.SwarmSegmentKey || !SegmentNearby(t, def, tileX, tileY);
    }

    /// <summary>Whether the centre of this footprint lies between the capture disk's two edges.</summary>
    private static bool InCaptureDisk(Theatre t, SolarGeometry solar, int tileX, int tileY, int size)
    {
        var d2 = FixVec2.DistanceSquared(FootprintCentre(tileX, tileY, size), HubPoint(t));
        return d2 >= Fix.FromInt(solar.CaptureInner * solar.CaptureInner) && d2 <= Fix.FromInt(solar.CaptureOuter * solar.CaptureOuter);
    }

    /// <summary>Another Segment, any player's, closer than the spacing to this footprint.</summary>
    private bool SegmentNearby(Theatre t, BuildingDef segment, int tileX, int tileY)
    {
        int gap = Content.SegmentSpacing, size = segment.Size;
        for (int y = tileY - gap; y < tileY + size + gap; y++)
            for (int x = tileX - gap; x < tileX + size + gap; x++)
                if (t.Map.InBounds(x, y) && Get(t.Map.GetOccupant(x, y)) is { Kind: EntityKind.Building } e && e.DefIndex == segment.Index) return true;
        return false;
    }

    /// <summary>
    /// Percent of its Flux a Segment yields where it stands: linear in its distance to the Sun's centre, from the near
    /// yield on the disk's inner edge to the far yield on its outer edge; 100 for anything else.
    /// </summary>
    public int SegmentYieldPercent(int theatre, BuildingDef def, int tileX, int tileY)
    {
        var t = _theatres[theatre];
        if (def.Key != GameContent.SwarmSegmentKey || t.Solar is not { } solar) return 100;
        var d = FixVec2.Distance(FootprintCentre(tileX, tileY, def.Size), HubPoint(t));
        var span = Fix.FromInt(solar.CaptureOuter - solar.CaptureInner);
        var along = Fix.Clamp(d - Fix.FromInt(solar.CaptureInner), Fix.Zero, span);
        int near = Content.SegmentNearYieldPercent, far = Content.SegmentFarYieldPercent;
        return near - (along * (near - far) / span).ToIntRound();
    }

    /// <summary>Flux this building makes each second, its place in the capture disk counted.</summary>
    public Fix FluxPerSecond(Entity b)
    {
        var def = BuildingDef(b);
        return FluxPerSecond(_players[b.Owner], def, SegmentYieldPercent(b.Theatre, def, b.TileX, b.TileY));
    }

    private static FixVec2 FootprintCentre(int tileX, int tileY, int size) =>
        new(Fix.FromInt(tileX) + Fix.Ratio(size, 2), Fix.FromInt(tileY) + Fix.Ratio(size, 2));

    private static FixVec2 HubPoint(Theatre t) => FixVec2.FromInts(t.Hub.X, t.Hub.Y);
}
