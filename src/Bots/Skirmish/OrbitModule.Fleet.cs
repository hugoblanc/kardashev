using System;
using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>The orbit's fleet: which ships to build against the enemy's (the triangle of lot 6b), when to strike, where to wait.</summary>
internal sealed partial class OrbitModule
{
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
                    if (pass == 0 && wanted[k] <= 0 || c.Me.Compute < Fix.FromInt(c.Price(ships[k]).Compute)) continue;
                    double g = wanted[k] - have[k] / total;
                    if (g > gap) { gap = g; pick = ships[k]; }
                }
            if (pick == null || !PopRoom(c, pick.Pop) || !Affordable(c, c.Price(pick))) return;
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
        // Our own Petal standing: the fleet waits beside it, where PetalModule guards it, not by the Dock. Once it has
        // opened the solar system (age 3) there is nothing left to guard.
        if (!_attacking && !c.Me.PetalDone && c.Sim.FindPetal(c.Player) is { } petal) { Wait(c, petal.Position, petal.Position); return; }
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
