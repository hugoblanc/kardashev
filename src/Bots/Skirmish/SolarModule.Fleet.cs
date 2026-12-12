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
            foreach (var key in c.Sim.Trains(b))
            {
                var def = c.Sim.Content.Units[key];
                if (FleetMath.IsWarship(def) && !_ships.Contains(def) && Array.IndexOf(Roles, def.BaseUnit ?? key) < 0) _ships.Add(def);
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
            if (k >= 0) have[k] += FleetMath.ShipValue(def.Cost);
            total += FleetMath.ShipValue(def.Cost);
        }
        foreach (var b in _buildings)
        {
            if (!b.IsComplete || b.ProductionQueue.Count > 0) continue;
            var role = RolePick(c, p, b);
            if (role != null && (!full || (role.BaseUnit ?? role.Key) == GameContent.SolarSailKey) && Affordable(c, c.Price(role)) && PopFree(c) >= role.Pop)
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
                if (Array.IndexOf(c.Sim.Trains(b), ships[k].Key) < 0 || !Affordable(c, c.Price(ships[k]))) continue;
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
        // No yard yet: only the roles (none of them is a line ship) may be trained.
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
        var sun = Sun(c);
        var enemyBeam = GreatBeamModule.EnemyBeam(c, _enemyBuildings);
        // A Great Beam counting down wins the match: no raid at home is worth more than felling it. One still waiting for
        // the enemies (lot 0) is a target like a Forge, struck once ready, until its countdown is about to start.
        bool waiting = enemyBeam is { IsComplete: true } && GreatBeamModule.FarFromCountdown(c, enemyBeam.Owner);
        bool countdown = enemyBeam is { IsComplete: true } && !waiting;
        if (_threats.Count > 0 && !(_attacking && pursuit) && !countdown)
        {
            _attacking = false;
            foreach (var u in _fleet) FleetMath.AttackMove(c, u, c.Nearest(_threats, u.Position)!.Position);
            return;
        }
        // Our own Grand Faisceau stands (decision 83): the match is ours if it lasts, so the fleet guards it rather than
        // strike a Forge, and the late enemy's catch-up fleet finds it there. Not once it opened the galaxy (lot 7a): it has nothing left to win.
        var ownBeam = !c.Me.GreatBeamDone && c.Sim.FindGreatBeam(c.Player) is { IsComplete: true } b ? b : null;
        var target = enemyBeam ?? (ownBeam == null ? NearestOpenForge(c, home.Position) : null);
        if (target == null) { _attacking = false; Guard(c, home.Position, sun, ownBeam); return; }
        bool beam = c.Sim.BuildingDef(target).Key == GameContent.GreatBeamKey && !waiting;
        if (_attacking && !beam && FleetMath.Losing(c, _fleet, _enemyFleet, _local, p.RetreatRatio)) _attacking = false;
        else if (!_attacking && (beam || waiting && ReadyForWaitingBeam(c, p, target) || ReadyToStrike(c, p, pursuit))) { _attacking = true; Attacks++; }
        if (!_attacking) { Guard(c, home.Position, sun, ownBeam); return; }
        foreach (var u in _fleet) FleetMath.AttackMove(c, u, target.Position);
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
        // The Forge struck fires too (decision 79): its guns weigh what a Plateforme de défense's do, as in orbit.
        if (_enemyForges.Count > 0) theirs += BotContext.Value(c.Sim.Content.Buildings[GameContent.DefensePlatformKey].Cost);
        // A full system goes anyway: two cautious bots must not wait for each other forever.
        return mine >= p.AttackAdvantage * theirs || PopFree(c) < 2 && value >= 2 * p.AttackValue;
    }

    private readonly List<Entity> _guards = new();

    /// <summary>
    /// An enemy Grand Faisceau waits for us (lot 0): striking it before its countdown is the late arrival's only way back
    /// (decision 83), so half a usual strike goes as soon as it outweighs what guards the Beam, its ships and towers
    /// nearby, rather than the whole enemy fleet; the retreat still holds if the strike is lost.
    /// </summary>
    private bool ReadyForWaitingBeam(BotContext c, SolarProfile p, Entity beam)
    {
        if (c.Minute < p.FirstAttackMinute || FleetMath.Value(c, _fleet) < p.AttackValue / 2) return false;
        _guards.Clear();
        foreach (var e in _enemyFleet) if (BotContext.Within(e.Position, beam.Position, GuardRadius)) _guards.Add(e);
        double mine = FleetMath.Strength(c, _fleet, _guards), theirs = FleetMath.Strength(c, _guards, _fleet);
        foreach (var b in _enemyBuildings)
            if (b.IsComplete && c.Sim.BuildingDef(b).Damage > 0 && BotContext.Within(b.Position, beam.Position, GuardRadius))
                theirs += BotContext.Value(c.Sim.BuildingDef(b).Cost);
        return mine >= theirs;
    }

    /// <summary>Tiles around a Grand Faisceau within which a ship or a tower counts as its guard.</summary>
    private const int GuardRadius = 20;

    /// <summary>Each ship waits at its own spot: by our complete Grand Faisceau, else between the home Forge and the ring, toward the Sun.</summary>
    private void Guard(BotContext c, FixVec2 home, FixVec2 sun, Entity? ownBeam) =>
        FleetMath.Hold(c, _fleet, ownBeam == null ? BotContext.Toward(home, sun, 8) : BotContext.Toward(ownBeam.Position, home, SolarMapGenerator.GreatBeamSize + 2));
}
