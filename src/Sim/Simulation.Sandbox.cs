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
    /// <param name="teams">Team of each player; by default each player alone in its own.</param>
    public static Simulation CreateSandbox(int playerCount = 2, int mapSize = 64, GameContent? content = null, ulong seed = 1, int[]? teams = null)
    {
        content ??= GameContent.CreateDefault();
        var players = new System.Collections.Generic.List<PlayerSetup>();
        for (int p = 0; p < playerCount; p++) players.Add(new PlayerSetup("sandbox", teams?[p] ?? p));
        var setup = new MatchSetup { Seed = seed, MapSize = mapSize, Players = players };
        var sim = new Simulation(content, setup, OpenMap(mapSize, mapSize), new DetRandom(seed)) { IsSandbox = true };
        var hqDef = content.Buildings["hq"];
        int far = mapSize - 2 - hqDef.Size, mid = (mapSize - hqDef.Size) / 2;
        // The four corners, then the middle of each edge: up to eight headquarters that never overlap.
        (int X, int Y)[] corners = [(2, 2), (far, far), (far, 2), (2, far), (mid, 2), (mid, far), (2, mid), (far, mid)];
        for (int p = 0; p < playerCount; p++)
        {
            var ps = new PlayerState(p, "sandbox", teams?[p] ?? p); // no nation: no bonus on either side
            sim.InitPlayerSystems(ps);
            sim._players.Add(ps);
            sim.SpawnBuilding(hqDef.Index, p, corners[p % corners.Length].X, corners[p % corners.Length].Y, complete: true, Ground);
            sim._groundStarts.Add(corners[p % corners.Length]);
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

    /// <summary>Sandbox only: a neutral objective of this kind centred on the tile (x, y) of the Earth (M18).</summary>
    public Objective SandboxAddObjective(ObjectiveKind kind, int x, int y)
    {
        RequireSandbox();
        AddObjectives([new ObjectiveSite(kind, x, y, 0)]);
        return _objectives[^1];
    }

    /// <summary>
    /// Sandbox only: adds an empty test theatre (open grass map, the headquarters as its anchor) and returns
    /// its index. Lets tests and benches check that several maps live side by side with the Earth's own
    /// buildings and units: it shares the Earth's key, so they may be built and trained there. Nobody holds it
    /// (<see cref="PlayerState.EnteredTheatres"/>): losing an anchor there drives no one out.
    /// </summary>
    public int SandboxAddTheatre(int width, int height)
    {
        RequireSandbox();
        var def = new TheatreDef { Key = GameContent.GroundTheatre, Name = "Théâtre de test", Age = 1, AnchorBuilding = "hq" };
        var theatre = AddTheatre(def, OpenMap(width, height));
        RecomputePlayerStats();
        return theatre.Index;
    }

    /// <summary>
    /// Sandbox only: adds the real orbit map (age 2) with its resources, a complete Dock for each player in its
    /// start zone and <paramref name="cargos"/> Cargos beside it, and returns the orbit's index. Every player holds
    /// the orbit from then on, but its Planetary project is not done, so the returns stay refused.
    /// </summary>
    public int SandboxAddOrbit(int cargos = 2)
    {
        RequireSandbox();
        var orbit = AddTheatreFor(Content.Theatres[GameContent.OrbitTheatre]);
        var cargo = Content.Units.IndexOf(GameContent.CargoKey);
        foreach (var p in _players)
        {
            var dock = SpawnStartAnchor(p.Index, orbit);
            for (int i = 0; i < cargos; i++) SpawnUnitNear(cargo, p.Index, dock);
            p.EnteredTheatres |= 1 << orbit.Index;
            p.MarkArrival(orbit.Index, Tick);
        }
        RecomputePlayerStats();
        return orbit.Index;
    }

    /// <summary>
    /// Sandbox only: adds the real solar system map (age 3) with its deposits, a complete Stellar Forge for each player
    /// in its start zone and <paramref name="swarms"/> Construction swarms beside it, and returns the map's index. Every
    /// player holds the system from then on; its age stays what it was (<see cref="SandboxCompletePetal"/> opens age 3).
    /// A real match opens the system with the First Petal (MatchSetup.MaxAge 3, or the "systeme" start).
    /// </summary>
    public int SandboxAddSolar(int swarms = 2)
    {
        RequireSandbox();
        var solar = AddTheatreFor(Content.Theatres[GameContent.SolarTheatre]);
        var swarm = Content.Units.IndexOf(GameContent.ConstructionSwarmKey);
        foreach (var p in _players)
        {
            var forge = SpawnStartAnchor(p.Index, solar);
            for (int i = 0; i < swarms; i++) SpawnUnitNear(swarm, p.Index, forge);
            p.EnteredTheatres |= 1 << solar.Index;
            p.MarkArrival(solar.Index, Tick);
        }
        RecomputePlayerStats();
        return solar.Index;
    }

    /// <summary>
    /// Sandbox only: adds the real galaxy map (age 4) with its deposits, a complete Citadel for each player in its start
    /// zone and <paramref name="replicators"/> Replicators beside it, and returns the map's index. Every player holds the
    /// galaxy from then on; its age stays what it was (<see cref="SandboxCompleteGreatBeam"/> opens age 4).
    /// A real match opens the galaxy with the Grand Faisceau (MatchSetup.MaxAge 4).
    /// </summary>
    public int SandboxAddGalaxy(int replicators = 2)
    {
        RequireSandbox();
        var galaxy = AddTheatreFor(Content.Theatres[GameContent.GalaxyTheatre]);
        var replicator = Content.Units.IndexOf(GameContent.ReplicatorKey);
        foreach (var p in _players)
        {
            var citadel = SpawnStartAnchor(p.Index, galaxy);
            for (int i = 0; i < replicators; i++) SpawnUnitNear(replicator, p.Index, citadel);
            p.EnteredTheatres |= 1 << galaxy.Index;
            p.MarkArrival(galaxy.Index, Tick);
        }
        RecomputePlayerStats();
        return galaxy.Index;
    }

    /// <summary>Sandbox only: the player's Planetary project, First Petal and Grand Faisceau count as done, so age 4 is open to it.</summary>
    public void SandboxCompleteGreatBeam(int player)
    {
        RequireSandbox();
        SandboxCompletePetal(player);
        _players[player].GreatBeamDone = true;
    }

    /// <summary>
    /// Sandbox only: this map opens to the player as its gate would open it (anchor, arrival units and stock, the late
    /// arrival's catch-up), the map being added first if the match lacks it. Returns the player's anchor there.
    /// </summary>
    public Entity SandboxOpenTheatre(int player, string key)
    {
        RequireSandbox();
        if (TheatreIndex(key) < 0) AddTheatreFor(Content.Theatres[key]);
        OpenTheatre(_players[player], key, _events);
        RecomputePlayerStats();
        int theatre = TheatreIndex(key);
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Theatre == theatre && e.DefIndex == _theatres[theatre].AnchorDef) return e;
        throw new System.InvalidOperationException($"No anchor for player {player} on {key}.");
    }

    /// <summary>Sandbox only: the player's Planetary project and First Petal count as done, so age 3 is open to it.</summary>
    public void SandboxCompletePetal(int player)
    {
        RequireSandbox();
        _players[player].PlanetaryDone = true;
        _players[player].PetalDone = true;
    }

    /// <summary>
    /// Sandbox only: the tick the player arrived on this map, -1 for never, whatever it was (client self-test of lot 0:
    /// a Grand Faisceau waiting for an enemy who has not come, then for one who just arrived).
    /// </summary>
    public void SandboxSetArrival(int player, int theatre, int tick)
    {
        RequireSandbox();
        var p = _players[player];
        p.MarkArrival(theatre, tick);
        p.ArrivalTicks[theatre] = tick;
    }

    /// <summary>
    /// Sandbox only: the catch-up of a player who opened this map <paramref name="late"/> minutes after an enemy, landed
    /// at its first anchor there (client self-test of decision 83).
    /// </summary>
    public void SandboxCatchUp(int player, int theatre, int late)
    {
        RequireSandbox();
        string anchor = _theatres[theatre].Def.AnchorBuilding;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Building && BuildingDef(e).Key == anchor)
            {
                CatchUp(_players[player], e, late, _events);
                RecomputePlayerStats();
                return;
            }
        throw new System.InvalidOperationException($"Player {player} has no anchor on theatre {theatre}.");
    }

    /// <summary>Sandbox only: adds these stocks to a player, outside the rules (client self-test of lot 6c).</summary>
    public void SandboxGive(int player, Cost stock)
    {
        RequireSandbox();
        _players[player].Refund(stock);
    }

    /// <summary>
    /// Sandbox only: the player owns this technology from now on, without its building nor its price (combat benches of the
    /// army tiers). Its modifiers count from the next step.
    /// </summary>
    public void SandboxGrantTech(int player, string key)
    {
        RequireSandbox();
        _players[player].TechTicks[Content.Techs[key].Index] = Tick;
    }

    /// <summary>Sandbox only: the player loses this technology again (a self-test that staged it gives the match back as it was).</summary>
    public void SandboxForgetTech(int player, string key)
    {
        RequireSandbox();
        _players[player].TechTicks[Content.Techs[key].Index] = PlayerState.NotResearched;
    }

    /// <summary>
    /// Sandbox only: the player's AI programme at a level (its capacity at the level's threshold, 0 for none), with this
    /// Compute put into alignment and this drift risk (Simulation.AiDrift.cs), without the minutes it takes.
    /// </summary>
    public void SandboxSetAi(int player, int level, int alignmentInvested, int driftRisk)
    {
        RequireSandbox();
        var p = _players[player];
        p.AiLevel = level;
        p.AiCapacity = Fix.FromInt(level == 0 ? 0 : Content.Ai.Levels[level - 1].Threshold);
        p.AiAlignmentInvested = Fix.FromInt(alignmentInvested);
        p.AiDriftRisk = driftRisk;
    }

    /// <summary>Sandbox only: the entity is destroyed now.</summary>
    public void SandboxKill(Entity e)
    {
        RequireSandbox();
        e.Hp = 0;
        Emit(SimEventType.EntityDied, e, e.Owner);
    }

    /// <summary>Sandbox only: the unit is left with these hit points, as if hit just now (its regeneration waits, Simulation.Recovery.cs).</summary>
    public void SandboxWound(Entity unit, int hp)
    {
        RequireSandbox();
        unit.Hp = System.Math.Max(1, hp);
        MarkHurt(unit);
    }

    /// <summary>Sandbox only: the building goes on strike for that long, as a Cohesion strike would (no income, no Flux).</summary>
    public void SandboxStrike(Entity building, int ticks)
    {
        RequireSandbox();
        building.StrikeUntilTick = Tick + ticks;
    }

    /// <summary>Sandbox only: the player's Planetary project counts as done, so age 2 is open to it.</summary>
    public void SandboxCompletePlanetary(int player)
    {
        RequireSandbox();
        _players[player].PlanetaryDone = true;
    }

    /// <summary>True only for <see cref="CreateSandbox"/> and <see cref="CreateBench"/>: the Sandbox* helpers refuse to touch a real match.</summary>
    public bool IsSandbox { get; private set; }

    /// <summary>
    /// The real start of <paramref name="setup"/> (its scenario, its maps), with the Sandbox* helpers allowed: for the
    /// client's self-tests that stage a late situation on a real map (lot 6c, the galaxy's victories). Never a played match.
    /// </summary>
    public static Simulation CreateBench(MatchSetup setup, GameContent? content = null)
    {
        var sim = Create(setup, content);
        sim.IsSandbox = true;
        return sim;
    }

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
