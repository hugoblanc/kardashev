using System.Collections.Generic;
using Kardashev.Sim.Core;

namespace Kardashev.Sim.World;

/// <summary>
/// The start kit: the metal and wood every player finds around its headquarters. The seed draws one kit per match (where
/// the metal lies, the shape and distance of the woods, sometimes a third vein of metal), and every seat gets that same kit,
/// mirrored toward the map centre: starts differ from one match to the next, never between the players of one match.
/// Offsets are in the frame of a start whose map centre lies toward (+1, +1), see <see cref="KitMirror"/>.
/// </summary>
internal static partial class MapGenerator
{
    /// <summary>The kit's four directions: the two flanks (along x and along y), toward the map centre, and away from it.</summary>
    internal enum KitSide { FlankX, FlankY, Front, Back }

    internal enum ForestShape { Grove, Wood, Edge }

    internal sealed record KitForest(KitSide Side, ForestShape Shape, int Distance);

    internal sealed record StartKit(KitSide MainOre, KitSide SecondOre, KitForest[] Forests, bool Vein, List<(string Key, int Ox, int Oy)> Nodes);

    /// <summary>No kit tile lies within this many tiles of the start on both axes: room for the first buildings around the HQ.</summary>
    internal const int KitInner = 6;

    private static readonly KitSide[] MainOreSides = [KitSide.FlankX, KitSide.FlankY, KitSide.Back];

    internal static StartKit BuildStartKit(DetRandom rng)
    {
        var mainOre = MainOreSides[rng.Next(MainOreSides.Length)];
        // The second ore never lies behind: there is no room for it between the base and the map edge.
        var secondChoices = new List<KitSide>();
        foreach (var side in new[] { KitSide.FlankX, KitSide.FlankY, KitSide.Front })
            if (side != mainOre) secondChoices.Add(side);
        var secondOre = secondChoices[rng.Next(secondChoices.Count)];
        bool vein = secondOre != KitSide.Front && rng.Next(3) == 0;

        var ore = new List<(int X, int Y)>();
        Ore(ore, mainOre, mainOre == KitSide.Back ? 12 : 10, 6);
        Ore(ore, secondOre, secondOre == KitSide.Front ? 17 : 15, 5);
        if (vein) Ore(ore, KitSide.Front, 19, 3);

        var forests = new List<KitForest>();
        foreach (var side in new[] { KitSide.FlankX, KitSide.FlankY, KitSide.Front, KitSide.Back })
        {
            if (side == mainOre || side == secondOre) continue;
            var shape = (ForestShape)rng.Next(3);
            bool far = side != KitSide.Back && rng.Chance(50);
            int distance = side switch { KitSide.Back => 12, KitSide.Front => far ? 14 : 10, _ => far ? 12 : 9 };
            forests.Add(new KitForest(side, shape, distance));
        }

        var nodes = new List<(string, int, int)>();
        // One flag per tile of the start zone's square: two pieces never put two deposits on one tile.
        const int side2 = 2 * ClearRadius + 1;
        var used = new bool[side2 * side2];
        bool Take((int X, int Y) t)
        {
            if (!Allowed(t)) return false;
            int i = (t.Y + ClearRadius) * side2 + t.X + ClearRadius;
            if (used[i]) return false;
            return used[i] = true;
        }
        foreach (var t in ore)
            if (Take(t)) nodes.Add(("ore", t.X, t.Y));
        foreach (var f in forests)
            foreach (var t in Forest(rng, f))
                if (!NextToOre(ore, t) && Take(t)) nodes.Add(("forest", t.X, t.Y));
        return new StartKit(mainOre, secondOre, forests.ToArray(), vein, nodes);
    }

    private static bool Allowed((int X, int Y) t) =>
        System.Math.Max(System.Math.Abs(t.X), System.Math.Abs(t.Y)) >= KitInner && t.X * t.X + t.Y * t.Y < ClearRadius * ClearRadius;

    /// <summary>Trees keep a free tile around every deposit, so the workers can reach it from all sides.</summary>
    private static bool NextToOre(List<(int X, int Y)> ore, (int X, int Y) t)
    {
        foreach (var o in ore)
            if (System.Math.Abs(o.X - t.X) <= 1 && System.Math.Abs(o.Y - t.Y) <= 1) return true;
        return false;
    }

    /// <summary>The point <paramref name="distance"/> tiles out on that side (the flanks run one tile off the axis, beside the HQ).</summary>
    private static (int X, int Y) Anchor(KitSide side, int distance) => side switch
    {
        KitSide.FlankX => (distance, -1),
        KitSide.FlankY => (-1, distance),
        KitSide.Front => (distance * 7 / 10, distance * 7 / 10),
        _ => (-(distance * 7 / 10), -(distance * 7 / 10)),
    };

    private static (int X, int Y) Direction(KitSide side) => side switch
    {
        KitSide.FlankX => (1, 0),
        KitSide.FlankY => (0, 1),
        KitSide.Front => (1, 1),
        _ => (-1, -1),
    };

    /// <summary>A block of deposits three wide, laid across the side's direction.</summary>
    private static void Ore(List<(int X, int Y)> ore, KitSide side, int distance, int count)
    {
        var (ax, ay) = Anchor(side, distance);
        for (int i = 0; i < count; i++)
            ore.Add(side == KitSide.FlankY ? (ax - 1 + i / 3, ay - 1 + i % 3) : (ax - 1 + i % 3, ay - 1 + i / 3));
    }

    /// <summary>
    /// A grove (dense, round), a wood (wider and sparse, the workers walk in) or an edge (a strip two tiles deep and eleven
    /// long, across the side's direction), around the side's anchor point. Some 20 trees each.
    /// </summary>
    private static List<(int X, int Y)> Forest(DetRandom rng, KitForest f)
    {
        var (ax, ay) = Anchor(f.Side, f.Distance);
        var (dx, dy) = Direction(f.Side);
        int norm2 = dx * dx + dy * dy;
        var trees = new List<(int, int)>();
        for (int vy = -7; vy <= 7; vy++)
            for (int vx = -7; vx <= 7; vx++)
            {
                int along = vx * dx + vy * dy, across = vx * dy - vy * dx;
                (bool inside, int percent) = f.Shape switch
                {
                    ForestShape.Grove => (vx * vx + vy * vy <= 7, 85),
                    ForestShape.Wood => (vx * vx + vy * vy <= 14, 45),
                    _ => (along >= 0 && along <= norm2 && across * across <= 25 * norm2, 85),
                };
                if (inside && rng.Chance(percent)) trees.Add((ax + vx, ay + vy));
            }
        return trees;
    }
}
