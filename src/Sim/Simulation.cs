using System;
using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// The whole game state of one match, advanced by <see cref="Step"/>.
/// Rules for determinism (checked by tests): no float/double, no System.Random, no iteration
/// over hash-based collections, no wall-clock time. Same setup + same commands = same state.
/// </summary>
public sealed partial class Simulation
{
    public const int TicksPerSecond = GameContent.TicksPerSecond;
    /// <summary>Pre-industrial reference + 1.3 °C at the start (2025).</summary>
    public const long StartClimateNanoDeg = 1_300_000_000;

    public GameContent Content { get; }
    /// <summary>Playable maps of the match, in content order. Theatre 0 is always the Earth.</summary>
    public IReadOnlyList<Theatre> Theatres => _theatres;
    public MatchSetup Setup { get; }
    public int Tick { get; private set; }
    public IReadOnlyList<PlayerState> Players => _players;
    /// <summary>Entities in ascending Id order. Includes entities that died this tick until cleanup.</summary>
    public IReadOnlyList<Entity> Entities => _entities;
    public bool IsOver { get; private set; }
    /// <summary>Winning team, or -1 while running or after a draw.</summary>
    public int WinningTeam { get; private set; } = -1;
    /// <summary>Global warming in nano-degrees above pre-industrial (shared by every player).</summary>
    public long ClimateNanoDeg { get; internal set; } = StartClimateNanoDeg;
    public Fix ClimateDeg => Fix.Ratio(ClimateNanoDeg / 1000, 1_000_000);

    private readonly List<PlayerState> _players = new();
    private readonly List<Entity> _entities = new();
    // Lookup only. Never iterate this dictionary: its order is not part of the contract.
    private readonly Dictionary<int, Entity> _byId = new();
    private readonly DetRandom _rng;
    private readonly List<Theatre> _theatres = new();
    private int _nextId = 1;
    /// <summary>Corner tile of each player's first headquarters: where a return capsule lands (section 3.7). From the setup.</summary>
    private readonly List<(int X, int Y)> _groundStarts = new();

    /// <summary>Events of the last tick, for the renderer and sound (never read by the simulation).</summary>
    public IReadOnlyList<SimEvent> Events => _events;
    private readonly List<SimEvent> _events = new();

    private Simulation(GameContent content, MatchSetup setup, Map map, DetRandom rng)
    {
        Content = content;
        Setup = setup;
        _rng = rng;
        AddTheatre(content.Theatres[0], map);
    }

    /// <summary>Adds a playable map. Theatres are only added while the match is being set up, never during a step.</summary>
    internal Theatre AddTheatre(TheatreDef def, Map map, TheatreLayout? layout = null)
    {
        // PlayerState.EnteredTheatres holds one bit per theatre.
        if (_theatres.Count >= MaxTheatres) throw new System.InvalidOperationException($"A match holds at most {MaxTheatres} theatres.");
        int anchor = Content.Buildings.Contains(def.AnchorBuilding) ? Content.Buildings.IndexOf(def.AnchorBuilding) : -1;
        var costs = new TerrainCosts(Content.UphillSlowPercentPerUnit, Content.FordSpeedPercent, Content.IceSpeedPercent);
        var theatre = new Theatre(_theatres.Count, def, map, anchor, layout, costs, _players.Count);
        _theatres.Add(theatre);
        return theatre;
    }

    public static Simulation Create(MatchSetup setup, GameContent? content = null)
    {
        setup.Validate();
        content ??= GameContent.CreateDefault();
        var scenario = ScenarioCatalog.Get(setup.Scenario);
        var rng = new DetRandom(setup.Seed);
        var gen = MapGenerator.Generate(setup, rng);
        var sim = new Simulation(content, setup, gen.Map, rng);

        foreach (var node in gen.Nodes)
            sim.SpawnNode(content.Nodes.IndexOf(node.NodeKey), node.X, node.Y, Ground);
        sim.AddObjectives(gen.Objectives);

        for (int p = 0; p < setup.Players.Count; p++)
        {
            var ps = new PlayerState(p, setup.Players[p].Nation, setup.Players[p].Team);
            sim.InitPlayerSystems(ps);
            int percent = setup.StartingResourcesPercent;
            foreach (var kind in Cost.Kinds)
                ps.AddResource(kind, Fix.FromInt(content.StartingResources[kind] * percent / 100));
            sim._players.Add(ps);

            var (sx, sy) = gen.Starts[p];
            var hqDef = content.Buildings["hq"];
            var hq = sim.SpawnBuilding(hqDef.Index, p, sx - HqOffset(sx, setup.MapSize, hqDef.Size), sy - HqOffset(sy, setup.MapSize, hqDef.Size), complete: true, Ground);
            sim._groundStarts.Add((hq.TileX, hq.TileY));
            var worker = content.Units[GameContent.WorkerKey];
            for (int i = 0; i < content.StartingWorkers + sim.ExtraStartingWorkers(ps); i++)
                sim.SpawnUnitNear(worker.Index, p, hq);
        }
        // Every map the match may reach exists from tick 0, empty until a player opens it (plan-technique-age2.md, section 3.1).
        foreach (var def in content.Theatres.All)
            if (def.Index != Ground && def.Age <= setup.MaxAge) sim.AddTheatreFor(def);
        sim.RecomputePlayerStats();
        sim.ApplyScenario(scenario);
        return sim;
    }

    /// <summary>
    /// Offset from the start tile to the HQ corner, mirrored like the start kit (tile x becomes
    /// size - 1 - x), so every HQ sits at the same distance from its resources.
    /// </summary>
    private static int HqOffset(int start, int mapSize, int hqSize) =>
        start < mapSize / 2 ? hqSize / 2 : hqSize - 1 - hqSize / 2;

    // Queries -------------------------------------------------------------------------------

    /// <summary>Index of the Earth theatre: the only one of an age 1 match.</summary>
    public const int Ground = 0;
    /// <summary>Theatres of one match at most: <see cref="PlayerState.EnteredTheatres"/> is a 32-bit mask.</summary>
    public const int MaxTheatres = 31;

    public Theatre TheatreOf(Entity e) => _theatres[e.Theatre];
    public Map MapOf(Entity e) => _theatres[e.Theatre].Map;

    public Entity? Get(int id) => id != 0 && _byId.TryGetValue(id, out var e) && e.Alive ? e : null;

    /// <summary>Theatre of an entity still listed this tick, dead or alive; -1 once it is gone.</summary>
    private int TheatreOfId(int id) => id != 0 && _byId.TryGetValue(id, out var e) ? e.Theatre : -1;

    /// <summary>The single way to raise an event about an entity: its theatre goes with it, for alerts from a hidden map.</summary>
    private void Emit(SimEventType type, Entity a, int b, int c = 0) => _events.Add(new SimEvent(type, a.Id, b, Tick, c, a.Theatre));

    public UnitDef UnitDef(Entity e) => Content.Units[e.DefIndex];
    public BuildingDef BuildingDef(Entity e) => Content.Buildings[e.DefIndex];
    public ResourceNodeDef NodeDef(Entity e) => Content.Nodes[e.DefIndex];

    /// <summary>Two players of different teams; a rogue AI (Simulation.AiDrift.cs) and any player. Never the nature, never two rogues.</summary>
    public bool AreEnemies(int playerA, int playerB) =>
        playerA >= 0 && playerB >= 0 ? playerA != playerB && _players[playerA].Team != _players[playerB].Team
        : IsRogue(playerA) && playerB >= 0 || IsRogue(playerB) && playerA >= 0;

    public bool HasCompletedBuilding(int player, string key)
    {
        int def = Content.Buildings.IndexOf(key);
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Building && e.Owner == player && e.DefIndex == def && e.IsComplete) return true;
        return false;
    }

    public bool MeetsRequirements(int player, BuildingDef def)
    {
        if (def.Age > _players[player].Age || !GameContent.ForNation(def.Nation, _players[player].Nation)) return false;
        if (def.Key == GameContent.GreatBeamKey && GreatBeamRequirement(player) != null) return false;
        if (def.Key == GameContent.LayeredBrainKey && LayeredBrainRequirement(player) != null) return false;
        foreach (var req in def.RequiresBuildings)
            if (!HasCompletedBuilding(player, req)) return false;
        if (DisasterCounterUseless(def.Key)) return false;
        return def.RequiresTech == null || HasTech(player, def.RequiresTech);
    }

    public bool CanPlaceBuilding(int theatre, int buildingDef, int tileX, int tileY) =>
        _theatres[theatre].Map.CanPlace(tileX, tileY, Content.Buildings[buildingDef].Size);

    // Step ------------------------------------------------------------------------------------

    /// <summary>
    /// Advances one tick. <paramref name="commands"/> must be in the same order on every machine
    /// (the lockstep layer sorts them by player, then by issue order).
    /// </summary>
    public void Step(IReadOnlyList<Command> commands)
    {
        _events.Clear();
        // The client reads ShieldedFrom between steps: the shelters it listed then must not stand in for this step's.
        _sheltersTick = -1;
        AnnounceScenario();
        if (IsOver) { Tick++; return; }

        ApplyCommands(commands);

        RecomputeModifiers();
        CollectJammers();
        RecomputePlayerStats();
        AddFlatIncome();
        UpdateBuildings();
        UpdateTransits();
        for (int i = 0; i < _entities.Count; i++)
        {
            var e = _entities[i];
            if (e.Alive && e.Kind == EntityKind.Unit) UpdateUnit(e);
        }
        UpdateShells();
        UpdateJamming();
        UpdateRecovery();
        SeparateUnits();
        UpdateGates();
        UpdateSeasons();
        UpdateRuins();
        UpdateObjectives();
        UpdateDebris();
        UpdateClimate();
        UpdateDisasters();
        UpdateSystems();
        ReleaseFallenShelters();
        MoveIntoPortals();
        CleanupDead();
        if (!IsOver) CheckVictory();
        Tick++;
        UpdateCamouflage();
    }

    // Spawning ---------------------------------------------------------------------------------

    private Entity AddEntity(Entity e)
    {
        e.Id = _nextId++;
        _entities.Add(e);
        _byId.Add(e.Id, e);
        return e;
    }

    internal Entity SpawnNode(int nodeDef, int x, int y, int theatre)
    {
        var def = Content.Nodes[nodeDef];
        var e = AddEntity(new Entity
        {
            Kind = EntityKind.ResourceNode, DefIndex = nodeDef, Owner = -1, Theatre = theatre,
            Position = FixVec2.TileCenter(x, y), TileX = x, TileY = y, Hp = 1, Amount = def.Amount, IsComplete = true,
        });
        _theatres[theatre].Map.Occupy(x, y, 1, e.Id);
        return e;
    }

    internal Entity SpawnBuilding(int buildingDef, int owner, int tileX, int tileY, bool complete, int theatre)
    {
        var def = Content.Buildings[buildingDef];
        var half = Fix.Ratio(def.Size, 2);
        var e = AddEntity(new Entity
        {
            Kind = EntityKind.Building, DefIndex = buildingDef, Owner = owner, Theatre = theatre,
            Position = new FixVec2(Fix.FromInt(tileX) + half, Fix.FromInt(tileY) + half),
            TileX = tileX, TileY = tileY,
            IsComplete = complete,
            Hp = complete ? BuildingMaxHp(owner, def) : System.Math.Max(1, BuildingMaxHp(owner, def) / 10),
            BuildProgress = complete ? Fix.FromInt(def.BuildTicks) : Fix.Zero,
        });
        _theatres[theatre].Map.Occupy(tileX, tileY, def.Size, e.Id);
        if (def.Fort != FortKind.None) RefreshFortification(e);
        return e;
    }

    internal Entity SpawnUnit(int unitDef, int owner, FixVec2 pos, int theatre)
    {
        var def = Content.Units[unitDef];
        return AddEntity(new Entity
        {
            Kind = EntityKind.Unit, DefIndex = unitDef, Owner = owner, Position = pos, Post = pos, Hp = UnitMaxHp(owner, def), Theatre = theatre,
        });
    }

    /// <summary>Spawns a unit on the first free tile around a building, on the building's theatre, scanning rings outward.</summary>
    internal Entity SpawnUnitNear(int unitDef, int owner, Entity building, FixVec2? toward = null)
    {
        var tile = FindFreeTileAround(building, toward);
        return SpawnUnit(unitDef, owner, FixVec2.TileCenter(tile.X, tile.Y), building.Theatre);
    }

    private (int X, int Y) FindFreeTileAround(Entity building, FixVec2? toward)
    {
        int size = BuildingDef(building).Size;
        var map = MapOf(building);
        (int, int) best = (building.TileX, building.TileY + size);
        Fix bestScore = Fix.MaxValue;
        for (int ring = 1; ring <= 6; ring++)
        {
            bool found = false;
            for (int y = building.TileY - ring; y < building.TileY + size + ring; y++)
                for (int x = building.TileX - ring; x < building.TileX + size + ring; x++)
                {
                    bool onRing = x == building.TileX - ring || x == building.TileX + size + ring - 1
                               || y == building.TileY - ring || y == building.TileY + size + ring - 1;
                    if (!onRing || !map.IsWalkable(x, y)) continue;
                    var center = FixVec2.TileCenter(x, y);
                    // Without a rally point, units appear on the side facing the map centre (same for every corner).
                    var goal = toward ?? new FixVec2(Fix.FromInt(map.Width / 2), Fix.FromInt(map.Height / 2));
                    // Linear distance, so the crowding penalty below stays comparable at any range:
                    // with a squared distance, neighbouring tiles differ by far more than the penalty
                    // and every unit (the whole start kit included) appeared on the same tile.
                    var score = FixVec2.Distance(center, goal);
                    // Spread spawns: each unit already standing there counts as two tiles farther.
                    score += Fix.FromInt(UnitsOnTile(building.Theatre, x, y) * 2);
                    if (score < bestScore) { bestScore = score; best = (x, y); found = true; }
                }
            if (found) return best;
        }
        return best;
    }

    private int UnitsOnTile(int theatre, int x, int y)
    {
        int n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.Theatre == theatre && e.Position.TileX == x && e.Position.TileY == y) n++;
        return n;
    }

    // Per-tick bookkeeping ------------------------------------------------------------------------

    /// <summary>Population, power grid and homes, map by map (plan-technique-age2.md, section 3.6).</summary>
    private void RecomputePlayerStats()
    {
        int maps = _theatres.Count;
        var upkeepCenti = new int[_players.Count * maps];
        foreach (var p in _players)
        {
            if (p.Economies.Length != maps)
            {
                p.Economies = new MapEconomy[maps];
                for (int t = 0; t < maps; t++) p.Economies[t] = new MapEconomy();
            }
            foreach (var grid in p.Economies) grid.Reset();
        }
        foreach (var t in _theatres)
        {
            if (t.Homes.Length != _players.Count) t.Homes = new FixVec2?[_players.Count];
            else System.Array.Clear(t.Homes);
        }
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner < 0) continue;
            var p = _players[e.Owner];
            var grid = p.Economies[e.Theatre];
            if (e.Kind == EntityKind.Unit)
            {
                var d = UnitDef(e);
                grid.PopUsed += d.Pop;
                upkeepCenti[e.Owner * maps + e.Theatre] += UnitUpkeep(p, d);
            }
            else if (e.Kind == EntityKind.Building && e.IsComplete)
            {
                var d = BuildingDef(e);
                grid.PopCap += BuildingPop(p.Index, d);
                AddBuildingEnergy(p, e, d);
                var theatre = _theatres[e.Theatre];
                if (e.DefIndex == theatre.AnchorDef) theatre.Homes[e.Owner] ??= e.Position;
                // Sheltered units are out of the world, not out of the population.
                foreach (var o in e.Sheltered)
                {
                    var d2 = Content.Units[o.UnitDef];
                    grid.PopUsed += d2.Pop;
                    upkeepCenti[e.Owner * maps + e.Theatre] += UnitUpkeep(p, d2);
                }
            }
        }
        CountTransits(upkeepCenti, maps);
        foreach (var p in _players)
        {
            p.Home = _theatres[Ground].Homes[p.Index];
            for (int t = 0; t < maps; t++)
            {
                var grid = p.Economies[t];
                grid.PopCap = System.Math.Min(grid.PopCap, Content.PopulationHardCap);
                FinishEnergy(p, grid, upkeepCenti[p.Index * maps + t]);
            }
        }
    }

    private void CleanupDead()
    {
        bool any = false;
        foreach (var e in _entities)
        {
            if (e.Alive) continue;
            any = true;
            if (e.Kind == EntityKind.Building) MapOf(e).Free(e.TileX, e.TileY, BuildingDef(e).Size, e.Id);
            else if (e.Kind == EntityKind.ResourceNode) MapOf(e).Free(e.TileX, e.TileY, 1, e.Id);
            _byId.Remove(e.Id);
        }
        if (any) _entities.RemoveAll(e => !e.Alive);
    }

    /// <summary>
    /// Section 3.8 of plan-technique-age2.md: a player without a living anchor (Centre de gouvernement on the Earth,
    /// Dock in orbit) on a map it holds is driven out of that map, and loses everything there; a player driven out
    /// of every map it held is defeated. A player that never reached the orbit only holds the Earth, so losing the
    /// Earth is losing the match, exactly as in age 1.
    /// </summary>
    private void CheckVictory()
    {
        var anchored = new int[_players.Count];
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Building && e.Owner >= 0 && e.DefIndex == _theatres[e.Theatre].AnchorDef)
                anchored[e.Owner] |= 1 << e.Theatre;

        for (int p = 0; p < _players.Count; p++)
        {
            var player = _players[p];
            if (player.Defeated) continue;
            int lost = player.EnteredTheatres & ~anchored[p];
            if (lost == 0) continue;
            if (lost == player.EnteredTheatres) { Defeat(p); continue; }
            for (int t = 0; t < _theatres.Count; t++)
                if ((lost & (1 << t)) != 0) LeaveTheatre(player, t);
        }

        int aliveTeam = -1;
        bool multipleTeams = false;
        foreach (var p in _players)
        {
            if (p.Defeated) continue;
            if (aliveTeam == -1) aliveTeam = p.Team;
            else if (aliveTeam != p.Team) multipleTeams = true;
        }
        if (!multipleTeams)
        {
            IsOver = true;
            WinningTeam = aliveTeam;
            Victory = aliveTeam >= 0 ? VictoryKind.Conquest : VictoryKind.None;
            _events.Add(new SimEvent(SimEventType.MatchOver, 0, aliveTeam, Tick));
        }
    }

    private void Defeat(int player)
    {
        _players[player].Defeated = true;
        _events.Add(new SimEvent(SimEventType.PlayerDefeated, 0, player, Tick));
        foreach (var e in _entities)
            if (e.Owner == player && e.Alive) e.Hp = 0;
        DropTransits(_players[player], -1, countLost: false);
        CleanupDead();
    }
}

public enum SimEventType : byte
{
    UnitTrained, BuildingCompleted, EntityDied, Attack, PlayerDefeated, MatchOver, NotEnoughResources, PopulationCapped,
    /// <summary>A = building, B = player, C = tech index.</summary>
    ResearchCompleted,
    /// <summary>A = spaceport, B = player, C = total launches of the player.</summary>
    SatelliteLaunched,
    /// <summary>B = player, C = decree index.</summary>
    DecreeChanged,
    /// <summary>A = building, B = player.</summary>
    Strike,
    /// <summary>B = player. Cohesion fell under the riot threshold: unit production stops.</summary>
    RiotsStarted,
    /// <summary>B = player.</summary>
    RiotsEnded,
    /// <summary>C = tier index (0 = +1.5 °C). Shared by every player.</summary>
    ClimateTierCrossed,
    /// <summary>B = player. The emergence gauge is full: the genius can be hosted.</summary>
    GeniusReady,
    /// <summary>B = player, C = genius index.</summary>
    GeniusArrived,
    /// <summary>A = spaceport, B = player, C = PlanetaryPath. Every opponent is warned.</summary>
    PlanetaryProjectStarted,
    /// <summary>A = spaceport, B = player. The spaceport was destroyed.</summary>
    PlanetaryProjectCancelled,
    /// <summary>A = spaceport, B = player. Wins an age 1 match; beyond, opens the orbit (<see cref="TheatreOpened"/> follows).</summary>
    PlanetaryProjectCompleted,
    /// <summary>A = the player's new anchor (Dock, or Centre de gouvernement site), B = player, C = theatre index. First entry or return; every player is told.</summary>
    TheatreOpened,
    /// <summary>B = player, C = theatre index. Its last anchor there fell: everything it had on that map is destroyed.</summary>
    TheatreLost,
    /// <summary>A = producing building, B = player, C = unit def index. A return to another map found no room to land: refunded.</summary>
    DeliveryFailed,
    /// <summary>A = the Petal site on L1, B = player. Every player is told.</summary>
    PetalStarted,
    /// <summary>A = the complete Petal, B = player. Its countdown to the passage to type II starts; every player is told.</summary>
    PetalCountdownStarted,
    /// <summary>A = the destroyed Petal, B = player. The countdown is lost.</summary>
    PetalCancelled,
    /// <summary>A = the Petal, B = player. Wins a match whose last age is 2 (MatchOver follows).</summary>
    PetalCompleted,
    /// <summary>A = the medic, B = the soldier it healed.</summary>
    Healed,
    /// <summary>A = the Grand Faisceau site on the capture ring, B = player. Every player is told.</summary>
    GreatBeamStarted,
    /// <summary>A = the complete Grand Faisceau, B = player. Its countdown to the victory starts, or first waits for the enemies (lot 0); every player is told.</summary>
    GreatBeamCountdownStarted,
    /// <summary>A = the destroyed Grand Faisceau, B = player. The countdown is lost.</summary>
    GreatBeamCancelled,
    /// <summary>A = the Grand Faisceau, B = player. Wins the match (MatchOver follows).</summary>
    GreatBeamCompleted,
    /// <summary>A = the anchor of a map opened late, B = player, C = minutes behind the first enemy there: it got the catch-up (lot E2).</summary>
    CatchUpGranted,
    /// <summary>A = the anchor a supply launch landed beside (its map is the event's theatre), B = player, C = the supply's unit def index (lot E2).</summary>
    SupplyLanded,
    /// <summary>A = the Replicator, B = player, C = ruin index (lot 6a of plan-technique-age4.md): its study is done, it pays from now.</summary>
    RuinStudied,
    /// <summary>
    /// A = the Replicator, B = the plunderer, C = ruin index: the ruin is gone for everyone. Every player who studied it
    /// is told too, by a second event with B = that player and A = 0.
    /// </summary>
    RuinPillaged,
    /// <summary>B = 1 winter with frozen lakes, 2 winter but the warming kept the lakes open, 0 thaw. Shared by every player.</summary>
    SeasonChanged,
    /// <summary>B = ticks left before the thaw: get off the ice. Shared by every player.</summary>
    ThawComing,
    /// <summary>B = the lowest living seat of the team, C = stars held (lot 6c of plan-technique-age4.md): the team holds the Type III threshold, its countdown starts or first waits for the enemies.</summary>
    TypeIIIStarted,
    /// <summary>B = the lowest living seat of the team, C = stars held: the team fell under the threshold, its Type III countdown is back to zero.</summary>
    TypeIIICancelled,
    /// <summary>B = player: its team's Type III wins the match (MatchOver follows).</summary>
    TypeIIICompleted,
    /// <summary>A = the Cerveau en couches site in a star's disk, B = player. Every player is told.</summary>
    LayeredBrainStarted,
    /// <summary>A = the complete Cerveau en couches, B = player. Its countdown starts, or first waits for the enemies.</summary>
    LayeredBrainCountdownStarted,
    /// <summary>A = the destroyed Cerveau en couches, B = player. The countdown is lost.</summary>
    LayeredBrainCancelled,
    /// <summary>A = the Cerveau en couches, B = player. Wins the match (MatchOver follows).</summary>
    LayeredBrainCompleted,
    /// <summary>B = disaster def index, C = ticks before it strikes. The zones are in <see cref="Simulation.DisasterZones"/>; shared by every player.</summary>
    DisasterWarning,
    /// <summary>B = disaster def index. It strikes now.</summary>
    DisasterStarted,
    /// <summary>B = disaster def index. It is over.</summary>
    DisasterEnded,
    /// <summary>A = a building it damaged, B = its owner, C = hit points lost, at each pulse.</summary>
    DisasterDamaged,
    /// <summary>A = the building, unit or forest the current disaster destroyed, B = its owner (-1 for a forest), C = its EntityKind. EntityDied follows for a building or a unit.</summary>
    DisasterKilled,
    /// <summary>A = the unit that went into a building (gone from the world, not dead), B = the building.</summary>
    Sheltered,
    /// <summary>A = the giver, B = the ally, C = the stock and the amount, read by <see cref="Simulation.DonationOf"/>.</summary>
    Donated,
    /// <summary>A = the construction site cancelled by its owner (M14), B = that player, C = the share of its price given back, in percent.</summary>
    SiteCancelled,
    /// <summary>B = the player who took it (searched it, for a Depot), C = objective index (Simulation.Objectives.cs).</summary>
    ObjectiveCaptured,
    /// <summary>B = the player who held it, C = objective index: another team took it.</summary>
    ObjectiveLost,
    /// <summary>B = the player who holds it, C = objective index: another team's units started taking it.</summary>
    ObjectiveThreatened,
    /// <summary>A = the unit that went into a Portal (gone from the world for the transit, not dead), B = the entry, C = the exit planned.</summary>
    PortalEntered,
    /// <summary>A = the unit back in the world, B = the Portal it came out of, 0 when both fell during its transit.</summary>
    PortalExited,
    /// <summary>B = player, C = the level its AI programme just reached (1 is the first).</summary>
    AiLevelReached,
    /// <summary>A = the Collector the order came from, B = the player who siphons, C = the star (index in its map's stars), lot 6e.</summary>
    StarSiphoned,
    /// <summary>A = the deposit it left (0 when its disk had no free tile), B = the player who siphoned it, C = the star: its siphon ran dry, it is out for everyone.</summary>
    StarExtinguished,
    /// <summary>B = player, C = seconds left at the present rate: its unbridled AI's drift risk passed the warning (Simulation.AiDrift.cs).</summary>
    AiDriftWarning,
    /// <summary>A = its first Centre de données (0 without one), B = player, C = units the rogue AI took or released: its AI broke free.</summary>
    AiDrifted,
}

/// <summary>
/// Something that happened during a tick. A = entity id when relevant, B = player or extra data, C = extra data (tech, tier, option).
/// Theatre = map of entity A, read when the event was raised (the entity may be gone since), -1 for a national event.
/// </summary>
public readonly record struct SimEvent(SimEventType Type, int A, int B, int Tick, int C = 0, int Theatre = -1);
