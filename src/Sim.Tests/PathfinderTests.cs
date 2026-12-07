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
}
