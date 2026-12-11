using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// A shell in flight (a unit with <see cref="UnitDef.ShellSpeed"/>, the artillery): fired at where its target stood, it lands
/// <see cref="ImpactTick"/> later at <see cref="To"/> and blasts every enemy within <see cref="UnitDef.SplashRadius"/>. A
/// target that kept moving is missed. Its Id is taken from the entity counter, so the client can tell two shells apart,
/// but it is not an entity.
/// </summary>
public readonly record struct ShellFlight(int Id, int GunId, int Owner, int UnitDef, int Theatre, FixVec2 From, FixVec2 To, int TargetId, int FireTick, int ImpactTick);

public sealed partial class Simulation
{
    /// <summary>Shells in flight on every map, oldest first.</summary>
    public IReadOnlyList<ShellFlight> Shells => _shells;
    private readonly List<ShellFlight> _shells = new();
    /// <summary>
    /// The gun of each shell, same order: a shell still lands once its gun is destroyed, and the damage rules read the gun
    /// (owner, home defense, kill count). Its id is hashed with the shell.
    /// </summary>
    private readonly List<Entity> _shellGuns = new();

    private void FireShell(Entity gun, UnitDef def, Entity target)
    {
        var to = target.Position;
        var distance = (to - gun.Position).Length();
        int flight = System.Math.Max(1, (distance / def.ShellSpeed).ToIntFloor() + 1);
        _shells.Add(new ShellFlight(_nextId++, gun.Id, gun.Owner, gun.DefIndex, gun.Theatre, gun.Position, to, target.Id, Tick, Tick + flight));
        _shellGuns.Add(gun);
        gun.LastAttackTick = Tick;
        gun.LastAttackTargetId = target.Id;
    }

    /// <summary>Lands the shells due this tick, oldest first; the others fly on.</summary>
    private void UpdateShells()
    {
        if (_shells.Count == 0) return;
        int kept = 0;
        for (int i = 0; i < _shells.Count; i++)
        {
            var shell = _shells[i];
            var gun = _shellGuns[i];
            if (shell.ImpactTick > Tick)
            {
                _shells[kept] = shell;
                _shellGuns[kept] = gun;
                kept++;
                continue;
            }
            Explode(shell, gun);
        }
        _shells.RemoveRange(kept, _shells.Count - kept);
        _shellGuns.RemoveRange(kept, _shellGuns.Count - kept);
    }

    /// <summary>
    /// Every enemy on the ground within the blast takes the shot, scaled from 100 % at the centre to the rim's
    /// <see cref="UnitDef.SplashEdgePercent"/>; a unit counts from the edge of its body, a building from its footprint.
    /// The gun's allies are spared: friendly fire would mostly punish the artillery for the melee its own army is in.
    /// </summary>
    private void Explode(ShellFlight shell, Entity gun)
    {
        var def = Content.Units[shell.UnitDef];
        var radius = def.SplashRadius;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Theatre != shell.Theatre || e.Kind == EntityKind.ResourceNode || !AreEnemies(shell.Owner, e.Owner)) continue;
            if (e.Kind == EntityKind.Unit && UnitDef(e).Flying) continue;
            var d = BlastDistance(shell.To, e);
            if (d > radius) continue;
            int percent = radius <= Fix.Zero ? 100 : 100 - (d * (100 - def.SplashEdgePercent) / radius).ToIntFloor();
            DealDamage(gun, def.Damage, def.Bonuses, e, percent);
        }
    }

    /// <summary>Distance from a blast to an entity: to the edge of a unit's body, to the footprint of a building.</summary>
    private Fix BlastDistance(FixVec2 at, Entity e)
    {
        if (e.Kind != EntityKind.Unit) return Fix.Sqrt(DistanceToEdgeSquared(at, e));
        return Fix.Max(Fix.Zero, (e.Position - at).Length() - UnitDef(e).Radius);
    }
}
