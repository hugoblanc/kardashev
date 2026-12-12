using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Entities;

public enum EntityKind : byte { Unit, Building, ResourceNode }

public enum OrderKind : byte
{
    Idle,
    Move,
    /// <summary>Move, but fight anything met on the way.</summary>
    AttackMove,
    Attack,
    Gather,
    ReturnCargo,
    Build,
    /// <summary>Attack-move back and forth between PatrolFrom and TargetPos.</summary>
    Patrol,
    /// <summary>Restore an own damaged building, paying materials.</summary>
    Repair,
    /// <summary>Walk to a ruin of the galaxy (TargetPos, its centre) and stay there to study or plunder it (Simulation.Ruins.cs).</summary>
    Ruin,
    /// <summary>Walk to an own building (TargetId) and take shelter inside (Simulation.Garrison.cs).</summary>
    Garrison,
}

/// <summary>
/// A unit sheltered in a building: out of the world (no entity) until it comes out, with what it needs to go on as before:
/// its health, its stance, its cargo and the source it worked.
/// </summary>
public readonly record struct Occupant(int UnitDef, int Hp, UnitStance Stance, ResourceKind CarryKind, Fix CarryAmount,
    int GatherTargetId, int GatherSourceDef, bool GatherSourceIsFarm, FixVec2 GatherSourcePos);

/// <summary>
/// How a unit reacts to enemies on its own, never to an order: an order given by its player is always carried out.
/// Aggressive chases what it sees without limit; Defensive chases a few tiles from its post, then walks back; StandGround
/// shoots what is in range and never moves; Passive neither acquires nor fights back.
/// </summary>
public enum UnitStance : byte { Aggressive, Defensive, StandGround, Passive }

/// <summary>An order waiting in a unit's queue (shift-click). Type is Move, AttackMove, Interact or Patrol.</summary>
public readonly record struct QueuedOrder(Commands.CommandType Type, int TargetId, FixVec2 TargetPos);

/// <summary>
/// One object on the map: unit, building or resource node. Kept as a plain class with
/// kind-specific fields rather than a full ECS: readable, and fast enough for a few hundred entities.
/// Entities are always iterated in ascending Id order (determinism).
/// </summary>
public sealed class Entity
{
    public int Id { get; internal set; }
    public EntityKind Kind { get; internal set; }
    /// <summary>Index in the matching registry (Units, Buildings or Nodes).</summary>
    public int DefIndex { get; internal set; }
    /// <summary>Player index, or -1 for neutral (resource nodes).</summary>
    public int Owner { get; internal set; }
    /// <summary>Index of the map it stands on (Simulation.Theatres); 0, the Earth, in an age 1 match.</summary>
    public int Theatre { get; internal set; }
    public FixVec2 Position { get; internal set; }
    public int Hp { get; internal set; }
    public bool Alive => Hp > 0;

    // Unit state ------------------------------------------------------------------------
    public OrderKind Order { get; internal set; }
    public int TargetId { get; internal set; }
    public FixVec2 TargetPos { get; internal set; }
    internal List<(int X, int Y)> Path { get; } = new();
    internal int PathIndex;
    internal int RepathCooldown;
    public ResourceKind CarryKind { get; internal set; }
    public Fix CarryAmount { get; internal set; }
    /// <summary>Last resource node or farm gathered, to go back to after dropping cargo.</summary>
    public int GatherTargetId { get; internal set; }
    /// <summary>
    /// What the last source was (node def or farm def) and where it stood: once it is exhausted and
    /// removed, the worker still knows which kind of source to look for, and around which point.
    /// </summary>
    internal int GatherSourceDef = -1;
    internal bool GatherSourceIsFarm;
    internal FixVec2 GatherSourcePos;
    /// <summary>Where the worker stands to gather, build or repair: its own spot around the target, so workers do not stack.</summary>
    public FixVec2 WorkSpot { get; internal set; }
    /// <summary>Where the worker is heading along the walls of its drop-off, so carriers do not pile on one point.</summary>
    public FixVec2 DropSpot { get; internal set; }
    internal int AttackCooldown;
    /// <summary>Tick of the last attack, for the renderer (muzzle flash).</summary>
    public int LastAttackTick { get; internal set; } = -1000;
    public int LastAttackTargetId { get; internal set; }
    public FixVec2 Facing { get; internal set; } = new(Fix.One, Fix.Zero);
    /// <summary>Orders to run once the current one is done, oldest first.</summary>
    public IReadOnlyList<QueuedOrder> OrderQueue => PendingOrders;
    internal readonly List<QueuedOrder> PendingOrders = new();
    /// <summary>The other end of a patrol.</summary>
    public FixVec2 PatrolFrom { get; internal set; }
    public UnitStance Stance { get; internal set; }
    /// <summary>Where the unit stood when it last went idle of its own order: a Defensive or StandGround unit walks back to it after a fight.</summary>
    public FixVec2 Post { get; internal set; }
    /// <summary>The current fight was started by the unit itself (an enemy in sight, a shot taken), so its stance bounds it.</summary>
    public bool AutoEngaged { get; internal set; }
    /// <summary>Pace of a group march in tiles per tick (Simulation.Formation.cs), zero for the unit's own speed.</summary>
    public Fix MarchSpeed { get; internal set; }
    /// <summary>
    /// Tick of the last damage taken, kept only for a unit that regenerates (UnitDef.RegenPerSecond, Simulation.Recovery.cs):
    /// 0 for every other one, so that a match without regeneration keeps its state and its hash.
    /// </summary>
    public int LastHurtTick { get; internal set; }
    /// <summary>
    /// Players (one bit each) a camouflaged unit is hidden from, as of the end of the last step (Simulation.Camouflage.cs);
    /// 0 for every other entity. Derived from the state, recomputed after each step and after a load.
    /// </summary>
    public int HiddenFrom { get; internal set; }
    /// <summary>
    /// The Portals an order goes through (Simulation.Portals.cs): the unit walks to <see cref="PortalEntry"/>, then comes
    /// out at <see cref="PortalExit"/>; 0 for a unit going straight, and for every other entity.
    /// </summary>
    public int PortalEntry { get; internal set; }
    public int PortalExit { get; internal set; }
    /// <summary>Ticks left inside a Portal: out of the world (<see cref="Simulation.InTransit"/>) while above 0.</summary>
    public int TransitTicks { get; internal set; }

    // Building state --------------------------------------------------------------------
    public int TileX { get; internal set; }
    public int TileY { get; internal set; }
    public bool IsComplete { get; internal set; }
    /// <summary>Construction progress in ticks of work, up to BuildTicks.</summary>
    public Fix BuildProgress { get; internal set; }
    public IReadOnlyList<int> ProductionQueue => ProductionItems;
    internal readonly List<int> ProductionItems = new();
    /// <summary>Price paid for each queued unit, alongside <see cref="ProductionQueue"/>: given back as is on cancel or a failed delivery.</summary>
    public IReadOnlyList<Content.Cost> ProductionPaid => ProductionPaidItems;
    internal readonly List<Content.Cost> ProductionPaidItems = new();
    public Fix ProductionProgress { get; internal set; }
    /// <summary>
    /// Production in a loop (Simulation.ProductionLoop.cs): each unit out goes back to the end of the queue, paid again when
    /// the stocks allow.
    /// </summary>
    public bool LoopsProduction { get; internal set; }
    /// <summary>Units of the loop out and not yet paid again, oldest first: they join the queue as soon as the stocks allow.</summary>
    public IReadOnlyList<int> LoopWaiting => LoopWaitingItems;
    internal readonly List<int> LoopWaitingItems = new();
    /// <summary>Price paid for a construction site, given back in proportion of the work left if it is cancelled; nothing once complete.</summary>
    public Content.Cost SitePaid { get; internal set; }
    public FixVec2? RallyPoint { get; internal set; }
    /// <summary>Technologies and launches queued in this building (indexes in GameContent.Techs).</summary>
    public IReadOnlyList<int> ResearchQueue => ResearchItems;
    internal readonly List<int> ResearchItems = new();
    /// <summary>Price paid for each queued research, refunded as is on cancel even if the price has changed since.</summary>
    public IReadOnlyList<Content.Cost> ResearchPaid => ResearchPaidItems;
    internal readonly List<Content.Cost> ResearchPaidItems = new();
    public Fix ResearchProgress { get; internal set; }
    /// <summary>On strike until this tick: no production, research, income or energy.</summary>
    public int StrikeUntilTick { get; internal set; } = -1;
    public bool IsOnStrike(int tick) => tick < StrikeUntilTick;
    /// <summary>Takes no damage until this tick: the arrival shield of a way back to a lost map (Simulation.ArrivalShield.cs).</summary>
    public int ShieldUntilTick { get; internal set; } = -1;
    /// <summary>Units sheltered inside, in the order they came in (Simulation.Garrison.cs).</summary>
    public IReadOnlyList<Occupant> Occupants => Sheltered;
    internal readonly List<Occupant> Sheltered = new();
    /// <summary>
    /// A unit that went into this building this tick: gone from the world without dying (no death to show). Only ever set on
    /// an entity removed at the end of the same tick.
    /// </summary>
    public int ShelteredIn { get; internal set; }
    /// <summary>A gate stays open this many ticks more (Simulation.Fortifications.cs); 0 when closed, and for any other entity.</summary>
    public int GateOpenTicks { get; internal set; }

    // Resource node state ---------------------------------------------------------------
    public int Amount { get; internal set; }

    public override string ToString() => $"#{Id} {Kind}[{DefIndex}] p{Owner} {Position} hp={Hp}";
}
