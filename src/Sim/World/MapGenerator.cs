using System.Collections.Generic;
using Kardashev.Sim.Core;

namespace Kardashev.Sim.World;

/// <summary>
/// Deterministic map generation. Every player gets the same start kit (resources at the same
/// relative offsets, mirrored toward the map centre), so starts are fair by construction;
/// random terrain only fills the space between bases.
/// </summary>
internal static class MapGenerator
{
    public const int StartInset = 14;
    // Covers the whole start kit, so terrain never eats a resource of one player only.
    private const int ClearRadius = 22;

    public sealed record NodePlacement(string NodeKey, int X, int Y);

    public sealed record Result(Map Map, List<(int X, int Y)> Starts, List<NodePlacement> Nodes);

    public static Result Generate(int size, int playerCount, DetRandom rng)
    {
        var map = new Map(size, size);
        var starts = StartPositions(size, playerCount);
        var nodes = new List<NodePlacement>();
        var taken = new bool[size * size];

        // 1. Terrain blobs (lakes and rocky ridges) away from bases.
        int blobs = size * size / 900;
        for (int i = 0; i < blobs; i++)
        {
            var terrain = rng.Chance(55) ? Terrain.Water : Terrain.Rock;
            int cx = rng.Range(4, size - 4), cy = rng.Range(4, size - 4);
            int radius = rng.Range(2, 5);
            PaintBlob(map, rng, cx, cy, radius, terrain, starts);
        }
        // Map border is rock, so units never walk off the edge.
        for (int i = 0; i < size; i++)
        {
            map.SetTerrain(i, 0, Terrain.Rock); map.SetTerrain(i, size - 1, Terrain.Rock);
            map.SetTerrain(0, i, Terrain.Rock); map.SetTerrain(size - 1, i, Terrain.Rock);
        }

        // 2. Identical start kit for each player, mirrored toward the centre.
        var kit = BuildStartKit(rng);
        foreach (var (sx, sy) in starts)
        {
            int dirX = sx < size / 2 ? 1 : -1;
            int dirY = sy < size / 2 ? 1 : -1;
            foreach (var (key, ox, oy) in kit)
                TryPlace(map, nodes, taken, key, sx + ox * dirX, sy + oy * dirY);
        }

        // 3. Contested resources in the open field.
        int fields = size / 12;
        for (int i = 0; i < fields; i++)
        {
            int cx = rng.Range(8, size - 8), cy = rng.Range(8, size - 8);
            if (NearAnyStart(starts, cx, cy, ClearRadius + 4)) continue;
            bool forest = rng.Chance(60);
            int count = forest ? rng.Range(10, 22) : rng.Range(4, 8);
            for (int k = 0; k < count; k++)
                TryPlace(map, nodes, taken, forest ? "forest" : "ore", cx + rng.Range(-3, 4), cy + rng.Range(-3, 4));
        }

        return new Result(map, starts, nodes);
    }

    private static List<(int, int)> StartPositions(int size, int playerCount)
    {
        int a = StartInset, b = size - 1 - StartInset;
        var corners = new List<(int, int)> { (a, a), (b, b), (b, a), (a, b) };
        return corners.GetRange(0, System.Math.Min(playerCount, 4));
    }

    /// <summary>Offsets relative to the HQ corner, expressed for a player whose centre direction is (+1, +1).</summary>
    private static List<(string Key, int Ox, int Oy)> BuildStartKit(DetRandom rng)
    {
        var kit = new List<(string, int, int)>();
        // Ore cluster beside the base.
        for (int i = 0; i < 6; i++) kit.Add(("ore", 9 + i % 3, -2 + i / 3));
        // Two forest groves.
        for (int i = 0; i < 26; i++) kit.Add(("forest", -3 + rng.Range(0, 6), 8 + rng.Range(0, 5)));
        for (int i = 0; i < 20; i++) kit.Add(("forest", 10 + rng.Range(0, 5), 9 + rng.Range(0, 5)));
        // Second ore patch, further out.
        for (int i = 0; i < 5; i++) kit.Add(("ore", -4 + i % 3, 14 + i / 3));
        return kit;
    }

    private static void TryPlace(Map map, List<NodePlacement> nodes, bool[] taken, string key, int x, int y)
    {
        if (x < 1 || y < 1 || x >= map.Width - 1 || y >= map.Height - 1) return;
        int i = y * map.Width + x;
        if (taken[i] || map.GetTerrain(x, y) != Terrain.Grass) return;
        taken[i] = true;
        nodes.Add(new NodePlacement(key, x, y));
    }

    private static void PaintBlob(Map map, DetRandom rng, int cx, int cy, int radius, Terrain terrain, List<(int X, int Y)> starts)
    {
        for (int y = cy - radius - 1; y <= cy + radius + 1; y++)
            for (int x = cx - radius - 1; x <= cx + radius + 1; x++)
            {
                if (!map.InBounds(x, y)) continue;
                int dx = x - cx, dy = y - cy;
                int jitter = rng.Range(-1, 2);
                if (dx * dx + dy * dy > (radius + jitter) * (radius + jitter)) continue;
                if (NearAnyStart(starts, x, y, ClearRadius)) continue;
                map.SetTerrain(x, y, terrain);
            }
    }

    private static bool NearAnyStart(List<(int X, int Y)> starts, int x, int y, int radius)
    {
        foreach (var (sx, sy) in starts)
            if ((x - sx) * (x - sx) + (y - sy) * (y - sy) <= radius * radius) return true;
        return false;
    }
}
