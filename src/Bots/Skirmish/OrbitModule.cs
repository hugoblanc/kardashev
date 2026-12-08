using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The orbit (plan-technique-age2.md, lot 7b): Cargos that mine, more Docks for population, a fleet of Fighters
/// and Frigates that guards the Dock and strikes the enemy Dock, and the ways back to a lost map (a Return capsule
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
    private readonly List<Entity> _nodes = new();
    private readonly List<Entity> _threats = new();
    private readonly List<Entity> _targets = new();
    private readonly List<Entity> _local = new();
    private readonly Dictionary<int, int> _gatherers = new();
    private readonly Placement _placement = new();
    private int _orbit = -1;
    /// <summary>Docks added to the level's own when the enemy holds nothing but the orbit.</summary>
    private const int PursuitDocks = 2;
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
        bool holdOrbit = c.Me.InTheatre(_orbit);
        if (!c.Me.InTheatre(Simulation.Ground)) ReturnToEarth(c);
        else if (!holdOrbit) ReturnToOrbit(c);
        if (!holdOrbit) { _attacking = false; return; }

        bool pursuit = EnemyOnlyInOrbit(c);
        Mine(c, p);
        Expand(c, p, pursuit);
        BuildFleet(c, p, pursuit);
        Steer(c, p, pursuit);
    }

    private void Refresh(BotContext c)
    {
        _cargos.Clear(); _fleet.Clear(); _docks.Clear(); _enemyFleet.Clear(); _enemyDocks.Clear(); _nodes.Clear(); _gatherers.Clear();
        string anchor = c.Sim.Theatres[_orbit].Def.AnchorBuilding;
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Theatre != _orbit) continue;
            if (e.Kind == EntityKind.ResourceNode) { _nodes.Add(e); continue; }
            bool mine = e.Owner == c.Player;
            if (!mine && !c.Sim.AreEnemies(c.Player, e.Owner)) continue;
            if (e.Kind == EntityKind.Building)
            {
                if (c.Sim.BuildingDef(e).Key == anchor) (mine ? _docks : _enemyDocks).Add(e);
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

    /// <summary>The orbit is lost while the Earth holds: a Pas de tir (after a spaceport), then a Station module.</summary>
    private void ReturnToOrbit(BotContext c)
    {
        var module = DeliveryUnit(c, Delivery.StationModule);
        if (module == null || c.Hq == null || !c.Hq.IsComplete) return;
        string? padKey = null;
        foreach (var def in c.Sim.Content.Buildings.All)
            if (System.Array.IndexOf(def.Trains, module.Key) >= 0) { padKey = def.Key; break; }
        if (padKey == null) return;
        foreach (var b in c.Buildings)
        {
            if (c.Sim.BuildingDef(b).Key != padKey || !b.IsComplete) continue;
            if (b.ProductionQueue.Count == 0 && c.Sim.DeliveryBlocker(c.Player, module) == null) TrainOrSave(c, b, module);
            return;
        }
        if (c.CountBuildings(padKey) > 0) return;
        var pad = c.Sim.Content.Buildings[padKey];
        foreach (var required in pad.RequiresBuildings)
            if (c.CountBuildings(required) == 0) { BuildOnEarth(c, c.Sim.Content.Buildings[required]); return; }
        if (c.Sim.MeetsRequirements(c.Player, pad)) BuildOnEarth(c, pad);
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

    private void BuildOnEarth(BotContext c, BuildingDef def)
    {
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!Affordable(c, cost)) { c.Reserve(cost); return; }
        var spot = _placement.Find(c, def.Size, c.Hq!.Position, 4, 26, 1, avoidResources: true);
        if (spot == null) return;
        Entity? builder = null;
        foreach (var w in c.Workers)
            if (!c.Busy.Contains(w.Id) && w.Order != OrderKind.Build && w.CarryAmount <= Fix.FromInt(5)) { builder = w; break; }
        if (builder == null) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.Value.X, spot.Value.Y));
        c.Reserve(cost);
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
        bool outgunned = Strength(c, _enemyFleet) > Strength(c, _fleet) && _cargos.Count > 0;
        if (!outgunned && _cargos.Count + queued < p.Cargos && HasOre() && PopRoom(c, cargo.Pop))
            foreach (var d in _docks)
                if (d.IsComplete && d.ProductionQueue.Count == 0 && Affordable(c, cargo.Cost))
                {
                    c.Issue(Command.Train(c.Player, d.Id, cargo.Index));
                    break;
                }

        foreach (var u in _cargos)
        {
            if (u.Order != OrderKind.Idle || c.Busy.Contains(u.Id)) continue;
            var node = PickNode(c, u.Position);
            if (node == null) continue;
            c.Issue(Command.Interact(c.Player, [u.Id], node.Id));
            _gatherers[node.Id] = _gatherers.GetValueOrDefault(node.Id) + 1;
        }
    }

    private bool HasOre()
    {
        foreach (var n in _nodes) if (n.Amount > 0) return true;
        return false;
    }

    /// <summary>Node with the shortest round trip to a Dock, not full, away from enemy ships and Docks.</summary>
    private Entity? PickNode(BotContext c, FixVec2 from)
    {
        Entity? best = null;
        long bestScore = long.MaxValue;
        foreach (var n in _nodes)
        {
            if (n.Amount <= 0 || _gatherers.GetValueOrDefault(n.Id) >= c.Sim.NodeDef(n).MaxGatherers || Dangerous(n.Position)) continue;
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

    private bool Dangerous(FixVec2 p)
    {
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
        var spot = DockSpot(c, def, home);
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

    /// <summary>Ring by ring around the home Dock, a footprint the rules accept with a free tile around it.</summary>
    private (int X, int Y)? DockSpot(BotContext c, BuildingDef def, Entity home)
    {
        var map = c.Sim.Theatres[_orbit].Map;
        int cx = home.TileX, cy = home.TileY;
        for (int r = def.Size + 2; r <= 24; r++)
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

    /// <summary>Frigates and Fighters by value share, up to the level's fleet (the whole orbit when chasing an enemy that only holds its Dock).</summary>
    private void BuildFleet(BotContext c, OrbitProfile p, bool pursuit)
    {
        var frigate = c.Sim.Content.Units["frigate"];
        var fighter = c.Sim.Content.Units["fighter"];
        int fleetPop = 0;
        double frigateValue = 0, total = 1;
        foreach (var u in _fleet)
        {
            var def = c.Sim.UnitDef(u);
            fleetPop += def.Pop;
            total += BotContext.Value(def.Cost);
            if (def.Index == frigate.Index) frigateValue += BotContext.Value(def.Cost);
        }
        if (!pursuit && fleetPop >= p.FleetPop) return;
        foreach (var d in _docks)
        {
            if (!d.IsComplete || d.ProductionQueue.Count > 0) continue;
            var pick = frigateValue / total < p.FrigateShare ? frigate : fighter;
            if (!PopRoom(c, pick.Pop) || !Affordable(c, pick.Cost)) return;
            c.Issue(Command.Train(c.Player, d.Id, pick.Index));
            total += BotContext.Value(pick.Cost);
            if (pick == frigate) frigateValue += BotContext.Value(pick.Cost);
        }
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
        double mine = Strength(c, _fleet), theirs = Strength(c, _enemyFleet);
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
        return Strength(c, _fleet) < p.RetreatRatio * Strength(c, _local);
    }

    private int FleetValue(BotContext c)
    {
        int v = 0;
        foreach (var u in _fleet) v += c.Value(u);
        return v;
    }

    /// <summary>Value weighted by remaining hit points: the orbit's ships have no counter table yet (lot 6b).</summary>
    private static double Strength(BotContext c, List<Entity> ships)
    {
        double s = 0;
        foreach (var u in ships)
        {
            var def = c.Sim.UnitDef(u);
            s += BotContext.Value(def.Cost) * (double)u.Hp / def.Hp;
        }
        return s;
    }

    /// <summary>Each ship waits at its own spot, a few tiles from the Dock toward the target.</summary>
    private void Wait(BotContext c, FixVec2 home, FixVec2 toward)
    {
        var staging = BotContext.Toward(home, toward, 8);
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
