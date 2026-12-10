using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The orbit (plan-technique-age2.md, lots 7b and 7c): Cargos that mine, more Docks for population, defence
/// platforms, a fleet built against the enemy's (the triangle of lot 6b) that guards the Dock and strikes the enemy Dock, and the ways back to a lost map (a Return capsule
/// from the Dock, a Station module from a Pas de tir on the Earth). It keeps its own lists of the orbit, so every
/// order it gives names orbit units only, and Earth orders (the Pas de tir) name Earth workers only.
/// Inert in a match without orbit: it reads nothing and orders nothing, so an age 1 match is unchanged.
/// </summary>
internal sealed partial class OrbitModule
{
    private readonly List<Entity> _cargos = new();
    private readonly List<Entity> _fleet = new();
    private readonly List<Entity> _docks = new();
    private readonly List<Entity> _enemyFleet = new();
    private readonly List<Entity> _enemyDocks = new();
    private readonly List<Entity> _platforms = new();
    private readonly List<Entity> _habitats = new();
    private readonly List<Entity> _enemyPlatforms = new();
    private readonly List<Entity> _nodes = new();
    private readonly List<Entity> _threats = new();
    private readonly List<Entity> _targets = new();
    private readonly List<Entity> _local = new();
    private readonly Dictionary<int, int> _gatherers = new();
    private int _orbit = -1;
    /// <summary>Docks added to the level's own when the enemy holds nothing but the orbit.</summary>
    private const int PursuitDocks = 2;
    /// <summary>Credits in stock before a second Nanofabrique: what the army does not spend.</summary>
    private const int FloatingCredits = 1500;
    /// <summary>Orbital mass under which the Earth sends supplies, and Food over which it sends them anyway (it would lie unused).</summary>
    internal const int SupplyMassBelow = 1500, SpareFood = 2000;
    private bool _attacking;

    /// <summary>Strikes launched on an enemy Dock, for match summaries.</summary>
    public int Attacks { get; private set; }

    /// <summary>The match has an orbit: without it the module never runs (no reads, no orders).</summary>
    public static bool InPlay(Simulation sim) => sim.TheatreIndex(GameContent.OrbitTheatre) >= 0;

    public void Think(BotContext c, OrbitProfile p)
    {
        _orbit = c.Sim.TheatreIndex(GameContent.OrbitTheatre);
        if (_orbit < 0 || !c.Me.PlanetaryDone) return;
        Refresh(c);
        FeedConverters(c);
        bool holdOrbit = c.Me.InTheatre(_orbit);
        if (!holdOrbit)
        {
            _attacking = false;
            if (c.Me.InTheatre(Simulation.Ground)) ReturnToOrbit(c);
            return;
        }

        bool pursuit = EnemyOnlyInOrbit(c);
        // Mining comes before the capsule's savings: without the Earth, the Orbital mass left buys nothing but Cargos.
        Mine(c, p);
        // The Earth's spare Food and Credits go up as Cargos and Orbital mass (lot E2).
        Supplies.Launch(c, GameContent.OrbitSupplyKey, Simulation.Ground, GameContent.OrbitTheatre,
            Supplies.Short(c.Me.OrbitalMass, SupplyMassBelow) || c.Me.Food > Fix.FromInt(SpareFood));
        if (!c.Me.InTheatre(Simulation.Ground)) ReturnToEarth(c);
        Expand(c, p, pursuit);
        Fortify(c, p);
        BuildFleet(c, p, pursuit);
        Steer(c, p, pursuit);
        _scout.Think(c, _orbit, Home(), _cargos.Count, OrbitPopFree(c));
    }

    private readonly Scout _scout = new(GameContent.OrbitalProbeKey);

    private void Refresh(BotContext c)
    {
        _cargos.Clear(); _fleet.Clear(); _docks.Clear(); _enemyFleet.Clear(); _enemyDocks.Clear(); _nodes.Clear(); _gatherers.Clear();
        _platforms.Clear(); _enemyPlatforms.Clear(); _habitats.Clear();
        string anchor = c.Sim.Theatres[_orbit].Def.AnchorBuilding;
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Theatre != _orbit) continue;
            if (e.Kind == EntityKind.ResourceNode) { _nodes.Add(e); continue; }
            bool mine = e.Owner == c.Player;
            if (!mine && !c.Sim.AreEnemies(c.Player, e.Owner)) continue;
            if (e.Kind == EntityKind.Building)
            {
                string key = c.Sim.BuildingDef(e).Key;
                if (key == anchor) (mine ? _docks : _enemyDocks).Add(e);
                else if (key == GameContent.DefensePlatformKey) (mine ? _platforms : _enemyPlatforms).Add(e);
                else if (mine && key == GameContent.OrbitalHabitatKey) _habitats.Add(e);
                continue;
            }
            var def = c.Sim.UnitDef(e);
            if (mine && def.CanGather)
            {
                _cargos.Add(e);
                if (e.Order is OrderKind.Gather or OrderKind.ReturnCargo) _gatherers[e.GatherTargetId] = _gatherers.GetValueOrDefault(e.GatherTargetId) + 1;
            }
            else if (FleetMath.IsWarship(def)) (mine ? _fleet : _enemyFleet).Add(e);
        }
    }

    /// <summary>
    /// Half a minute of what the Nanofabriques and the Pas de tir burn stays away from the army: a converter without
    /// its inputs stands still, and the whole orbit then stops (no Advanced materials, so no Orbital mass, so no ship).
    /// </summary>
    private static void FeedConverters(BotContext c)
    {
        foreach (var b in c.Buildings)
            if (b.IsComplete && c.Sim.BuildingDef(b) is { DrawsLargestStock: false, ConsumesPerMinute: var feed } && feed != Cost.None) c.Reserve(feed.Percent(50));
    }

    /// <summary>The first complete Dock (smallest id): where the fleet waits and new Docks go.</summary>
    private Entity? Home()
    {
        foreach (var d in _docks) if (d.IsComplete) return d;
        return null;
    }

    /// <summary>
    /// An enemy holds the orbit but has no standing Centre de gouvernement on the Earth (lost, or only a capsule's
    /// site): the match ends only if its Dock falls. One that also holds the solar system is hunted here all the same:
    /// with its Dock down it is left with the system, where SolarModule hunts it in turn (lot 7b). The galaxy is not looked
    /// at either (lot 7a of plan-technique-age4.md): an enemy that holds only the galaxy has no Dock and is no pursuit here.
    /// </summary>
    private bool EnemyOnlyInOrbit(BotContext c)
    {
        foreach (var d in _enemyDocks)
        {
            bool earth = false;
            foreach (var b in c.EnemyBuildings)
                if (b.Owner == d.Owner && b.IsComplete && c.Sim.BuildingDef(b).IsHeadquarters) { earth = true; break; }
            if (!earth) return true;
        }
        return false;
    }

    // Ways back (section 3.7) ---------------------------------------------------------------------------

    /// <summary>The Earth is lost: a Return capsule from a Dock, saved for before any ship.</summary>
    private void ReturnToEarth(BotContext c)
    {
        var capsule = Returns.Unit(c, Delivery.ReturnCapsule);
        if (capsule == null || c.Sim.DeliveryBlocker(c.Player, capsule) != null) return;
        foreach (var dock in _docks)
            if (dock.IsComplete && dock.ProductionQueue.Count == 0) { Returns.TrainOrSave(c, dock, capsule); return; }
        // Every Dock busy: keep the price aside until one is free.
        c.Reserve(c.Price(capsule));
    }

    /// <summary>
    /// The orbit is lost while the Earth holds: a Station module from a Pas de tir. The Pas de tir itself comes with
    /// the age 2 economy (<see cref="EarthWish"/>), which the construction of the Earth builds.
    /// </summary>
    private void ReturnToOrbit(BotContext c)
    {
        var module = Returns.Unit(c, Delivery.StationModule);
        if (module == null || c.Hq == null || !c.Hq.IsComplete || c.Sim.DeliveryBlocker(c.Player, module) != null
            || Returns.Underway(c, Delivery.ReturnShuttle)) return;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || System.Array.IndexOf(c.Sim.BuildingDef(b).Trains, module.Key) < 0) continue;
            if (b.ProductionQueue.Count == 0) { Returns.TrainOrSave(c, b, module); return; }
        }
    }

    /// <summary>
    /// The age 2 economy of the Earth, next building to raise once the Planetary project is done: a Nanofabrique
    /// (Advanced materials) and a Pas de tir (Orbital mass, and the way back to the orbit), the Centre spatial first if
    /// it was lost. Then, up to the level's count, more of whichever stock runs short: every ship costs as much of one
    /// as of the other, and a Pas de tir burns the Advanced materials it launches; another Nanofabrique also waits for
    /// spare Credits, since it starves the army otherwise. Null in an age 1 match.
    /// </summary>
    public static string? EarthWish(Simulation sim, int player, OrbitProfile p)
    {
        var me = sim.Players[player];
        if (!me.PlanetaryDone || !InPlay(sim) || !me.InTheatre(Simulation.Ground)) return null;
        var pad = sim.Content.Buildings[GameContent.LaunchPadKey];
        int nano = 0, pads = 0, spaceports = 0;
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != player || e.Kind != EntityKind.Building || e.Theatre != Simulation.Ground) continue;
            string key = sim.BuildingDef(e).Key;
            if (key == GameContent.NanofactoryKey) nano++;
            else if (key == GameContent.LaunchPadKey) pads++;
            else if (System.Array.IndexOf(pad.RequiresBuildings, key) >= 0) spaceports++;
        }
        if (nano == 0) return GameContent.NanofactoryKey;
        if (pads < p.LaunchPads && spaceports == 0) return pad.RequiresBuildings[0];
        // One Pas de tir for the way back to the orbit; more only once the orbit's asteroids, which give Orbital mass
        // for nothing but a Cargo's time, are worked out (lot E2: the Pas de tir pays two Advanced materials for one).
        if (pads == 0) return GameContent.LaunchPadKey;
        bool massShort = me.OrbitalMass <= me.AdvancedMaterials;
        if (pads < p.LaunchPads && massShort && !OrbitHasMass(sim)) return GameContent.LaunchPadKey;
        // A Nanofabrique eats 240 Credits a minute whatever happens: another one only once the Earth floats them.
        if (nano < p.Nanofactories && !massShort && me.Credits > Fix.FromInt(FloatingCredits)) return GameContent.NanofactoryKey;
        return null;
    }

    /// <summary>Some deposit of the orbit still gives Orbital mass.</summary>
    private static bool OrbitHasMass(Simulation sim)
    {
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        foreach (var e in sim.Entities)
            if (e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == orbit && e.Amount > 0 && sim.NodeDef(e).Gives == ResourceKind.OrbitalMass) return true;
        return false;
    }

    /// <summary>Every stock the price needs (the orbit's own resources included), on top of what other modules reserved.</summary>
    private static bool Affordable(BotContext c, Cost cost) => c.Me.CanAfford(cost) && c.CanAfford(cost);

    // Economy -------------------------------------------------------------------------------------------

    private void Mine(BotContext c, OrbitProfile p)
    {
        var cargo = c.Sim.Content.Units[GameContent.CargoKey];
        int queued = 0;
        foreach (var d in _docks) foreach (int q in d.ProductionQueue) if (q == cargo.Index) queued++;
        // Outgunned (back on the orbit, or losing the fleet battle): ships first, mining once the fleet holds.
        bool outgunned = FleetMath.Strength(c, _enemyFleet, _fleet) > FleetMath.Strength(c, _fleet, _enemyFleet) && _cargos.Count > 0;
        if (!outgunned && _cargos.Count + queued < p.Cargos && HasOre() && PopRoom(c, cargo.Pop))
            foreach (var d in _docks)
                if (d.IsComplete && d.ProductionQueue.Count == 0 && Affordable(c, c.Price(cargo)))
                {
                    c.Issue(Command.Train(c.Player, d.Id, cargo.Index));
                    break;
                }

        bool wantHelium = WantsHelium(c);
        foreach (var u in _cargos)
        {
            // Helium-3 pays for a capsule only: once one is in stock, its Cargo goes back to the fleet's Orbital mass.
            if (!wantHelium && u.Order == OrderKind.Gather && HeliumDone(c) && c.Sim.Get(u.GatherTargetId) is { } on && on.Theatre == _orbit
                && on.Kind == EntityKind.ResourceNode && c.Sim.NodeDef(on).Gives == ResourceKind.Helium3
                && PickNode(c, u.Position, ResourceKind.OrbitalMass) is { } ore)
            {
                c.Issue(Command.Interact(c.Player, [u.Id], ore.Id));
                continue;
            }
            if (u.Order != OrderKind.Idle || c.Busy.Contains(u.Id)) continue;
            var kind = wantHelium ? ResourceKind.Helium3 : MinedKind(c);
            var node = PickNode(c, u.Position, kind) ?? PickNode(c, u.Position, null);
            if (node == null) continue;
            if (c.Sim.NodeDef(node).Gives == ResourceKind.Helium3) wantHelium = false;
            c.Issue(Command.Interact(c.Player, [u.Id], node.Id));
            _gatherers[node.Id] = _gatherers.GetValueOrDefault(node.Id) + 1;
        }
    }

    /// <summary>
    /// What an idle Cargo goes for: Orbital mass, which the orbit spends twice as much of, unless Advanced materials run
    /// shorter than half of it (the metal asteroids toward the globe, lot E2).
    /// </summary>
    private static ResourceKind MinedKind(BotContext c) =>
        c.Me.AdvancedMaterials * 2 < c.Me.OrbitalMass ? ResourceKind.AdvancedMaterials : ResourceKind.OrbitalMass;

    private bool HasOre()
    {
        foreach (var n in _nodes) if (n.Amount > 0) return true;
        return false;
    }

    /// <summary>
    /// Helium-3 pays only for the Return capsule (and the Étoile captive, which the bots do not build): one Cargo
    /// goes for it while the stock is short of a capsule's, the others bring Orbital mass for the fleet.
    /// </summary>
    private bool WantsHelium(BotContext c)
    {
        var capsule = Returns.Unit(c, Delivery.ReturnCapsule);
        if (capsule == null || c.Me.Helium3 >= Fix.FromInt(c.Price(capsule).Helium3)) return false;
        foreach (var n in _nodes)
            if (c.Sim.NodeDef(n).Gives == ResourceKind.Helium3 && _gatherers.GetValueOrDefault(n.Id) > 0) return false;
        return true;
    }

    private static bool HeliumDone(BotContext c) =>
        Returns.Unit(c, Delivery.ReturnCapsule) is not { } capsule || c.Me.Helium3 >= Fix.FromInt(c.Price(capsule).Helium3);

    /// <summary>Node of that kind (any when null) with the shortest round trip to a Dock, not full, away from enemy ships and Docks.</summary>
    private Entity? PickNode(BotContext c, FixVec2 from, ResourceKind? kind)
    {
        Entity? best = null;
        long bestScore = long.MaxValue;
        foreach (var n in _nodes)
        {
            if (n.Amount <= 0 || _gatherers.GetValueOrDefault(n.Id) >= c.Sim.NodeDef(n).MaxGatherers || Dangerous(c, n.Position)) continue;
            if (kind != null && c.Sim.NodeDef(n).Gives != kind) continue;
            var dock = NearestCompleteDock(n.Position);
            if (dock == null) return null;
            long score = 2 * Tiles(n.Position, dock.Position) + Tiles(n.Position, from) / 2;
            if (score < bestScore) { bestScore = score; best = n; }
        }
        return best;
    }

    private Entity? NearestCompleteDock(FixVec2 from)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var d in _docks)
        {
            if (!d.IsComplete) continue;
            long dist = BotContext.Dist2(d.Position, from);
            if (dist < bestD) { bestD = dist; best = d; }
        }
        return best;
    }

    private bool Dangerous(BotContext c, FixVec2 p)
    {
        if (c.Sim.DebrisDamageAt(_orbit, p) > 0) return true;
        foreach (var d in _enemyDocks) if (BotContext.Within(p, d.Position, 20)) return true;
        foreach (var e in _enemyFleet) if (BotContext.Within(p, e.Position, 8)) return true;
        return false;
    }

    private static long Tiles(FixVec2 a, FixVec2 b) => FixVec2.Distance(a, b).ToIntFloor();

    private int OrbitPopFree(BotContext c)
    {
        var grid = c.Me.EconomyIn(_orbit);
        int queued = 0;
        foreach (var d in _docks) foreach (int q in d.ProductionQueue) queued += c.Sim.Content.Units[q].Pop;
        return grid.PopCap - grid.PopUsed - queued;
    }

    private bool PopRoom(BotContext c, int pop) => OrbitPopFree(c) >= pop;

    /// <summary>
    /// One more Habitat orbital when the orbit's population runs short, up to the level's count (twice a Dock's room for
    /// a fifth of its price, lot E2), then one more Dock: the fleet needs room, and a Dock is also a production line.
    /// Built by the nearest idle Cargo, ring by ring around the first complete Dock.
    /// </summary>
    private void Expand(BotContext c, OrbitProfile p, bool pursuit)
    {
        foreach (var d in _docks) if (!d.IsComplete) { StaffSite(c, d); return; }
        foreach (var h in _habitats) if (!h.IsComplete) { StaffSite(c, h); return; }
        if (Home() is not { } home || OrbitPopFree(c) > 3) return;
        // Chasing an enemy left with only its orbit: the Earth pays for a bigger fleet than the level's usual one.
        int maxDocks = pursuit ? p.MaxDocks + PursuitDocks : p.MaxDocks;
        string? key = _habitats.Count < p.Habitats && c.Sim.Content.Buildings.Contains(GameContent.OrbitalHabitatKey) ? GameContent.OrbitalHabitatKey
            : _docks.Count < maxDocks ? c.Sim.Theatres[_orbit].Def.AnchorBuilding : null;
        if (key == null) return;
        var def = c.Sim.Content.Buildings[key];
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!Affordable(c, cost)) return;
        var spot = c.Sim.FindSite(c.Player, _orbit, def.Index, home.TileX, home.TileY, fromRing: def.Size + 2);
        var builder = spot == null ? null : FreeCargo(c, home.Position);
        if (builder == null) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot!.Value.X, spot.Value.Y));
        c.Reserve(cost);
    }

    private void StaffSite(BotContext c, Entity site)
    {
        foreach (var u in _cargos) if (u.Order == OrderKind.Build && u.TargetId == site.Id) return;
        if (FreeCargo(c, site.Position) is { } builder) c.Issue(Command.Interact(c.Player, [builder.Id], site.Id));
    }

    private Entity? FreeCargo(BotContext c, FixVec2 near)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var u in _cargos)
        {
            if (c.Busy.Contains(u.Id) || u.Order == OrderKind.Build) continue;
            long d = BotContext.Dist2(u.Position, near);
            if (d < bestD) { bestD = d; best = u; }
        }
        return best;
    }

    /// <summary>
    /// Defence platforms beside the home Dock, on the enemy's side: they outrange every ship, so a strike on the
    /// Dock has to get through them. Built by a Cargo once a few ships guard it, never ahead of a missing Dock.
    /// </summary>
    private void Fortify(BotContext c, OrbitProfile p)
    {
        foreach (var s in _platforms) if (!s.IsComplete) { StaffSite(c, s); return; }
        if (_platforms.Count >= p.Platforms || _fleet.Count < 2 || Home() is not { } home) return;
        foreach (var d in _docks) if (!d.IsComplete) return;
        var def = c.Sim.Content.Buildings[GameContent.DefensePlatformKey];
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!Affordable(c, cost)) return;
        var toward = c.Nearest(_enemyDocks, home.Position)?.Position ?? home.Position;
        var front = BotContext.Toward(home.Position, toward, 6);
        var spot = c.Sim.FindSite(c.Player, _orbit, def.Index, front.X.ToIntFloor(), front.Y.ToIntFloor());
        var builder = spot == null ? null : FreeCargo(c, home.Position);
        if (builder == null) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot!.Value.X, spot.Value.Y));
        c.Reserve(cost);
    }
}
