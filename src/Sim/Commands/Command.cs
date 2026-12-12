using System;
using System.Collections.Generic;
using System.IO;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Commands;

public enum CommandType : byte
{
    /// <summary>Units move to TargetPos.</summary>
    Move = 1,
    /// <summary>Units move to TargetPos and fight on the way.</summary>
    AttackMove = 2,
    /// <summary>Contextual order on an entity: attack an enemy, gather a resource or farm, help build an own site.</summary>
    Interact = 3,
    /// <summary>Workers place a construction site of building DefIndex at tile (TileX, TileY) and build it.</summary>
    Build = 4,
    /// <summary>Building Units[0] queues unit DefIndex.</summary>
    Train = 5,
    /// <summary>Building Units[0] removes queued unit TargetId - 1, or the last one with TargetId 0 (refunded if paid).</summary>
    CancelTrain = 6,
    Stop = 7,
    /// <summary>Building Units[0] sets its rally point to TargetPos.</summary>
    SetRally = 8,
    /// <summary>The player concedes the match.</summary>
    Resign = 9,
    /// <summary>Building Units[0] queues technology or launch DefIndex (index in GameContent.Techs).</summary>
    Research = 10,
    /// <summary>Building Units[0] removes the last queued technology (refunded).</summary>
    CancelResearch = 11,
    /// <summary>Decree DefIndex switches to option TargetId (0 = status quo).</summary>
    SetDecree = 12,
    /// <summary>Pays the hosting cost of the player's genius once the emergence gauge is full.</summary>
    HostGenius = 13,
    /// <summary>Spaceport Units[0] starts the Planetary project (the cheapest eligible path).</summary>
    StartPlanetaryProject = 14,
    /// <summary>Units walk back and forth between where they stand and TargetPos, fighting on the way.</summary>
    Patrol = 15,
    /// <summary>Destroys the player's own Units (units, buildings or sites) at once, with no refund.</summary>
    Delete = 16,
    /// <summary>
    /// The first Replicator of Units walks to ruin TargetId of the galaxy (its index in Simulation.Ruins) and studies it
    /// (DefIndex 0) or plunders it (DefIndex 1): lot 6a of plan-technique-age4.md.
    /// </summary>
    RuinWork = 17,
    /// <summary>
    /// A marker for the allies at TargetPos on map DefIndex. Changes nothing in the simulation: it rides the lockstep
    /// only because that is the one channel every machine shares, and the clients draw it.
    /// </summary>
    Signal = 18,
    /// <summary>Units take stance DefIndex (<see cref="Entities.UnitStance"/>) and make where they stand their post.</summary>
    SetStance = 19,
    /// <summary>
    /// Workers and foot soldiers of Units walk into own building TargetId and take shelter (Simulation.Garrison.cs); with
    /// TargetId 0, each into the nearest own building with room: the general alert.
    /// </summary>
    Garrison = 20,
    /// <summary>
    /// The own buildings of Units let their occupants out, the workers back to their work. DefIndex
    /// <see cref="Command.AllClear"/>: every own building does, and the units still on their way to a shelter turn back.
    /// </summary>
    Ungarrison = 21,
    /// <summary>
    /// Market (Simulation.Market.cs): TargetId lots of stock DefIndex, bought for Credits when positive, sold when negative.
    /// </summary>
    Trade = 22,
    /// <summary>Gives TileX of stock DefIndex to ally TargetId (Simulation.Market.cs).</summary>
    Donate = 23,
    // Reserved for the next lots of manques-genre.md (section 4): the simulation ignores them until their lot gives them a
    // meaning. Numbers only, so that lots developed in parallel never pick the same one.
    /// <summary>Reserved, element 22 of manques-genre.md: Units guard or follow entity TargetId.</summary>
    Guard = 24,
    /// <summary>Reserved, lot D (element 23): Units take formation DefIndex.</summary>
    SetFormation = 25,
    /// <summary>
    /// The own construction sites of Units are cancelled: each is removed and its price given back in proportion of the work
    /// left, all of it before any work (Simulation.ProductionLoop.cs, M14).
    /// </summary>
    CancelBuild = 26,
    /// <summary>The own buildings of Units produce in a loop (DefIndex 1) or stop looping (DefIndex 0): M14.</summary>
    SetProductionLoop = 27,
    /// <summary>
    /// Workers of Units lay a line of wall DefIndex from tile (TileX, TileY) to the tile of TargetPos
    /// (Simulation.Fortifications.cs, M2).
    /// </summary>
    BuildLine = 28,
    /// <summary>The player's AI programme takes pace DefIndex and capacity step TargetId (Simulation.ArtificialIntelligence.cs).</summary>
    SetAiPolicy = 29,
    /// <summary>
    /// The player's Stellar collector TargetId siphons the star of its disk (Simulation.Siphon.cs, lot 6e of
    /// plan-technique-age4.md): a star its team holds, for good.
    /// </summary>
    SiphonStar = 30,
}

/// <summary>
/// A player order. Commands are the only input of the simulation: local players, bots and
/// remote players all produce them, which is what makes lockstep multiplayer and replays possible.
/// </summary>
public sealed class Command
{
    public CommandType Type { get; init; }
    public int Player { get; init; }
    public int[] Units { get; init; } = [];
    public int TargetId { get; init; }
    public FixVec2 TargetPos { get; init; }
    public int DefIndex { get; init; }
    public int TileX { get; init; }
    public int TileY { get; init; }
    /// <summary>Shift-click: the order goes to the end of each unit's order queue instead of replacing it.</summary>
    public bool Queued { get; init; }

    /// <summary>
    /// DefIndex of a Move or AttackMove for a group that does not march together: each unit at its own speed, for a chase
    /// or a retreat (Simulation.Formation.cs). Any other value lets a group sent far march at one pace.
    /// </summary>
    public const int LooseMarch = 1;

    public static Command Move(int player, int[] units, FixVec2 pos, bool loose = false) =>
        new() { Type = CommandType.Move, Player = player, Units = units, TargetPos = pos, DefIndex = loose ? LooseMarch : 0 };
    public static Command AttackMove(int player, int[] units, FixVec2 pos, bool loose = false) =>
        new() { Type = CommandType.AttackMove, Player = player, Units = units, TargetPos = pos, DefIndex = loose ? LooseMarch : 0 };
    /// <summary>DefIndex of an Ungarrison: the end of the general alert, everyone back to work.</summary>
    public const int AllClear = 1;

    /// <param name="building">The shelter, or 0 for the nearest own one with room (the general alert).</param>
    public static Command Garrison(int player, int[] units, int building = 0) =>
        new() { Type = CommandType.Garrison, Player = player, Units = units, TargetId = building };
    public static Command Ungarrison(int player, int[] buildings) => new() { Type = CommandType.Ungarrison, Player = player, Units = buildings };
    public static Command AllClearAlert(int player) => new() { Type = CommandType.Ungarrison, Player = player, DefIndex = AllClear };
    public static Command SetStance(int player, int[] units, Entities.UnitStance stance) =>
        new() { Type = CommandType.SetStance, Player = player, Units = units, DefIndex = (int)stance };
    public static Command Interact(int player, int[] units, int target) => new() { Type = CommandType.Interact, Player = player, Units = units, TargetId = target };
    public static Command Build(int player, int[] workers, int buildingDef, int tileX, int tileY) => new() { Type = CommandType.Build, Player = player, Units = workers, DefIndex = buildingDef, TileX = tileX, TileY = tileY };
    public static Command Train(int player, int building, int unitDef) => new() { Type = CommandType.Train, Player = player, Units = [building], DefIndex = unitDef };
    public static Command CancelTrain(int player, int building) => new() { Type = CommandType.CancelTrain, Player = player, Units = [building] };
    public static Command Stop(int player, int[] units) => new() { Type = CommandType.Stop, Player = player, Units = units };
    public static Command SetRally(int player, int building, FixVec2 pos) => new() { Type = CommandType.SetRally, Player = player, Units = [building], TargetPos = pos };
    public static Command Resign(int player) => new() { Type = CommandType.Resign, Player = player };
    public static Command Research(int player, int building, int tech) => new() { Type = CommandType.Research, Player = player, Units = [building], DefIndex = tech };
    public static Command CancelResearch(int player, int building) => new() { Type = CommandType.CancelResearch, Player = player, Units = [building] };
    public static Command SetDecree(int player, int decree, int option) => new() { Type = CommandType.SetDecree, Player = player, DefIndex = decree, TargetId = option };
    public static Command HostGenius(int player) => new() { Type = CommandType.HostGenius, Player = player };
    public static Command StartPlanetaryProject(int player, int spaceport) => new() { Type = CommandType.StartPlanetaryProject, Player = player, Units = [spaceport] };
    public static Command Patrol(int player, int[] units, FixVec2 pos) => new() { Type = CommandType.Patrol, Player = player, Units = units, TargetPos = pos };
    public static Command Delete(int player, int[] entities) => new() { Type = CommandType.Delete, Player = player, Units = entities };
    public static Command Signal(int player, int theatre, FixVec2 pos) => new() { Type = CommandType.Signal, Player = player, DefIndex = theatre, TargetPos = pos };
    public static Command RuinWork(int player, int[] units, int ruin, bool pillage) =>
        new() { Type = CommandType.RuinWork, Player = player, Units = units, TargetId = ruin, DefIndex = pillage ? 1 : 0 };
    /// <param name="lots">Lots to buy, or to sell when negative.</param>
    public static Command Trade(int player, Content.ResourceKind good, int lots) =>
        new() { Type = CommandType.Trade, Player = player, DefIndex = (int)good, TargetId = lots };
    public static Command Donate(int player, int ally, Content.ResourceKind stock, int amount) =>
        new() { Type = CommandType.Donate, Player = player, TargetId = ally, DefIndex = (int)stock, TileX = amount < 0 ? 0 : System.Math.Min(amount, Simulation.MaxDonation) };
    public static Command BuildLine(int player, int[] workers, int wallDef, int fromX, int fromY, int toX, int toY) =>
        new() { Type = CommandType.BuildLine, Player = player, Units = workers, DefIndex = wallDef, TileX = fromX, TileY = fromY, TargetPos = FixVec2.TileCenter(toX, toY) };
    /// <param name="pace">Index in AiRules.PacesPerMinute.</param>
    /// <param name="capacityStep">Index in AiRules.CapacitySteps.</param>
    public static Command SetAiPolicy(int player, int pace, int capacityStep) =>
        new() { Type = CommandType.SetAiPolicy, Player = player, DefIndex = pace, TargetId = capacityStep };
    public static Command SiphonStar(int player, int collector) => new() { Type = CommandType.SiphonStar, Player = player, TargetId = collector };
    public static Command CancelBuild(int player, int[] sites) => new() { Type = CommandType.CancelBuild, Player = player, Units = sites };
    public static Command SetProductionLoop(int player, int[] buildings, bool on) =>
        new() { Type = CommandType.SetProductionLoop, Player = player, Units = buildings, DefIndex = on ? 1 : 0 };
    /// <summary>
    /// Removes the unit at <paramref name="slot"/> of the production queue followed by the loop's waiting units
    /// (<see cref="Entities.Entity.LoopWaiting"/>), refunded if paid (TargetId = slot + 1; 0 means the last one). With
    /// <paramref name="unitDef"/>, only if that slot still holds that unit (DefIndex = unitDef + 1).
    /// </summary>
    public static Command CancelTrainAt(int player, int building, int slot, int unitDef = -1) =>
        new() { Type = CommandType.CancelTrain, Player = player, Units = [building], TargetId = slot + 1, DefIndex = unitDef + 1 };
    public static Command CancelResearchAt(int player, int building, int slot) => new() { Type = CommandType.CancelResearch, Player = player, Units = [building], TargetId = slot + 1 };

    /// <summary>The same order, appended to the unit queues instead of replacing the current order.</summary>
    public Command AsQueued() => new()
    {
        Type = Type, Player = Player, Units = Units, TargetId = TargetId, TargetPos = TargetPos,
        DefIndex = DefIndex, TileX = TileX, TileY = TileY, Queued = true,
    };

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Type);
        w.Write((byte)Player);
        w.Write((ushort)Units.Length);
        foreach (int id in Units) w.Write(id);
        w.Write(TargetId);
        w.Write(TargetPos.X.Raw);
        w.Write(TargetPos.Y.Raw);
        w.Write((short)DefIndex);
        w.Write((short)TileX);
        w.Write((short)TileY);
        w.Write((byte)(Queued ? 1 : 0));
    }

    public static Command Read(BinaryReader r)
    {
        var type = (CommandType)r.ReadByte();
        int player = r.ReadByte();
        int count = r.ReadUInt16();
        var units = new int[count];
        for (int i = 0; i < count; i++) units[i] = r.ReadInt32();
        int target = r.ReadInt32();
        var pos = new FixVec2(Fix.FromRaw(r.ReadInt64()), Fix.FromRaw(r.ReadInt64()));
        return new Command
        {
            Type = type, Player = player, Units = units, TargetId = target, TargetPos = pos,
            DefIndex = r.ReadInt16(), TileX = r.ReadInt16(), TileY = r.ReadInt16(),
            Queued = (r.ReadByte() & 1) != 0,
        };
    }

    public static byte[] Serialize(IReadOnlyList<Command> commands)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)commands.Count);
        foreach (var c in commands) c.Write(w);
        w.Flush();
        return ms.ToArray();
    }

    public static List<Command> Deserialize(ReadOnlySpan<byte> data)
    {
        using var ms = new MemoryStream(data.ToArray());
        using var r = new BinaryReader(ms);
        int n = r.ReadUInt16();
        var list = new List<Command>(n);
        for (int i = 0; i < n; i++) list.Add(Read(r));
        return list;
    }

    public override string ToString() => $"{Type} p{Player} [{string.Join(",", Units)}] t={TargetId} pos={TargetPos} def={DefIndex} tile=({TileX},{TileY})" + (Queued ? " queued" : "");
}
