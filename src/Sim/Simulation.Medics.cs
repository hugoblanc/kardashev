using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The medic (UnitDef.Heal, docs/design/unites-sol-age1.md): it gives hit points back to its owner's wounded soldiers
/// (Infantry armour) within its range, the most wounded first, whatever it is doing. Idle or advancing with the army
/// (attack-move, patrol), it walks to the most wounded soldier in sight, and while nobody needs it with an enemy in
/// sight it stops where it is instead of walking into the fight. Its target is the soldier it tends, or the enemy it
/// keeps an eye on; its heal pace uses the attack cooldown.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Heals, then steers the medic. True when it took over the movement of this tick.</summary>
    private bool UpdateMedic(Entity u, UnitDef def)
    {
        if (def.Heal > 0 && u.AttackCooldown == 0) HealNearby(u, def);
        if (u.Order is not (OrderKind.Idle or OrderKind.AttackMove or OrderKind.Patrol)) return false;
        var sight = Fix.FromInt(def.SightTiles);
        int previous = u.TargetId;
        if ((Tick + u.Id) % AcquireIntervalTicks == 0)
            u.TargetId = (FindWounded(u, def, sight) ?? FindNearestEnemy(u, sight))?.Id ?? 0;
        var target = Get(u.TargetId);
        if (target == null || !target.Alive || target.Theatre != u.Theatre || !AreEnemies(u.Owner, target.Owner) && !IsWounded(u, def, target))
            return DropTarget(u, previous);
        if (AreEnemies(u.Owner, target.Owner))
        {
            // Holds back; resumes its walk on the next look around without an enemy in sight.
            if (u.Order != OrderKind.Idle) u.Path.Clear();
            return true;
        }
        if (InRange(u, def.Radius, target, CareRange(def))) { u.Path.Clear(); return true; }
        if (u.RepathCooldown == 0 || u.Path.Count == 0)
        {
            RequestPath(u, target.Position, target.Id);
            u.RepathCooldown = ChaseRepathTicks;
        }
        FollowPath(u, def, target.Position);
        return true;
    }

    /// <summary>
    /// Nobody to tend or watch: an idle medic stands still, an advancing one goes back to its order. Its path may still
    /// lead to the soldier it gave up, so the order plans a fresh one to its destination.
    /// </summary>
    private bool DropTarget(Entity u, int previous)
    {
        u.TargetId = 0;
        if (u.Order == OrderKind.Idle) return true;
        if (previous != 0) { u.Path.Clear(); u.RepathCooldown = 0; }
        return false;
    }

    private void HealNearby(Entity u, UnitDef def)
    {
        Entity? patient = null;
        foreach (var e in _entities)
            if (IsWounded(u, def, e) && InRange(u, def.Radius, e, def.Range) && (patient == null || MoreWounded(e, patient))) patient = e;
        if (patient == null) return;
        patient.Hp = System.Math.Min(MaxHp(patient), patient.Hp + def.Heal);
        u.AttackCooldown = def.AttackCooldownTicks;
        u.LastAttackTick = Tick;
        u.LastAttackTargetId = patient.Id;
        if (u.Path.Count == 0) Face(u, patient.Position);
        Emit(SimEventType.Healed, u, patient.Id);
    }

    /// <summary>The most wounded unit the carer tends within <paramref name="radius"/>, the nearest among equals.</summary>
    private Entity? FindWounded(Entity u, UnitDef def, Fix radius)
    {
        Entity? best = null;
        Fix bestDist = Fix.MaxValue;
        var r2 = radius * radius;
        foreach (var e in _entities)
        {
            if (!IsWounded(u, def, e)) continue;
            var d = FixVec2.DistanceSquared(u.Position, e.Position);
            if (d > r2) continue;
            if (best == null || MoreWounded(e, best) || !MoreWounded(best, e) && d < bestDist) { best = e; bestDist = d; }
        }
        return best;
    }

    /// <summary>
    /// A wounded unit of the carer's owner (or of an ally, for a repairer: « le vaisseau allié le plus abîmé »), on its map,
    /// of an armour class it tends (<see cref="Tends"/>), never itself.
    /// </summary>
    private bool IsWounded(Entity carer, UnitDef def, Entity e) =>
        e.Alive && e.Kind == EntityKind.Unit && e.Id != carer.Id && e.Theatre == carer.Theatre
        && (e.Owner == carer.Owner || def.RepairPerSecond > 0 && e.Owner >= 0 && !AreEnemies(carer.Owner, e.Owner))
        && Tends(def, UnitDef(e).Armor) && e.Hp < MaxHp(e);

    /// <summary>Lower share of its hit points left, compared without rounding.</summary>
    private bool MoreWounded(Entity a, Entity b) => (long)a.Hp * MaxHp(b) < (long)b.Hp * MaxHp(a);
}
