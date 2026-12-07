using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    private const int AcquireIntervalTicks = 8;
    private const int ChaseRepathTicks = 12;
    private static readonly Fix InteractSlack = Fix.Cents(35);
    private static readonly Fix ArrivalEpsilon = Fix.Cents(10);
    private static readonly Fix WaypointSlack = Fix.Cents(40);

    private void UpdateUnit(Entity u)
    {
        var def = UnitDef(u);
        if (u.AttackCooldown > 0) u.AttackCooldown--;
        if (u.RepathCooldown > 0) u.RepathCooldown--;
        if (u.Order == OrderKind.Idle && u.OrderQueue.Count > 0) StartNextQueued(u);

        switch (u.Order)
        {
            case OrderKind.Idle: UpdateIdle(u, def); break;
            case OrderKind.Move:
                if (FollowPath(u, def, u.TargetPos)) ResetOrderKeepCargo(u);
                break;
            case OrderKind.AttackMove: UpdateAttackMove(u, def); break;
            case OrderKind.Attack: UpdateAttack(u, def); break;
            case OrderKind.Gather: UpdateGather(u, def); break;
            case OrderKind.ReturnCargo: UpdateReturnCargo(u, def); break;
            case OrderKind.Build: UpdateBuild(u, def); break;
            case OrderKind.Patrol: UpdatePatrol(u, def); break;
            case OrderKind.Repair: UpdateRepair(u, def); break;
        }
    }

    private static void ResetOrderKeepCargo(Entity u)
    {
        u.Order = OrderKind.Idle;
        u.TargetId = 0;
        u.Path.Clear();
        u.PathIndex = 0;
    }

    // Idle and combat ------------------------------------------------------------------------------

    private void UpdateIdle(Entity u, UnitDef def)
    {
        // Military units defend themselves; workers do not chase enemies on their own.
        if (def.Damage <= 0 || def.CanGather) return;
        if ((Tick + u.Id) % AcquireIntervalTicks != 0) return;
        var enemy = FindNearestEnemy(u, Fix.FromInt(def.SightTiles));
        if (enemy == null) return;
        u.Order = OrderKind.Attack;
        u.TargetId = enemy.Id;
        u.RepathCooldown = 0;
    }

    private void UpdateAttackMove(Entity u, UnitDef def)
    {
        var target = Get(u.TargetId);
        if (target == null && (Tick + u.Id) % AcquireIntervalTicks == 0)
        {
            target = FindNearestEnemy(u, Fix.FromInt(def.SightTiles));
            u.TargetId = target?.Id ?? 0;
        }
        if (target != null)
        {
            if (!EngageTarget(u, def, target))
            {
                u.TargetId = 0;
                RequestPath(u, u.TargetPos, 0);
            }
            return;
        }
        if (u.Path.Count == 0 && u.RepathCooldown == 0)
        {
            RequestPath(u, u.TargetPos, 0);
            // An unreachable goal gives an empty path: without a cooldown the full search ran every tick.
            u.RepathCooldown = ChaseRepathTicks;
        }
        if (FollowPath(u, def, u.TargetPos)) ResetOrderKeepCargo(u);
    }

    /// <summary>Attack-move to TargetPos, then turn around towards PatrolFrom, forever.</summary>
    private void UpdatePatrol(Entity u, UnitDef def)
    {
        var target = Get(u.TargetId);
        if (target == null && def.Damage > 0 && (Tick + u.Id) % AcquireIntervalTicks == 0)
        {
            target = FindNearestEnemy(u, Fix.FromInt(def.SightTiles));
            u.TargetId = target?.Id ?? 0;
        }
        if (target != null)
        {
            if (!EngageTarget(u, def, target))
            {
                u.TargetId = 0;
                RequestPath(u, u.TargetPos, 0);
            }
            return;
        }
        if (u.Path.Count == 0 && u.RepathCooldown == 0)
        {
            RequestPath(u, u.TargetPos, 0);
            // Same as attack-move: an unreachable leg gives an empty path, so wait before searching again.
            u.RepathCooldown = ChaseRepathTicks;
        }
        if (!FollowPath(u, def, u.TargetPos)) return;
        var back = u.PatrolFrom;
        u.PatrolFrom = u.TargetPos;
        u.TargetPos = back;
        RequestPath(u, back, 0);
        u.RepathCooldown = ChaseRepathTicks;
    }

    private void UpdateAttack(Entity u, UnitDef def)
    {
        var target = Get(u.TargetId);
        if (target == null || !EngageTarget(u, def, target)) ResetOrderKeepCargo(u);
    }

    /// <summary>Moves into range then shoots. Returns false when the target is no longer valid.</summary>
    private bool EngageTarget(Entity u, UnitDef def, Entity target)
    {
        if (!target.Alive || !AreEnemies(u.Owner, target.Owner) || def.Damage <= 0) return false;
        if (InRange(u, def.Radius, target, def.Range))
        {
            u.Path.Clear();
            Face(u, target.Position);
            if (u.AttackCooldown == 0)
            {
                DealDamage(u, def.Damage, def.Bonuses, target);
                u.AttackCooldown = def.AttackCooldownTicks;
            }
            return true;
        }
        if (u.RepathCooldown == 0 || u.Path.Count == 0 && def.Flying)
        {
            RequestPath(u, target.Position, target.Id);
            u.RepathCooldown = ChaseRepathTicks;
        }
        FollowPath(u, def, target.Position);
        return true;
    }

    internal void DealDamage(Entity attacker, int baseDamage, DamageBonus[] bonuses, Entity target)
    {
        var armor = ArmorOf(target);
        int percent = 100;
        foreach (var b in bonuses) if (b.Against == armor) percent += b.Percent;
        percent += HomeDefenseBonus(attacker);
        percent = percent * (100 - System.Math.Min(50, HomeDefenseBonus(target))) / 100;
        int dmg = System.Math.Max(1, baseDamage * percent / 100);
        target.Hp -= dmg;
        attacker.LastAttackTick = Tick;
        attacker.LastAttackTargetId = target.Id;
        Events.Add(new SimEvent(SimEventType.Attack, attacker.Id, target.Id, Tick));
        if (target.Hp > 0) ReactToAttack(target, attacker);
        if (target.Hp <= 0)
        {
            target.Hp = 0;
            Events.Add(new SimEvent(SimEventType.EntityDied, target.Id, target.Owner, Tick));
            if (attacker.Owner >= 0) _players[attacker.Owner].UnitsKilled += target.Kind == EntityKind.Unit ? 1 : 0;
            if (target.Owner >= 0 && target.Kind == EntityKind.Unit) _players[target.Owner].UnitsLost++;
        }
    }

    private const int CallForHelpTiles = 7;

    /// <summary>
    /// Units fight back when shot, even from beyond their sight (artillery), and idle soldiers
    /// nearby join in. Explicit player moves are respected: a unit ordered to walk keeps walking.
    /// </summary>
    private void ReactToAttack(Entity victim, Entity attacker)
    {
        if (victim.Kind == EntityKind.Unit) Retaliate(victim, attacker);
        var radius = Fix.FromInt(CallForHelpTiles);
        foreach (var ally in _entities)
        {
            if (ally == victim || !ally.Alive || ally.Kind != EntityKind.Unit || ally.Owner != victim.Owner) continue;
            if (ally.Order != OrderKind.Idle) continue;
            if (FixVec2.DistanceSquared(ally.Position, victim.Position) > radius * radius) continue;
            Retaliate(ally, attacker);
        }
    }

    private void Retaliate(Entity u, Entity attacker)
    {
        var def = UnitDef(u);
        if (def.Damage <= 0 || def.CanGather || !attacker.Alive || !AreEnemies(u.Owner, attacker.Owner)) return;
        bool idle = u.Order == OrderKind.Idle;
        // A unit busy hitting a building switches to the soldier shooting at it.
        var current = Get(u.TargetId);
        bool hittingBuilding = (u.Order == OrderKind.Attack || u.Order == OrderKind.AttackMove)
                               && current != null && current.Kind == EntityKind.Building && attacker.Kind == EntityKind.Unit;
        if (!idle && !hittingBuilding) return;
        if (idle) u.Order = OrderKind.Attack;
        u.TargetId = attacker.Id;
        u.RepathCooldown = 0;
    }

    public ArmorClass ArmorOf(Entity e) => e.Kind == EntityKind.Unit ? UnitDef(e).Armor : ArmorClass.Building;

    /// <summary>
    /// Nearest enemy within radius. Units that can fight back come first, then other units,
    /// then buildings, so an army does not stop to shoot a wall while being shot.
    /// </summary>
    internal Entity? FindNearestEnemy(Entity from, Fix radius)
    {
        Entity? best = null;
        int bestRank = int.MaxValue;
        Fix bestDist = Fix.MaxValue;
        var r2 = radius * radius;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind == EntityKind.ResourceNode || !AreEnemies(from.Owner, e.Owner)) continue;
            var d = DistanceToEdgeSquared(from.Position, e);
            if (d > r2) continue;
            int rank = e.Kind == EntityKind.Unit ? (UnitDef(e).Damage > 0 && !UnitDef(e).CanGather ? 0 : 1) : 2;
            if (rank < bestRank || rank == bestRank && d < bestDist)
            {
                best = e; bestRank = rank; bestDist = d;
            }
        }
        return best;
    }

    // Economy orders ---------------------------------------------------------------------------------

    private void UpdateGather(Entity u, UnitDef def)
    {
        var source = Get(u.TargetId);
        if (source == null || !IsGatherable(u, source))
        {
            source = FindReplacementSource(u, u.GatherTargetId);
            if (source == null)
            {
                if (u.CarryAmount > Fix.Zero) StartReturn(u); else ResetOrderKeepCargo(u);
                return;
            }
            u.TargetId = source.Id;
            u.GatherTargetId = source.Id;
            RequestPath(u, source.Position, source.Id);
        }

        var kind = source.Kind == EntityKind.ResourceNode ? NodeDef(source).Gives : ResourceKind.Food;
        if (u.CarryAmount > Fix.Zero && u.CarryKind != kind) u.CarryAmount = Fix.Zero; // drops other cargo
        u.CarryKind = kind;

        if (u.CarryAmount >= Fix.FromInt(def.CarryCapacity)) { StartReturn(u); return; }

        if (!InRange(u, def.Radius, source, InteractSlack))
        {
            if (u.Path.Count == 0 && u.RepathCooldown == 0) { RequestPath(u, source.Position, source.Id); u.RepathCooldown = ChaseRepathTicks; }
            FollowPath(u, def, source.Position);
            return;
        }
        u.Path.Clear();
        Face(u, source.Position);
        var amount = GatherAmount(u, def, source);
        if (source.Kind == EntityKind.ResourceNode)
        {
            // Nodes hold whole units; take one unit each time the cargo crosses an integer.
            int before = u.CarryAmount.ToIntFloor();
            u.CarryAmount += amount;
            int taken = u.CarryAmount.ToIntFloor() - before;
            if (taken > 0)
            {
                source.Amount -= taken;
                if (source.Amount <= 0) { source.Amount = 0; source.Hp = 0; }
            }
        }
        else
        {
            u.CarryAmount += amount;
        }
    }

    private bool IsGatherable(Entity u, Entity source)
    {
        if (source.Kind == EntityKind.ResourceNode) return source.Amount > 0;
        if (source.Kind != EntityKind.Building || source.Owner != u.Owner || !source.IsComplete) return false;
        if (!BuildingDef(source).IsFarm) return false;
        return FarmWorkers(source, u.Id) < BuildingDef(source).FarmWorkerSlots;
    }

    private int FarmWorkers(Entity farm, int excludeUnit)
    {
        int n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.Id != excludeUnit && e.Order == OrderKind.Gather && e.TargetId == farm.Id) n++;
        return n;
    }

    /// <summary>When a node is exhausted or a farm full, look for the same kind of source nearby.</summary>
    private Entity? FindReplacementSource(Entity u, int previousId)
    {
        var previous = _byId.TryGetValue(previousId, out var p) ? p : null;
        if (previous == null) return null;
        bool wantFarm = previous.Kind == EntityKind.Building;
        int nodeDef = previous.DefIndex;
        Entity? best = null;
        Fix bestDist = Fix.FromInt(12 * 12);
        foreach (var e in _entities)
        {
            if (!e.Alive) continue;
            if (wantFarm ? e.Kind != EntityKind.Building || e.DefIndex != nodeDef : e.Kind != EntityKind.ResourceNode || e.DefIndex != nodeDef) continue;
            if (!IsGatherable(u, e)) continue;
            var d = FixVec2.DistanceSquared(u.Position, e.Position);
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }

    private void StartReturn(Entity u)
    {
        var drop = FindNearestDropOff(u.Owner, u.Position, u.CarryKind);
        if (drop == null) { ResetOrderKeepCargo(u); return; }
        u.Order = OrderKind.ReturnCargo;
        u.TargetId = drop.Id;
        RequestPath(u, drop.Position, drop.Id);
    }

    private void UpdateReturnCargo(Entity u, UnitDef def)
    {
        var drop = Get(u.TargetId);
        if (drop == null || drop.Owner != u.Owner || !IsDropOffFor(drop, u.CarryKind))
        {
            drop = FindNearestDropOff(u.Owner, u.Position, u.CarryKind);
            if (drop == null) { ResetOrderKeepCargo(u); return; }
            u.TargetId = drop.Id;
            RequestPath(u, drop.Position, drop.Id);
        }
        if (!InRange(u, def.Radius, drop, InteractSlack))
        {
            if (u.Path.Count == 0 && u.RepathCooldown == 0) { RequestPath(u, drop.Position, drop.Id); u.RepathCooldown = ChaseRepathTicks; }
            FollowPath(u, def, drop.Position);
            return;
        }
        var player = _players[u.Owner];
        player.AddResource(u.CarryKind, u.CarryAmount);
        player.TotalGathered += u.CarryAmount;
        u.CarryAmount = Fix.Zero;

        var back = Get(u.GatherTargetId);
        if (back != null && IsGatherable(u, back)) StartGather(u, back);
        else
        {
            var replacement = FindReplacementSource(u, u.GatherTargetId);
            if (replacement != null) StartGather(u, replacement); else ResetOrderKeepCargo(u);
        }
    }

    internal Entity? FindNearestDropOff(int owner, FixVec2 from, ResourceKind kind)
    {
        Entity? best = null;
        Fix bestDist = Fix.MaxValue;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner != owner || !IsDropOffFor(e, kind)) continue;
            var d = DistanceToEdgeSquared(from, e);
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }

    private void UpdateBuild(Entity u, UnitDef def)
    {
        var site = Get(u.TargetId);
        if (site == null || site.Owner != u.Owner || site.IsComplete)
        {
            if (site != null && site.IsComplete && BuildingDef(site).IsFarm && def.CanGather && IsGatherable(u, site) && u.OrderQueue.Count == 0)
                StartGather(u, site);
            else
                ResetOrderKeepCargo(u);
            return;
        }
        if (!InRange(u, def.Radius, site, InteractSlack))
        {
            if (u.Path.Count == 0 && u.RepathCooldown == 0) { RequestPath(u, site.Position, site.Id); u.RepathCooldown = ChaseRepathTicks; }
            FollowPath(u, def, site.Position);
            return;
        }
        u.Path.Clear();
        Face(u, site.Position);
        var bdef = BuildingDef(site);
        site.BuildProgress += _players[u.Owner].Scale(Stat.BuildSpeed, def.BuildRate);
        var total = Fix.FromInt(bdef.BuildTicks);
        // HP grows with progress, from 10% to 100%.
        int hpTarget = bdef.Hp / 10 + (int)((long)(bdef.Hp - bdef.Hp / 10) * site.BuildProgress.Raw / total.Raw);
        if (hpTarget > site.Hp) site.Hp = System.Math.Min(bdef.Hp, hpTarget);
        if (site.BuildProgress >= total)
        {
            site.BuildProgress = total;
            site.IsComplete = true;
            site.Hp = System.Math.Max(site.Hp, bdef.Hp);
            Events.Add(new SimEvent(SimEventType.BuildingCompleted, site.Id, site.Owner, Tick));
        }
    }

    /// <summary>Restores a damaged building at construction pace; a full repair costs half its materials.</summary>
    private void UpdateRepair(Entity u, UnitDef def)
    {
        var b = Get(u.TargetId);
        if (b == null || b.Owner != u.Owner || !b.IsComplete || b.Hp >= BuildingDef(b).Hp) { ResetOrderKeepCargo(u); return; }
        if (!InRange(u, def.Radius, b, InteractSlack))
        {
            if (u.Path.Count == 0 && u.RepathCooldown == 0) { RequestPath(u, b.Position, b.Id); u.RepathCooldown = ChaseRepathTicks; }
            FollowPath(u, def, b.Position);
            return;
        }
        u.Path.Clear();
        Face(u, b.Position);
        var bdef = BuildingDef(b);
        int hp = System.Math.Max(1, bdef.Hp / bdef.BuildTicks);
        var cost = Fix.Ratio(bdef.Cost.Materials * hp, 2 * bdef.Hp);
        var player = _players[u.Owner];
        if (player.Materials < cost)
        {
            Events.Add(new SimEvent(SimEventType.NotEnoughResources, b.Id, u.Owner, Tick));
            ResetOrderKeepCargo(u);
            return;
        }
        player.Materials -= cost;
        b.Hp = System.Math.Min(bdef.Hp, b.Hp + hp);
    }

    // Geometry -----------------------------------------------------------------------------------------

    /// <summary>Squared distance from a point to the nearest edge of an entity (its footprint for buildings and nodes).</summary>
    internal Fix DistanceToEdgeSquared(FixVec2 p, Entity e)
    {
        if (e.Kind == EntityKind.Unit) return FixVec2.DistanceSquared(p, e.Position);
        int size = e.Kind == EntityKind.Building ? BuildingDef(e).Size : 1;
        var minX = Fix.FromInt(e.TileX); var maxX = Fix.FromInt(e.TileX + size);
        var minY = Fix.FromInt(e.TileY); var maxY = Fix.FromInt(e.TileY + size);
        var cx = Fix.Clamp(p.X, minX, maxX);
        var cy = Fix.Clamp(p.Y, minY, maxY);
        return FixVec2.DistanceSquared(p, new FixVec2(cx, cy));
    }

    internal bool InRange(Entity u, Fix radius, Entity target, Fix range)
    {
        var reach = radius + range + (target.Kind == EntityKind.Unit ? UnitDef(target).Radius : Fix.Zero);
        return DistanceToEdgeSquared(u.Position, target) <= reach * reach;
    }

    private static void Face(Entity u, FixVec2 point)
    {
        var dir = (point - u.Position).Normalized();
        if (dir != FixVec2.Zero) u.Facing = dir;
    }
}
