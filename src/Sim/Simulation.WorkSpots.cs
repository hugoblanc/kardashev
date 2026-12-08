using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// Where workers stand: their own spot around what they gather, build, repair or drop cargo at, clear of
/// every blocked tile (never inside a tree), and which node of a forest or an ore patch each one takes,
/// so a group spreads over several nodes instead of crowding one.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Gap between a worker's body and the edge of its target.</summary>
    private static readonly Fix WorkSpotStandOff = Fix.Cents(8);
    /// <summary>Gap kept between a worker's body and the other blocked tiles around its spot (the next tree).</summary>
    private static readonly Fix NeighbourClearance = Fix.Cents(4);
    /// <summary>
    /// A worker this close to its spot is on it, provided it touches no tree. Pushed around by passing units,
    /// a worker rarely stands exactly on its spot; demanding that made some walk back and forth for nothing.
    /// </summary>
    private static readonly Fix SpotArrival = Fix.Cents(30);
    /// <summary>A spot already taken counts as this many tiles farther: workers spread before they share.</summary>
    private static readonly Fix TakenSpotPenalty = Fix.FromInt(3);
    /// <summary>At a drop-off, a spot another carrier is heading to counts as this much farther: they line up along the wall.</summary>
    private static readonly Fix DropSpotPenalty = Fix.One;
    /// <summary>
    /// Above or below a tree counts as this much farther. The camera looks north from the south: a crown
    /// hides the lumberjack behind it, as if he stood inside the tree. Penalising both rows, not only the
    /// north one, keeps the two starts (point mirrors, north swapped for south) worth the same.
    /// </summary>
    private static readonly Fix OffSidePenalty = Fix.FromInt(1);
    /// <summary>A group sent to a full node spreads to nodes of the same kind this close to it.</summary>
    private const int ClickSpreadTiles = 8;

    /// <summary>Two spots closer than this are one: the bodies of two workers on them would overlap.</summary>
    private static readonly Fix SpotSpacing = Fix.Cents(60);

    private readonly List<FixVec2> _spots = new();
    private readonly List<FixVec2> _held = new();
    private readonly Dictionary<int, int> _gatherers = new();

    // Spots ------------------------------------------------------------------------------------------

    /// <summary>
    /// The worker's own spot around a target, the nearest one no other worker holds (whatever it works on:
    /// two trees side by side can offer the same tile). Falls back to the target itself when there is no
    /// spot around.
    /// </summary>
    private FixVec2 PickWorkSpot(Entity u, Entity target)
    {
        CollectHeldSpots(u);
        CollectSpots(target, UnitDef(u).Radius);
        var best = target.Position;
        Fix bestScore = Fix.MaxValue, bestHome = Fix.MaxValue;
        var home = HomeOf(u.Owner, target.Theatre, target.Position);
        bool tree = target.Kind == EntityKind.ResourceNode && NodeDef(target).Kind == NodeKind.Forest;
        foreach (var spot in _spots)
        {
            var score = FixVec2.Distance(u.Position, spot) + TakenSpotPenalty * HoldersAt(spot);
            if (tree && !BesideTree(spot, target)) score += OffSidePenalty;
            var toHome = FixVec2.DistanceSquared(spot, home);
            if (score < bestScore || score == bestScore && toHome < bestHome) { bestScore = score; bestHome = toHome; best = spot; }
        }
        return best;
    }

    /// <summary>
    /// The spots of every worker at work on the same theatre as <paramref name="except"/>, and of those away
    /// dropping their cargo (they come back to it). Also counts, per node, how many workers gather from it.
    /// </summary>
    private void CollectHeldSpots(Entity except)
    {
        _held.Clear();
        _gatherers.Clear();
        foreach (var e in _entities)
        {
            if (e == except || !e.Alive || e.Kind != EntityKind.Unit || e.Theatre != except.Theatre) continue;
            bool working = e.Order is OrderKind.Gather or OrderKind.Build or OrderKind.Repair && e.TargetId != 0;
            bool coming = e.Order == OrderKind.ReturnCargo && e.GatherTargetId != 0;
            if (working || coming) _held.Add(e.WorkSpot);
            int node = e.Order == OrderKind.Gather ? e.TargetId : coming ? e.GatherTargetId : 0;
            if (node != 0) _gatherers[node] = _gatherers.GetValueOrDefault(node) + 1;
        }
    }

    /// <summary>Workers holding a spot this close (their bodies would overlap).</summary>
    private int HoldersAt(FixVec2 spot)
    {
        var limit = SpotSpacing * SpotSpacing;
        int n = 0;
        foreach (var held in _held)
            if (FixVec2.DistanceSquared(held, spot) < limit) n++;
        return n;
    }

    /// <summary>
    /// Fills <see cref="_spots"/> with the spots around a target for a body of this radius, one per free
    /// tile touching the footprint, in a fixed order. A tile wedged between two blocked ones (a gap between
    /// two trees, diagonal to the target) gives a spot only if the body fits there and still reaches.
    /// </summary>
    private void CollectSpots(Entity target, Fix radius)
    {
        _spots.Clear();
        var map = MapOf(target);
        int size = target.Kind == EntityKind.Building ? BuildingDef(target).Size : 1;
        var min = new FixVec2(Fix.FromInt(target.TileX), Fix.FromInt(target.TileY));
        var max = new FixVec2(Fix.FromInt(target.TileX + size), Fix.FromInt(target.TileY + size));
        for (int y = target.TileY - 1; y <= target.TileY + size; y++)
            for (int x = target.TileX - 1; x <= target.TileX + size; x++)
            {
                bool onRing = x == target.TileX - 1 || x == target.TileX + size || y == target.TileY - 1 || y == target.TileY + size;
                if (onRing && Enterable(map, x, y) && SpotInTile(map, x, y, min, max, radius) is { } spot) _spots.Add(spot);
            }
    }

    /// <summary>
    /// A free tile with a free side. Paths never cut corners, so a tile boxed in on its four sides (a gap
    /// between trees, open only diagonally) cannot be reached. Larger enclosed clearings pass this test;
    /// <see cref="PathToWorkSpot"/> catches them.
    /// </summary>
    private static bool Enterable(Map map, int x, int y) =>
        map.IsWalkable(x, y) && (map.IsWalkable(x - 1, y) || map.IsWalkable(x + 1, y) || map.IsWalkable(x, y - 1) || map.IsWalkable(x, y + 1));

    private static FixVec2? SpotInTile(Map map, int x, int y, FixVec2 min, FixVec2 max, Fix radius)
    {
        var center = FixVec2.TileCenter(x, y);
        var edge = Clamp(center, min, max);
        var ideal = edge + (center - edge).Normalized() * (radius + WorkSpotStandOff);
        // Stay off the sides of the tile that border a blocked one (the target is one of them).
        var m = Fix.Min(radius + WorkSpotStandOff, Fix.Half);
        var lo = new FixVec2(Fix.FromInt(x) + (map.IsWalkable(x - 1, y) ? Fix.Zero : m), Fix.FromInt(y) + (map.IsWalkable(x, y - 1) ? Fix.Zero : m));
        var hi = new FixVec2(Fix.FromInt(x + 1) - (map.IsWalkable(x + 1, y) ? Fix.Zero : m), Fix.FromInt(y + 1) - (map.IsWalkable(x, y + 1) ? Fix.Zero : m));
        var spot = Clamp(ideal, lo, hi);
        if (!ClearOfBlocked(map, spot, x, y, radius + NeighbourClearance)) spot = center;
        if (!ClearOfBlocked(map, spot, x, y, radius + NeighbourClearance)) return null;
        var reach = radius + InteractSlack - ArrivalEpsilon;
        return FixVec2.DistanceSquared(spot, Clamp(spot, min, max)) <= reach * reach ? spot : null;
    }

    /// <summary>True when a body of this radius at <paramref name="p"/>, in tile (x, y), touches none of the blocked tiles around.</summary>
    private static bool ClearOfBlocked(Map map, FixVec2 p, int x, int y, Fix radius)
    {
        var r2 = radius * radius;
        for (int ny = y - 1; ny <= y + 1; ny++)
            for (int nx = x - 1; nx <= x + 1; nx++)
            {
                if ((nx == x && ny == y) || map.IsWalkable(nx, ny)) continue;
                var nearest = Clamp(p, FixVec2.FromInts(nx, ny), FixVec2.FromInts(nx + 1, ny + 1));
                if (FixVec2.DistanceSquared(p, nearest) < r2) return false;
            }
        return true;
    }

    /// <summary>On the east or west side of the tree, where the camera sees the lumberjack whole.</summary>
    private static bool BesideTree(FixVec2 spot, Entity tree) =>
        spot.Y >= Fix.FromInt(tree.TileY) && spot.Y <= Fix.FromInt(tree.TileY + 1);

    private static FixVec2 Clamp(FixVec2 p, FixVec2 min, FixVec2 max) =>
        new(Fix.Clamp(p.X, min.X, max.X), Fix.Clamp(p.Y, min.Y, max.Y));

    /// <summary>On its own spot and in reach of the target (a spot that has become blocked no longer counts).</summary>
    private bool AtWork(Entity u, UnitDef def, Entity target)
    {
        if (!InRange(u, def.Radius, target, InteractSlack)) return false;
        var map = MapOf(u);
        if (!map.IsWalkable(u.WorkSpot.TileX, u.WorkSpot.TileY)) return true;
        return FixVec2.DistanceSquared(u.Position, u.WorkSpot) <= SpotArrival * SpotArrival
               && ClearOfBlocked(map, u.Position, u.Position.TileX, u.Position.TileY, def.Radius);
    }

    private void WalkToWork(Entity u, UnitDef def, Entity target)
    {
        if (u.Path.Count == 0 && u.RepathCooldown == 0)
        {
            if (!PathToWorkSpot(u, target)) { GiveUpWork(u); return; }
            u.RepathCooldown = ChaseRepathTicks;
        }
        // A spot in a pocket only reachable diagonally between two trees: the path stops short of it, and
        // walking on in a straight line would cut through them. This is as close as it gets.
        // A worker already brushing a tree (pushed there) is not in a pocket: it just walks out to its spot.
        var map = MapOf(u);
        bool pocket = u.PathIndex >= u.Path.Count && ClearOfBlocked(map, u.Position, u.Position.TileX, u.Position.TileY, def.Radius)
                      && !SegmentClear(map, u.Position, u.WorkSpot, def.Radius);
        if (!pocket && !FollowPath(u, def, u.WorkSpot)) return;
        // Arrived as close as the ground allows: work from here if in reach.
        if (InRange(u, def.Radius, target, InteractSlack)) { u.WorkSpot = u.Position; return; }
        // Out of reach: pick a spot again, now and then. A tile around may have been freed since
        // (the tree next to this one just fell), and a worker must never wait forever.
        if (u.RepathCooldown > 0) return;
        u.WorkSpot = PickWorkSpot(u, target);
        if (!PathToWorkSpot(u, target)) { GiveUpWork(u); return; }
        u.RepathCooldown = ChaseRepathTicks;
    }

    /// <summary>Nothing to do about a target out of reach for good (walled in): drop the cargo home, or stop.</summary>
    private void GiveUpWork(Entity u)
    {
        if (u.CarryAmount > Fix.Zero) StartReturn(u); else ResetOrderKeepCargo(u);
    }

    /// <summary>
    /// Paths to the worker's spot. With no spot around the target, or no way to its spot (a clearing walled in
    /// by trees), the spot becomes the target itself and the path runs into its footprint: the worker stops at
    /// the first place in reach. False when even that path does not get there: an unreachable goal costs a
    /// search of the whole map, so the caller gives up rather than search again.
    /// </summary>
    private bool PathToWorkSpot(Entity u, Entity target)
    {
        var def = UnitDef(u);
        if (def.Flying) { u.Path.Clear(); u.PathIndex = 0; return true; }
        if (u.WorkSpot != target.Position)
        {
            if (u.Position.TileX == u.WorkSpot.TileX && u.Position.TileY == u.WorkSpot.TileY) { u.Path.Clear(); u.PathIndex = 0; return true; }
            RequestPath(u, u.WorkSpot, 0);
            if (PathReaches(u, u.WorkSpot)) return true;
            u.WorkSpot = target.Position;
        }
        RequestPath(u, target.Position, target.Id);
        return PathReaches(u, target.Position) || InRange(u, def.Radius, target, InteractSlack);
    }

    /// <summary>The pathfinder answers an unreachable goal with a path to the nearest tile it found: check the end.</summary>
    private static bool PathReaches(Entity u, FixVec2 goal) => u.Path.Count > 0 && u.Path[^1] == (goal.TileX, goal.TileY);

    // Which node -------------------------------------------------------------------------------------

    /// <summary>
    /// The node a worker gathers from: <paramref name="preferred"/> while it has room, otherwise the nearest
    /// node of the same kind around <paramref name="around"/> with room (see <see cref="HasRoom"/>), so a
    /// group spreads and a tree deep in a forest is skipped. When every node nearby is full, the worker
    /// shares rather than idles: the nearest one with a spot around it, else the preferred one or the nearest one.
    /// </summary>
    private Entity? PickNode(Entity u, int nodeDef, FixVec2 around, int radiusTiles, Entity? preferred)
    {
        CollectHeldSpots(u);
        var radius = UnitDef(u).Radius;
        bool preferredLeft = preferred != null && preferred.Alive && preferred.Amount > 0;
        if (preferredLeft && HasRoom(preferred!, radius)) return preferred;
        var home = HomeOf(u.Owner, u.Theatre, around);
        var limit = Fix.FromInt(radiusTiles * radiusTiles);
        Entity? best = null, shared = null, walledIn = null;
        Fix bestDist = limit, bestHome = Fix.MaxValue, sharedDist = limit, sharedHome = Fix.MaxValue, walledDist = limit, walledHome = Fix.MaxValue;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.ResourceNode || e.Theatre != u.Theatre || e.DefIndex != nodeDef || e.Amount <= 0) continue;
            var d = FixVec2.DistanceSquared(around, e.Position);
            var h = FixVec2.DistanceSquared(home, e.Position);
            // The fallbacks are never farther than the nearest node with room: one test prunes all three.
            if (!(d < bestDist || d == bestDist && h < bestHome)) continue;
            bool nearerShared = d < sharedDist || d == sharedDist && h < sharedHome;
            bool nearerWalled = d < walledDist || d == walledDist && h < walledHome;
            if (HasRoom(e, radius)) { best = e; bestDist = d; bestHome = h; }
            if (nearerShared && _spots.Count > 0) { shared = e; sharedDist = d; sharedHome = h; }
            if (nearerWalled) { walledIn = e; walledDist = d; walledHome = h; }
        }
        // A node with no spot around may still be worked from a corner, or by waiting for a neighbour to fall.
        return best ?? shared ?? (preferredLeft ? preferred : walledIn);
    }

    /// <summary>
    /// Below its worker cap, with a spot around it that no worker holds. Leaves the node's spots in
    /// <see cref="_spots"/>; needs <see cref="CollectHeldSpots"/> first.
    /// </summary>
    private bool HasRoom(Entity node, Fix radius)
    {
        CollectSpots(node, radius);
        int cap = NodeDef(node).MaxGatherers;
        if (cap > 0 && _gatherers.GetValueOrDefault(node.Id) >= cap) return false;
        foreach (var spot in _spots)
            if (HoldersAt(spot) == 0) return true;
        return false;
    }

    // Drop-off -----------------------------------------------------------------------------------------

    /// <summary>
    /// Where a carrier walks to drop its cargo: the nearest spot along the drop-off's walls, one another
    /// carrier is not already heading to if a neighbouring one is about as near. Carriers coming from the
    /// same forest fan out along the wall instead of piling on one point.
    /// </summary>
    private void PathToDropOff(Entity u, Entity drop)
    {
        CollectSpots(drop, UnitDef(u).Radius);
        var best = drop.Position;
        Fix bestScore = Fix.MaxValue, bestHome = Fix.MaxValue;
        var home = HomeOf(u.Owner, drop.Theatre, drop.Position);
        foreach (var spot in _spots)
        {
            var score = FixVec2.Distance(u.Position, spot) + DropSpotPenalty * CarriersHeadingTo(u, drop, spot);
            var toHome = FixVec2.DistanceSquared(spot, home);
            if (score < bestScore || score == bestScore && toHome < bestHome) { bestScore = score; bestHome = toHome; best = spot; }
        }
        u.DropSpot = best;
        // Through the drop-off if need be: a spot walled in by other buildings stays reachable, and the
        // carrier drops its cargo as soon as it is in reach, before entering.
        RequestPath(u, best, drop.Id);
    }

    private int CarriersHeadingTo(Entity u, Entity drop, FixVec2 spot)
    {
        int n = 0;
        foreach (var e in _entities)
            if (e != u && e.Alive && e.Kind == EntityKind.Unit && e.Order == OrderKind.ReturnCargo && e.TargetId == drop.Id && e.DropSpot == spot) n++;
        return n;
    }
}
