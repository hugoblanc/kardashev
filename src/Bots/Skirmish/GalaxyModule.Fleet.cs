using System;
using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The galaxy's fleet (design-age4-galactique.md, sections 5 and 10): the triangle Sentinelle > Brise-coque > Vaisseau-monde
/// weighed by <see cref="FleetMath"/> against what the enemy fields, Lanceurs relativistes beside the line once there is a
/// Citadel, a Bastion or a Cerveau to fell; the yard, the Portals (the routing through them is the simulation's, decision 111)
/// and the Bastions. The fleet guards the bot's stars and its Cerveau, goes at once for an enemy Cerveau or for the stars of
/// an enemy counting down its Type III, and otherwise strikes the enemy's stars out of its start zone, then its Citadel.
/// </summary>
internal sealed partial class GalaxyModule
{
    private readonly List<Entity> _threats = new();
    private readonly List<Entity> _local = new();
    private readonly List<UnitDef> _ships = new();
    private bool _attacking;
    /// <summary>Exotic matter in stock from which the bot raises one more yard.</summary>
    private const int ExoticToSpare = 600;

    private static bool IsLauncher(UnitDef def) => (def.BaseUnit ?? def.Key) == GameContent.RelativisticLauncherKey;

    /// <summary>The line ships the bot can train now (the Lanceur apart): what its complete buildings of the galaxy train.</summary>
    private List<UnitDef> Ships(BotContext c)
    {
        _ships.Clear();
        foreach (var b in _buildings)
        {
            if (!b.IsComplete) continue;
            foreach (var key in c.Sim.Trains(b))
            {
                var def = c.Sim.Content.Units[key];
                if (FleetMath.IsWarship(def) && !IsLauncher(def) && !_ships.Contains(def)) _ships.Add(def);
            }
        }
        _ships.Sort((a, b) => a.Index.CompareTo(b.Index));
        return _ships;
    }

    /// <summary>The Chantiers galactiques, beside the home Citadel toward the black hole, as soon as there is one Collector.</summary>
    private void BuildYard(BotContext c, GalaxyProfile p)
    {
        if (Count(c, GameContent.GalacticYardKey) >= p.Yards || Rising(c, GameContent.GalacticYardKey) || Home() is not { } home) return;
        if (Count(c, GameContent.StellarCollectorKey) == 0 && _enemyFleet.Count == 0) return;
        // One more yard only while the Exotic matter piles up faster than the yards spend it.
        if (Count(c, GameContent.GalacticYardKey) > 0 && c.Me.ExoticMatter < Fix.FromInt(ExoticToSpare)) return;
        PlaceNear(c, GameContent.GalacticYardKey, BotContext.Toward(home.Position, Centre(c), 8), 0);
    }

    /// <summary>The black hole's centre, the middle of the map.</summary>
    private FixVec2 Centre(BotContext c)
    {
        var hub = c.Sim.Theatres[_galaxy].Hub;
        return FixVec2.FromInts(hub.X, hub.Y);
    }

    /// <summary>
    /// Ships up to the level's fleet (without cap when hunting an enemy left with only the galaxy); each time the kind furthest
    /// below its wanted share, and a Lanceur while the line lacks them and there is something to besiege.
    /// </summary>
    private void BuildFleet(BotContext c, GalaxyProfile p, bool pursuit)
    {
        FindThreats(c);
        int fleetPop = 0, launchers = 0, line = 0;
        foreach (var u in _fleet)
        {
            var d = c.Sim.UnitDef(u);
            fleetPop += d.Pop;
            if (IsLauncher(d)) launchers++; else line++;
        }
        if (!pursuit && fleetPop >= p.FleetPop) return;
        var ships = Ships(c).ToArray();
        var wanted = WantedShares(c, ships);
        var have = new double[ships.Length];
        double total = 1;
        foreach (var u in _fleet)
        {
            var def = c.Sim.UnitDef(u);
            int k = Array.IndexOf(ships, def);
            if (k >= 0) have[k] += FleetMath.ShipValue(def.Cost);
            total += FleetMath.ShipValue(def.Cost);
        }
        var launcher = c.Sim.Content.Units[c.Sim.UnitFor(c.Player, GameContent.RelativisticLauncherKey)];
        launchers += Queued(c, launcher.Key);
        bool siege = (_enemyCitadels.Count > 0 || EnemyBrain(c) != null) && FleetMath.Value(c, _fleet) >= p.AttackValue / 3;
        foreach (var b in _buildings)
        {
            if (!b.IsComplete || b.ProductionQueue.Count >= p.ShipQueue) continue;
            var trains = c.Sim.Trains(b);
            if (siege && launchers < Math.Min(p.Launchers, 1 + line / 5) && Array.IndexOf(trains, launcher.Key) >= 0
                && c.CanPay(c.Price(launcher)) && PopFree(c) >= launcher.Pop)
            {
                c.Issue(Command.Train(c.Player, b.Id, launcher.Index));
                c.Reserve(c.Price(launcher));
                launchers++;
                continue;
            }
            UnitDef? pick = null;
            double gap = double.MinValue;
            for (int k = 0; k < ships.Length; k++)
            {
                if (Array.IndexOf(trains, ships[k].Key) < 0 || !c.CanPay(c.Price(ships[k]))) continue;
                double g = wanted[k] - have[k] / total;
                if (g > gap) { gap = g; pick = ships[k]; }
            }
            if (pick == null || PopFree(c) < pick.Pop) continue;
            c.Issue(Command.Train(c.Player, b.Id, pick.Index));
            c.Reserve(c.Price(pick));
            have[Array.IndexOf(ships, pick)] += FleetMath.ShipValue(pick.Cost);
            total += FleetMath.ShipValue(pick.Cost);
        }
    }

    /// <summary>Against an enemy fleet, the ship of ours with the best bonus against each of its armours, by value; otherwise an even mix.</summary>
    private double[] WantedShares(BotContext c, UnitDef[] ships)
    {
        var wanted = new double[ships.Length];
        if (ships.Length == 0) return wanted;
        double sum = 0;
        foreach (var e in _enemyFleet)
        {
            var def = c.Sim.UnitDef(e);
            double v = FleetMath.ShipValue(def.Cost);
            wanted[FleetMath.BestAgainst(ships, def.Armor)] += v;
            sum += v;
        }
        if (sum <= 0)
        {
            for (int k = 0; k < ships.Length; k++) wanted[k] = 1.0 / ships.Length;
            return wanted;
        }
        for (int k = 0; k < ships.Length; k++) wanted[k] /= sum;
        return wanted;
    }

    /// <summary>
    /// What the fleet must answer at home: enemy ships near the bot's buildings or Replicators, and enemy Collectors in the
    /// disk of a star the bot has Collectors in (a star disputed is a star lost for the Type III).
    /// </summary>
    private void FindThreats(BotContext c)
    {
        _threats.Clear();
        foreach (var e in _enemyFleet)
        {
            bool near = false;
            foreach (var b in _buildings) if (BotContext.Within(e.Position, b.Position, 14)) { near = true; break; }
            if (!near) foreach (var u in _replicators) if (BotContext.Within(e.Position, u.Position, 8)) { near = true; break; }
            if (near) _threats.Add(e);
        }
        foreach (var b in _enemyBuildings)
            if (HoldsStar(c, b) && c.Sim.StarOf(b) is var s and >= 0 && _mine[s] > 0 && !c.Sim.IsShielded(b)) _threats.Add(b);
    }

    /// <summary>An enemy Cerveau en couches, rising or complete, that can be hit.</summary>
    private Entity? EnemyBrain(BotContext c) => _enemyBrain != null && !c.Sim.IsShielded(_enemyBrain) ? _enemyBrain : null;

    private bool BrainThreatened()
    {
        if (_brain == null) return false;
        foreach (var t in _threats) if (BotContext.Within(t.Position, _brain.Position, 16)) return true;
        return false;
    }

    /// <summary>
    /// Guard first, unless a complete enemy Cerveau counts down while the bot's own is safe: every ship goes for the nearest
    /// threat. Then a complete enemy Cerveau, or the stars of an enemy near its Type III, at once; otherwise, once strong
    /// enough, a rising enemy Cerveau, the enemy's stars out of its start zone and then its nearest Citadel (at once against an
    /// enemy left with only the galaxy). Otherwise the fleet waits by the bot's Cerveau, or between its home Citadel and the black hole.
    /// </summary>
    private void Steer(BotContext c, GalaxyProfile p, bool pursuit)
    {
        if (Home() is not { } home || _fleet.Count == 0) { _attacking = false; return; }
        var brain = EnemyBrain(c);
        bool urgent = brain is { IsComplete: true };
        if (_threats.Count > 0 && (!urgent || BrainThreatened()) && !(_attacking && pursuit))
        {
            _attacking = false;
            foreach (var u in _fleet) FleetMath.AttackMove(c, u, c.Nearest(_threats, u.Position)!.Position);
            return;
        }
        var own = _brain;
        Entity? target = brain;
        if (target == null && DisputeTeam(c) is { } team && FleetMath.Value(c, _fleet) >= p.AttackValue / 3)
        {
            target = ExposedStarBuilding(c, home.Position, team);
            urgent = target != null;
        }
        target ??= ExposedStarBuilding(c, home.Position, null) ?? NearestOpenCitadel(c, home.Position);
        if (target == null) { _attacking = false; Guard(c, home.Position, own); return; }
        if (_attacking && !urgent && FleetMath.Losing(c, _fleet, _enemyFleet, _local, p.RetreatRatio)) _attacking = false;
        else if (!_attacking && (urgent || ReadyToStrike(c, p, pursuit))) { _attacking = true; Attacks++; }
        if (!_attacking) { Guard(c, home.Position, own); return; }
        if (pursuit && c.Sim.BuildingDef(target).Key != GameContent.LayeredBrainKey) target = NearestOpenCitadel(c, home.Position) ?? target;
        foreach (var u in _fleet) FleetMath.AttackMove(c, u, target.Position);
    }

    /// <summary>
    /// The enemy Collector (of that team, or any) nearest to <paramref name="from"/> in a star out of its owner's start zone:
    /// raze it and the star is no longer theirs. Null when none.
    /// </summary>
    private Entity? ExposedStarBuilding(BotContext c, FixVec2 from, int? team)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var b in _enemyBuildings)
        {
            if (!HoldsStar(c, b) || c.Sim.IsShielded(b) || team != null && c.Sim.Players[b.Owner].Team != team) continue;
            if (c.Sim.StarOf(b) is not (var s and >= 0) || Star(c, s).Seat == b.Owner) continue;
            long d = BotContext.Dist2(b.Position, from);
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    /// <summary>A shielded Citadel takes no damage: shooting at it would only park the fleet on the enemy's doorstep.</summary>
    private Entity? NearestOpenCitadel(BotContext c, FixVec2 from)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var f in _enemyCitadels)
        {
            if (c.Sim.IsShielded(f)) continue;
            long d = BotContext.Dist2(f.Position, from);
            if (d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    private bool ReadyToStrike(BotContext c, GalaxyProfile p, bool pursuit)
    {
        int value = FleetMath.Value(c, _fleet);
        if (pursuit) return value >= p.AttackValue / 2 || PopFree(c) < 2;
        if (MinutesIn(c) < p.FirstAttackMinute || value < p.AttackValue) return false;
        if (p.AttackAdvantage <= 0) return true;
        double mine = FleetMath.Strength(c, _fleet, _enemyFleet), theirs = FleetMath.Strength(c, _enemyFleet, _fleet);
        // A full galaxy goes anyway: two cautious bots must not wait for each other forever.
        return mine >= p.AttackAdvantage * theirs || PopFree(c) < 2 && value >= 2 * p.AttackValue;
    }

    /// <summary>Each ship waits at its own spot: beside the bot's Cerveau, else between the home Citadel and the black hole.</summary>
    private void Guard(BotContext c, FixVec2 home, Entity? brain) =>
        FleetMath.Hold(c, _fleet, brain != null ? BotContext.Toward(brain.Position, home, 6) : BotContext.Toward(home, Centre(c), 12));

    // Portals and Bastions ------------------------------------------------------------------------------------------

    /// <summary>
    /// Portals once the fleet is worth half a strike (Normal and above): the first beside the home Citadel, the next at the
    /// front, by the bot's Cerveau or its star the farthest from home, so that the fleet reaches its territory in seconds.
    /// </summary>
    private void BuildPortals(BotContext c, GalaxyProfile p)
    {
        int portals = Count(c, GameContent.PortalKey);
        if (portals >= p.Portals || Rising(c, GameContent.PortalKey) || Home() is not { } home || FleetMath.Value(c, _fleet) < p.AttackValue / 2) return;
        if (portals == 0) { PlaceNear(c, GameContent.PortalKey, BotContext.Toward(home.Position, Centre(c), 6), 0); return; }
        if (_brain is { } brain && !PortalNear(c, brain.Position))
        {
            PlaceNear(c, GameContent.PortalKey, BotContext.Toward(brain.Position, home.Position, 8), 0);
            return;
        }
        int far = -1;
        long farD = 0;
        for (int s = 0; s < _mine.Length; s++)
        {
            if (_mine[s] == 0 || _holders[s] != c.Me.Team) continue;
            long d = BotContext.Dist2(Star(c, s).Centre, home.Position);
            if (d > farD && !PortalNear(c, Star(c, s).Centre)) { farD = d; far = s; }
        }
        if (far >= 0 && farD > BotContext.Tiles2(60)) PlaceNear(c, GameContent.PortalKey, BotContext.Toward(Star(c, far).Centre, home.Position, Star(c, far).Outer + 3), 0);
    }

    private bool PortalNear(BotContext c, FixVec2 at)
    {
        foreach (var b in _buildings)
            if (c.Sim.BuildingDef(b).Key == GameContent.PortalKey && BotContext.Within(b.Position, at, 25)) return true;
        return false;
    }

    /// <summary>Bastions beside the bot's Cerveau en couches: its defence while the fleet is away (design, section 10).</summary>
    private void BuildBastions(BotContext c, GalaxyProfile p)
    {
        if (_brain is not { } brain || Home() is not { } home || Rising(c, GameContent.BastionKey)) return;
        int near = 0;
        foreach (var b in _buildings)
            if (c.Sim.BuildingDef(b).Key == GameContent.BastionKey && BotContext.Within(b.Position, brain.Position, 12)) near++;
        if (near >= p.Bastions) return;
        PlaceNear(c, GameContent.BastionKey, BotContext.Toward(brain.Position, Centre(c), 6), 0);
    }
}
