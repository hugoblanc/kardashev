using System;
using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The system's fleet: which ships to build, when to guard the ring, when to strike an enemy Forge. The line names no
/// ship: it builds the warships that its own buildings of the system train (the Chantier stellaire's Corvettes, Nuées and
/// Frégates of lot 6b), against what the enemy fields, and raises the first building of the content that trains one
/// when it has none. The ships with a role of their own (<see cref="Roles"/>: Voiles, Remorqueurs) are in SolarModule.Roles.cs.
/// </summary>
internal sealed partial class SolarModule
{
    private readonly List<Entity> _threats = new();
    private readonly List<Entity> _local = new();
    private readonly List<UnitDef> _ships = new();
    private bool _attacking;

    /// <summary>The warships the bot can train now in the system, in content order: what its complete buildings there train.</summary>
    private List<UnitDef> Ships(BotContext c)
    {
        _ships.Clear();
        foreach (var b in _buildings)
        {
            if (!b.IsComplete) continue;
            foreach (var key in c.Sim.BuildingDef(b).Trains)
            {
                var def = c.Sim.Content.Units[key];
                if (FleetMath.IsWarship(def) && !_ships.Contains(def) && Array.IndexOf(Roles, key) < 0) _ships.Add(def);
            }
        }
        _ships.Sort((a, b) => a.Index.CompareTo(b.Index));
        return _ships;
    }

    /// <summary>
    /// No building of the bot trains a warship in the system: it raises the first one of the content that does (the
    /// Chantier stellaire of lot 6b), beside its home Forge, once its economy stands. Nothing to do while the Forge trains ships.
    /// </summary>
    private void BuildYard(BotContext c)
    {
        if (CompleteSegments < EconomyFirst || Ships(c).Count > 0 || Home() is not { } home) return;
        foreach (var b in _buildings) if (TrainsWarship(c, c.Sim.BuildingDef(b))) return;
        foreach (var def in c.Sim.Content.Buildings.All)
            if (def.Theatre == GameContent.SolarTheatre && def.Key != GameContent.StellarForgeKey && TrainsWarship(c, def))
            {
                PlaceNear(c, def.Key, home.Position, 4);
                return;
            }
    }

    private static bool TrainsWarship(BotContext c, BuildingDef def)
    {
        foreach (var key in def.Trains)
            if (FleetMath.IsWarship(c.Sim.Content.Units[key])) return true;
        return false;
    }

    /// <summary>
    /// Ships up to the level's fleet (without cap when hunting an enemy left with only the system), once the economy
    /// stands or as soon as enemy ships come; each time the kind furthest below its wanted share, skipping one the stocks
    /// cannot pay (a Frégate without Helium-3).
    /// </summary>
    private void BuildFleet(BotContext c, SolarProfile p, bool pursuit)
    {
        FindThreats();
        if (CompleteSegments < EconomyFirst && _threats.Count == 0 && !pursuit) return;
        int fleetPop = 0;
        foreach (var u in _fleet) fleetPop += c.Sim.UnitDef(u).Pop;
        bool full = !pursuit && fleetPop >= p.FleetPop;
        var ships = Ships(c).ToArray();
        var wanted = WantedShares(c, ships);
        var have = new double[ships.Length];
        double total = 1;
        foreach (var u in _fleet)
        {
            var def = c.Sim.UnitDef(u);
            int k = Array.IndexOf(ships, def);
            if (k >= 0) have[k] += BotContext.Value(def.Cost);
            total += BotContext.Value(def.Cost);
        }
        foreach (var b in _buildings)
        {
            if (!b.IsComplete || b.ProductionQueue.Count > 0) continue;
            var role = RolePick(c, p, b);
            if (role != null && (!full || role.Key == GameContent.SolarSailKey) && Affordable(c, c.Price(role)) && PopFree(c) >= role.Pop)
            {
                c.Issue(Command.Train(c.Player, b.Id, role.Index));
                c.Reserve(c.Price(role));
                continue;
            }
            if (full) continue;
            UnitDef? pick = null;
            double gap = double.MinValue;
            for (int k = 0; k < ships.Length; k++)
            {
                if (Array.IndexOf(c.Sim.BuildingDef(b).Trains, ships[k].Key) < 0 || !Affordable(c, c.Price(ships[k]))) continue;
                double g = wanted[k] - have[k] / total;
                if (g > gap) { gap = g; pick = ships[k]; }
            }
            if (pick == null || PopFree(c) < pick.Pop) continue;
            c.Issue(Command.Train(c.Player, b.Id, pick.Index));
            c.Reserve(c.Price(pick));
            have[Array.IndexOf(ships, pick)] += BotContext.Value(pick.Cost);
            total += BotContext.Value(pick.Cost);
        }
    }

    /// <summary>Against an enemy fleet, the ship of ours with the best bonus against each of its armours, by value; otherwise an even mix.</summary>
    private double[] WantedShares(BotContext c, UnitDef[] ships)
    {
        var wanted = new double[ships.Length];
        // No yard yet: only the roles (none of them is a line ship) may be trained.
        if (ships.Length == 0) return wanted;
        double sum = 0;
        foreach (var e in _enemyFleet)
        {
            var def = c.Sim.UnitDef(e);
            double v = BotContext.Value(def.Cost);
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

    /// <summary>Enemy ships near what the bot holds in the system: its buildings (the ring's Segments among them) and its Essaims.</summary>
    private void FindThreats()
    {
        _threats.Clear();
        foreach (var e in _enemyFleet)
        {
            bool near = false;
            foreach (var b in _buildings) if (BotContext.Within(e.Position, b.Position, 14)) { near = true; break; }
            if (!near) foreach (var u in _swarms) if (BotContext.Within(e.Position, u.Position, 8)) { near = true; break; }
            if (near) _threats.Add(e);
        }
    }

    /// <summary>
    /// Guard first: every ship goes for the nearest enemy ship among the bot's buildings and Essaims. Then the enemy's Great
    /// Beam if one rises, else the nearest enemy Forge once strong enough (at once against an enemy left with only the
    /// system). Otherwise the fleet waits between the home Forge and the ring it guards.
    /// </summary>
    private void Steer(BotContext c, SolarProfile p, bool pursuit)
    {
        if (Home() is not { } home) { _attacking = false; return; }
        Raid(c, home.Position);
        if (_fleet.Count == 0) { _attacking = false; return; }
        var sun = FixVec2.TileCenter(SolarMapGenerator.Centre, SolarMapGenerator.Centre);
        var enemyBeam = GreatBeamModule.EnemyBeam(c, _enemyBuildings);
        // A Great Beam counting down wins the match: no raid at home is worth more than felling it.
        bool countdown = enemyBeam is { IsComplete: true };
        if (_threats.Count > 0 && !(_attacking && pursuit) && !countdown)
        {
            _attacking = false;
            foreach (var u in _fleet) AttackMove(c, u, c.Nearest(_threats, u.Position)!.Position);
            return;
        }
        var target = enemyBeam ?? NearestOpenForge(c, home.Position);
        if (target == null) { _attacking = false; Wait(c, home.Position, sun); return; }
        bool beam = c.Sim.BuildingDef(target).Key == GameContent.GreatBeamKey;
        if (_attacking && !beam && FallBack(c, p)) _attacking = false;
        else if (!_attacking && (beam || ReadyToStrike(c, p, pursuit))) { _attacking = true; Attacks++; }
        if (!_attacking) { Wait(c, home.Position, sun); return; }
        foreach (var u in _fleet) AttackMove(c, u, target.Position);
    }

    /// <summary>A shielded Forge takes no damage: shooting at it would only park the fleet on the enemy's doorstep.</summary>
    private Entity? NearestOpenForge(BotContext c, FixVec2 from)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var f in _enemyForges)
        {
            if (c.Sim.IsShielded(f)) continue;
            long d = BotContext.Dist2(f.Position, from);
            if (d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    private bool ReadyToStrike(BotContext c, SolarProfile p, bool pursuit)
    {
        int value = FleetMath.Value(c, _fleet);
        if (pursuit) return value >= p.AttackValue / 2 || PopFree(c) < 2;
        if (c.Minute < p.FirstAttackMinute || value < p.AttackValue) return false;
        if (p.AttackAdvantage <= 0) return true;
        double mine = FleetMath.Strength(c, _fleet, _enemyFleet), theirs = FleetMath.Strength(c, _enemyFleet, _fleet);
        // A full system goes anyway: two cautious bots must not wait for each other forever.
        return mine >= p.AttackAdvantage * theirs || PopFree(c) < 2 && value >= 2 * p.AttackValue;
    }

    /// <summary>The strike is losing where it fights: back home to join the next one.</summary>
    private bool FallBack(BotContext c, SolarProfile p)
    {
        if (p.RetreatRatio <= 0) return false;
        var center = BotContext.Centroid(_fleet);
        _local.Clear();
        foreach (var e in _enemyFleet) if (BotContext.Within(e.Position, center, 14)) _local.Add(e);
        if (_local.Count == 0) return false;
        return FleetMath.Strength(c, _fleet, _local) < p.RetreatRatio * FleetMath.Strength(c, _local, _fleet);
    }

    /// <summary>Each ship waits at its own spot, between the home Forge and the ring, toward the Sun.</summary>
    private void Wait(BotContext c, FixVec2 home, FixVec2 sun)
    {
        var staging = BotContext.Toward(home, sun, 8);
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
