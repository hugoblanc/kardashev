using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    /// <summary>Diagnostics only: path searches and A* nodes expanded since the start (not part of the state).</summary>
    public (long Searches, long Expanded) PathStats => (_pathfinder.Searches, _pathfinder.Expanded);

    private void RequestPath(Entity u, FixVec2 goal, int ignoreOccupant)
    {
        u.Path.Clear();
        u.PathIndex = 0;
        if (UnitDef(u).Flying) return; // flyers go straight
        var before = _pathfinder.Expanded;
        var path = _pathfinder.FindPath(u.Position.TileX, u.Position.TileY, goal.TileX, goal.TileY, ignoreOccupant);
        u.Path.AddRange(path);
        if (_pathfinder.Expanded - before > 1500) DebugPath?.Invoke($"{u.Order} from {u.Position} to {goal} ign={ignoreOccupant} tgt={u.TargetId} n={_pathfinder.Expanded - before} len={path.Count} {new System.Diagnostics.StackTrace().GetFrame(1)?.GetMethod()?.Name}");
    }
    public static System.Action<string>? DebugPath;

    /// <summary>
    /// Moves the unit one tick along its path, then straight to <paramref name="finalPos"/>.
    /// Returns true once the unit has arrived (or cannot get closer).
    /// </summary>
    private bool FollowPath(Entity u, UnitDef def, FixVec2 finalPos)
    {
        FixVec2 waypoint;
        bool last;
        if (def.Flying || u.PathIndex >= u.Path.Count)
        {
            waypoint = finalPos;
            last = true;
            // The final straight segment must stay on walkable ground.
            if (!def.Flying && !Map.IsWalkable(finalPos.TileX, finalPos.TileY) && u.Path.Count > 0)
                return true;
        }
        else
        {
            var (tx, ty) = u.Path[u.PathIndex];
            if (!Map.IsWalkable(tx, ty) && (Map.GetOccupant(tx, ty) == 0 || Map.GetOccupant(tx, ty) != u.TargetId))
            {
                // Something was built on the path: recompute.
                if (u.RepathCooldown == 0) { RequestPath(u, finalPos, u.TargetId); u.RepathCooldown = 10; }
                return false;
            }
            waypoint = FixVec2.TileCenter(tx, ty);
            last = false;
        }

        var delta = waypoint - u.Position;
        var dist = delta.Length();
        if (dist <= def.Speed)
        {
            u.Position = waypoint;
            if (last) return true;
            u.PathIndex++;
            if (u.PathIndex >= u.Path.Count && (!Map.IsWalkable(finalPos.TileX, finalPos.TileY) && !def.Flying))
                return true;
            return false;
        }
        if (!last && dist <= WaypointSlack + def.Radius && CanCutCorner(u, def, finalPos))
        {
            // Close enough to an intermediate waypoint: in a crowd, neighbours push a unit around
            // the exact tile centre and it would never reach it, jamming the whole column.
            // Move on toward the next one in the same tick, so skipping a waypoint costs no time.
            u.PathIndex++;
            if (u.PathIndex >= u.Path.Count && !Map.IsWalkable(finalPos.TileX, finalPos.TileY) && !def.Flying) return true;
            return FollowPath(u, def, finalPos);
        }
        var step = delta * (def.Speed / dist);
        u.Position += step;
        u.Facing = step.Normalized();
        return last && dist <= ArrivalEpsilon;
    }

    private static readonly Fix CornerCheckStep = Fix.Cents(20);

    /// <summary>
    /// Heading for the next waypoint early must not brush a tree or a wall: the body has to stay clear of
    /// blocked tiles along the whole straight line, or the unit keeps going to the centre of its current tile.
    /// </summary>
    private bool CanCutCorner(Entity u, UnitDef def, FixVec2 finalPos)
    {
        if (def.Flying) return true;
        var next = u.PathIndex + 1 < u.Path.Count ? FixVec2.TileCenter(u.Path[u.PathIndex + 1].X, u.Path[u.PathIndex + 1].Y) : finalPos;
        return SegmentClear(u.Position, next, def.Radius);
    }

    /// <summary>True when a body of this radius can slide in a straight line from a to b without touching a blocked tile.</summary>
    private bool SegmentClear(FixVec2 a, FixVec2 b, Fix radius)
    {
        var to = b - a;
        int samples = (to.Length() / CornerCheckStep).ToIntFloor() + 1;
        for (int i = 1; i <= samples; i++)
        {
            var p = a + to * Fix.Ratio(i, samples);
            if (!ClearOfBlocked(p, p.TileX, p.TileY, radius)) return false;
        }
        return true;
    }

    // Separation ----------------------------------------------------------------------------------

    private int[] _cellHead = [];
    private int[] _cellNext = [];
    private Entity?[] _cellUnits = [];

    /// <summary>Bucket grid of units per tile, rebuilt every tick, for O(n) neighbour queries.</summary>
    private void BuildSpatialIndex()
    {
        int cells = Map.Width * Map.Height;
        if (_cellHead.Length != cells) _cellHead = new int[cells];
        System.Array.Fill(_cellHead, -1);
        if (_cellNext.Length < _entities.Count) { _cellNext = new int[_entities.Count * 2]; _cellUnits = new Entity?[_entities.Count * 2]; }
        for (int i = 0; i < _entities.Count; i++)
        {
            var e = _entities[i];
            _cellUnits[i] = e;
            if (!e.Alive || e.Kind != EntityKind.Unit) continue;
            int tx = e.Position.TileX, ty = e.Position.TileY;
            if (!Map.InBounds(tx, ty)) continue;
            int c = ty * Map.Width + tx;
            _cellNext[i] = _cellHead[c];
            _cellHead[c] = i;
        }
    }

    private long[] _pushX = [];
    private long[] _pushY = [];

    /// <summary>
    /// Pushes overlapping units apart, and pushes ground units out of blocked tiles.
    /// Pushes are summed first and applied at the end: applying them pair by pair made the result
    /// depend on the scan order, which drifted crowds toward one corner of the map.
    /// </summary>
    private void SeparateUnits()
    {
        BuildSpatialIndex();
        if (_pushX.Length < _entities.Count) { _pushX = new long[_cellNext.Length]; _pushY = new long[_cellNext.Length]; }
        System.Array.Clear(_pushX, 0, _entities.Count);
        System.Array.Clear(_pushY, 0, _entities.Count);
        for (int i = 0; i < _entities.Count; i++)
        {
            var a = _entities[i];
            if (!a.Alive || a.Kind != EntityKind.Unit) continue;
            var ad = UnitDef(a);
            if (!ad.Flying && !Map.IsWalkable(a.Position.TileX, a.Position.TileY)) { Unstick(a); continue; }

            int tx = a.Position.TileX, ty = a.Position.TileY;
            for (int cy = ty - 1; cy <= ty + 1; cy++)
                for (int cx = tx - 1; cx <= tx + 1; cx++)
                {
                    if (!Map.InBounds(cx, cy)) continue;
                    for (int j = _cellHead[cy * Map.Width + cx]; j != -1; j = _cellNext[j])
                    {
                        if (j <= i) continue; // each pair once, in id order
                        var b = _cellUnits[j]!;
                        var bd = UnitDef(b);
                        if (ad.Flying != bd.Flying) continue;
                        // Friendly workers walk through each other: avoids traffic jams on busy gathering lanes.
                        // At work they stand on their own spots; only idle ones would stay stacked.
                        if (ad.CanGather && bd.CanGather && a.Owner == b.Owner && (a.Order != OrderKind.Idle || b.Order != OrderKind.Idle)) continue;
                        var minDist = ad.Radius + bd.Radius;
                        var delta = b.Position - a.Position;
                        var d2 = delta.LengthSquared();
                        if (d2 >= minDist * minDist) continue;
                        var dist = Fix.Sqrt(d2);
                        FixVec2 push;
                        if (dist.Raw < 64)
                        {
                            // Same spot: split along a direction derived from ids (deterministic).
                            push = ((a.Id + b.Id) & 1) == 0 ? new FixVec2(Fix.Cents(5), Fix.Zero) : new FixVec2(Fix.Zero, Fix.Cents(5));
                        }
                        else
                        {
                            var overlap = (minDist - dist) / 2;
                            var normal = delta * (Fix.One / dist);
                            // A sideways component lets units meeting head-on slide past each other instead of locking.
                            var side = new FixVec2(-normal.Y, normal.X);
                            push = normal * (overlap * Fix.Ratio(1, 2)) + side * (overlap * Fix.Ratio(1, 4));
                        }
                        _pushX[i] -= push.X.Raw; _pushY[i] -= push.Y.Raw;
                        _pushX[j] += push.X.Raw; _pushY[j] += push.Y.Raw;
                    }
                }
        }
        for (int i = 0; i < _entities.Count; i++)
        {
            if (_pushX[i] == 0 && _pushY[i] == 0) continue;
            var u = _entities[i];
            TryNudge(u, UnitDef(u), Fix.FromRaw(_pushX[i]), Fix.FromRaw(_pushY[i]));
        }
    }

    private void TryNudge(Entity u, UnitDef def, Fix dx, Fix dy)
    {
        var next = new FixVec2(u.Position.X + dx, u.Position.Y + dy);
        if (def.Flying || Map.IsWalkable(next.TileX, next.TileY)) u.Position = next;
    }

    /// <summary>
    /// Moves a ground unit out of a blocked tile to the nearest free tile. Nearest by distance, not
    /// by scan order: a fixed scan order pushed every stuck unit toward the same map corner.
    /// </summary>
    private void Unstick(Entity u)
    {
        int ux = u.Position.TileX, uy = u.Position.TileY;
        for (int r = 1; r <= 8; r++)
        {
            FixVec2? best = null;
            Fix bestD = Fix.MaxValue;
            for (int y = uy - r; y <= uy + r; y++)
                for (int x = ux - r; x <= ux + r; x++)
                {
                    if (!Map.IsWalkable(x, y)) continue;
                    var c = FixVec2.TileCenter(x, y);
                    var d = FixVec2.DistanceSquared(u.Position, c);
                    if (d < bestD) { bestD = d; best = c; }
                }
            if (best is { } b) { u.Position = b; return; }
        }
    }
}
