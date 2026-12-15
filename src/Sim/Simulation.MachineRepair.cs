using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// Workers repair the machines of the Earth (M13), as they repair buildings and as villagers repair siege in the genre:
/// a right click of a worker on its own damaged vehicle, artillery piece or drone. The worker walks up to it, follows it if
/// it moves (and gives up on one it cannot walk up to), and gives it back its hit points at its training pace (a full repair takes as long as training it), for half
/// its Materials over its whole health, paid as it goes. At most <see cref="MaxRepairersPerTarget"/> workers work on one
/// machine at a time: a crowd of workers cannot outheal any fire. Space fleets keep their own repairers (nation units).
/// No new state: the order is <see cref="OrderKind.Repair"/> with a unit as its target.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Gap between a repairing worker's body and the machine's.</summary>
    private static readonly Fix MachineRepairReach = Fix.Cents(60);

    /// <summary>A unit the workers repair: a vehicle, an artillery piece or a drone of the Earth.</summary>
    public static bool IsMachine(UnitDef def) =>
        def.Theatre == GameContent.GroundTheatre && def.Armor is ArmorClass.Vehicle or ArmorClass.Siege or ArmorClass.Air;

    /// <summary>A machine of <paramref name="player"/> that has lost hit points: its workers can repair it.</summary>
    public bool NeedsMachineRepair(int player, Entity target) =>
        target.Alive && target.Kind == EntityKind.Unit && target.Owner == player && IsMachine(UnitDef(target)) && target.Hp < MaxHp(target);

    /// <summary>
    /// What repairing the whole damage of a machine costs: half its Materials, in proportion of the hit points lost. The
    /// crew's Food counts as Materials (decision 123 moved a third of a vehicle's Materials to its crew): the repair keeps its price.
    /// </summary>
    public Cost MachineRepairCost(Entity target)
    {
        int lost = System.Math.Max(0, MaxHp(target) - target.Hp);
        var price = UnitDef(target).Cost;
        int Half(int amount) => (int)(((long)amount * lost + 2L * MaxHp(target) - 1) / (2L * MaxHp(target)));
        return new Cost(0, Half(RepairMaterials(price)), 0, AdvancedMaterials: Half(price.AdvancedMaterials));
    }

    private static int RepairMaterials(Cost price) => price.Materials + price.Food;

    /// <summary>Hit points one worker gives back each second: the machine's full health over its training time.</summary>
    private int MachineRepairPerSecond(Entity target) =>
        System.Math.Max(1, (int)((long)MaxHp(target) * TicksPerSecond / UnitDef(target).TrainTicks));

    private void StartMachineRepair(Entity u, Entity target)
    {
        ResetOrder(u);
        u.Order = OrderKind.Repair;
        u.TargetId = target.Id;
        u.WorkSpot = u.Position;
        RequestPath(u, target.Position, target.Id);
    }

    private void UpdateMachineRepair(Entity u, UnitDef def, Entity target)
    {
        if (target.Theatre != u.Theatre || !NeedsMachineRepair(u.Owner, target)) { ResetOrderKeepCargo(u); return; }
        if (!InRange(u, def.Radius, target, MachineRepairReach))
        {
            if (u.RepathCooldown == 0 || u.Path.Count == 0)
            {
                RequestPath(u, target.Position, target.Id);
                u.RepathCooldown = ChaseRepathTicks;
                // A drone over water or a cliff: no closer tile to walk to, the worker gives up rather than wait forever.
                if (!PathReaches(u, target.Position) && (u.Path.Count == 0 || u.Path[^1] == (u.Position.TileX, u.Position.TileY)))
                {
                    ResetOrderKeepCargo(u);
                    return;
                }
            }
            FollowPath(u, def, target.Position);
            return;
        }
        u.Path.Clear();
        u.WorkSpot = u.Position;
        Face(u, target.Position);
        if (Tick % TicksPerSecond != 0 || RepairersAhead(u, target) >= MaxRepairersPerTarget) return;
        int hp = System.Math.Min(MachineRepairPerSecond(target), MaxHp(target) - target.Hp);
        var price = UnitDef(target).Cost;
        var materials = Fix.Ratio(RepairMaterials(price) * hp, 2 * MaxHp(target));
        var advanced = Fix.Ratio(price.AdvancedMaterials * hp, 2 * MaxHp(target));
        var player = _players[u.Owner];
        if (player.Materials < materials || player.AdvancedMaterials < advanced)
        {
            Emit(SimEventType.NotEnoughResources, target, u.Owner);
            ResetOrderKeepCargo(u);
            return;
        }
        player.Materials -= materials;
        player.AdvancedMaterials -= advanced;
        target.Hp += hp;
        Emit(SimEventType.Healed, u, target.Id);
    }

    /// <summary>Workers with a lower Id already at work on this machine: they repair first.</summary>
    private int RepairersAhead(Entity u, Entity target)
    {
        int n = 0;
        foreach (var e in _entities)
        {
            if (e.Id >= u.Id) break;
            if (e.Alive && e.Kind == EntityKind.Unit && e.Order == OrderKind.Repair && e.TargetId == target.Id
                && InRange(e, UnitDef(e).Radius, target, MachineRepairReach)) n++;
        }
        return n;
    }
}
