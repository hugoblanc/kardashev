using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// Sandbox matches for balance benches and scenario tests: an open grass map, one headquarters
/// per player in its own corner, and direct spawning. Never used in a real match: spawning
/// bypasses costs and commands, so a lockstep peer could not reproduce it from the command log.
/// </summary>
public sealed partial class Simulation
{
    public static Simulation CreateSandbox(int playerCount = 2, int mapSize = 64, GameContent? content = null, ulong seed = 1)
    {
        content ??= GameContent.CreateDefault();
        var players = new System.Collections.Generic.List<PlayerSetup>();
        for (int p = 0; p < playerCount; p++) players.Add(new PlayerSetup("sandbox", p));
        var setup = new MatchSetup { Seed = seed, MapSize = mapSize, Players = players };
        var sim = new Simulation(content, setup, OpenMap(mapSize, mapSize), new DetRandom(seed)) { IsSandbox = true };
        var hqDef = content.Buildings["hq"];
        (int X, int Y)[] corners = [(2, 2), (mapSize - 2 - hqDef.Size, mapSize - 2 - hqDef.Size), (mapSize - 2 - hqDef.Size, 2), (2, mapSize - 2 - hqDef.Size)];
        for (int p = 0; p < playerCount; p++)
        {
            var ps = new PlayerState(p, "sandbox", p); // no nation: no bonus on either side
            sim.InitPlayerSystems(ps);
            sim._players.Add(ps);
            sim.SpawnBuilding(hqDef.Index, p, corners[p % 4].X, corners[p % 4].Y, complete: true, Ground);
        }
        sim.RecomputePlayerStats();
        return sim;
    }

    /// <summary>Grass inside a rock border, so units never walk off the edge.</summary>
    private static Map OpenMap(int width, int height)
    {
        var map = new Map(width, height);
        for (int x = 0; x < width; x++) { map.SetTerrain(x, 0, Terrain.Rock); map.SetTerrain(x, height - 1, Terrain.Rock); }
        for (int y = 0; y < height; y++) { map.SetTerrain(0, y, Terrain.Rock); map.SetTerrain(width - 1, y, Terrain.Rock); }
        return map;
    }

    /// <summary>
    /// Sandbox only: adds an empty test theatre (open grass map, the headquarters as its anchor) and returns
    /// its index. Lets tests and benches check that several maps live side by side before age 2 content exists.
    /// </summary>
    public int SandboxAddTheatre(int width, int height)
    {
        RequireSandbox();
        var def = new TheatreDef { Key = $"test{_theatres.Count}", Name = "Théâtre de test", Age = 1, AnchorBuilding = "hq" };
        var theatre = AddTheatre(def, OpenMap(width, height));
        RecomputePlayerStats();
        return theatre.Index;
    }

    /// <summary>True only for <see cref="CreateSandbox"/>: the Sandbox* helpers refuse to touch a real match.</summary>
    public bool IsSandbox { get; private init; }

    private void RequireSandbox()
    {
        if (!IsSandbox) throw new System.InvalidOperationException("Sandbox helpers are for benches and tests only, never a real match.");
    }

    /// <summary>Sandbox only: spawns a unit at a position, outside the rules.</summary>
    public Entity SandboxSpawnUnit(string key, int owner, FixVec2 position, int theatre = Ground)
    {
        RequireSandbox();
        return SpawnUnit(Content.Units.IndexOf(key), owner, position, theatre);
    }

    /// <summary>Sandbox only: spawns a completed building, outside the rules. Returns null when the tiles are taken.</summary>
    public Entity? SandboxSpawnBuilding(string key, int owner, int tileX, int tileY, int theatre = Ground)
    {
        RequireSandbox();
        var def = Content.Buildings[key];
        return CanPlaceBuilding(theatre, def.Index, tileX, tileY) ? SpawnBuilding(def.Index, owner, tileX, tileY, complete: true, theatre) : null;
    }

    /// <summary>Sandbox only: spawns a resource node, outside the rules. Returns null when the tile is taken.</summary>
    public Entity? SandboxSpawnNode(string key, int tileX, int tileY, int theatre = Ground)
    {
        RequireSandbox();
        return _theatres[theatre].Map.IsWalkable(tileX, tileY) ? SpawnNode(Content.Nodes.IndexOf(key), tileX, tileY, theatre) : null;
    }
}
