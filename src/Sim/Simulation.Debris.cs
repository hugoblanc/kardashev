using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// A debris field (design-age2-planetaire.md, section 3, "Débris"): what a ship or a building destroyed in orbit leaves
/// where it died. Neutral, neither selectable nor a target: it only wears down the units inside it, and thins out
/// linearly from <see cref="BornTick"/> until it is gone at <see cref="ExpiresTick"/>.
/// Its Id is taken from the entity counter, so the client can tell two fields apart, but it is not an entity.
/// </summary>
public readonly record struct DebrisField(int Id, int Theatre, FixVec2 Position, int Mass, int BornTick, int ExpiresTick)
{
    /// <summary>Debris left at <paramref name="tick"/>: the full mass at birth, down to 1 just before the end, 0 after.</summary>
    public int MassAt(int tick)
    {
        if (tick >= ExpiresTick) return 0;
        long left = ExpiresTick - tick, span = System.Math.Max(1, ExpiresTick - BornTick);
        return (int)System.Math.Min(Mass, (Mass * left + span - 1) / span);
    }

    /// <summary>Radius in tiles: two, plus one per eight of debris left. A thinning field shrinks.</summary>
    public Fix RadiusAt(int tick) => Fix.FromInt(2) + Fix.Ratio(MassAt(tick), 8);
}

public sealed partial class Simulation
{
    /// <summary>Debris fields of every map, oldest first.</summary>
    public IReadOnlyList<DebrisField> Debris => _debris;
    private readonly List<DebrisField> _debris = new();

    /// <summary>
    /// The debris counter of a map, from 0 to <see cref="GameContent.DebrisCounterMax"/>: the debris left in all its
    /// fields. It caps what new losses can add, so a battle never sets off a cascade.
    /// </summary>
    public int DebrisCounter(int theatre)
    {
        int total = 0;
        foreach (var d in _debris)
            if (d.Theatre == theatre) total += d.MassAt(Tick);
        return System.Math.Min(total, Content.DebrisCounterMax);
    }

    /// <summary>Whether a point lies in the dense zone of its map (the low orbit).</summary>
    public bool InDenseDebrisZone(int theatre, FixVec2 p)
    {
        var t = _theatres[theatre];
        if (t.Def.DenseDebrisRadius <= 0) return false;
        var r = Fix.FromInt(t.Def.DenseDebrisRadius);
        return FixVec2.DistanceSquared(p, FixVec2.TileCenter(t.Hub.X, t.Hub.Y)) <= r * r;
    }

    /// <summary>
    /// A ship or building just destroyed in combat on a map that keeps debris: a field where it died, or more debris in
    /// the field it died in. Losses to debris itself leave none (Debris damage below), so fields never breed fields.
    /// </summary>
    private void LeaveDebris(Entity dead)
    {
        if (!_theatres[dead.Theatre].Def.LeavesDebris) return;
        int hp = dead.Kind switch
        {
            EntityKind.Unit => UnitDef(dead).Hp,
            EntityKind.Building => BuildingDef(dead).Hp,
            _ => 0,
        };
        if (hp <= 0) return;
        int mass = System.Math.Min(20, System.Math.Max(2, hp / Content.DebrisHpPerMass));
        bool dense = InDenseDebrisZone(dead.Theatre, dead.Position);
        if (dense) mass = mass * 3 / 2;
        mass = System.Math.Min(mass, Content.DebrisCounterMax - DebrisCounter(dead.Theatre));
        if (mass <= 0) return;
        int lifetime = dense ? Content.DebrisDenseLifetimeTicks : Content.DebrisLifetimeTicks;

        for (int i = 0; i < _debris.Count; i++)
        {
            var d = _debris[i];
            if (d.Theatre != dead.Theatre || d.ExpiresTick <= Tick) continue;
            var r = d.RadiusAt(Tick);
            if (FixVec2.DistanceSquared(d.Position, dead.Position) > r * r) continue;
            // Merged: the field starts thinning again from its new mass, and lasts at least a full lifetime more.
            _debris[i] = d with
            {
                Mass = System.Math.Min(Content.DebrisFieldMaxMass, d.MassAt(Tick) + mass),
                BornTick = Tick,
                ExpiresTick = Tick + System.Math.Max(lifetime, d.ExpiresTick - Tick),
            };
            return;
        }
        _debris.Add(new DebrisField(_nextId++, dead.Theatre, dead.Position, mass, Tick, Tick + lifetime));
    }

    /// <summary>
    /// Once a second, every unit inside a field loses 1 hit point, plus one per <see cref="GameContent.DebrisMassPerDamage"/>
    /// of debris left there (the densest field only when several overlap). Buildings are spared: debris must not bring
    /// down a Dock, the anchor of the map, on its own. So are units that cannot move (the Constellations in low orbit):
    /// they could never leave a field laid beside them by someone else's battle.
    /// </summary>
    private void UpdateDebris()
    {
        if (_debris.Count == 0) return;
        _debris.RemoveAll(d => d.ExpiresTick <= Tick);
        if (Tick % TicksPerSecond != 0) return;
        for (int i = 0; i < _entities.Count; i++)
        {
            var u = _entities[i];
            if (!u.Alive || u.Kind != EntityKind.Unit || IsShielded(u) || UnitDef(u).Speed == Fix.Zero) continue;
            int damage = DebrisDamageAt(u.Theatre, u.Position);
            if (damage > 0) HitByDebris(u, damage);
        }
    }

    /// <summary>Hit points per second that debris takes from a unit standing at this point, 0 outside every field.</summary>
    public int DebrisDamageAt(int theatre, FixVec2 p)
    {
        int damage = 0;
        foreach (var d in _debris)
        {
            if (d.Theatre != theatre || d.ExpiresTick <= Tick) continue;
            var r = d.RadiusAt(Tick);
            if (FixVec2.DistanceSquared(d.Position, p) > r * r) continue;
            damage = System.Math.Max(damage, 1 + d.MassAt(Tick) / Content.DebrisMassPerDamage);
        }
        return damage;
    }

    private void HitByDebris(Entity u, int damage)
    {
        u.Hp -= damage;
        MarkHurt(u);
        if (u.Hp > 0) return;
        u.Hp = 0;
        Emit(SimEventType.EntityDied, u, u.Owner);
        if (u.Owner >= 0) _players[u.Owner].UnitsLost++;
    }
}
