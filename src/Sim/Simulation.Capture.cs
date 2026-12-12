using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// The star disks (lot E1, retour 13 d'Hugo; generalized by lot 3 of plan-technique-age4.md, section 3.2): the capture disk
/// around the Sun in the solar system, the disk of every star in the galaxy (<see cref="Theatre.Stars"/>). The buildings
/// that capture (the Swarm segment, the Stellar collector) and the Great Beam stand freely anywhere inside a disk, no longer
/// on marked slots. A capturing building yields more Flux the nearer it stands to its star, from
/// <see cref="GameContent.SegmentNearYieldPercent"/> on the disk's inner edge to <see cref="GameContent.SegmentFarYieldPercent"/>
/// on its outer edge, times the star's own <see cref="StarDisk.YieldPercent"/>, and keeps <see cref="GameContent.SegmentSpacing"/>
/// free tiles from any other of its kind, whoever owns it: the best places near a star are few, and taken first.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Buildings that only stand inside a star disk.</summary>
    private static bool StandsInStarDisk(BuildingDef def) => HoldsStar(def) || def.Key == GameContent.GreatBeamKey;

    /// <summary>Buildings that hold a star of the galaxy: the Collectors, and the Cerveau en couches (lot 6c), which makes no Flux.</summary>
    private static bool HoldsStar(BuildingDef def) => Captures(def) || def.Key == GameContent.LayeredBrainKey;

    /// <summary>Buildings whose Flux depends on their place in a star disk, and which keep their spacing.</summary>
    private static bool Captures(BuildingDef def) => def.Key is GameContent.SwarmSegmentKey or GameContent.StellarCollectorKey;

    /// <summary>Whether this building may stand at (x, y) as far as the star disks go: always true for a building that needs none.</summary>
    private bool CaptureAllows(int player, Theatre t, BuildingDef def, int tileX, int tileY)
    {
        if (!StandsInStarDisk(def)) return true;
        int disk = DiskAt(t, tileX, tileY, def.Size);
        if (disk < 0 || StarExtinct(t.Index, disk) || !LayeredBrainSiteAllows(player, t, def, disk)) return false;
        return !Captures(def) || !SameKindNearby(t, def, tileX, tileY);
    }

    /// <summary>Index in <see cref="Theatre.Stars"/> of the disk whose ring holds the centre of this footprint, -1 for none.</summary>
    private static int DiskAt(Theatre t, int tileX, int tileY, int size)
    {
        var centre = FootprintCentre(tileX, tileY, size);
        for (int i = 0; i < t.Stars.Count; i++)
        {
            var s = t.Stars[i];
            var d2 = FixVec2.DistanceSquared(centre, s.Centre);
            if (d2 >= Fix.FromInt(s.Inner * s.Inner) && d2 <= Fix.FromInt(s.Outer * s.Outer)) return i;
        }
        return -1;
    }

    /// <summary>Another building of this kind, any player's, closer than the spacing to this footprint.</summary>
    private bool SameKindNearby(Theatre t, BuildingDef def, int tileX, int tileY)
    {
        int gap = Content.SegmentSpacing, size = def.Size;
        for (int y = tileY - gap; y < tileY + size + gap; y++)
            for (int x = tileX - gap; x < tileX + size + gap; x++)
                if (t.Map.InBounds(x, y) && Get(t.Map.GetOccupant(x, y)) is { Kind: EntityKind.Building } e && e.DefIndex == def.Index) return true;
        return false;
    }

    /// <summary>
    /// Percent of its Flux a capturing building yields where it stands: linear in its distance to its star's centre, from
    /// the near yield on the disk's inner edge to the far yield on its outer edge, times the star's yield; 100 for anything
    /// else. Outside every disk (spawned by a test), the nearest star's yield at the nearest edge.
    /// </summary>
    public int SegmentYieldPercent(int theatre, BuildingDef def, int tileX, int tileY)
    {
        var t = _theatres[theatre];
        if (!Captures(def) || t.Stars.Count == 0) return 100;
        var centre = FootprintCentre(tileX, tileY, def.Size);
        int index = DiskAt(t, tileX, tileY, def.Size);
        if (index < 0) index = NearestDisk(t, centre);
        var star = t.Stars[index];
        var d = FixVec2.Distance(centre, star.Centre);
        var span = Fix.FromInt(star.Outer - star.Inner);
        var along = Fix.Clamp(d - Fix.FromInt(star.Inner), Fix.Zero, span);
        int near = Content.SegmentNearYieldPercent, far = Content.SegmentFarYieldPercent;
        return (near - (along * (near - far) / span).ToIntRound()) * star.YieldPercent / 100;
    }

    private static int NearestDisk(Theatre t, FixVec2 centre)
    {
        int best = 0;
        for (int i = 1; i < t.Stars.Count; i++)
            if (FixVec2.DistanceSquared(centre, t.Stars[i].Centre) < FixVec2.DistanceSquared(centre, t.Stars[best].Centre)) best = i;
        return best;
    }

    /// <summary>Flux this building makes each second, its place in a star disk and its star's siphon counted.</summary>
    public Fix FluxPerSecond(Entity b)
    {
        var def = BuildingDef(b);
        return SiphonedFlux(b, FluxPerSecond(_players[b.Owner], def, SegmentYieldPercent(b.Theatre, def, b.TileX, b.TileY)));
    }

    /// <summary>Who holds a star: nobody yet.</summary>
    public const int NoHolder = -1;
    /// <summary>Who holds a star: nobody, two teams have capturing buildings in its disk.</summary>
    public const int Disputed = -2;

    /// <summary>
    /// Who holds each star of this map, in <see cref="Theatre.Stars"/> order (design-age4-galactique.md, section 3.4): the team
    /// that alone has complete Collectors (or a complete Cerveau en couches, lot 6c) in its disk, <see cref="NoHolder"/> when no
    /// one has, <see cref="Disputed"/> when two teams have, and nobody once it went out (Simulation.Siphon.cs). Read from the entities when asked, so that it is never state of its
    /// own (the victories of lot 6c read it once a second).
    /// </summary>
    public int[] StarHolders(int theatre)
    {
        var t = _theatres[theatre];
        var holders = new int[t.Stars.Count];
        System.Array.Fill(holders, NoHolder);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Theatre != theatre || e.Kind != EntityKind.Building || !e.IsComplete || !HoldsStar(BuildingDef(e))) continue;
            int disk = DiskAt(t, e.TileX, e.TileY, BuildingDef(e).Size);
            if (disk < 0) continue;
            int team = _players[e.Owner].Team;
            holders[disk] = holders[disk] == NoHolder || holders[disk] == team ? team : Disputed;
        }
        // A star whose siphon ran dry is never held again (lot 6e).
        foreach (var s in _siphons)
            if (s.Theatre == theatre && s.Extinct) holders[s.Star] = NoHolder;
        return holders;
    }

    /// <summary>Stars of this map held by this team, each counted once however many allies have Collectors there.</summary>
    public int StarsHeldBy(int team, int theatre)
    {
        int held = 0;
        foreach (int h in StarHolders(theatre))
            if (h == team) held++;
        return held;
    }

    private static FixVec2 FootprintCentre(int tileX, int tileY, int size) =>
        new(Fix.FromInt(tileX) + Fix.Ratio(size, 2), Fix.FromInt(tileY) + Fix.Ratio(size, 2));
}
