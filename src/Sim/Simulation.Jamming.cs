using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// Jamming, the counter of the AI's units (GameContent.ArtificialIntelligence.cs): a unit with a jammer
/// (<see cref="UnitDef.JamRadiusTiles"/>, the Batterie antiaérienne) cuts the link of every enemy autonomous unit
/// (<see cref="UnitDef.Autonomous"/>) within reach. A flying one falls, a share of its health each second; one on the
/// ground fights on in a degraded mode, its shots weakened. Nothing is saved: who is jammed follows from the positions.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>The living jammers, in Id order, gathered at the start of each step (scratch, never saved).</summary>
    private readonly List<Entity> _jammers = new();

    private void CollectJammers()
    {
        _jammers.Clear();
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.Owner >= 0 && UnitDef(e).JamRadiusTiles > 0) _jammers.Add(e);
    }

    /// <summary>Whether an enemy jammer cuts this autonomous unit's link now (false for any other unit).</summary>
    public bool IsJammed(Entity u)
    {
        if (_jammers.Count == 0 || u.Kind != EntityKind.Unit || u.Owner == NatureOwner || !UnitDef(u).Autonomous) return false;
        foreach (var j in _jammers)
        {
            if (!j.Alive || j.Theatre != u.Theatre || !AreEnemies(j.Owner, u.Owner)) continue;
            var reach = Fix.FromInt(UnitDef(j).JamRadiusTiles);
            if (FixVec2.DistanceSquared(j.Position, u.Position) <= reach * reach) return true;
        }
        return false;
    }

    /// <summary>Share of a shot an autonomous unit still lands, in percent: less while it is jammed.</summary>
    private int JamDamagePercent(Entity attacker) => IsJammed(attacker) ? Content.Ai.JamDamagePercent : 100;

    /// <summary>Each second, every jammed flying autonomous unit loses a share of its full health: its drones fall.</summary>
    private void UpdateJamming()
    {
        if (_jammers.Count == 0 || Tick % TicksPerSecond != 0) return;
        foreach (var u in _entities)
        {
            if (!u.Alive || u.Kind != EntityKind.Unit || !UnitDef(u).Flying || !IsJammed(u)) continue;
            u.Hp -= System.Math.Max(1, MaxHp(u) * Content.Ai.JamCrashPercentPerSecond / 100);
            MarkHurt(u);
            if (u.Hp > 0) continue;
            u.Hp = 0;
            Emit(SimEventType.EntityDied, u, u.Owner);
            if (u.Owner >= 0) _players[u.Owner].UnitsLost++;
        }
    }
}
