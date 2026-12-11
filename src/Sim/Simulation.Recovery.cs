using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// Regeneration and repair, two generic rules the civilisations ask for (docs/design/civilisations/GABARIT.md, section 11).
/// Once a second: a unit with <see cref="UnitDef.RegenPerSecond"/> that took no damage for its delay gets hit points back;
/// a unit with <see cref="UnitDef.RepairPerSecond"/> gives some to the most wounded unit of its owner within its reach,
/// whatever else it does. A target takes at most <see cref="MaxRepairersPerTarget"/> repairs a second, so that a fleet of
/// repairers cannot outheal any fire. Both stop at the unit's full hit points.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Most repairers that work on one unit in the same second (india.md, section 8).</summary>
    public const int MaxRepairersPerTarget = 2;

    /// <summary>Remembers when a unit that regenerates was last hurt: its regeneration waits for the delay after it.</summary>
    private void MarkHurt(Entity target)
    {
        if (target.Kind == EntityKind.Unit && UnitDef(target).RegenPerSecond > 0) target.LastHurtTick = Tick;
    }

    private void UpdateRecovery()
    {
        if (Tick % TicksPerSecond != 0) return;
        List<int>? given = null;
        foreach (var u in _entities)
        {
            if (!u.Alive || u.Kind != EntityKind.Unit) continue;
            var def = UnitDef(u);
            if (def.RegenPerSecond > 0 && Tick - u.LastHurtTick >= def.RegenDelayTicks && u.Hp < MaxHp(u))
                u.Hp = System.Math.Min(MaxHp(u), u.Hp + def.RegenPerSecond);
            if (def.RepairPerSecond > 0) Repair(u, def, given ??= new());
        }
    }

    /// <summary>The most wounded unit in reach that has not had its share of repairs this second (<paramref name="given"/>: one id per repair).</summary>
    private void Repair(Entity u, UnitDef def, List<int> given)
    {
        Entity? patient = null;
        foreach (var e in _entities)
        {
            if (!IsWounded(u, def, e) || !InRange(u, def.Radius, e, def.RepairRange)) continue;
            if (Repairs(given, e.Id) >= MaxRepairersPerTarget) continue;
            if (patient == null || MoreWounded(e, patient)) patient = e;
        }
        if (patient == null) return;
        given.Add(patient.Id);
        patient.Hp = System.Math.Min(MaxHp(patient), patient.Hp + def.RepairPerSecond);
        Emit(SimEventType.Healed, u, patient.Id);
    }

    private static int Repairs(List<int> given, int id)
    {
        int n = 0;
        foreach (int g in given) if (g == id) n++;
        return n;
    }

    /// <summary>Whether <paramref name="def"/> heals or repairs units of this armour class (<see cref="UnitDef.HealArmor"/>).</summary>
    private static bool Tends(UnitDef def, ArmorClass armor) =>
        def.HealArmor is { } classes ? System.Array.IndexOf(classes, armor) >= 0 : def.Heal > 0 ? armor == ArmorClass.Infantry : true;

    /// <summary>A unit with no weapon that repairs is steered like the medic (Simulation.Medics.cs).</summary>
    private static bool TendsLikeAMedic(UnitDef def) => def.Heal > 0 || def.Damage <= 0 && def.RepairPerSecond > 0;

    /// <summary>Where the medic or the repairer gives its care: the medic's weapon range, the repairer's reach.</summary>
    private static Fix CareRange(UnitDef def) => def.Heal > 0 ? def.Range : def.RepairRange;
}
