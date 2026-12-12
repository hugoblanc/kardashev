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
        DevelopTheatre(hqs, GameContent.OrbitTheatre, scenario.OrbitBuildings, scenario.OrbitUnits);
        DevelopTheatre(hqs, GameContent.SolarTheatre, scenario.SolarBuildings, scenario.SolarUnits);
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
        GrantStartTechs(p, s);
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

        SpawnGroups(hq, s.Army);
    }

    /// <summary>
    /// Each group by its nation's version: the unit that replaces the common one, or for a combat unit the nation adds
    /// beside it, its <see cref="NationAi.UniqueSharePercent"/> of the count, as its bots would train them. Beside the
    /// first building that trains it on the anchor's map, else beside the anchor.
    /// </summary>
    private void SpawnGroups(Entity anchor, IReadOnlyList<ArmyGroup> groups)
    {
        var p = _players[anchor.Owner];
        foreach (var (common, count) in groups)
        {
            string unit = UnitFor(p.Index, common);
            int own = 0;
            string? added = unit == common ? AddedVersion(p, common) : null;
            if (added != null) own = (count * Content.Nations[p.NationIndex].Ai.UniqueSharePercent + 50) / 100;
            for (int i = 0; i < count; i++)
            {
                string key = i < own ? added! : unit;
                var home = FirstProducer(anchor, key) ?? anchor;
                SpawnUnitNear(Content.Units[key].Index, p.Index, home);
            }
        }
    }

    /// <summary>The combat unit this player's nation adds beside the common one (Replaces: false) at its age, or null.</summary>
    private string? AddedVersion(PlayerState p, string common)
    {
        if (p.NationIndex < 0) return null;
        foreach (var nu in Content.Nations[p.NationIndex].UniqueUnits)
        {
            var def = Content.Units[nu.Unit];
            if (!nu.Replaces && def.BaseUnit == common && def.Age <= p.Age && def.Damage > 0) return nu.Unit;
        }
        return null;
    }

    /// <summary>
    /// The technologies of <see cref="ScenarioDef.NeutralTechsBelowAge"/> and <see cref="ScenarioDef.ArmyTier"/>: common
    /// (or this nation's) neutral ones with no exclusion, climate, genius or launch about them, whose prerequisite is granted too.
    /// </summary>
    private void GrantStartTechs(PlayerState p, ScenarioDef s)
    {
        if (s.NeutralTechsBelowAge <= 0 && s.ArmyTier <= 0) return;
        // Until nothing more comes: a prerequisite listed after the technology that needs it is granted on a later pass.
        for (bool granted = true; granted;)
        {
            granted = false;
            foreach (var t in Content.Techs.All)
            {
                if (p.HasTech(t.Index) || !IsStartTech(t, p, s)) continue;
                if (t.Requires != null && !p.HasTech(Content.Techs.IndexOf(t.Requires))) continue;
                p.TechTicks[t.Index] = Tick;
                granted = true;
            }
        }
    }

    /// <summary>
    /// A technology a start of age gives: of an earlier age or an army tier it reaches, neutral, and no choice of the player's
    /// (neither side of an exclusion, the game checks both, nor a launch, a repeat, the genius' refusal, a climate tier).
    /// </summary>
    private bool IsStartTech(TechDef t, PlayerState p, ScenarioDef s)
    {
        bool wanted = t.Tier > 0 ? t.Tier <= s.ArmyTier : t.Age < s.NeutralTechsBelowAge;
        if (!wanted || t.Tag != EthicsTag.Neutral || t.Excludes != null || t.Repeatable || t.IsLaunch || t.ExcludesGenius
            || t.RequiresClimateTier > 0 || !GameContent.ForNation(t.Nation, p.Nation)) return false;
        foreach (var other in Content.Techs.All)
            if (other.Excludes == t.Key) return false;
        return true;
    }

    /// <summary>
    /// A map opened "before" tick 0 and already developed: its buildings, then its units, every player in turn one building
    /// at a time so that none takes the best spots of a shared place (the capture disk) first.
    /// </summary>
    private void DevelopTheatre(List<Entity> hqs, string theatreKey, IReadOnlyList<string> buildings, IReadOnlyList<ArmyGroup> units)
    {
        if (buildings.Count == 0 && units.Count == 0) return;
        int theatre = TheatreIndex(theatreKey);
        if (theatre < 0) return;
        var anchors = new List<Entity>();
        foreach (var hq in hqs)
            if (FirstAnchor(hq.Owner, theatre) is { } anchor) anchors.Add(anchor);
        foreach (var key in buildings)
            foreach (var anchor in anchors) PlaceNearAnchor(anchor, Content.Buildings[key]);
        foreach (var anchor in anchors) SpawnGroups(anchor, units);
        RecomputePlayerStats();
    }

    /// <summary>
    /// A completed building near this anchor (a Dock, a Forge): in its capture disk for a Segment, else on the nearest spot
    /// the player may build on with a free tile all around. Distances and ties are measured in the frame of the anchor seen
    /// from the map's centre, which turns with the seats (SeatRotation): every seat gets the same layout.
    /// </summary>
    private void PlaceNearAnchor(Entity anchor, BuildingDef def)
    {
        int theatre = anchor.Theatre;
        if (StandsInStarDisk(def))
        {
            var (sx, sy) = NearestStarSite(anchor.Owner, theatre, def, anchor.TileX, anchor.TileY)
                ?? throw new System.InvalidOperationException($"No room for {def.Key} of player {anchor.Owner} in scenario {Scenario.Key}.");
            SpawnBuilding(def.Index, anchor.Owner, sx, sy, complete: true, theatre);
            return;
        }
        var map = _theatres[theatre].Map;
        int anchorSize = BuildingDef(anchor).Size;
        long ax = 2L * anchor.TileX + anchorSize, ay = 2L * anchor.TileY + anchorSize;
        long dx = ax - map.Width, dy = ay - map.Height;
        (long D, long Cross, long Dot) best = (long.MaxValue, 0, 0);
        (int X, int Y)? at = null;
        int r = ScenarioPlacementRadius + anchorSize;
        for (int y = anchor.TileY - r; y <= anchor.TileY + r; y++)
            for (int x = anchor.TileX - r; x <= anchor.TileX + r; x++)
            {
                long ox = 2L * x + def.Size - ax, oy = 2L * y + def.Size - ay;
                var score = (ox * ox + oy * oy, dx * oy - dy * ox, dx * ox + dy * oy);
                if (score.CompareTo(best) >= 0) continue;
                if (!map.CanPlace(x - 1, y - 1, def.Size + 2) || !CanBuildAt(anchor.Owner, theatre, def.Index, x, y)) continue;
                best = score;
                at = (x, y);
            }
        if (at is not { } spot) throw new System.InvalidOperationException($"No room for {def.Key} of player {anchor.Owner} in scenario {Scenario.Key}.");
        SpawnBuilding(def.Index, anchor.Owner, spot.X, spot.Y, complete: true, theatre);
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
