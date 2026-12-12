using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    /// <summary>Diagnostics only: path searches and A* nodes expanded since the start (not part of the state).</summary>
    public (long Searches, long Expanded) PathStats
    {
        get
        {
            long searches = 0, expanded = 0;
            foreach (var t in _theatres) { searches += t.Pathfinder.Searches; expanded += t.Pathfinder.Expanded; }
            return (searches, expanded);
        }
    }

    private void RequestPath(Entity u, FixVec2 goal, int ignoreOccupant)
    {
        u.Path.Clear();
        u.PathIndex = 0;
        if (UnitDef(u).Flying) return; // flyers go straight
        var path = TheatreOf(u).Pathfinder.FindPath(u.Position.TileX, u.Position.TileY, goal.TileX, goal.TileY, ignoreOccupant, u.Owner);
        u.Path.AddRange(path);
    }

    /// <summary>
    /// Moves the unit one tick along its path, then straight to <paramref name="finalPos"/>.
    /// Returns true once the unit has arrived (or cannot get closer).
    /// </summary>
    private bool FollowPath(Entity u, UnitDef def, FixVec2 finalPos)
    {
        var map = MapOf(u);
        FixVec2 waypoint;
        bool last;
        if (def.Flying || u.PathIndex >= u.Path.Count)
        {
            waypoint = finalPos;
            last = true;
            // The final straight segment must stay on walkable ground.
            if (!def.Flying && !map.CanStand(finalPos.TileX, finalPos.TileY, u.Owner) && u.Path.Count > 0)
                return true;
            // Never straight through a wall: pushed out of it, the unit would land on the far side.
            if (!def.Flying && map.HasFortifications && CrossesWall(map, u.Position, finalPos, u.Owner)) return true;
        }
        else
        {
            var (tx, ty) = u.Path[u.PathIndex];
            if (!map.CanStand(tx, ty, u.Owner) && (map.GetOccupant(tx, ty) == 0 || map.GetOccupant(tx, ty) != u.TargetId))
            {
                // Something was built on the path: recompute. The target's footprint is crossed only when the
                // goal lies inside it, never on the way to a work spot beside it (a lumberjack would cut through his tree).
                int ignore = map.InBounds(finalPos.TileX, finalPos.TileY) && map.GetOccupant(finalPos.TileX, finalPos.TileY) == u.TargetId ? u.TargetId : 0;
                if (u.RepathCooldown == 0) { RequestPath(u, finalPos, ignore); u.RepathCooldown = 10; }
                return false;
            }
            waypoint = FixVec2.TileCenter(tx, ty);
            last = false;
        }

        var delta = waypoint - u.Position;
        var dist = delta.Length();
        var speed = SpeedOf(u, def);
        // A group march sets the pace of the walk only: a unit that meets an enemy fights at its own speed.
        if (u.MarchSpeed > Fix.Zero && u.TargetId == 0 && u.Order is OrderKind.Move or OrderKind.AttackMove) speed = Fix.Min(speed, u.MarchSpeed);
        int climb = ClimbPercent(u, def, waypoint);
        if (climb != 100) speed = speed * climb / 100;
        if (dist <= speed)
        {
            u.Position = waypoint;
            if (last) return true;
            u.PathIndex++;
            if (u.PathIndex >= u.Path.Count && (!map.CanStand(finalPos.TileX, finalPos.TileY, u.Owner) && !def.Flying))
                return true;
            return false;
        }
        if (!last && dist <= WaypointSlack + def.Radius && CanCutCorner(u, def, finalPos))
        {
            // Close enough to an intermediate waypoint: in a crowd, neighbours push a unit around
            // the exact tile centre and it would never reach it, jamming the whole column.
            // Move on toward the next one in the same tick, so skipping a waypoint costs no time.
            u.PathIndex++;
            if (u.PathIndex >= u.Path.Count && !map.CanStand(finalPos.TileX, finalPos.TileY, u.Owner) && !def.Flying) return true;
            return FollowPath(u, def, finalPos);
        }
        var step = delta * (speed / dist);
        u.Position += step;
        u.Facing = step.Normalized();
        return last && dist <= ArrivalEpsilon;
    }

    /// <summary>
    /// Tiles per tick of a unit where it stands: its def's, plus <see cref="UnitDef.FastNearHubPercent"/> within
    /// <see cref="UnitDef.FastNearHubTiles"/> of its map's centre, measured in whole tiles squared (no square root); only
    /// <see cref="GameContent.NebulaSpeedPercent"/> of that on a tile of a nebula (the galaxy, lot 3 of plan-technique-age4.md).
    /// </summary>
    public Fix SpeedOf(Entity u, UnitDef def)
    {
        var speed = def.Speed;
        var theatre = TheatreOf(u);
        if (def.FastNearHubTiles > 0)
        {
            var hub = theatre.Hub;
            int dx = u.Position.TileX - hub.X, dy = u.Position.TileY - hub.Y;
            if (dx * dx + dy * dy <= def.FastNearHubTiles * def.FastNearHubTiles) speed = def.Speed * (100 + def.FastNearHubPercent) / 100;
        }
        if (theatre.Map.IsSlow(u.Position.TileX, u.Position.TileY)) speed = speed * Content.NebulaSpeedPercent / 100;
        int ground = GroundSpeedPercent(u, def);
        return ground == 100 ? speed : speed * ground / 100;
    }

    private static readonly Fix CornerCheckStep = Fix.Cents(20);

    /// <summary>The straight line from a to b passes over a wall or gate the player cannot stand on.</summary>
    private static bool CrossesWall(Map map, FixVec2 a, FixVec2 b, int player)
    {
        var to = b - a;
        int samples = (to.Length() / CornerCheckStep).ToIntFloor() + 1;
        for (int i = 1; i <= samples; i++)
        {
            var p = a + to * Fix.Ratio(i, samples);
            if (map.IsFortification(p.TileX, p.TileY) && !map.CanStand(p.TileX, p.TileY, player)) return true;
        }
        return false;
    }

    /// <summary>
    /// Heading for the next waypoint early must not brush a tree or a wall: the body has to stay clear of
    /// blocked tiles along the whole straight line, or the unit keeps going to the centre of its current tile.
    /// </summary>
    private bool CanCutCorner(Entity u, UnitDef def, FixVec2 finalPos)
    {
        if (def.Flying) return true;
        var next = u.PathIndex + 1 < u.Path.Count ? FixVec2.TileCenter(u.Path[u.PathIndex + 1].X, u.Path[u.PathIndex + 1].Y) : finalPos;
        return SegmentClear(MapOf(u), u.Position, next, def.Radius);
    }

    /// <summary>True when a body of this radius can slide in a straight line from a to b without touching a blocked tile.</summary>
    private static bool SegmentClear(Map map, FixVec2 a, FixVec2 b, Fix radius)
    {
        var to = b - a;
        int samples = (to.Length() / CornerCheckStep).ToIntFloor() + 1;
        for (int i = 1; i <= samples; i++)
        {
            var p = a + to * Fix.Ratio(i, samples);
            if (!ClearOfBlocked(map, p, p.TileX, p.TileY, radius)) return false;
        }
        return true;
    }

    // Separation ----------------------------------------------------------------------------------

    private int[] _cellNext = [];
    private Entity?[] _cellUnits = [];

    /// <summary>
    /// Bucket grid of units per tile, one per theatre, rebuilt every tick, for O(n) neighbour queries.
    /// The chains run through one shared array indexed like the entity list: a unit is in its theatre's chain only.
    /// Only valid until the entity list changes (a spawn, CleanupDead): build it right before reading it, as SeparateUnits does.
    /// </summary>
    private void BuildSpatialIndex()
    {
        foreach (var t in _theatres)
        {
            int cells = t.Map.Width * t.Map.Height;
            if (t.CellHead.Length != cells) t.CellHead = new int[cells];
            System.Array.Fill(t.CellHead, -1);
        }
        if (_cellNext.Length < _entities.Count) { _cellNext = new int[_entities.Count * 2]; _cellUnits = new Entity?[_entities.Count * 2]; }
        for (int i = 0; i < _entities.Count; i++)
        {
            var e = _entities[i];
            _cellUnits[i] = e;
            if (!e.Alive || e.Kind != EntityKind.Unit) continue;
            int tx = e.Position.TileX, ty = e.Position.TileY;
            var theatre = _theatres[e.Theatre];
            if (!theatre.Map.InBounds(tx, ty)) continue;
            int c = ty * theatre.Map.Width + tx;
            _cellNext[i] = theatre.CellHead[c];
            theatre.CellHead[c] = i;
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
            var map = MapOf(a);
            var cellHead = TheatreOf(a).CellHead;
            if (!ad.Flying && !map.CanStand(a.Position.TileX, a.Position.TileY, a.Owner)) { Unstick(a); continue; }

            int tx = a.Position.TileX, ty = a.Position.TileY;
            for (int cy = ty - 1; cy <= ty + 1; cy++)
                for (int cx = tx - 1; cx <= tx + 1; cx++)
                {
                    if (!map.InBounds(cx, cy)) continue;
                    for (int j = cellHead[cy * map.Width + cx]; j != -1; j = _cellNext[j])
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
            // Standing its ground, a unit is an anchor: the crowd flows around it instead of shoving it off its spot.
            if (u.Stance == UnitStance.StandGround && (u.Order == OrderKind.Idle || u.Order == OrderKind.Attack && u.AutoEngaged)) continue;
            TryNudge(u, UnitDef(u), Fix.FromRaw(_pushX[i]), Fix.FromRaw(_pushY[i]));
        }
    }

    private void TryNudge(Entity u, UnitDef def, Fix dx, Fix dy)
    {
        var next = new FixVec2(u.Position.X + dx, u.Position.Y + dy);
        if (def.Flying || MapOf(u).CanStand(next.TileX, next.TileY, u.Owner)) u.Position = next;
    }

    /// <summary>
    /// Moves a ground unit out of a blocked tile to the nearest free tile. Nearest by distance, not
    /// by scan order: a fixed scan order pushed every stuck unit toward the same map corner.
    /// </summary>
    private const int UnstickRings = 8;

    /// <returns>False when no free tile lies within <see cref="UnstickRings"/> tiles: the unit stays where it is.</returns>
    private bool Unstick(Entity u)
    {
        int ux = u.Position.TileX, uy = u.Position.TileY;
        var map = MapOf(u);
        for (int r = 1; r <= UnstickRings; r++)
        {
            FixVec2? best = null;
            Fix bestD = Fix.MaxValue;
            for (int y = uy - r; y <= uy + r; y++)
                for (int x = ux - r; x <= ux + r; x++)
                {
                    if (!map.IsWalkable(x, y)) continue;
                    var c = FixVec2.TileCenter(x, y);
                    var d = FixVec2.DistanceSquared(u.Position, c);
                    if (d < bestD) { bestD = d; best = c; }
                }
            if (best is { } b) { u.Position = b; return true; }
        }
        return false;
    }
}
