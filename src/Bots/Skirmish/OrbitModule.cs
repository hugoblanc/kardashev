using System;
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
internal sealed class OrbitModule
{
    private readonly List<Entity> _cargos = new();
    private readonly List<Entity> _fleet = new();
    private readonly List<Entity> _docks = new();
    private readonly List<Entity> _enemyFleet = new();
    private readonly List<Entity> _enemyDocks = new();
    private readonly List<Entity> _platforms = new();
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
        if (!c.Me.InTheatre(Simulation.Ground)) ReturnToEarth(c);
        Expand(c, p, pursuit);
        Fortify(c, p);
        BuildFleet(c, p, pursuit);
        Steer(c, p, pursuit);
    }

    private void Refresh(BotContext c)
    {
        _cargos.Clear(); _fleet.Clear(); _docks.Clear(); _enemyFleet.Clear(); _enemyDocks.Clear(); _nodes.Clear(); _gatherers.Clear();
        _platforms.Clear(); _enemyPlatforms.Clear();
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
                continue;
            }
            var def = c.Sim.UnitDef(e);
            if (mine && def.CanGather)
            {
                _cargos.Add(e);
                if (e.Order is OrderKind.Gather or OrderKind.ReturnCargo) _gatherers[e.GatherTargetId] = _gatherers.GetValueOrDefault(e.GatherTargetId) + 1;
            }
            else if (IsWarship(def)) (mine ? _fleet : _enemyFleet).Add(e);
        }
    }

    /// <summary>
    /// Half a minute of what the Nanofabriques and the Pas de tir burn stays away from the army: a converter without
    /// its inputs stands still, and the whole orbit then stops (no Advanced materials, so no Orbital mass, so no ship).
    /// </summary>
    private static void FeedConverters(BotContext c)
    {
        foreach (var b in c.Buildings)
            if (b.IsComplete && c.Sim.BuildingDef(b).ConsumesPerMinute is var feed && feed != Cost.None) c.Reserve(feed.Percent(50));
    }

    /// <summary>The first complete Dock (smallest id): where the fleet waits and new Docks go.</summary>
    private Entity? Home()
    {
        foreach (var d in _docks) if (d.IsComplete) return d;
        return null;
    }

    private static bool IsWarship(UnitDef def) => def.Damage > 0 && !def.CanGather && def.Speed > Fix.Zero;

    /// <summary>
    /// An enemy holds the orbit but has no standing Centre de gouvernement on the Earth (lost, or only a capsule's
    /// site): the match ends only if its Dock falls.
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
        var capsule = DeliveryUnit(c, Delivery.ReturnCapsule);
        if (capsule == null || c.Sim.DeliveryBlocker(c.Player, capsule) != null) return;
        foreach (var dock in _docks)
            if (dock.IsComplete && dock.ProductionQueue.Count == 0) { TrainOrSave(c, dock, capsule); return; }
        // Every Dock busy: keep the price aside until one is free.
        c.Reserve(capsule.Cost);
    }

    /// <summary>
    /// The orbit is lost while the Earth holds: a Station module from a Pas de tir. The Pas de tir itself comes with
    /// the age 2 economy (<see cref="EarthWish"/>), which the construction of the Earth builds.
    /// </summary>
    private void ReturnToOrbit(BotContext c)
    {
        var module = DeliveryUnit(c, Delivery.StationModule);
        if (module == null || c.Hq == null || !c.Hq.IsComplete || c.Sim.DeliveryBlocker(c.Player, module) != null) return;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || System.Array.IndexOf(c.Sim.BuildingDef(b).Trains, module.Key) < 0) continue;
            if (b.ProductionQueue.Count == 0) { TrainOrSave(c, b, module); return; }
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
        if (pads == 0) return GameContent.LaunchPadKey;
        bool massShort = me.OrbitalMass <= me.AdvancedMaterials;
        if (pads < p.LaunchPads && massShort) return GameContent.LaunchPadKey;
        // A Nanofabrique eats 240 Credits a minute whatever happens: another one only once the Earth floats them.
        if (nano < p.Nanofactories && !massShort && me.Credits > Fix.FromInt(FloatingCredits)) return GameContent.NanofactoryKey;
        return null;
    }

    private static UnitDef? DeliveryUnit(BotContext c, Delivery kind)
    {
        foreach (var u in c.Sim.Content.Units.All)
            if (u.Delivers == kind) return u;
        return null;
    }

    /// <summary>Trains it when affordable, otherwise keeps its price away from every later purchase.</summary>
    private static void TrainOrSave(BotContext c, Entity building, UnitDef unit)
    {
        if (Affordable(c, unit.Cost)) c.Issue(Command.Train(c.Player, building.Id, unit.Index));
        c.Reserve(unit.Cost);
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
        bool outgunned = Strength(c, _enemyFleet, _fleet) > Strength(c, _fleet, _enemyFleet) && _cargos.Count > 0;
        if (!outgunned && _cargos.Count + queued < p.Cargos && HasOre() && PopRoom(c, cargo.Pop))
            foreach (var d in _docks)
                if (d.IsComplete && d.ProductionQueue.Count == 0 && Affordable(c, cargo.Cost))
                {
                    c.Issue(Command.Train(c.Player, d.Id, cargo.Index));
                    break;
                }

        bool wantHelium = WantsHelium(c);
        foreach (var u in _cargos)
        {
            // Helium-3 pays for a capsule only: once one is in stock, its Cargo goes back to the fleet's materials.
            if (!wantHelium && u.Order == OrderKind.Gather && HeliumDone(c) && c.Sim.Get(u.GatherTargetId) is { } on
                && on.Kind == EntityKind.ResourceNode && c.Sim.NodeDef(on).Gives == ResourceKind.Helium3
                && PickNode(c, u.Position, ResourceKind.AdvancedMaterials) is { } ore)
            {
                c.Issue(Command.Interact(c.Player, [u.Id], ore.Id));
                continue;
            }
            if (u.Order != OrderKind.Idle || c.Busy.Contains(u.Id)) continue;
            var kind = wantHelium ? ResourceKind.Helium3 : ResourceKind.AdvancedMaterials;
            var node = PickNode(c, u.Position, kind) ?? PickNode(c, u.Position, null);
            if (node == null) continue;
            if (c.Sim.NodeDef(node).Gives == ResourceKind.Helium3) wantHelium = false;
            c.Issue(Command.Interact(c.Player, [u.Id], node.Id));
            _gatherers[node.Id] = _gatherers.GetValueOrDefault(node.Id) + 1;
        }
    }

    private bool HasOre()
    {
        foreach (var n in _nodes) if (n.Amount > 0) return true;
        return false;
    }

    /// <summary>
    /// Helium-3 pays only for the Return capsule (and the Étoile captive, which the bots do not build): one Cargo
    /// goes for it while the stock is short of a capsule's, the others bring Advanced materials for the fleet.
    /// </summary>
    private bool WantsHelium(BotContext c)
    {
        var capsule = DeliveryUnit(c, Delivery.ReturnCapsule);
        if (capsule == null || c.Me.Helium3 >= Fix.FromInt(capsule.Cost.Helium3)) return false;
        foreach (var n in _nodes)
            if (c.Sim.NodeDef(n).Gives == ResourceKind.Helium3 && _gatherers.GetValueOrDefault(n.Id) > 0) return false;
        return true;
    }

    private static bool HeliumDone(BotContext c) =>
        DeliveryUnit(c, Delivery.ReturnCapsule) is not { } capsule || c.Me.Helium3 >= Fix.FromInt(capsule.Cost.Helium3);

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
    /// One more Dock when the orbit's population runs short: the fleet needs room. Built by the nearest idle Cargo,
    /// ring by ring around the first complete Dock.
    /// </summary>
    private void Expand(BotContext c, OrbitProfile p, bool pursuit)
    {
        foreach (var d in _docks) if (!d.IsComplete) { StaffSite(c, d); return; }
        // Chasing an enemy left with only its orbit: the Earth pays for a bigger fleet than the level's usual one.
        int maxDocks = pursuit ? p.MaxDocks + PursuitDocks : p.MaxDocks;
        if (Home() is not { } home || _docks.Count >= maxDocks || OrbitPopFree(c) > 3) return;
        var def = c.Sim.Content.Buildings[c.Sim.Theatres[_orbit].Def.AnchorBuilding];
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!Affordable(c, cost)) return;
        var spot = Spot(c, def, home.TileX, home.TileY, def.Size + 2);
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
        var spot = Spot(c, def, front.X.ToIntFloor(), front.Y.ToIntFloor(), 0);
        var builder = spot == null ? null : FreeCargo(c, home.Position);
        if (builder == null) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot!.Value.X, spot.Value.Y));
        c.Reserve(cost);
    }

    /// <summary>Ring by ring around a tile, a footprint the rules accept with a free tile around it.</summary>
    private (int X, int Y)? Spot(BotContext c, BuildingDef def, int cx, int cy, int fromRing)
    {
        var map = c.Sim.Theatres[_orbit].Map;
        for (int r = fromRing; r <= 24; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (System.Math.Abs(dx) != r && System.Math.Abs(dy) != r) continue;
                    int x = cx + dx, y = cy + dy;
                    if (c.Sim.CanBuildAt(c.Player, _orbit, def.Index, x, y) && map.CanPlace(x - 1, y - 1, def.Size + 2)) return (x, y);
                }
        return null;
    }

    // Fleet ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Ships up to the level's fleet (the whole orbit when chasing an enemy that only holds its Dock), each time the
    /// kind furthest below its wanted share of the fleet's value. A Torpilleur short only of Compute gives way to the next.
    /// </summary>
    private void BuildFleet(BotContext c, OrbitProfile p, bool pursuit)
    {
        int fleetPop = 0;
        foreach (var u in _fleet) fleetPop += c.Sim.UnitDef(u).Pop;
        if (!pursuit && fleetPop >= p.FleetPop) return;
        var ships = Ships(c);
        var wanted = WantedShares(c, p, ships);
        var have = new double[ships.Length];
        double total = 1;
        foreach (var u in _fleet)
        {
            var def = c.Sim.UnitDef(u);
            int k = System.Array.IndexOf(ships, def);
            if (k >= 0) have[k] += BotContext.Value(def.Cost);
            total += BotContext.Value(def.Cost);
        }
        foreach (var d in _docks)
        {
            if (!d.IsComplete || d.ProductionQueue.Count > 0) continue;
            UnitDef? pick = null;
            double gap = double.MinValue;
            // Wanted ships first; when the only one wanted lacks Compute, the best of the others rather than none.
            for (int pass = 0; pass < 2 && pick == null; pass++)
                for (int k = 0; k < ships.Length; k++)
                {
                    if (pass == 0 && wanted[k] <= 0 || c.Me.Compute < Fix.FromInt(ships[k].Cost.Compute)) continue;
                    double g = wanted[k] - have[k] / total;
                    if (g > gap) { gap = g; pick = ships[k]; }
                }
            if (pick == null || !PopRoom(c, pick.Pop) || !Affordable(c, pick.Cost)) return;
            c.Issue(Command.Train(c.Player, d.Id, pick.Index));
            have[System.Array.IndexOf(ships, pick)] += BotContext.Value(pick.Cost);
            total += BotContext.Value(pick.Cost);
        }
    }

    /// <summary>The three ships of the triangle (lot 6b): Chasseur, Frégate, Torpilleur.</summary>
    private static UnitDef[] Ships(BotContext c) =>
        [c.Sim.Content.Units[GameContent.FighterKey], c.Sim.Content.Units[GameContent.FrigateKey], c.Sim.Content.Units[GameContent.TorpedoKey]];

    /// <summary>
    /// Share of the fleet's value wanted in each ship. A bot that reads the enemy builds against what it fields: for
    /// each ship of the enemy, the one of ours with the biggest bonus against its armour, and Torpilleurs against
    /// Plateformes. With nothing to read (or a blind level), the level's Frégates and Chasseurs.
    /// </summary>
    private double[] WantedShares(BotContext c, OrbitProfile p, UnitDef[] ships)
    {
        var wanted = new double[ships.Length];
        double sum = 0;
        if (p.Counters)
        {
            foreach (var e in _enemyFleet)
            {
                var def = c.Sim.UnitDef(e);
                double v = BotContext.Value(def.Cost);
                wanted[BestAgainst(ships, def.Armor)] += v;
                sum += v;
            }
            foreach (var e in _enemyPlatforms)
            {
                double v = BotContext.Value(c.Sim.BuildingDef(e).Cost);
                wanted[BestAgainst(ships, ArmorClass.Building)] += v;
                sum += v;
            }
        }
        if (sum <= 0)
        {
            wanted[0] = 1 - p.FrigateShare;
            wanted[1] = p.FrigateShare;
            return wanted;
        }
        for (int k = 0; k < wanted.Length; k++) wanted[k] /= sum;
        return wanted;
    }

    private static int BestAgainst(UnitDef[] ships, ArmorClass armor)
    {
        int best = 0;
        double bestEdge = double.MinValue;
        for (int k = 0; k < ships.Length; k++)
        {
            double edge = 1 + BonusPercent(ships[k], armor) / 100.0;
            if (edge > bestEdge) { bestEdge = edge; best = k; }
        }
        return best;
    }

    private static int BonusPercent(UnitDef def, ArmorClass armor)
    {
        foreach (var b in def.Bonuses) if (b.Against == armor) return b.Percent;
        return 0;
    }

    /// <summary>Defend the Docks and Cargos first; otherwise strike the nearest enemy Dock when strong enough, or wait beside our Dock.</summary>
    private void Steer(BotContext c, OrbitProfile p, bool pursuit)
    {
        if (_fleet.Count == 0 || Home() is not { } homeDock) { _attacking = false; return; }
        FindThreats();
        _targets.Clear();
        foreach (var d in _enemyDocks) if (!c.Sim.IsShielded(d)) _targets.Add(d);
        var home = homeDock.Position;
        // A shielded Dock takes no damage: shooting at it would only park the fleet on the enemy's doorstep.
        var target = c.Nearest(_targets, home);
        if (_threats.Count > 0 && !(_attacking && pursuit))
        {
            _attacking = false;
            foreach (var u in _fleet)
            {
                var threat = c.Nearest(_threats, u.Position)!;
                AttackMove(c, u, threat.Position);
            }
            return;
        }
        if (target == null) { _attacking = false; Wait(c, home, home); return; }
        if (_attacking && FallBack(c, p)) _attacking = false;
        else if (!_attacking && ReadyToStrike(c, p, pursuit)) { _attacking = true; Attacks++; }
        // Our own Petal standing: the fleet waits beside it, where PetalModule guards it, not by the Dock.
        if (!_attacking && c.Sim.FindPetal(c.Player) is { } petal) { Wait(c, petal.Position, petal.Position); return; }
        if (!_attacking) { Wait(c, home, target.Position); return; }
        foreach (var u in _fleet) AttackMove(c, u, target.Position);
    }

    private void FindThreats()
    {
        _threats.Clear();
        foreach (var e in _enemyFleet)
        {
            bool near = false;
            foreach (var d in _docks) if (BotContext.Within(e.Position, d.Position, 18)) { near = true; break; }
            if (!near) foreach (var u in _cargos) if (BotContext.Within(e.Position, u.Position, 8)) { near = true; break; }
            if (near) _threats.Add(e);
        }
    }

    private bool ReadyToStrike(BotContext c, OrbitProfile p, bool pursuit)
    {
        if (!pursuit && c.Minute < p.FirstAttackMinute) return false;
        double mine = Strength(c, _fleet, _enemyFleet), theirs = Strength(c, _enemyFleet, _fleet) + PlatformStrength(c);
        int needed = pursuit ? p.AttackValue / 2 : p.AttackValue;
        if (FleetValue(c) < needed && !(pursuit && OrbitPopFree(c) < 2)) return false;
        if (p.AttackAdvantage <= 0) return true;
        double advantage = pursuit ? 1.0 : p.AttackAdvantage;
        // A full orbit goes anyway: two cautious bots must not wait for each other forever.
        return mine >= advantage * theirs || OrbitPopFree(c) < 2 && FleetValue(c) >= 2 * needed;
    }

    /// <summary>The strike is losing where it fights: back home to join the next one.</summary>
    private bool FallBack(BotContext c, OrbitProfile p)
    {
        if (p.RetreatRatio <= 0) return false;
        var center = BotContext.Centroid(_fleet);
        _local.Clear();
        foreach (var e in _enemyFleet) if (BotContext.Within(e.Position, center, 14)) _local.Add(e);
        if (_local.Count == 0) return false;
        return Strength(c, _fleet, _local) < p.RetreatRatio * Strength(c, _local, _fleet);
    }

    private int FleetValue(BotContext c)
    {
        int v = 0;
        foreach (var u in _fleet) v += c.Value(u);
        return v;
    }

    /// <summary>
    /// Value weighted by remaining hit points and by the triangle: each ship counts for its bonus against the ships it
    /// faces, on average by their value (a Chasseur facing only Torpilleurs counts double).
    /// </summary>
    private static double Strength(BotContext c, List<Entity> ships, List<Entity> against)
    {
        double s = 0, faced = 0;
        foreach (var e in against) faced += BotContext.Value(c.Sim.UnitDef(e).Cost);
        foreach (var u in ships)
        {
            var def = c.Sim.UnitDef(u);
            double edge = 1;
            if (faced > 0)
            {
                edge = 0;
                foreach (var e in against)
                {
                    var foe = c.Sim.UnitDef(e);
                    edge += (1 + BonusPercent(def, foe.Armor) / 100.0) * BotContext.Value(foe.Cost) / faced;
                }
            }
            s += BotContext.Value(def.Cost) * (double)u.Hp / def.Hp * edge;
        }
        return s;
    }

    /// <summary>Enemy platforms guarding the Dock the fleet would strike: their value, by remaining hit points.</summary>
    private double PlatformStrength(BotContext c)
    {
        double s = 0;
        foreach (var e in _enemyPlatforms)
        {
            if (!e.IsComplete || c.Nearest(_targets, e.Position) is not { } dock || !BotContext.Within(e.Position, dock.Position, 14)) continue;
            var def = c.Sim.BuildingDef(e);
            s += BotContext.Value(def.Cost) * (double)e.Hp / def.Hp;
        }
        return s;
    }

    /// <summary>Each ship waits at its own spot, a few tiles from the Dock toward the target.</summary>
    private void Wait(BotContext c, FixVec2 home, FixVec2 toward)
    {
        var staging = BotContext.Toward(home, toward, 8);
        // Out of the debris fields: they wear down every ship that idles in them.
        foreach (int tiles in (ReadOnlySpan<int>)[3, 14])
            if (c.Sim.DebrisDamageAt(_orbit, staging) > 0) staging = BotContext.Toward(home, toward, tiles);
        foreach (var u in _fleet)
        {
            int k = u.Id * 17 % 25;
            var spot = new FixVec2(staging.X + Fix.Cents(150) * (k % 5 - 2), staging.Y + Fix.Cents(150) * (k / 5 - 2));
            if (BotContext.Within(u.Position, spot, 2)) continue;
            AttackMove(c, u, spot);
        }
    }

    /// <summary>Re-issued only when the goal moved, so ships keep shooting what they engaged on the way.</summary>
    private static void AttackMove(BotContext c, Entity u, FixVec2 goal)
    {
        if (c.Busy.Contains(u.Id)) return;
        if (u.Order is OrderKind.AttackMove or OrderKind.Attack && BotContext.Within(u.TargetPos, goal, 3)) return;
        if (u.Order == OrderKind.Attack && u.TargetId != 0) return;
        c.Issue(Command.AttackMove(c.Player, [u.Id], goal));
    }
}
