using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    /// <summary>Free space between two neighbours of a formation, on top of their radii.</summary>
    private static readonly Fix FormationGap = Fix.Cents(40);
    private const int FormationSearchRings = 6;

    /// <summary>
    /// Move, attack-move or patrol. A group does not converge on the clicked point: each unit gets its
    /// own slot of a formation centred on it, facing the way the group moves.
    /// </summary>
    private void ApplyPositional(Command cmd)
    {
        var units = OwnUnits(cmd);
        if (units.Count == 0) return;
        var theatre = TheatreOf(units[0]);
        var goal = theatre.Clamp(cmd.TargetPos);
        // One choice of Portals for the whole order, from the centre of the group (Simulation.Portals.cs); a queued order
        // chooses when it starts, unit by unit.
        RouteChoice? choice = cmd.Queued ? null : GroupRoute(units, goal);
        var route = choice?.Route;
        var slots = units.Count > 1 ? FormationSlots(theatre, units, goal, cmd.Queued, route?.Exit.Position) : [goal];
        var paces = MarchPaces(cmd, units, slots, route);
        for (int i = 0; i < units.Count; i++)
        {
            var u = units[i];
            if (TryQueue(u, cmd.Queued, new QueuedOrder(cmd.Type, 0, slots[i]))) continue;
            StartPositional(u, cmd.Type, slots[i], choice);
            if (paces != null) u.MarchSpeed = paces[i];
        }
    }

    /// <summary>Below this distance from its slot for every unit, a group order is not a march: each unit goes at its own speed.</summary>
    public const int GroupMarchMinTiles = 8;

    /// <summary>
    /// A group sent far marches as one body: each unit's pace is set so that all of them reach their slot together, which
    /// is the pace of the slowest when they start side by side. The group keeps its shape on the way and forms up on
    /// arrival. Null when the order is not a march: one unit, a short move, a patrol, a queued order, or
    /// <see cref="Command.LooseMarch"/> (a chase or a retreat).
    /// </summary>
    /// <param name="route">The Portals the group goes through: each unit's walk is to the entry, then from the exit.</param>
    private Fix[]? MarchPaces(Command cmd, List<Entity> units, FixVec2[] slots, PortalRoute? route)
    {
        if (units.Count < 2 || cmd.Queued || cmd.DefIndex == Command.LooseMarch || cmd.Type is not (CommandType.Move or CommandType.AttackMove)) return null;
        var distance = new Fix[units.Count];
        Fix longest = Fix.Zero, ticks = Fix.Zero;
        for (int i = 0; i < units.Count; i++)
        {
            distance[i] = route is { } r
                ? (r.Entry.Position - units[i].Position).Length() + (slots[i] - r.Exit.Position).Length()
                : (slots[i] - units[i].Position).Length();
            longest = Fix.Max(longest, distance[i]);
            var speed = SpeedOf(units[i], UnitDef(units[i]));
            if (speed > Fix.Zero) ticks = Fix.Max(ticks, distance[i] / speed);
        }
        if (longest < Fix.FromInt(GroupMarchMinTiles) || ticks <= Fix.Zero) return null;
        var paces = new Fix[units.Count];
        for (int i = 0; i < units.Count; i++)
        {
            // Never under a tenth of a tile per second: a unit already near its slot still gets there.
            paces[i] = Fix.Max(distance[i] / ticks, MinMarchPace);
        }
        return paces;
    }

    private static readonly Fix MinMarchPace = Fix.Ratio(1, 10 * TicksPerSecond);

    /// <summary>
    /// Rows across the direction of movement, about twice as wide as deep, short-range units in front.
    /// A slot on blocked ground moves to the nearest free slot of the same lattice. Returns one slot per
    /// unit of <paramref name="units"/>, in the same order.
    /// </summary>
    /// <param name="comingFrom">Where the group comes from when not from where it stands (the exit of its Portals): the formation faces away from it.</param>
    private FixVec2[] FormationSlots(Theatre theatre, List<Entity> units, FixVec2 goal, bool queued, FixVec2? comingFrom = null)
    {
        int n = units.Count;
        var from = new FixVec2[n];
        var centroid = FixVec2.Zero;
        Fix maxRadius = Fix.Zero;
        for (int i = 0; i < n; i++)
        {
            from[i] = PlannedPosition(units[i], queued);
            centroid += from[i];
            maxRadius = Fix.Max(maxRadius, UnitDef(units[i]).Radius);
        }
        centroid = centroid / n;
        var forward = (goal - (comingFrom ?? centroid)).Normalized();
        if (forward == FixVec2.Zero) forward = new FixVec2(Fix.Zero, Fix.One);
        var right = new FixVec2(-forward.Y, forward.X);
        var halfStep = (maxRadius * 2 + FormationGap) / 2;

        int cols = 1;
        while (cols * cols < 2 * n) cols++;
        cols = System.Math.Min(cols, n);
        int rows = (n + cols - 1) / cols;

        // Front rows first: short range, then closest to the goal. Within a row, left to right as they stand.
        var order = new int[n];
        for (int i = 0; i < n; i++) order[i] = i;
        var depth = new Fix[n];
        var side = new Fix[n];
        for (int i = 0; i < n; i++) { depth[i] = Dot(from[i] - centroid, forward); side[i] = Dot(from[i] - centroid, right); }
        System.Array.Sort(order, (a, b) =>
        {
            int c = UnitDef(units[a]).Range.CompareTo(UnitDef(units[b]).Range);
            if (c == 0) c = depth[b].CompareTo(depth[a]);
            return c != 0 ? c : units[a].Id.CompareTo(units[b].Id);
        });

        var slots = new FixVec2[n];
        var taken = new HashSet<(int, int)>(n); // looked up, never iterated: no order to keep
        for (int r = 0; r < rows; r++)
        {
            int start = r * cols, count = System.Math.Min(cols, n - start);
            System.Array.Sort(order, start, count, Comparer<int>.Create((a, b) =>
            {
                int c = side[a].CompareTo(side[b]);
                return c != 0 ? c : units[a].Id.CompareTo(units[b].Id);
            }));
            for (int c = 0; c < count; c++)
            {
                // Lattice coordinates in half steps, so even rows stay centred on the goal.
                int lateral = 2 * c - (count - 1), ahead = rows - 1 - 2 * r;
                int unit = order[start + c];
                slots[unit] = FreeSlot(theatre, goal, right, forward, halfStep, lateral, ahead, UnitDef(units[unit]).Flying, taken);
            }
        }
        return slots;
    }

    private static FixVec2 FreeSlot(Theatre theatre, FixVec2 goal, FixVec2 right, FixVec2 forward, Fix halfStep, int lateral, int ahead, bool flying, HashSet<(int, int)> taken)
    {
        for (int ring = 0; ring <= FormationSearchRings; ring++)
        {
            (int L, int A)? best = null;
            int bestD = int.MaxValue;
            for (int dj = -ring; dj <= ring; dj++)
                for (int di = -ring; di <= ring; di++)
                {
                    if (System.Math.Max(System.Math.Abs(di), System.Math.Abs(dj)) != ring) continue;
                    var cell = (lateral + 2 * di, ahead + 2 * dj);
                    int d = di * di + dj * dj;
                    if (d >= bestD || taken.Contains(cell)) continue;
                    if (!SlotUsable(theatre, goal, SlotAt(goal, right, forward, halfStep, cell.Item1, cell.Item2), flying)) continue;
                    best = cell; bestD = d;
                }
            if (best is { } found)
            {
                taken.Add(found);
                return SlotAt(goal, right, forward, halfStep, found.L, found.A);
            }
        }
        return goal;
    }

    private static FixVec2 SlotAt(FixVec2 goal, FixVec2 right, FixVec2 forward, Fix halfStep, int lateral, int ahead) =>
        goal + right * (halfStep * lateral) + forward * (halfStep * ahead);

    /// <summary>
    /// On the map, on free ground, and in a straight line of free ground from the goal: a slot across
    /// a river or a wall is walkable but would split the group around the obstacle.
    /// </summary>
    private static bool SlotUsable(Theatre theatre, FixVec2 goal, FixVec2 p, bool flying)
    {
        if (p != theatre.Clamp(p)) return false;
        if (flying) return true;
        var map = theatre.Map;
        if (!map.IsWalkable(p.TileX, p.TileY)) return false;
        // A goal on blocked ground (a click on a building) has no line to check from.
        if (!map.IsWalkable(goal.TileX, goal.TileY)) return true;
        var delta = p - goal;
        int steps = System.Math.Max(1, (delta.Length() * 2).ToIntFloor() + 1);
        for (int i = 0; i <= steps; i++)
        {
            var q = goal + delta * Fix.Ratio(i, steps);
            if (!map.IsWalkable(q.TileX, q.TileY)) return false;
        }
        return true;
    }

    /// <summary>Where the unit will be when this order starts: the end of its queue for a shift-order.</summary>
    private static FixVec2 PlannedPosition(Entity u, bool queued)
    {
        if (!queued) return u.Position;
        if (u.OrderQueue.Count > 0) return u.OrderQueue[^1].TargetPos;
        return u.Order is OrderKind.Move or OrderKind.AttackMove ? u.TargetPos : u.Position;
    }

    private static Fix Dot(FixVec2 a, FixVec2 b) => a.X * b.X + a.Y * b.Y;
}
