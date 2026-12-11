using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Sim;

/// <summary>
/// Builds the advanced starting state of a <see cref="ScenarioDef"/> at tick 0, the same for every
/// player. Layouts are computed in a frame mirrored like the start kit (see MapGenerator), so each
/// corner gets the same base at the same distances from its resources.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>How far from its anchor (headquarters or ore) a scenario building may be placed.</summary>
    private const int ScenarioPlacementRadius = 18;

    public ScenarioDef Scenario { get; private set; } = ScenarioCatalog.Debut;

    /// <summary>What the scenario did "before" tick 0 (genius arrived, project started), announced on the first step like live events.</summary>
    private readonly List<SimEvent> _scenarioEvents = new();

    private void ApplyScenario(ScenarioDef scenario)
    {
        Scenario = scenario;
        if (scenario.Key == ScenarioCatalog.Default) return;
        var hqs = new List<Entity>();
        foreach (var e in _entities)
            if (e.Kind == EntityKind.Building && BuildingDef(e).IsHeadquarters) hqs.Add(e);
        foreach (var hq in hqs) BuildScenarioBase(scenario, hq);
        RecomputeModifiers();
        RecomputePlayerStats();
        if (scenario.OrbitOpen)
        {
            foreach (var hq in hqs) OpenOrbitAtStart(_players[hq.Owner]);
            RecomputePlayerStats();
        }
        if (scenario.SystemOpen)
        {
            foreach (var hq in hqs) OpenSystemAtStart(_players[hq.Owner]);
            RecomputePlayerStats();
        }
        if (scenario.GalaxyOpen)
        {
            foreach (var hq in hqs) OpenGalaxyAtStart(_players[hq.Owner]);
            RecomputePlayerStats();
        }
        if (!scenario.PlanetaryStarted || !Setup.PlanetaryVictory) return;
        foreach (var hq in hqs)
        {
            var p = _players[hq.Owner];
            p.PlanetaryPath = PlanetaryPathFor(p.Index);
            p.PlanetarySpaceportId = FirstOwned(p.Index, Content.Rules.SpaceportKey)?.Id ?? 0;
            _scenarioEvents.Add(new SimEvent(SimEventType.PlanetaryProjectStarted, p.PlanetarySpaceportId, p.Index, Tick, (int)p.PlanetaryPath, TheatreOfId(p.PlanetarySpaceportId)));
        }
    }

    /// <summary>The project done "before" tick 0: the orbit opens exactly as at the end of the countdown.</summary>
    private void OpenOrbitAtStart(PlayerState p)
    {
        p.PlanetaryPath = PlanetaryPathFor(p.Index);
        p.PlanetarySpaceportId = FirstOwned(p.Index, Content.Rules.SpaceportKey)?.Id ?? 0;
        p.PlanetaryDone = true;
        OpenTheatre(p, GameContent.OrbitTheatre, _scenarioEvents);
    }

    /// <summary>The Petal done "before" tick 0: it stands on the player's L1 slot, and the system opens as at the end of its countdown.</summary>
    private void OpenSystemAtStart(PlayerState p)
    {
        var site = PetalSite(p.Index) ?? throw new System.InvalidOperationException($"No L1 slot for player {p.Index}.");
        SpawnBuilding(Content.Buildings.IndexOf(GameContent.PetalKey), p.Index, site.TileX, site.TileY, complete: true, TheatreIndex(GameContent.OrbitTheatre));
        p.PetalDone = true;
        OpenTheatre(p, GameContent.SolarTheatre, _scenarioEvents);
    }

    /// <summary>
    /// The Grand Faisceau done "before" tick 0: it stands in the capture disk, the nearest free spot to the player's Forge,
    /// and the galaxy opens as at the end of its countdown.
    /// </summary>
    private void OpenGalaxyAtStart(PlayerState p)
    {
        int solar = TheatreIndex(GameContent.SolarTheatre);
        var beam = Content.Buildings[GameContent.GreatBeamKey];
        var forge = FirstAnchor(p.Index, solar) ?? throw new System.InvalidOperationException($"No Forge for player {p.Index}.");
        var (x, y) = NearestStarSite(p.Index, solar, beam, forge.TileX, forge.TileY)
            ?? throw new System.InvalidOperationException($"No room for the Grand Faisceau of player {p.Index}.");
        SpawnBuilding(beam.Index, p.Index, x, y, complete: true, solar);
        p.GreatBeamDone = true;
        OpenTheatre(p, GameContent.GalaxyTheatre, _scenarioEvents);
    }

    /// <summary>
    /// The tile of a star disk of this map nearest to (x, y) where the player may raise this building; on ties, the first
    /// found, star by star in their order, then by y and x. Null when none. Scans the square around each disk only.
    /// </summary>
    private (int X, int Y)? NearestStarSite(int player, int theatre, BuildingDef def, int x, int y)
    {
        (int, int)? best = null;
        long bestD = long.MaxValue;
        foreach (var star in _theatres[theatre].Stars)
        {
            int cx = star.Centre.X.ToIntFloor(), cy = star.Centre.Y.ToIntFloor(), r = star.Outer + def.Size;
            for (int ty = cy - r; ty <= cy + r; ty++)
                for (int tx = cx - r; tx <= cx + r; tx++)
                {
                    long dx = tx - x, dy = ty - y, d = dx * dx + dy * dy;
                    if (d < bestD && CanBuildAt(player, theatre, def.Index, tx, ty)) { bestD = d; best = (tx, ty); }
                }
        }
        return best;
    }

    private void AnnounceScenario()
    {
        _events.AddRange(_scenarioEvents);
        _scenarioEvents.Clear();
    }

    private void BuildScenarioBase(ScenarioDef s, Entity hq)
    {
        var p = _players[hq.Owner];
        var map = MapOf(hq);
        var frame = new MirrorFrame(hq, BuildingDef(hq).Size, map.Width, map.Height);
        int hqCentre2 = BuildingDef(hq).Size - 1;

        foreach (var key in s.Buildings)
        {
            var def = Content.Buildings[key];
            var anchor = (X2: hqCentre2, Y2: hqCentre2);
            if (def.DropOff.Length > 0 && !def.IsFarm && !def.IsHeadquarters && NearestNode(hq.Theatre, frame, "ore", hqCentre2, hqCentre2) is { } ore)
                anchor = (2 * frame.ToLocalX(ore.TileX), 2 * frame.ToLocalY(ore.TileY));
            PlaceScenarioBuilding(hq.Theatre, frame, def.Index, hq.Owner, anchor.X2, anchor.Y2);
        }

        foreach (var tech in s.Techs) p.TechTicks[Content.Techs.IndexOf(tech)] = Tick;
        p.Launches = s.Launches;
        if (s.GeniusReady || s.GeniusHosted) p.GeniusGauge = Fix.FromInt(Content.Rules.GeniusGaugeMax);
        if (s.GeniusHosted && GeniusOf(p) is { } genius)
        {
            p.GeniusHosted = true; p.GeniusHostedTick = Tick; p.GeniusReadyAnnounced = true;
            _scenarioEvents.Add(new SimEvent(SimEventType.GeniusArrived, 0, p.Index, Tick, genius.Index));
        }
        if (s.Stock is { } stock)
        {
            // The menu's resource level scales the scenario stock too; a richer content stock (tests) still wins.
            var start = Content.StartingResources;
            int percent = Setup.StartingResourcesPercent;
            p.Food = Fix.FromInt(System.Math.Max(stock.Food, start.Food) * percent / 100);
            p.Materials = Fix.FromInt(System.Math.Max(stock.Materials, start.Materials) * percent / 100);
            p.Credits = Fix.FromInt(System.Math.Max(stock.Credits, start.Credits) * percent / 100);
        }

        var workerDef = Content.Units[GameContent.WorkerKey].Index;
        var workers = new List<Entity>();
        foreach (var e in _entities)
            if (e.Kind == EntityKind.Unit && e.Owner == hq.Owner && e.Theatre == hq.Theatre && e.DefIndex == workerDef) workers.Add(e);
        while (workers.Count < s.Workers) workers.Add(SpawnUnitNear(workerDef, hq.Owner, hq));
        PutWorkersToWork(frame, s, hq, workers);

        foreach (var (common, count) in s.Army)
        {
            string unit = UnitFor(hq.Owner, common);
            var def = Content.Units[unit];
            var home = FirstProducer(hq, unit) ?? hq;
            for (int i = 0; i < count; i++) SpawnUnitNear(def.Index, hq.Owner, home);
        }
    }

    /// <summary>Farms take three workers each, then <see cref="ScenarioDef.OreWorkers"/> go to ore, the rest to the forest.</summary>
    private void PutWorkersToWork(MirrorFrame frame, ScenarioDef s, Entity hq, List<Entity> workers)
    {
        var farms = new List<Entity>();
        foreach (var e in _entities)
            if (e.Kind == EntityKind.Building && e.Owner == hq.Owner && e.Theatre == hq.Theatre && BuildingDef(e).IsFarm) farms.Add(e);
        int hqCentre2 = BuildingDef(hq).Size - 1;
        var ore = NodesByDistance(hq.Theatre, frame, "ore", hqCentre2, hqCentre2);
        var forest = NodesByDistance(hq.Theatre, frame, "forest", hqCentre2, hqCentre2);
        int next = 0;
        foreach (var farm in farms)
            for (int slot = 0; slot < BuildingDef(farm).FarmWorkerSlots && next < workers.Count; slot++)
                AssignInteraction(workers[next++], farm);
        for (int i = 0; i < s.OreWorkers && next < workers.Count && ore.Count > 0; i++)
            AssignInteraction(workers[next++], ore[i % ore.Count]);
        for (int i = 0; next < workers.Count && forest.Count > 0; i++)
            AssignInteraction(workers[next++], forest[i % forest.Count]);
    }

    private Entity? FirstProducer(Entity hq, string unit)
    {
        foreach (var e in _entities)
            if (e.Kind == EntityKind.Building && e.Owner == hq.Owner && e.Theatre == hq.Theatre && System.Array.IndexOf(Trains(e), unit) >= 0) return e;
        return null;
    }

    private Entity? FirstOwned(int player, string buildingKey)
    {
        int def = Content.Buildings.IndexOf(buildingKey);
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Building && e.Owner == player && e.DefIndex == def) return e;
        return null;
    }

    /// <summary>
    /// Places a completed building as close as possible to an anchor given in doubled local
    /// coordinates (so half tiles are integers), with a free tile all around it for paths.
    /// Ties go to the smallest local y then x, which mirrors the same way for every corner.
    /// </summary>
    private void PlaceScenarioBuilding(int theatre, MirrorFrame frame, int buildingDef, int owner, int anchorX2, int anchorY2)
    {
        int size = Content.Buildings[buildingDef].Size;
        int ax = anchorX2 / 2, ay = anchorY2 / 2, r = ScenarioPlacementRadius;
        long bestScore = long.MaxValue;
        (int X, int Y) best = (0, 0);
        for (int ly = ay - r; ly <= ay + r; ly++)
            for (int lx = ax - r; lx <= ax + r; lx++)
            {
                long dx = 2 * lx + size - 1 - anchorX2, dy = 2 * ly + size - 1 - anchorY2;
                long score = dx * dx + dy * dy;
                if (score >= bestScore) continue;
                var (x, y) = frame.ToMap(lx, ly, size);
                if (!_theatres[theatre].Map.CanPlace(x - 1, y - 1, size + 2)) continue;
                bestScore = score;
                best = (x, y);
            }
        if (bestScore == long.MaxValue)
            throw new System.InvalidOperationException($"No room for {Content.Buildings[buildingDef].Key} of player {owner} in scenario {Scenario.Key}.");
        SpawnBuilding(buildingDef, owner, best.X, best.Y, complete: true, theatre);
    }

    private Entity? NearestNode(int theatre, MirrorFrame frame, string key, int fromX2, int fromY2)
    {
        var nodes = NodesByDistance(theatre, frame, key, fromX2, fromY2);
        return nodes.Count > 0 ? nodes[0] : null;
    }

    /// <summary>Resource nodes of a kind within reach of the base, nearest first (ties by local y then x).</summary>
    private List<Entity> NodesByDistance(int theatre, MirrorFrame frame, string key, int fromX2, int fromY2)
    {
        int def = Content.Nodes.IndexOf(key);
        var found = new List<(long Score, int Ly, int Lx, Entity Node)>();
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.ResourceNode || e.Theatre != theatre || e.DefIndex != def) continue;
            int lx = frame.ToLocalX(e.TileX), ly = frame.ToLocalY(e.TileY);
            long dx = 2 * lx - fromX2, dy = 2 * ly - fromY2;
            long score = dx * dx + dy * dy;
            if (score <= 4L * ScenarioPlacementRadius * ScenarioPlacementRadius) found.Add((score, ly, lx, e));
        }
        found.Sort((a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.Ly != b.Ly ? a.Ly.CompareTo(b.Ly) : a.Lx.CompareTo(b.Lx));
        var result = new List<Entity>(found.Count);
        foreach (var f in found) result.Add(f.Node);
        return result;
    }

    /// <summary>
    /// Local coordinates of a base: origin on the headquarters corner, axes pointing toward the map
    /// centre. A building of local tiles [lx, lx + size - 1] lands on the mirrored map tiles.
    /// </summary>
    private readonly record struct MirrorFrame(int OriginX, int OriginY, int DirX, int DirY)
    {
        public MirrorFrame(Entity hq, int hqSize, int mapWidth, int mapHeight) : this(
            hq.TileX * 2 + hqSize < mapWidth ? hq.TileX : hq.TileX + hqSize - 1,
            hq.TileY * 2 + hqSize < mapHeight ? hq.TileY : hq.TileY + hqSize - 1,
            hq.TileX * 2 + hqSize < mapWidth ? 1 : -1,
            hq.TileY * 2 + hqSize < mapHeight ? 1 : -1) { }

        public int ToLocalX(int x) => (x - OriginX) * DirX;
        public int ToLocalY(int y) => (y - OriginY) * DirY;

        public (int X, int Y) ToMap(int lx, int ly, int size) => (
            DirX > 0 ? OriginX + lx : OriginX - lx - (size - 1),
            DirY > 0 ? OriginY + ly : OriginY - ly - (size - 1));
    }
}
