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
        if (TendsLikeAMedic(def) && UpdateMedic(u, def)) return;
        if (u.PortalEntry != 0 && WalkToPortal(u, def)) return;

        switch (u.Order)
        {
            case OrderKind.Idle: UpdateIdle(u, def); break;
            case OrderKind.Move:
                if (!FollowPath(u, def, u.TargetPos)) break;
                // Back from a fight as near its post as the ground allows: that is its post now, or it would walk back forever.
                if (u.AutoEngaged) u.Post = u.Position;
                ResetOrderKeepCargo(u);
                break;
            case OrderKind.AttackMove: UpdateAttackMove(u, def); break;
            case OrderKind.Attack: UpdateAttack(u, def); break;
            case OrderKind.Gather: UpdateGather(u, def); break;
            case OrderKind.ReturnCargo: UpdateReturnCargo(u, def); break;
            case OrderKind.Build: UpdateBuild(u, def); break;
            case OrderKind.Patrol: UpdatePatrol(u, def); break;
            case OrderKind.Repair: UpdateRepair(u, def); break;
            // Arrived, it stays: the work is counted by UpdateRuins.
            case OrderKind.Ruin: FollowPath(u, def, u.TargetPos); break;
            case OrderKind.Garrison: UpdateGarrison(u, def); break;
        }
    }

    private static void ResetOrderKeepCargo(Entity u)
    {
        u.Order = OrderKind.Idle;
        u.TargetId = 0;
        u.Path.Clear();
        u.PathIndex = 0;
        u.MarchSpeed = Fix.Zero;
        u.PortalEntry = 0;
        u.PortalExit = 0;
    }

    // Idle and combat ------------------------------------------------------------------------------

    /// <summary>How far a Defensive unit follows an enemy from its post before it gives up and walks back.</summary>
    public const int DefensiveLeashTiles = 6;
    private static readonly Fix PostSlack = Fix.One;

    private void UpdateIdle(Entity u, UnitDef def)
    {
        // Military units defend themselves; workers do not chase enemies on their own.
        if (def.Damage <= 0 || def.CanGather) return;
        if (!u.AutoEngaged) u.Post = u.Position;
        else if (WalkBackToPost(u)) return;
        if (u.Stance == UnitStance.Passive || (Tick + u.Id) % AcquireIntervalTicks != 0) return;
        var enemy = FindNearestEnemy(u, AcquireRadius(u, def), shooter: def);
        if (enemy == null || !MayFight(u, def, enemy)) return;
        u.Order = OrderKind.Attack;
        u.TargetId = enemy.Id;
        u.RepathCooldown = 0;
        u.AutoEngaged = true;
    }

    /// <summary>
    /// A fight the unit started by itself is over: a Defensive or StandGround unit pushed or lured away walks back to its
    /// post (true), anything else stays where it is and makes it its post.
    /// </summary>
    private bool WalkBackToPost(Entity u)
    {
        if (u.Stance is UnitStance.Defensive or UnitStance.StandGround && FixVec2.DistanceSquared(u.Position, u.Post) > PostSlack * PostSlack)
        {
            u.Order = OrderKind.Move;
            u.TargetPos = u.Post;
            u.TargetId = 0;
            RequestPath(u, u.Post, 0);
            return true;
        }
        u.AutoEngaged = false;
        u.Post = u.Position;
        return false;
    }

    /// <summary>Sight, or for a unit that never moves by itself, its reach.</summary>
    private static Fix AcquireRadius(Entity u, UnitDef def)
    {
        var sight = Fix.FromInt(def.SightTiles);
        return u.Stance == UnitStance.StandGround ? Fix.Min(sight, def.Range + def.Radius + Fix.One) : sight;
    }

    /// <summary>Whether the unit's stance lets it take on, or keep after, an enemy it did not get an order about.</summary>
    private bool MayFight(Entity u, UnitDef def, Entity enemy) => u.Stance switch
    {
        UnitStance.Passive => false,
        UnitStance.StandGround => InRange(u, def.Radius, enemy, ReachOf(u, def.Range, enemy)) && CanSpot(u, enemy) && !TooClose(u, def, enemy),
        UnitStance.Defensive => WithinLeash(u, def, enemy),
        _ => true,
    };

    /// <summary>The unit is no farther than the leash from its post, and the enemy within its reach from there.</summary>
    private bool WithinLeash(Entity u, UnitDef def, Entity enemy)
    {
        var leash = Fix.FromInt(DefensiveLeashTiles);
        if (FixVec2.DistanceSquared(u.Position, u.Post) > leash * leash) return false;
        var reach = leash + def.Range + def.Radius;
        return DistanceToEdgeSquared(u.Post, enemy) <= reach * reach;
    }

    private void UpdateAttackMove(Entity u, UnitDef def)
    {
        var target = Get(u.TargetId);
        if (target == null && (Tick + u.Id) % AcquireIntervalTicks == 0)
        {
            target = FindNearestEnemy(u, Fix.FromInt(def.SightTiles), shooter: def);
            u.TargetId = target?.Id ?? 0;
        }
        if (target != null)
        {
            if (!EngageTarget(u, def, target))
            {
                u.TargetId = 0;
                ResumeWalk(u);
            }
            return;
        }
        if (u.Path.Count == 0 && u.RepathCooldown == 0)
        {
            RequestPath(u, u.TargetPos, 0);
            // An unreachable goal gives an empty path: without a cooldown the full search ran every tick.
            u.RepathCooldown = ChaseRepathTicks;
        }
        if (!FollowPath(u, def, u.TargetPos)) return;
        // As near as it gets, and a wall shuts it out: it breaks the wall (Simulation.Fortifications.cs).
        if (BreachTarget(u, def, u.TargetPos, 0) is { } wall) { TurnOnWall(u, wall, new QueuedOrder(Commands.CommandType.AttackMove, 0, u.TargetPos)); return; }
        ResetOrderKeepCargo(u);
    }

    /// <summary>Attack-move to TargetPos, then turn around towards PatrolFrom, forever.</summary>
    private void UpdatePatrol(Entity u, UnitDef def)
    {
        var target = Get(u.TargetId);
        if (target == null && def.Damage > 0 && (Tick + u.Id) % AcquireIntervalTicks == 0)
        {
            target = FindNearestEnemy(u, Fix.FromInt(def.SightTiles), shooter: def);
            u.TargetId = target?.Id ?? 0;
        }
        if (target != null)
        {
            if (!EngageTarget(u, def, target))
            {
                u.TargetId = 0;
                ResumeWalk(u);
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
        // Each leg of a far patrol goes through the Portals when that is shorter (Simulation.Portals.cs).
        GoTo(u, back, 0, UnitRoute(u, back));
        u.RepathCooldown = ChaseRepathTicks;
    }

    /// <summary>
    /// An ordered attack runs until the target is gone. One the unit started by itself also ends where its stance says:
    /// the unit then goes idle and, Defensive or StandGround, walks back to its post.
    /// </summary>
    private void UpdateAttack(Entity u, UnitDef def)
    {
        var target = Get(u.TargetId);
        if (target == null || u.AutoEngaged && target.Alive && !MayFight(u, def, target) || !EngageTarget(u, def, target)) ResetOrderKeepCargo(u);
    }

    /// <summary>Moves into range then shoots. Returns false when the target is no longer valid, or out of reach for good.</summary>
    private bool EngageTarget(Entity u, UnitDef def, Entity target)
    {
        if (!target.Alive || target.Theatre != u.Theatre || !AreEnemies(u.Owner, target.Owner) || def.Damage <= 0 || IsShielded(target)) return false;
        if (!CanHit(def, target)) return false;
        // A unit gone under camouflage (Simulation.Camouflage.cs) is lost: nobody chases what he no longer sees.
        if (target.HiddenFrom != 0 && HiddenFrom(u.Owner, target)) return false;
        // A target behind a crest cannot be shot: the unit keeps closing in, around or over the ridge.
        if (InRange(u, def.Radius, target, ReachOf(u, def.Range, target)) && CanSpot(u, target))
        {
            if (TooClose(u, def, target))
            {
                // Only a direct order backs off to fire again, or a wall to break; an attack-move or a fight of its own looks
                // for another target.
                if ((u.Order != OrderKind.Attack || u.AutoEngaged) && !IsFortification(target)) return false;
                BackOff(u, def, target);
                return true;
            }
            u.Path.Clear();
            Face(u, target.Position);
            if (u.AttackCooldown == 0)
            {
                if (def.ShellSpeed > Fix.Zero) FireShell(u, def, target);
                else DealDamage(u, def.Damage, def.Bonuses, target);
                u.AttackCooldown = def.AttackCooldownTicks;
            }
            return true;
        }
        if (u.RepathCooldown == 0)
        {
            RequestPath(u, target.Position, target.Id);
            u.RepathCooldown = ChaseRepathTicks;
            // Turned on a wall: its path leads there now, not to the old target.
            if (!def.Flying && !TheatreOf(u).Pathfinder.LastReached && BreakInTowards(u, def, target)) return true;
        }
        FollowPath(u, def, target.Position);
        return true;
    }

    /// <summary>
    /// An ordered attack or an attack-move on a target walled off: the unit turns on the wall or gate in the way; an ordered
    /// attack takes its target back once the wall is down. A fight the unit picked by itself never breaks walls.
    /// </summary>
    private bool BreakInTowards(Entity u, UnitDef def, Entity target)
    {
        if (u.AutoEngaged || u.Order is not (OrderKind.Attack or OrderKind.AttackMove)) return false;
        if (BreachTarget(u, def, target.Position, target.Id) is not { } wall || wall == target) return false;
        TurnOnWall(u, wall, u.Order == OrderKind.Attack
            ? new QueuedOrder(Commands.CommandType.Interact, target.Id, target.Position)
            : new QueuedOrder(Commands.CommandType.AttackMove, 0, u.TargetPos));
        return true;
    }

    /// <summary>The unit attacks the wall as if ordered to, and takes up <paramref name="resume"/> once it is down.</summary>
    private void TurnOnWall(Entity u, Entity wall, QueuedOrder resume)
    {
        if (u.PendingOrders.Count >= MaxOrderQueue) u.PendingOrders.RemoveAt(u.PendingOrders.Count - 1);
        u.PendingOrders.Insert(0, resume);
        u.Order = OrderKind.Attack;
        u.TargetId = wall.Id;
        u.AutoEngaged = false;
        u.MarchSpeed = Fix.Zero;
        RequestPath(u, wall.Position, wall.Id);
        u.RepathCooldown = ChaseRepathTicks;
    }

    /// <summary>A shell cannot reach a flying unit.</summary>
    private bool CanHit(UnitDef def, Entity target) =>
        def.ShellSpeed <= Fix.Zero || target.Kind != EntityKind.Unit || !UnitDef(target).Flying;

    /// <summary>Inside the minimum range (<see cref="UnitDef.MinRange"/>), measured edge to edge like the range.</summary>
    private bool TooClose(Entity u, UnitDef def, Entity target)
    {
        if (def.MinRange <= Fix.Zero) return false;
        var near = def.Radius + def.MinRange + (target.Kind == EntityKind.Unit ? UnitDef(target).Radius : Fix.Zero);
        return DistanceToEdgeSquared(u.Position, target) < near * near;
    }

    private static readonly Fix BackOffMargin = Fix.FromInt(2);

    /// <summary>Walks straight away from a target too close to shoot, to a little beyond the minimum range.</summary>
    private void BackOff(Entity u, UnitDef def, Entity target)
    {
        if (u.RepathCooldown == 0 || u.Path.Count == 0 && def.Flying)
        {
            var away = (u.Position - target.Position).Normalized();
            if (away == FixVec2.Zero) away = new FixVec2(-u.Facing.X, -u.Facing.Y);
            // From the target's centre: a building's half footprint comes on top of the edge distance TooClose measures.
            var half = target.Kind == EntityKind.Building ? Fix.FromInt(BuildingDef(target).Size) / 2 : Fix.Zero;
            u.TargetPos = TheatreOf(u).Clamp(target.Position + away * (def.MinRange + def.Radius + half + BackOffMargin));
            RequestPath(u, u.TargetPos, 0);
            u.RepathCooldown = ChaseRepathTicks;
        }
        FollowPath(u, def, u.TargetPos);
    }

    /// <param name="scalePercent">Share of the shot that lands, in percent: less than 100 at the rim of a blast.</param>
    internal void DealDamage(Entity attacker, int baseDamage, DamageBonus[] bonuses, Entity target, int scalePercent = 100)
    {
        if (ShieldAbsorbs(attacker, target)) return;
        var armor = ArmorOf(target);
        int percent = 100;
        foreach (var b in bonuses) if (b.Against == armor) percent += b.Percent;
        if (armor == ArmorClass.Building) percent = percent * FortificationDamagePercent(bonuses, target) / 100;
        percent += UpgradeDamage(attacker, armor);
        percent += HomeDefenseBonus(attacker);
        if (attacker.Kind == EntityKind.Unit && UnitDef(attacker).Autonomous) percent = percent * JamDamagePercent(attacker) / 100;
        percent += TerrainDamagePercent(attacker, target);
        percent = percent * (100 - System.Math.Min(50, HomeDefenseBonus(target))) / 100;
        int classArmor = UpgradeArmor(target, armor);
        int attack = attacker.Kind == EntityKind.Unit ? UnitDamagePercent(attacker.Owner, UnitDef(attacker)) : 0;
        int totalArmor = target.Kind == EntityKind.Unit && target.Owner >= 0 ? UnitArmorPercent(target.Owner, UnitDef(target)) : classArmor;
        int dmg;
        if (attack == 0 && totalArmor == classArmor)
        {
            percent = percent * (100 - classArmor) / 100;
            dmg = System.Math.Max(1, scalePercent == 100 ? baseDamage * percent / 100 : baseDamage * percent * scalePercent / 10000);
        }
        else dmg = TieredDamage((long)baseDamage * percent * scalePercent, attack, totalArmor, ShotNoise(attacker.Id, target.Id, Tick));
        target.Hp -= dmg;
        MarkHurt(target);
        attacker.LastAttackTick = Tick;
        attacker.LastAttackTargetId = target.Id;
        Emit(SimEventType.Attack, attacker, target.Id);
        if (target.Hp > 0) ReactToAttack(target, attacker);
        if (target.Hp <= 0)
        {
            target.Hp = 0;
            Emit(SimEventType.EntityDied, target, target.Owner);
            if (attacker.Owner >= 0) _players[attacker.Owner].UnitsKilled += target.Kind == EntityKind.Unit ? 1 : 0;
            if (target.Owner >= 0 && target.Kind == EntityKind.Unit) _players[target.Owner].UnitsLost++;
            LeaveDebris(target);
        }
    }

    /// <summary>Damage bonus of a building's defense against an armour class, from its owner's upgrades (<see cref="Stat.BuildingDamage"/>).</summary>
    private int UpgradeDamage(Entity attacker, ArmorClass armor) =>
        attacker.Owner < 0 || attacker.Kind != EntityKind.Building ? 0 : _players[attacker.Owner].BuildingDamageModifier(attacker.DefIndex, armor);

    /// <summary>Damage reduction from the class armour upgrades of the target's owner (Gilets pare-balles, Blindage réactif), in percent (max 50).</summary>
    private int UpgradeArmor(Entity target, ArmorClass armor)
    {
        if (target.Owner < 0 || target.Kind != EntityKind.Unit) return 0;
        var p = _players[target.Owner];
        int reduction = armor switch
        {
            ArmorClass.Infantry => p.Modifier(Stat.InfantryArmor),
            ArmorClass.Vehicle => p.Modifier(Stat.VehicleArmor),
            _ => 0,
        };
        return System.Math.Min(50, System.Math.Max(0, reduction));
    }

    /// <summary>Damage of a unit type for its owner from the army tiers (<see cref="Stat.UnitDamage"/>), in percent added.</summary>
    public int UnitDamagePercent(int player, UnitDef def) =>
        player < 0 ? 0 : System.Math.Max(0, _players[player].UnitModifier(def.Index, Stat.UnitDamage));

    /// <summary>
    /// Damage a unit type of this player takes less, in percent: its class upgrade (Gilets pare-balles, Blindage réactif)
    /// plus its army tiers (<see cref="Stat.UnitArmor"/>), 50 at most. What the unit sheet shows.
    /// </summary>
    public int UnitArmorPercent(int player, UnitDef def)
    {
        if (player < 0) return 0;
        var p = _players[player];
        int byClass = def.Armor switch
        {
            ArmorClass.Infantry => p.Modifier(Stat.InfantryArmor),
            ArmorClass.Vehicle => p.Modifier(Stat.VehicleArmor),
            _ => 0,
        };
        return System.Math.Min(50, System.Math.Max(0, byClass + p.UnitModifier(def.Index, Stat.UnitArmor)));
    }

    /// <summary>
    /// A shot with an army tier on either side (M8): the attacker's damage tier, then the target's whole armour (class
    /// upgrade and tiers, under one cap of 50) in a single step. A unit deals a few points per shot (6 for a soldier), so
    /// the result is rounded up or down by a fixed hash of the shot rather than truncated: +15 % on 6 gives 6.9 on average,
    /// not 6. A shot with no tier on either side keeps the older reckoning, to the point.
    /// </summary>
    /// <param name="raw">Damage before armour, in ten-thousandths (base damage times percent times share that lands).</param>
    private static int TieredDamage(long raw, int attack, int armor, int noise)
    {
        long scaled = raw * (100 + attack) * (100 - armor) + noise * 10000L;
        return (int)System.Math.Max(1, scaled / 100_000_000);
    }

    /// <summary>A number from 0 to 9 999 fixed by the shot (who, at whom, when): the same on every machine.</summary>
    private static int ShotNoise(int attacker, int target, int tick)
    {
        uint h = (uint)attacker * 0x9E3779B1u ^ (uint)target * 0x85EBCA77u ^ (uint)tick * 0xC2B2AE3Du;
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        return (int)(h % 10000u);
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
            if (ally == victim || !ally.Alive || ally.Kind != EntityKind.Unit || ally.Owner != victim.Owner || ally.Theatre != victim.Theatre) continue;
            if (ally.Order != OrderKind.Idle) continue;
            if (FixVec2.DistanceSquared(ally.Position, victim.Position) > radius * radius) continue;
            Retaliate(ally, attacker);
        }
    }

    private void Retaliate(Entity u, Entity attacker)
    {
        var def = UnitDef(u);
        if (def.Damage <= 0 || def.CanGather || !attacker.Alive || !AreEnemies(u.Owner, attacker.Owner) || !CanHit(def, attacker)) return;
        bool idle = u.Order == OrderKind.Idle;
        // A stance bounds the answer of an idle unit as it bounds what it picks by itself, except that a Defensive unit
        // shot from beyond its leash (artillery) goes after the shooter as if ordered to: waiting would only get it killed.
        bool outranged = u.Stance == UnitStance.Defensive && !WithinLeash(u, def, attacker);
        if (idle && !outranged && !MayFight(u, def, attacker)) return;
        // A unit busy hitting a building switches to the soldier shooting at it.
        var current = Get(u.TargetId);
        bool hittingBuilding = (u.Order == OrderKind.Attack || u.Order == OrderKind.AttackMove)
                               && current != null && current.Kind == EntityKind.Building && attacker.Kind == EntityKind.Unit;
        if (!idle && !hittingBuilding) return;
        if (idle) { u.Order = OrderKind.Attack; u.AutoEngaged = !outranged; }
        u.TargetId = attacker.Id;
        u.RepathCooldown = 0;
    }

    public ArmorClass ArmorOf(Entity e) => e.Kind == EntityKind.Unit ? UnitDef(e).Armor : ArmorClass.Building;

    /// <summary>
    /// Nearest enemy within radius, on the same theatre. Units that can fight back come first, then other units,
    /// then buildings, so an army does not stop to shoot a wall while being shot.
    /// </summary>
    /// <param name="shooter">The weapon that will fire: enemies it cannot hit from where it stands (too close, flying for a shell) are skipped.</param>
    internal Entity? FindNearestEnemy(Entity from, Fix radius, UnitDef? shooter = null)
    {
        Entity? best = null;
        int bestRank = int.MaxValue;
        Fix bestDist = Fix.MaxValue;
        var r2 = radius * radius;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind == EntityKind.ResourceNode || e.Theatre != from.Theatre || !AreEnemies(from.Owner, e.Owner) || IsShielded(e)) continue;
            // Walls and gates are broken on purpose (an order, or a breach: Simulation.Fortifications.cs), never picked in passing.
            if (from.Kind == EntityKind.Unit && IsFortification(e)) continue;
            var d = DistanceToEdgeSquared(from.Position, e);
            if (d > r2 || !CanSpot(from, e)) continue;
            if (shooter != null && (!CanHit(shooter, e) || TooClose(from, shooter, e))) continue;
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
            source = FindReplacementSource(u);
            if (source == null)
            {
                if (u.CarryAmount > Fix.Zero) StartReturn(u); else ResetOrderKeepCargo(u);
                return;
            }
            SetWorkTarget(u, source);
            RememberSource(u, source);
        }

        var kind = source.Kind == EntityKind.ResourceNode ? NodeDef(source).Gives : ResourceKind.Food;
        if (u.CarryAmount > Fix.Zero && u.CarryKind != kind) u.CarryAmount = Fix.Zero; // drops other cargo
        u.CarryKind = kind;

        if (u.CarryAmount >= Fix.FromInt(def.CarryCapacity)) { StartReturn(u); return; }

        if (!AtWork(u, def, source)) { WalkToWork(u, def, source); return; }
        u.Path.Clear();
        Face(u, source.Position);
        var amount = GatherAmount(u, def, source);
        if (source.Kind == EntityKind.ResourceNode)
        {
            // Nodes hold whole units; take one unit each time the cargo crosses an integer.
            int depletion = DepletionPercent(u.Owner, kind);
            int before = (u.CarryAmount * depletion / 100).ToIntFloor();
            u.CarryAmount += amount;
            int taken = (u.CarryAmount * depletion / 100).ToIntFloor() - before;
            if (taken > 0)
            {
                source.Amount -= taken;
                if (source.Amount <= 0)
                {
                    source.Amount = 0;
                    source.Hp = 0;
                    // Free its tile at once: the lumberjacks moving on this very tick may need it to reach the next tree.
                    MapOf(source).Free(source.TileX, source.TileY, 1, source.Id);
                }
            }
        }
        else
        {
            u.CarryAmount += amount;
        }
    }

    /// <summary>
    /// Share of the cargo a node loses, in percent: the Quotas d'écopage make the player's gatherers take 30 % less
    /// Helium-3 out of the shared deposits for the same cargo (<see cref="Stat.Helium3Depletion"/>).
    /// </summary>
    private int DepletionPercent(int player, ResourceKind kind) => kind switch
    {
        ResourceKind.Helium3 => _players[player].Percent(Stat.Helium3Depletion),
        ResourceKind.ExoticMatter => _players[player].Percent(Stat.ExoticMatterDepletion),
        _ => 100,
    };

    /// <summary>
    /// Build progress a worker adds each tick to a site: the national <see cref="Stat.BuildSpeed"/> and that of the site's
    /// type (the American genius' Portals, lot 6e).
    /// </summary>
    private static Fix BuildRate(PlayerState p, BuildingDef site, Fix rate) =>
        rate * System.Math.Max(0, 100 + p.Modifier(Stat.BuildSpeed) + p.BuildingModifier(site.Index, Stat.BuildSpeed)) / 100;

    private bool IsGatherable(Entity u, Entity source)
    {
        if (source.Theatre != u.Theatre) return false;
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

    private const int ReplacementSourceTiles = 12;

    /// <summary>
    /// When a node is exhausted or a farm full, the nearest source of the same kind around the old one.
    /// Works from what the worker remembers: an exhausted node is already gone from the lookup.
    /// </summary>
    private Entity? FindReplacementSource(Entity u)
    {
        if (u.GatherSourceDef < 0) return null;
        if (!u.GatherSourceIsFarm) return PickNode(u, u.GatherSourceDef, u.GatherSourcePos, ReplacementSourceTiles, null);
        Entity? best = null;
        Fix bestDist = Fix.FromInt(ReplacementSourceTiles * ReplacementSourceTiles), bestHome = Fix.MaxValue;
        var home = HomeOf(u.Owner, u.Theatre, u.GatherSourcePos);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Building || e.Theatre != u.Theatre || e.DefIndex != u.GatherSourceDef || !IsGatherable(u, e)) continue;
            var d = FixVec2.DistanceSquared(u.GatherSourcePos, e.Position);
            var h = FixVec2.DistanceSquared(home, e.Position);
            if (d < bestDist || d == bestDist && h < bestHome) { bestDist = d; bestHome = h; best = e; }
        }
        return best;
    }

    private const int AutoGatherTiles = 6;

    /// <summary>Nearest resource node a new drop-off accepts, close enough to be the reason it was built there.</summary>
    private Entity? NodeServedBy(Entity dropOff)
    {
        var accepts = BuildingDef(dropOff).DropOff;
        Entity? best = null;
        Fix bestDist = Fix.FromInt(AutoGatherTiles * AutoGatherTiles), bestHome = Fix.MaxValue;
        var home = HomeOf(dropOff.Owner, dropOff.Theatre, dropOff.Position);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.ResourceNode || e.Theatre != dropOff.Theatre || e.Amount <= 0) continue;
            if (System.Array.IndexOf(accepts, NodeDef(e).Gives) < 0) continue;
            var d = DistanceToEdgeSquared(e.Position, dropOff);
            var h = FixVec2.DistanceSquared(home, e.Position);
            if (d < bestDist || d == bestDist && h < bestHome) { bestDist = d; bestHome = h; best = e; }
        }
        return best;
    }

    /// <summary>
    /// Ties between equally near sources or spots go to the side facing home, never to the scan order:
    /// the two starts are point mirrors, and a fixed scan order favours one corner. Each theatre has its own home.
    /// </summary>
    private FixVec2 HomeOf(int player, int theatre, FixVec2 fallback)
    {
        var homes = _theatres[theatre].Homes;
        return player < homes.Length && homes[player] is { } home ? home : fallback;
    }

    private void StartReturn(Entity u)
    {
        var drop = FindNearestDropOff(u, u.CarryKind);
        if (drop == null) { ResetOrderKeepCargo(u); return; }
        u.Order = OrderKind.ReturnCargo;
        u.TargetId = drop.Id;
        PathToDropOff(u, drop);
    }

    private void UpdateReturnCargo(Entity u, UnitDef def)
    {
        var drop = Get(u.TargetId);
        if (drop == null || drop.Owner != u.Owner || drop.Theatre != u.Theatre || !IsDropOffFor(drop, u.CarryKind))
        {
            drop = FindNearestDropOff(u, u.CarryKind);
            if (drop == null) { ResetOrderKeepCargo(u); return; }
            u.TargetId = drop.Id;
            PathToDropOff(u, drop);
        }
        if (!InRange(u, def.Radius, drop, InteractSlack))
        {
            // At the end of its path and still out of reach (a building went up on its drop spot): look again.
            if (u.PathIndex >= u.Path.Count && u.RepathCooldown == 0) { PathToDropOff(u, drop); u.RepathCooldown = ChaseRepathTicks; }
            FollowPath(u, def, u.DropSpot);
            return;
        }
        var player = _players[u.Owner];
        player.AddResource(u.CarryKind, u.CarryAmount);
        player.TotalGathered += u.CarryAmount;
        u.CarryAmount = Fix.Zero;

        var back = Get(u.GatherTargetId);
        if (back == null || !IsGatherable(u, back)) back = FindReplacementSource(u);
        if (back != null) StartGather(u, back); else ResetOrderKeepCargo(u);
    }

    /// <summary>The carrier's nearest own drop-off for this resource, on its theatre.</summary>
    internal Entity? FindNearestDropOff(Entity carrier, ResourceKind kind)
    {
        Entity? best = null;
        Fix bestDist = Fix.MaxValue;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner != carrier.Owner || e.Theatre != carrier.Theatre || !IsDropOffFor(e, kind)) continue;
            var d = DistanceToEdgeSquared(carrier.Position, e);
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }

    private void UpdateBuild(Entity u, UnitDef def)
    {
        var site = Get(u.TargetId);
        if (site == null || site.Owner != u.Owner || site.IsComplete)
        {
            // A wall line: on to the next site of it.
            if (site != null && site.Owner == u.Owner && u.OrderQueue.Count == 0 && IsFortification(site) && NextFortSite(u, site) is { } more)
            {
                StartWork(u, OrderKind.Build, more);
                return;
            }
            var next = site != null && site.Owner == u.Owner && site.IsComplete && def.CanGather && u.OrderQueue.Count == 0
                ? SourceAfterBuilding(u, site) : null;
            if (next != null) StartGather(u, next); else ResetOrderKeepCargo(u);
            return;
        }
        if (!AtWork(u, def, site)) { WalkToWork(u, def, site); return; }
        u.Path.Clear();
        Face(u, site.Position);
        var bdef = BuildingDef(site);
        site.BuildProgress += BuildRate(_players[u.Owner], bdef, def.BuildRate);
        var total = Fix.FromInt(bdef.BuildTicks);
        // HP grows with progress, from 10% to 100%.
        int full = BuildingMaxHp(site.Owner, bdef);
        int hpTarget = full / 10 + (int)((long)(full - full / 10) * site.BuildProgress.Raw / total.Raw);
        if (hpTarget > site.Hp) site.Hp = System.Math.Min(full, hpTarget);
        if (site.BuildProgress >= total)
        {
            site.BuildProgress = total;
            site.IsComplete = true;
            site.SitePaid = Kardashev.Sim.Content.Cost.None;
            site.Hp = System.Math.Max(site.Hp, full);
            if (bdef.Fort != FortKind.None) RefreshFortification(site);
            Emit(SimEventType.BuildingCompleted, site, site.Owner);
        }
    }

    /// <summary>Restores a damaged building at construction pace; a full repair costs half its materials. A machine: Simulation.MachineRepair.cs.</summary>
    private void UpdateRepair(Entity u, UnitDef def)
    {
        var b = Get(u.TargetId);
        if (b is { Kind: EntityKind.Unit }) { UpdateMachineRepair(u, def, b); return; }
        if (b == null || b.Owner != u.Owner || !b.IsComplete || b.Hp >= MaxHp(b)) { EndRepair(u, def, b); return; }
        if (!AtWork(u, def, b)) { WalkToWork(u, def, b); return; }
        u.Path.Clear();
        Face(u, b.Position);
        var bdef = BuildingDef(b);
        int hp = System.Math.Max(1, bdef.Hp / bdef.BuildTicks);
        var cost = Fix.Ratio(bdef.Cost.Materials * hp, 2 * bdef.Hp);
        // Age 2 buildings are made of Advanced materials: they are repaired with them (zero for an age 1 building).
        var advanced = Fix.Ratio(bdef.Cost.AdvancedMaterials * hp, 2 * bdef.Hp);
        var player = _players[u.Owner];
        if (player.Materials < cost || player.AdvancedMaterials < advanced)
        {
            Emit(SimEventType.NotEnoughResources, b, u.Owner);
            EndRepair(u, def, b);
            return;
        }
        player.Materials -= cost;
        player.AdvancedMaterials -= advanced;
        b.Hp = System.Math.Min(MaxHp(b), b.Hp + hp);
    }

    /// <summary>A farm goes back to being farmed once repaired, or when there is nothing left to repair it with.</summary>
    private void EndRepair(Entity u, UnitDef def, Entity? b)
    {
        if (b != null && b.Owner == u.Owner && b.IsComplete && BuildingDef(b).IsFarm && def.CanGather && IsGatherable(u, b) && u.OrderQueue.Count == 0)
            StartGather(u, b);
        else ResetOrderKeepCargo(u);
    }

    /// <summary>
    /// What a builder does once its building stands: farm a farm, or gather the nearest node a new
    /// drop-off (mine, headquarters) accepts. Null leaves the builder idle.
    /// </summary>
    private Entity? SourceAfterBuilding(Entity u, Entity building)
    {
        if (BuildingDef(building).IsFarm) return IsGatherable(u, building) ? building : null;
        if (BuildingDef(building).DropOff.Length == 0 || NodeServedBy(building) is not { } node) return null;
        return PickNode(u, node.DefIndex, node.Position, AutoGatherTiles, node);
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
