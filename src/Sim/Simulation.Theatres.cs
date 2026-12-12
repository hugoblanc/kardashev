using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// Maps beyond the Earth (plan-technique-age2.md, sections 3.1, 3.7 and 3.8): creating the orbit, opening it to a
/// player, holding and losing a map, the productions that arrive on another map, and the building rules of each map.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// Index of the theatre with this content key in the match, -1 when the match does not have it. It may differ
    /// from <see cref="TheatreDef.Index"/> (the content order) when the sandbox adds test theatres, which play by
    /// the Earth's rules and share its key: this finds the Earth first.
    /// </summary>
    public int TheatreIndex(string key)
    {
        foreach (var t in _theatres)
            if (t.Def.Key == key) return t.Index;
        return -1;
    }

    /// <summary>
    /// Adds a map beyond the Earth with its resources, laid out by its generator from the match's seed and Earth size.
    /// Setup only, like every theatre: each generator draws from a stream of its own, never from the match's random generator. Opening it to a player is <see cref="OpenTheatre"/>.
    /// </summary>
    internal Theatre AddTheatreFor(TheatreDef def)
    {
        if (TheatreIndex(def.Key) >= 0) throw new System.InvalidOperationException($"The match already has its {def.Key} theatre.");
        var teams = new List<int>();
        foreach (var p in _players) teams.Add(p.Team);
        var layout = def.Generator switch
        {
            TheatreGenerator.Orbit => OrbitMapGenerator.Generate(teams, Setup.Seed, Setup.MapSize),
            TheatreGenerator.Solar => SolarMapGenerator.Generate(teams, Setup.Seed, Setup.MapSize),
            TheatreGenerator.Galaxy => GalaxyMapGenerator.Generate(teams.Count, Setup.Seed, Setup.MapSize),
            _ => throw new System.NotSupportedException($"No generator for the {def.Key} theatre ({def.Generator})."),
        };
        var theatre = AddTheatre(def, layout.Map, layout);
        foreach (var node in layout.Nodes)
            SpawnNode(Content.Nodes.IndexOf(node.NodeKey), node.X, node.Y, theatre.Index);
        AddRuins(theatre);
        return theatre;
    }

    /// <summary>
    /// The highest age among the maps of the match: its <see cref="MatchSetup.MaxAge"/> in a real match (Create adds every
    /// map up to it), the maps added in a sandbox. The state of a later age stays out of the hash below it.
    /// </summary>
    public int TopAge
    {
        get
        {
            int age = MatchSetup.FirstAge;
            foreach (var t in _theatres) age = System.Math.Max(age, t.Def.Age);
            return age;
        }
    }

    /// <summary>
    /// The theatre's anchor building, complete, in the player's start zone (in the galaxy, the wormhole's exit:
    /// <see cref="LandingZone"/>): on its anchor tile, or the nearest free spot.
    /// </summary>
    internal Entity SpawnStartAnchor(int player, Theatre theatre)
    {
        if (theatre.AnchorDef < 0 || player >= theatre.StartZones.Count)
            throw new System.InvalidOperationException($"Theatre {theatre.Def.Key} has no start for player {player}.");
        var zone = LandingZone(player, theatre);
        var spot = FindSite(player, theatre.Index, theatre.AnchorDef, zone.AnchorX, zone.AnchorY)
            ?? throw new System.InvalidOperationException($"No room for the anchor of player {player} on {theatre.Def.Key}.");
        return SpawnBuilding(theatre.AnchorDef, player, spot.X, spot.Y, complete: true, theatre.Index);
    }

    // Holding maps (section 3.8) ---------------------------------------------------------------------

    /// <summary>
    /// The gate of this map is passed (the Planetary project for the orbit): the player's anchor appears in its start
    /// zone, with the arrival units and stock of the map (<see cref="TheatreDef.ArrivalUnit"/>, <see cref="TheatreDef.ArrivalStock"/>).
    /// </summary>
    private void OpenTheatre(PlayerState p, string key, List<SimEvent> events)
    {
        var theatre = _theatres[TheatreIndex(key)];
        var anchor = SpawnStartAnchor(p.Index, theatre);
        SpawnArrivalUnits(p, anchor, theatre.Def, theatre.Def.ArrivalUnitCount);
        p.Refund(theatre.Def.ArrivalStock);
        CatchUp(p, anchor, LateMinutes(p.Index, theatre.Index), events);
        EnterTheatre(p, anchor, events);
    }

    private void SpawnArrivalUnits(PlayerState p, Entity anchor, TheatreDef def, int count)
    {
        if (def.ArrivalUnit == null) return;
        int unit = Content.Units.IndexOf(def.ArrivalUnit);
        for (int i = 0; i < count; i++) SpawnUnitNear(unit, p.Index, anchor);
    }

    private void EnterTheatre(PlayerState p, Entity anchor, List<SimEvent> events)
    {
        p.EnteredTheatres |= 1 << anchor.Theatre;
        p.MarkArrival(anchor.Theatre, Tick);
        events.Add(new SimEvent(SimEventType.TheatreOpened, anchor.Id, p.Index, Tick, anchor.Theatre, anchor.Theatre));
    }

    /// <summary>
    /// Whole minutes since the first enemy entered this map, when the player has not entered it yet, capped at the map's
    /// <see cref="TheatreDef.CatchUpMaxMinutes"/>; 0 when no enemy is there before it (lot E2: the late arrival's catch-up).
    /// Only enemies count: an ally already there does not shorten the head start the enemy has over this player.
    /// </summary>
    public int LateMinutes(int player, int theatre)
    {
        var def = _theatres[theatre].Def;
        if (_players[player].ArrivedAt(theatre) >= 0 || def.CatchUpMaxMinutes <= 0) return 0;
        int first = -1;
        foreach (var o in _players)
            if (AreEnemies(player, o.Index) && o.ArrivedAt(theatre) is >= 0 and var at && (first < 0 || at < first)) first = at;
        return first < 0 ? 0 : System.Math.Min((Tick - first) / (60 * TicksPerSecond), def.CatchUpMaxMinutes);
    }

    /// <summary>
    /// What a player who opens this map <paramref name="late"/> whole minutes after an enemy gets on top of the usual
    /// arrival (at most <see cref="TheatreDef.CatchUpMaxMinutes"/>): the stock, each unit with its count (arrival units
    /// first, then warships in list order), and the housing those units need, so that they do not fill the population.
    /// </summary>
    public (Cost Stock, List<(UnitDef Unit, int Count)> Units, BuildingDef? Housing, int HousingCount) CatchUpGift(TheatreDef def, int late)
    {
        var units = new List<(UnitDef Unit, int Count)>();
        late = System.Math.Min(late, def.CatchUpMaxMinutes);
        if (late <= 0) return (default, units, null, 0);
        if (def.ArrivalUnit != null && def.CatchUpUnitEveryMinutes > 0 && late / def.CatchUpUnitEveryMinutes > 0)
            units.Add((Content.Units[def.ArrivalUnit], late / def.CatchUpUnitEveryMinutes));
        var ships = def.CatchUpWarships;
        int total = late * def.CatchUpWarshipsPerMinute;
        for (int k = 0; k < ships.Length && k < total; k++)
            units.Add((Content.Units[ships[k]], (total - k + ships.Length - 1) / ships.Length));
        var housing = def.CatchUpHousing == null ? null : Content.Buildings[def.CatchUpHousing];
        int pop = 0;
        foreach (var (unit, count) in units) pop += unit.Pop * count;
        int rooms = housing == null || housing.PopProvided <= 0 ? 0 : (pop + housing.PopProvided - 1) / housing.PopProvided;
        return (def.CatchUpPerMinute.Percent(100 * late), units, housing, rooms);
    }

    /// <summary>
    /// A player who opens a map long after an enemy gets more on arrival (lot E2): stock for each minute late, an arrival
    /// unit every few minutes and warships each minute (decision 83), housed, up to a cap. The first one keeps its head
    /// start, the time to take the best deposits; the second one does not start from nothing against a grown economy, and
    /// can strike a Grand Faisceau that waits for it.
    /// </summary>
    private void CatchUp(PlayerState p, Entity anchor, int late, List<SimEvent> events)
    {
        if (late <= 0) return;
        var gift = CatchUpGift(_theatres[anchor.Theatre].Def, late);
        p.Refund(gift.Stock);
        // The housing first, complete beside the anchor, so that the units land around what is left free.
        for (int i = 0; i < gift.HousingCount; i++)
            if (FindSite(p.Index, anchor.Theatre, gift.Housing!.Index, anchor.TileX, anchor.TileY) is { } spot)
                SpawnBuilding(gift.Housing.Index, p.Index, spot.X, spot.Y, complete: true, anchor.Theatre);
        foreach (var (unit, count) in gift.Units)
            for (int i = 0; i < count; i++) SpawnUnitNear(unit.Index, p.Index, anchor);
        events.Add(new SimEvent(SimEventType.CatchUpGranted, anchor.Id, p.Index, Tick, late, anchor.Theatre));
    }

    /// <summary>The player's last anchor on this map fell: it leaves the map and everything it had there is destroyed.</summary>
    private void LeaveTheatre(PlayerState p, int theatre)
    {
        p.EnteredTheatres &= ~(1 << theatre);
        _events.Add(new SimEvent(SimEventType.TheatreLost, 0, p.Index, Tick, theatre, theatre));
        foreach (var e in _entities)
        {
            if (e.Owner != p.Index || e.Theatre != theatre || !e.Alive) continue;
            e.Hp = 0;
            Emit(SimEventType.EntityDied, e, p.Index);
            if (e.Kind == EntityKind.Unit) p.UnitsLost++;
        }
        DropTransits(p, theatre, countLost: true);
        CleanupDead();
    }

    // Productions that arrive on another map (section 3.7) ----------------------------------------------

    /// <summary>How a return lands on its map.</summary>
    private enum Arrival : byte
    {
        /// <summary>
        /// The map's anchor, complete, in the player's start zone (the Dock of the Station module and of the Return shuttle),
        /// with <see cref="DeliveryRoute.Units"/> of the map's arrival unit (the Essaim of the Vaisseau de retour).
        /// </summary>
        Anchor,
        /// <summary>The anchor, with the map's arrival units and its return stock (the Forge of the Swarm seed).</summary>
        Settlement,
        /// <summary>A site of the map's anchor and a few workers on the player's first Earth start (the Return capsule).</summary>
        GroundSite,
        /// <summary>A supply launch (lot E2): its unit beside the player's first anchor of a map it already holds, and its stock.</summary>
        Supply,
    }

    /// <summary>
    /// Each production for another map: the map it lands on, how, what the blocker says when that map's state forbids
    /// it (a return to a map the player already holds; a supply to a map it does not hold), where it arrives, for its
    /// tooltip (French), and how many arrival units come with an <see cref="Arrival.Anchor"/>. A new return or supply is
    /// one more row here, nothing else in the rules.
    /// </summary>
    private readonly record struct DeliveryRoute(Delivery Kind, string Theatre, Arrival Form, string Refusal, string Arrives, int Units = 0);

    private static readonly DeliveryRoute[] Deliveries =
    [
        new(Delivery.StationModule, GameContent.OrbitTheatre, Arrival.Anchor, "Vous tenez déjà l'orbite", "Arrive dans votre zone de départ de l'orbite."),
        new(Delivery.ReturnCapsule, GameContent.GroundTheatre, Arrival.GroundSite, "Vous tenez déjà la Terre", "Atterrit près de votre coin de départ sur Terre, ou au plus près s'il est occupé."),
        new(Delivery.SwarmSeed, GameContent.SolarTheatre, Arrival.Settlement, "Vous tenez déjà le système solaire",
            "Arrive dans votre secteur du système solaire : une Forge stellaire, deux Essaims de construction et un stock."),
        new(Delivery.ReturnShuttle, GameContent.OrbitTheatre, Arrival.Anchor, "Vous tenez déjà l'orbite", "Arrive dans votre zone de départ de l'orbite."),
        new(Delivery.OrbitSupply, GameContent.OrbitTheatre, Arrival.Supply, "Aucun Dock orbital à ravitailler", "Arrive à votre premier Dock orbital."),
        new(Delivery.SolarSupply, GameContent.SolarTheatre, Arrival.Supply, "Aucune Forge stellaire à ravitailler", "Arrive à votre première Forge stellaire."),
        // Age 4 (lot 4 of plan-technique-age4.md; design-age4-galactique.md, section 2.3).
        new(Delivery.GalacticSeed, GameContent.GalaxyTheatre, Arrival.Settlement, "Vous tenez déjà la galaxie",
            "Arrive à votre foyer du bras galactique : une Citadelle, deux Réplicateurs et un stock."),
        new(Delivery.GalacticReturn, GameContent.SolarTheatre, Arrival.Anchor, "Vous tenez déjà le système solaire",
            "Arrive dans votre secteur du système solaire : une Forge stellaire et un Essaim de construction, avec un stock.", Units: 1),
        new(Delivery.GalacticSupply, GameContent.GalaxyTheatre, Arrival.Supply, "Aucune Citadelle à ravitailler", "Arrive à votre première Citadelle."),
    ];

    private static DeliveryRoute DeliveryOf(UnitDef unit)
    {
        foreach (var d in Deliveries)
            if (d.Kind == unit.Delivers) return d;
        throw new System.InvalidOperationException($"No arrival for the return {unit.Key} ({unit.Delivers}).");
    }

    /// <summary>Where a return or a supply arrives, for its tooltip (French); "" for an ordinary unit.</summary>
    public static string ArrivalText(UnitDef unit) => unit.Delivers == Delivery.None ? "" : DeliveryOf(unit).Arrives;

    /// <summary>
    /// The age a return needs: the one that opens the later of its two maps (the Capsule from the orbit to the Earth
    /// needs age 2, as the Module from the Earth to the orbit).
    /// </summary>
    private int DeliveryAge(UnitDef unit) =>
        System.Math.Max(Content.Theatres[unit.Theatre].Age, Content.Theatres[DeliveryOf(unit).Theatre].Age);

    /// <summary>The gate that gives this age, for a blocker (French).</summary>
    public static string AgeRequirement(int age) => age switch
    {
        <= 2 => "Projet planétaire achevé requis",
        3 => "Premier Pétale achevé requis",
        _ => "Grand Faisceau achevé requis",
    };

    /// <summary>Why this return cannot be produced now, or null when it can (null too for an ordinary unit).</summary>
    public string? DeliveryBlocker(int player, UnitDef unit)
    {
        if (unit.Delivers == Delivery.None) return null;
        var p = _players[player];
        int target = DeliveryTheatre(unit);
        // First: in a match that never reaches that map (a Swarm seed at age 2), no gate would ever open it.
        if (target < 0) return "Carte absente de cette partie";
        int age = DeliveryAge(unit);
        if (p.Age < age) return AgeRequirement(age);
        var delivery = DeliveryOf(unit);
        // A supply goes to a map the player holds, one launch at a time per building (its queue); a return to a map it lost, one at a time.
        if (delivery.Form == Arrival.Supply) return p.InTheatre(target) ? null : delivery.Refusal;
        if (p.InTheatre(target)) return delivery.Refusal;
        if (IsTraining(player, unit.Index)) return "Déjà en production";
        return null;
    }

    /// <summary>Whether this production lands on another map the player already holds (a supply launch, lot E2): read from <see cref="Deliveries"/>.</summary>
    public static bool IsSupply(UnitDef unit) => unit.Delivers != Delivery.None && DeliveryOf(unit).Form == Arrival.Supply;

    /// <summary>
    /// The anchor a supply lands beside when it has no room for its unit yet (the population of that map is full), or null
    /// when it may land now; it then waits, like any production, and tells the player which map is full.
    /// </summary>
    private Entity? SupplyWaitsFor(PlayerState p, UnitDef unit)
    {
        if (!IsSupply(unit) || unit.SupplyUnit == null) return null;
        int target = DeliveryTheatre(unit);
        if (target < 0 || !p.InTheatre(target) || FirstAnchor(p.Index, target) is not { } anchor) return null;
        var grid = p.EconomyIn(target);
        return SupplyPop(unit) > 0 && grid.PopUsed + SupplyPop(unit) > grid.PopCap ? anchor : null;
    }

    /// <summary>Population the units of a supply take on the map they land on.</summary>
    public int SupplyPop(UnitDef unit) => unit.SupplyUnit == null ? 0 : Content.Units[unit.SupplyUnit].Pop * unit.SupplyUnitCount;

    /// <summary>Whether the match has the map this return lands on: the menus hide a return that could never be produced.</summary>
    public bool HasDeliveryMap(UnitDef unit) => unit.Delivers == Delivery.None || DeliveryTheatre(unit) >= 0;

    private int DeliveryTheatre(UnitDef unit) => TheatreIndex(DeliveryOf(unit).Theatre);

    private bool IsTraining(int player, int unitDef)
    {
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.ProductionItems.Contains(unitDef)) return true;
        return false;
    }

    /// <summary>
    /// A Station module or a Return shuttle becomes a Dock in the player's orbital start zone; a Return capsule becomes a
    /// Centre de gouvernement site with workers on the player's Earth start; a Swarm seed becomes a Forge with its
    /// Construction swarms and a stock in the system, a Galactic seed a Citadel with its Replicators and a stock in the
    /// galaxy, a Vaisseau de retour a Forge with one Essaim and its stock (<see cref="Deliveries"/>). No room to land (or the player already back
    /// there, which the blocker forbids): the price paid is given back.
    /// </summary>
    private void Deliver(Entity from, PlayerState p, UnitDef unit, Cost paid)
    {
        int target = DeliveryTheatre(unit);
        Entity? anchor = null;
        var route = DeliveryOf(unit);
        var form = route.Form;
        if (form == Arrival.Supply)
        {
            LandSupply(from, p, unit, paid, target);
            return;
        }
        if (target >= 0 && !p.InTheatre(target))
            anchor = form == Arrival.GroundSite ? LandCapsule(p) : LandAnchor(p, _theatres[target]);
        if (anchor == null)
        {
            p.Refund(paid);
            Emit(SimEventType.DeliveryFailed, from, p.Index, unit.Index);
            return;
        }
        RaiseArrivalShield(anchor);
        if (form == Arrival.Settlement)
        {
            SpawnArrivalUnits(p, anchor, _theatres[target].Def, _theatres[target].Def.ArrivalUnitCount);
            p.Refund(_theatres[target].Def.ReturnStock);
        }
        else SpawnArrivalUnits(p, anchor, _theatres[target].Def, route.Units);
        // Decision 85: a return may bring its own stock (the Vaisseau de retour's Advanced materials); none for the others.
        p.Refund(unit.SupplyStock);
        EnterTheatre(p, anchor, _events);
    }

    /// <summary>
    /// A supply launch arrives (lot E2): its unit beside the player's first anchor of the map, its stock in the national
    /// stocks. The map lost meanwhile (no anchor left): the price paid is given back, as for a return with no room.
    /// </summary>
    private void LandSupply(Entity from, PlayerState p, UnitDef unit, Cost paid, int target)
    {
        if (target < 0 || !p.InTheatre(target) || FirstAnchor(p.Index, target) is not { } anchor)
        {
            p.Refund(paid);
            Emit(SimEventType.DeliveryFailed, from, p.Index, unit.Index);
            return;
        }
        for (int i = 0; unit.SupplyUnit != null && i < unit.SupplyUnitCount; i++)
        {
            var landed = SpawnUnitNear(Content.Units.IndexOf(unit.SupplyUnit), p.Index, anchor);
            p.EconomyIn(target).PopUsed += UnitDef(landed).Pop;
            Emit(SimEventType.UnitTrained, landed, p.Index);
        }
        p.Refund(unit.SupplyStock);
        Emit(SimEventType.SupplyLanded, anchor, p.Index, unit.Index);
    }

    private Entity? LandAnchor(PlayerState p, Theatre theatre)
    {
        var zone = LandingZone(p.Index, theatre);
        var spot = FindSite(p.Index, theatre.Index, theatre.AnchorDef, zone.AnchorX, zone.AnchorY);
        return spot is { } s ? SpawnBuilding(theatre.AnchorDef, p.Index, s.X, s.Y, complete: true, theatre.Index) : null;
    }

    private Entity? LandCapsule(PlayerState p)
    {
        var earth = _theatres[Ground];
        var (x, y) = _groundStarts[p.Index];
        if (FindSite(p.Index, Ground, earth.AnchorDef, x, y) is not { } spot) return null;
        var site = SpawnBuilding(earth.AnchorDef, p.Index, spot.X, spot.Y, complete: false, Ground);
        var worker = Content.Units.IndexOf(GameContent.WorkerKey);
        for (int i = 0; i < Content.CapsuleWorkers; i++) AssignInteraction(SpawnUnitNear(worker, p.Index, site), site);
        return site;
    }

    /// <summary>Rings searched around a preferred spot for a landing: a capsule may find its old start built over.</summary>
    private const int LandingRings = 24;

    /// <summary>
    /// The nearest spot to (x, y) where the player may raise this building (<see cref="CanBuildAt"/>) with a free
    /// tile all around it, so that what lands there can walk out; ring by ring from <paramref name="fromRing"/>, then
    /// by y and x. Null when none. The bots place their orbital buildings with it too.
    /// </summary>
    public (int X, int Y)? FindSite(int player, int theatre, int buildingDef, int x, int y, int fromRing = 0)
    {
        var map = _theatres[theatre].Map;
        int size = Content.Buildings[buildingDef].Size;
        for (int ring = fromRing; ring <= LandingRings; ring++)
            for (int ty = y - ring; ty <= y + ring; ty++)
                for (int tx = x - ring; tx <= x + ring; tx++)
                {
                    if (System.Math.Max(System.Math.Abs(tx - x), System.Math.Abs(ty - y)) != ring) continue;
                    if (CanBuildAt(player, theatre, buildingDef, tx, ty) && map.CanPlace(tx - 1, ty - 1, size + 2)) return (tx, ty);
                }
        return null;
    }

    /// <summary>A satellite launched by a player who holds the orbit becomes a Constellation beside its Dock.</summary>
    private void PlaceConstellation(PlayerState p)
    {
        int orbit = TheatreIndex(GameContent.OrbitTheatre);
        if (orbit < 0 || !p.InTheatre(orbit)) return;
        var dock = FirstAnchor(p.Index, orbit);
        if (dock == null) return;
        var spawned = SpawnUnitNear(Content.Units.IndexOf(GameContent.ConstellationKey), p.Index, dock);
        Emit(SimEventType.UnitTrained, spawned, p.Index);
    }

    /// <summary>The player's complete anchor building with the smallest id on this map, or null.</summary>
    private Entity? FirstAnchor(int player, int theatre)
    {
        int def = _theatres[theatre].AnchorDef;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Building && e.DefIndex == def && e.IsComplete) return e;
        return null;
    }

    /// <summary>
    /// Whether <paramref name="player"/> may raise this building at (tileX, tileY) on this map: a building of the
    /// map (no Dock on the Earth, no Centre de gouvernement in orbit), free tiles, and outside another player's
    /// start zone. A Build command that fails it is ignored, before anything is paid.
    /// </summary>
    public bool CanBuildAt(int player, int theatre, int buildingDef, int tileX, int tileY)
    {
        var t = _theatres[theatre];
        var def = Content.Buildings[buildingDef];
        return def.Theatre == t.Def.Key
            && (t.Map.CanPlace(tileX, tileY, def.Size) || WallUnderGate(player, theatre, def, tileX, tileY) != null)
            && !t.InOtherStartZone(player, tileX, tileY, def.Size)
            && SiteAllows(player, t, def, tileX, tileY)
            && CaptureAllows(player, t, def, tileX, tileY)
            && ObjectivesAllow(t, def, tileX, tileY);
    }
}
