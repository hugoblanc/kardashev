using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// Shelter (manques-genre.md, element 3): workers and foot soldiers walk into an own building that has room (the Centre de
/// gouvernement, a Tourelle), leave the world, and each adds <see cref="BuildingDef.GarrisonShotDamage"/> to its shots.
/// They come out on an order, the workers back to their work, or by themselves when the building falls.
/// A sheltered unit is no entity: nothing can hit, push, heal or order it, and its population stays counted with its building.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Workers and foot soldiers of the Earth's ground: what a building can shelter.</summary>
    public static bool CanShelter(UnitDef def) =>
        !def.Flying && def.Theatre == GameContent.GroundTheatre && def.Armor is ArmorClass.Civilian or ArmorClass.Infantry;

    /// <summary>A finished building that shelters units.</summary>
    public bool IsShelter(Entity b) => b.Kind == EntityKind.Building && b.Alive && b.IsComplete && BuildingDef(b).GarrisonSlots > 0;

    /// <summary>
    /// Damage the occupants add to each shot of the building. A soldier inside fires with his own attack tier (M8): the
    /// building itself never gets the army tiers, the men behind its loopholes do.
    /// </summary>
    public int GarrisonFire(Entity b) => GarrisonFireHundredths(b) / 100;

    /// <summary>
    /// What the occupants add to one shot at this target: a tier's share of a point is rounded up or down by the shot's
    /// fixed hash, as a soldier's own shot is (<see cref="TieredDamage"/>), so a lone soldier's +15 % still counts.
    /// </summary>
    internal int GarrisonShot(Entity b, Entity target) => (GarrisonFireHundredths(b) + ShotNoise(b.Id, target.Id, Tick) % 100) / 100;

    /// <summary>Occupants' damage in hundredths of a point: exact hundreds without a tier, so the rounding changes nothing then.</summary>
    private int GarrisonFireHundredths(Entity b)
    {
        int armedPercent = 0;
        // A medic inside has no weapon: only the armed occupants add to the shots.
        foreach (var o in b.Sheltered)
            if (Content.Units[o.UnitDef] is { Damage: > 0 } def) armedPercent += 100 + UnitDamagePercent(b.Owner, def);
        return armedPercent == 0 ? 0 : armedPercent * _players[b.Owner].Scale(Stat.GarrisonDamage, BuildingDef(b).GarrisonShotDamage);
    }

    /// <summary>Occupants plus the units on their way in: what will be inside once everyone arrived.</summary>
    private int Expected(Entity shelter, Entity? except)
    {
        int n = shelter.Sheltered.Count;
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.Order == OrderKind.Garrison && e.TargetId == shelter.Id && e != except) n++;
        return n;
    }

    private bool HasRoomFor(Entity shelter, Entity unit) => Expected(shelter, unit) < BuildingDef(shelter).GarrisonSlots;

    /// <summary>The own shelter nearest to the unit, on its map, that still has room for it; null when none.</summary>
    private Entity? NearestShelter(Entity u, Entity? skip)
    {
        Entity? best = null;
        Fix bestDist = Fix.MaxValue;
        foreach (var b in _entities)
        {
            if (b == skip || b.Owner != u.Owner || b.Theatre != u.Theatre || !IsShelter(b)) continue;
            var d = DistanceToEdgeSquared(u.Position, b);
            if (d >= bestDist || !HasRoomFor(b, u)) continue;
            bestDist = d;
            best = b;
        }
        return best;
    }

    private void ApplyGarrison(Command cmd)
    {
        var target = cmd.TargetId != 0 ? Get(cmd.TargetId) : null;
        if (cmd.TargetId != 0 && (target == null || target.Owner != cmd.Player || !IsShelter(target))) return;
        // In Id order: each unit counts those already sent before it, so a general alert spreads over the shelters.
        foreach (var u in OwnUnits(cmd))
        {
            if (!CanShelter(UnitDef(u))) continue;
            var shelter = target ?? NearestShelter(u, null);
            if (shelter == null || shelter.Theatre != u.Theatre) continue;
            u.PendingOrders.Clear();
            StartGarrison(u, shelter);
        }
    }

    private void StartGarrison(Entity u, Entity shelter)
    {
        ResetOrder(u);
        u.Order = OrderKind.Garrison;
        u.TargetId = shelter.Id;
        RequestPath(u, shelter.Position, shelter.Id);
    }

    private void UpdateGarrison(Entity u, UnitDef def)
    {
        var shelter = Get(u.TargetId);
        if (shelter == null || shelter.Owner != u.Owner || !IsShelter(shelter))
        {
            // Gone on the way: the next one, or stay out.
            if (NearestShelter(u, shelter) is { } other) StartGarrison(u, other); else ResetOrderKeepCargo(u);
            return;
        }
        if (InRange(u, def.Radius, shelter, InteractSlack))
        {
            if (shelter.Sheltered.Count < BuildingDef(shelter).GarrisonSlots) Enter(u, shelter);
            // Others got in first: the next shelter with room, or wait outside.
            else if (NearestShelter(u, shelter) is { } other) StartGarrison(u, other);
            else ResetOrderKeepCargo(u);
            return;
        }
        if (u.PathIndex >= u.Path.Count && u.RepathCooldown == 0)
        {
            RequestPath(u, shelter.Position, shelter.Id);
            u.RepathCooldown = ChaseRepathTicks;
        }
        FollowPath(u, def, shelter.Position);
    }

    /// <summary>The unit leaves the world without dying: it is removed with the dead at the end of the tick, no death shown.</summary>
    private void Enter(Entity u, Entity shelter)
    {
        shelter.Sheltered.Add(new Occupant(u.DefIndex, u.Hp, u.Stance, u.CarryKind, u.CarryAmount,
            u.GatherTargetId, u.GatherSourceDef, u.GatherSourceIsFarm, u.GatherSourcePos));
        u.ShelteredIn = shelter.Id;
        u.Hp = 0;
        Emit(SimEventType.Sheltered, u, shelter.Id);
    }

    private void ApplyUngarrison(Command cmd)
    {
        if (cmd.DefIndex == Command.AllClear)
        {
            // Collected first: the units let out are appended to the entity list.
            var shelters = new System.Collections.Generic.List<Entity>();
            foreach (var e in _entities)
            {
                if (!e.Alive || e.Owner != cmd.Player) continue;
                if (e.Kind == EntityKind.Building && e.Sheltered.Count > 0) shelters.Add(e);
                else if (e.Kind == EntityKind.Unit && e.Order == OrderKind.Garrison) { ResetOrderKeepCargo(e); ResumeWork(e); }
            }
            // The end of the alert lets the workers out; the soldiers put in a Tourelle on purpose stay at their post.
            foreach (var b in shelters) Release(b, backToWork: true, workersOnly: true);
            return;
        }
        var ids = (int[])cmd.Units.Clone();
        System.Array.Sort(ids);
        for (int i = 0; i < ids.Length; i++)
        {
            if (i > 0 && ids[i] == ids[i - 1]) continue;
            if (Get(ids[i]) is { Kind: EntityKind.Building } b && b.Owner == cmd.Player) Release(b, backToWork: true);
        }
    }

    /// <summary>Every occupant comes out around the building, as it went in; the workers go back to their work.</summary>
    private void Release(Entity b, bool backToWork, bool workersOnly = false)
    {
        if (b.Sheltered.Count == 0) return;
        var occupants = b.Sheltered.ToArray();
        b.Sheltered.Clear();
        foreach (var o in occupants)
        {
            if (workersOnly && !Content.Units[o.UnitDef].CanGather) { b.Sheltered.Add(o); continue; }
            var u = SpawnUnitNear(o.UnitDef, b.Owner, b);
            u.Hp = System.Math.Min(u.Hp, o.Hp);
            u.Stance = o.Stance;
            u.CarryKind = o.CarryKind;
            u.CarryAmount = o.CarryAmount;
            u.GatherTargetId = o.GatherTargetId;
            u.GatherSourceDef = o.GatherSourceDef;
            u.GatherSourceIsFarm = o.GatherSourceIsFarm;
            u.GatherSourcePos = o.GatherSourcePos;
            if (backToWork) ResumeWork(u);
        }
    }

    /// <summary>A worker goes back to the source it worked, or the nearest one of the same kind; anyone else stays put.</summary>
    private void ResumeWork(Entity u)
    {
        if (!UnitDef(u).CanGather || u.GatherSourceDef < 0) return;
        var source = Get(u.GatherTargetId);
        if (source == null || !IsGatherable(u, source)) source = FindReplacementSource(u);
        if (source != null) StartGather(u, source);
    }

    /// <summary>
    /// The occupants of a building that fell this tick come out around its ruin, before the dead are removed. Not on a
    /// defeat or a lost map (Defeat, LeaveTheatre): those remove their dead themselves, and everything goes with them.
    /// </summary>
    private void ReleaseFallenShelters()
    {
        int count = _entities.Count;
        for (int i = 0; i < count; i++)
        {
            var b = _entities[i];
            if (b.Alive || b.Kind != EntityKind.Building || b.Sheltered.Count == 0 || b.Owner < 0 || _players[b.Owner].Defeated) continue;
            Release(b, backToWork: false);
        }
    }
}
