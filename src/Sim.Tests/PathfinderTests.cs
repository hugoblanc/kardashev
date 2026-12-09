using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

public class PathfinderTests
{
    [Fact]
    public void Goes_around_a_wall()
    {
        var map = new Map(20, 20);
        for (int y = 0; y < 15; y++) map.SetTerrain(10, y, Terrain.Rock);
        var path = new Pathfinder(map).FindPath(2, 2, 18, 2);
        Assert.Equal((18, 2), path[^1]);
        Assert.DoesNotContain(path, p => map.GetTerrain(p.X, p.Y) != Terrain.Grass);
        Assert.Contains(path, p => p.Y >= 15);
    }

    [Fact]
    public void Unreachable_goal_returns_path_to_closest_tile()
    {
        var map = new Map(20, 20);
        for (int y = 0; y < 20; y++) map.SetTerrain(10, y, Terrain.Water);
        var path = new Pathfinder(map).FindPath(2, 5, 18, 5);
        Assert.NotEmpty(path);
        Assert.Equal(9, path[^1].X);
    }

    /// <summary>
    /// A deposit walled in by buildings (lot 10): the search toward it no longer floods the whole map budget to learn it
    /// is out of reach, but still ends on the closest tile; once a building falls and opens the wall, the full search
    /// runs again and reaches it. The map is 100 x 100, so a full search would expand 8,000 tiles.
    /// </summary>
    [Fact]
    public void A_walled_in_goal_costs_a_small_search_until_the_wall_opens()
    {
        var map = new Map(100, 100);
        const int wall = 7;
        // A ring of occupied tiles (a different building on each) around (50, 50).
        for (int i = -2; i <= 2; i++)
        {
            map.SetOccupant(50 + i, 48, wall + 1 + i + 2);
            map.SetOccupant(50 + i, 52, wall + 10 + i + 2);
            map.SetOccupant(48, 50 + i, wall + 20 + i + 2);
            map.SetOccupant(52, 50 + i, wall + 30 + i + 2);
        }
        var pathfinder = new Pathfinder(map);
        var path = pathfinder.FindPath(10, 50, 50, 50);
        Assert.True(pathfinder.Expanded <= Pathfinder.UnreachableBudget, $"{pathfinder.Expanded} tiles expanded");
        Assert.Equal((47, 50), path[^1]);

        // The node in the middle, with its own id ignored: still walled in.
        map.SetOccupant(50, 50, 99);
        long before = pathfinder.Expanded;
        Assert.NotEqual((50, 50), pathfinder.FindPath(10, 50, 50, 50, ignoreOccupant: 99)[^1]);
        Assert.True(pathfinder.Expanded - before <= Pathfinder.UnreachableBudget);

        // A rock wall makes the way a long detour, so that the search goes past the budget where it reads the regions;
        // the goal stays walled in. Then one building of the ring falls (an occupant, as in a match, not the terrain):
        // the regions must be rebuilt for the search to reach the node.
        for (int y = 0; y < 98; y++) map.SetTerrain(30, y, Terrain.Rock);
        Assert.NotEqual((50, 50), pathfinder.FindPath(10, 50, 50, 50, ignoreOccupant: 99)[^1]);
        map.SetOccupant(48, 50, 0);
        before = pathfinder.Expanded;
        Assert.Equal((50, 50), pathfinder.FindPath(10, 50, 50, 50, ignoreOccupant: 99)[^1]);
        Assert.True(pathfinder.Expanded - before > Pathfinder.UnreachableBudget, $"{pathfinder.Expanded - before} tiles expanded");
    }

    /// <summary>A goal across water that a longer way reaches is not cut short: only goals out of reach for good are.</summary>
    [Fact]
    public void A_goal_reached_the_long_way_still_gets_the_full_search()
    {
        var map = new Map(100, 100);
        for (int y = 0; y < 99; y++) map.SetTerrain(50, y, Terrain.Water);
        var path = new Pathfinder(map).FindPath(45, 2, 55, 2);
        Assert.Equal((55, 2), path[^1]);
    }

    /// <summary>The pathfinder looks for the tiles of a target within this reach of the goal: no building may be larger.</summary>
    [Fact]
    public void Every_footprint_fits_the_pathfinder_reach()
    {
        foreach (var def in Kardashev.Sim.Content.GameContent.CreateDefault().Buildings.All)
            Assert.True(def.Size <= Pathfinder.MaxFootprint + 1, def.Key);
    }
}
