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
        var map = new Map(mapSize, mapSize);
        for (int i = 0; i < mapSize; i++)
        {
            map.SetTerrain(i, 0, Terrain.Rock); map.SetTerrain(i, mapSize - 1, Terrain.Rock);
            map.SetTerrain(0, i, Terrain.Rock); map.SetTerrain(mapSize - 1, i, Terrain.Rock);
        }
        var sim = new Simulation(content, setup, map, new DetRandom(seed)) { IsSandbox = true };
        var hqDef = content.Buildings["hq"];
        (int X, int Y)[] corners = [(2, 2), (mapSize - 2 - hqDef.Size, mapSize - 2 - hqDef.Size), (mapSize - 2 - hqDef.Size, 2), (2, mapSize - 2 - hqDef.Size)];
        for (int p = 0; p < playerCount; p++)
        {
            var ps = new PlayerState(p, "sandbox", p); // no nation: no bonus on either side
            sim.InitPlayerSystems(ps);
            sim._players.Add(ps);
            sim.SpawnBuilding(hqDef.Index, p, corners[p % 4].X, corners[p % 4].Y, complete: true);
        }
        sim.RecomputePlayerStats();
        return sim;
    }

    /// <summary>True only for <see cref="CreateSandbox"/>: the Sandbox* helpers refuse to touch a real match.</summary>
    public bool IsSandbox { get; private init; }

    private void RequireSandbox()
    {
        if (!IsSandbox) throw new System.InvalidOperationException("Sandbox helpers are for benches and tests only, never a real match.");
    }

    /// <summary>Sandbox only: spawns a unit at a position, outside the rules.</summary>
    public Entity SandboxSpawnUnit(string key, int owner, FixVec2 position)
    {
        RequireSandbox();
        return SpawnUnit(Content.Units.IndexOf(key), owner, position);
    }

    /// <summary>Sandbox only: spawns a completed building, outside the rules. Returns null when the tiles are taken.</summary>
    public Entity? SandboxSpawnBuilding(string key, int owner, int tileX, int tileY)
    {
        RequireSandbox();
        var def = Content.Buildings[key];
        return Map.CanPlace(tileX, tileY, def.Size) ? SpawnBuilding(def.Index, owner, tileX, tileY, complete: true) : null;
    }

    /// <summary>Sandbox only: sets a player's stock, for economy scenarios.</summary>
    public void SandboxSetResources(int player, int food, int materials, int credits)
    {
        RequireSandbox();
        var p = _players[player];
        p.Food = Fix.FromInt(food); p.Materials = Fix.FromInt(materials); p.Credits = Fix.FromInt(credits);
    }
}
