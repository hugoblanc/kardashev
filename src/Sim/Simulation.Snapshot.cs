using System.Collections.Generic;
using System.IO;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// A snapshot of the whole state between two steps, to resume a long match without replaying it from tick 0.
/// <see cref="LoadState"/> takes a simulation freshly created from the same setup and content (<see cref="Create"/>): what
/// comes from the setup (maps as generated, layouts, constants) is already there, and everything a step can change is
/// overwritten. A loaded simulation steps exactly like the one saved, bit for bit: StateSnapshotTests changes each field
/// of the state's classes (and each member of the structs they hold, shells, debris, orders) and fails on one added to
/// the state without being written here. A class newly reached from the state goes into SnapshotLayout.StateTypes.
/// Adding a field: write it in the Write method of its owner below, read it back in the same order in the matching
/// Read method (checked like the rest: an index points somewhere, an enum is defined), or list it in
/// StateSnapshotTests with the reason it needs no saving (scratch, constant from the setup).
/// </summary>
public sealed partial class Simulation
{
    private const uint SnapshotMagic = 0x5453444B; // "KDST"
    /// <summary>Bump on any change of the layout below that keeps the same fields (the signature catches the others).</summary>
    private const int SnapshotFormat = 2;

    /// <summary>
    /// The state between two steps, the same bytes on every machine for the same state. Not for a sandbox, whose maps do
    /// not come from its setup.
    /// </summary>
    public byte[] SaveState()
    {
        if (IsSandbox) throw new System.InvalidOperationException("A sandbox has no snapshot: its maps do not come from its setup.");
        var w = new StateWriter();
        w.Int(unchecked((int)SnapshotMagic));
        w.Int(SnapshotFormat);
        w.ULong(SnapshotLayout.Signature);
        w.ULong(Setup.Seed);
        WriteShape(w);

        w.Int(Tick); w.ULong(_rng.State); w.Int(_nextId);
        w.Bool(IsOver); w.Int(WinningTeam); w.Byte((byte)Victory);
        w.Long(ClimateNanoDeg); w.Int(ClimateTier);
        WriteDisaster(w);
        foreach (var p in _players) WritePlayer(w, p);
        w.Int(_entities.Count);
        foreach (var e in _entities) WriteEntity(w, e);
        w.Int(_inTransit.Count);
        foreach (var e in _inTransit) WriteEntity(w, e);
        foreach (var t in _theatres) t.WriteState(w);
        foreach (var r in _ruins) WriteRuin(w, r);
        WriteSiphons(w);
        foreach (var o in _objectives) WriteObjective(w, o);
        w.Int(_debris.Count);
        foreach (var d in _debris) { w.Int(d.Id); w.Int(d.Theatre); w.Vec(d.Position); w.Int(d.Mass); w.Int(d.BornTick); w.Int(d.ExpiresTick); }
        WriteShells(w);
        w.Int(_scenarioEvents.Count);
        foreach (var ev in _scenarioEvents) { w.Byte((byte)ev.Type); w.Int(ev.A); w.Int(ev.B); w.Int(ev.Tick); w.Int(ev.C); w.Int(ev.Theatre); }
        return w.ToArray();
    }

    /// <summary>
    /// Overwrites the state with a snapshot taken by <see cref="SaveState"/> in a match of the same setup and content. Throws
    /// <see cref="InvalidDataException"/> on a snapshot of another match, layout or build, or damaged: the simulation is
    /// then unusable, and the caller starts again from a new one.
    /// </summary>
    public void LoadState(byte[] data)
    {
        if (IsSandbox) throw new System.InvalidOperationException("A sandbox has no snapshot.");
        try { ReadState(new StateReader(data)); }
        catch (EndOfStreamException e) { throw new InvalidDataException("Bad state snapshot: truncated.", e); }
    }

    private void ReadState(StateReader r)
    {
        if (unchecked((uint)r.Int()) != SnapshotMagic) throw StateReader.Bad("not a snapshot");
        r.Expect(SnapshotFormat, "format");
        if (r.ULong() != SnapshotLayout.Signature) throw StateReader.Bad("written by a simulation with other fields");
        if (r.ULong() != Setup.Seed) throw StateReader.Bad("another match");
        ReadShape(r);

        Tick = r.Int(0, int.MaxValue);
        _rng.Restore(r.ULong());
        _nextId = r.Int(1, int.MaxValue);
        IsOver = r.Bool(); WinningTeam = r.Int(-1, int.MaxValue); Victory = r.Enum<VictoryKind>();
        ClimateNanoDeg = r.Long(); ClimateTier = r.Int(0, Content.ClimateTiers.Count + 1);
        ReadDisaster(r);
        foreach (var p in _players) ReadPlayer(r, p);

        _entities.Clear();
        _byId.Clear();
        int count = r.Count();
        for (int i = 0; i < count; i++)
        {
            var e = ReadEntity(r);
            if (e.Id >= _nextId || _entities.Count > 0 && e.Id <= _entities[^1].Id) throw StateReader.Bad($"entity id {e.Id} out of order");
            _entities.Add(e);
            _byId.Add(e.Id, e);
        }
        ReadTransits(r);
        foreach (var t in _theatres) t.ReadState(r, _players.Count, _byId.ContainsKey);
        foreach (var ruin in _ruins) ReadRuin(r, ruin);
        ReadSiphons(r);
        foreach (var o in _objectives) ReadObjective(r, o);
        _debris.Clear();
        count = r.Count();
        for (int i = 0; i < count; i++)
            _debris.Add(new DebrisField(r.Int(), r.Index(_theatres.Count), r.Vec(), r.Int(), r.Int(), r.Int()));
        ReadShells(r);
        _scenarioEvents.Clear();
        count = r.Count();
        for (int i = 0; i < count; i++)
            _scenarioEvents.Add(new SimEvent(r.Enum<SimEventType>(), r.Int(), r.Int(), r.Int(), r.Int(), r.Int(-1, _theatres.Count)));
        _events.Clear();
        _stormsTick = -1;
        _sheltersTick = -1;
        _breachesTick = -1;
        if (!r.AtEnd) throw StateReader.Bad("trailing bytes");
        RebuildFortifications();
        UpdateCamouflage();
    }

    /// <summary>What the snapshot must agree on with the simulation it is loaded into: players, maps and content sizes.</summary>
    private void WriteShape(StateWriter w)
    {
        w.Int(_players.Count); w.Int(_theatres.Count); w.Int(_ruins.Count); w.Int(_objectives.Count);
        foreach (var t in _theatres) { w.Int(t.Map.Width); w.Int(t.Map.Height); }
        w.Int(Content.Units.Count); w.Int(Content.Buildings.Count); w.Int(Content.Nodes.Count);
        w.Int(Content.Techs.Count); w.Int(Content.Decrees.Count);
    }

    private void ReadShape(StateReader r)
    {
        r.Expect(_players.Count, "players"); r.Expect(_theatres.Count, "maps"); r.Expect(_ruins.Count, "ruins"); r.Expect(_objectives.Count, "objectives");
        foreach (var t in _theatres) { r.Expect(t.Map.Width, "map width"); r.Expect(t.Map.Height, "map height"); }
        r.Expect(Content.Units.Count, "units"); r.Expect(Content.Buildings.Count, "buildings"); r.Expect(Content.Nodes.Count, "nodes");
        r.Expect(Content.Techs.Count, "technologies"); r.Expect(Content.Decrees.Count, "decrees");
    }

    // Disasters -------------------------------------------------------------------------------------------------------

    private void WriteDisaster(StateWriter w)
    {
        w.Int(_disasterWaitFrom); w.Int(_disasterDef); w.Int(_lastDisasterDef);
        w.Int(_disasterWarnTick); w.Int(_disasterStartTick); w.Int(_disasterEndTick); w.Int(_disasterSeverity);
        w.Int(_disasterZones.Count);
        foreach (var z in _disasterZones) { w.Int(z.Player); w.Vec(z.Centre); w.Int(z.Radius); }
    }

    private void ReadDisaster(StateReader r)
    {
        _disasterWaitFrom = r.Int(-1, int.MaxValue);
        _disasterDef = r.Index(Content.Disasters.Count, noneAllowed: true);
        _lastDisasterDef = r.Index(Content.Disasters.Count, noneAllowed: true);
        _disasterWarnTick = r.Int(); _disasterStartTick = r.Int(); _disasterEndTick = r.Int(); _disasterSeverity = r.Int(0, int.MaxValue);
        _disasterZones.Clear();
        int count = r.Count();
        for (int i = 0; i < count; i++) _disasterZones.Add(new DisasterZone(r.Int(-1, _players.Count), r.Vec(), r.Int(0, int.MaxValue)));
    }

    // Players ---------------------------------------------------------------------------------------------------------

    private static void WritePlayer(StateWriter w, PlayerState p)
    {
        foreach (var kind in Cost.Kinds) w.Fix(p.Get(kind));
        w.Fix(p.Cohesion); w.Fix(p.CohesionTarget); w.Bool(p.Rioting); w.Bool(p.Defeated);
        w.Fix(p.TotalGathered); w.Int(p.UnitsLost); w.Int(p.UnitsKilled);
        w.Fix(p.GeniusGauge); w.Bool(p.GeniusHosted); w.Int(p.GeniusHostedTick); w.Bool(p.GeniusReadyAnnounced);
        w.Int(p.Launches); w.Int(p.PeakWorkers); w.Int(p.StartForest); w.Bool(p.StartForestCounted); w.Long(p.EmittedNanoDeg); w.OptVec(p.Home);
        w.Byte((byte)p.PlanetaryPath); w.Int(p.PlanetarySpaceportId); w.Int(p.PlanetaryTicksDone); w.Bool(p.PlanetaryDone);
        w.Int(p.PetalId); w.Int(p.PetalTicksDone); w.Bool(p.PetalDone);
        w.Int(p.GreatBeamId); w.Int(p.GreatBeamTicksDone); w.Int(p.GreatBeamWaitTicks); w.Bool(p.GreatBeamDone);
        w.Bool(p.TypeIIIActive); w.Int(p.TypeIIITicksDone); w.Int(p.TypeIIIWaitTicks);
        w.Int(p.LayeredBrainId); w.Int(p.LayeredBrainTicksDone); w.Int(p.LayeredBrainWaitTicks);
        w.Int(p.EnteredTheatres); w.Ints(p.ArrivalTicks);
        w.Ints(p.TechTicks); w.Ints(p.DecreeOptions); w.Ints(p.DecreeTicks);
        w.Ints(p.ModifierTotals); w.Ints(p.BuildingTotals); w.Ints(p.UnitTotals); w.Ints(p.BuildingDamageTotals);
        w.Ints(p.MarketPrices);
        w.Int(p.AiPace); w.Int(p.AiCapacityStep); w.Fix(p.AiCapacity); w.Fix(p.AiAlignmentInvested); w.Fix(p.AiSpent); w.Int(p.AiLevel);
        w.Int(p.AiDriftRisk); w.Int(p.AiDrifts);
        w.Int(p.Economies.Length);
        foreach (var m in p.Economies)
        {
            w.Int(m.PopUsed); w.Int(m.PopCap); w.Int(m.EnergyProduced); w.Int(m.EnergyConsumed);
            w.Int(m.EnergyFossil); w.Int(m.EnergyRenewable); w.Int(m.EnergyFusion);
        }
    }

    private void ReadPlayer(StateReader r, PlayerState p)
    {
        foreach (var kind in Cost.Kinds) p.AddResource(kind, r.Fixed() - p.Get(kind));
        p.Cohesion = r.Fixed(); p.CohesionTarget = r.Fixed(); p.Rioting = r.Bool(); p.Defeated = r.Bool();
        p.TotalGathered = r.Fixed(); p.UnitsLost = r.Int(); p.UnitsKilled = r.Int();
        p.GeniusGauge = r.Fixed(); p.GeniusHosted = r.Bool(); p.GeniusHostedTick = r.Int(); p.GeniusReadyAnnounced = r.Bool();
        p.Launches = r.Int(); p.PeakWorkers = r.Int(0, int.MaxValue); p.StartForest = r.Int(0, int.MaxValue); p.StartForestCounted = r.Bool();
        p.EmittedNanoDeg = r.Long(); p.Home = r.OptVec();
        p.PlanetaryPath = r.Enum<PlanetaryPath>(); p.PlanetarySpaceportId = r.Int(); p.PlanetaryTicksDone = r.Int(); p.PlanetaryDone = r.Bool();
        p.PetalId = r.Int(); p.PetalTicksDone = r.Int(); p.PetalDone = r.Bool();
        p.GreatBeamId = r.Int(); p.GreatBeamTicksDone = r.Int(); p.GreatBeamWaitTicks = r.Int(); p.GreatBeamDone = r.Bool();
        p.TypeIIIActive = r.Bool(); p.TypeIIITicksDone = r.Int(); p.TypeIIIWaitTicks = r.Int();
        p.LayeredBrainId = r.Int(); p.LayeredBrainTicksDone = r.Int(); p.LayeredBrainWaitTicks = r.Int();
        p.EnteredTheatres = r.Int();
        p.ArrivalTicks.Clear();
        p.ArrivalTicks.AddRange(r.IntList(_theatres.Count));
        r.Ints(p.TechTicks); r.Ints(p.DecreeOptions); r.Ints(p.DecreeTicks);
        for (int d = 0; d < p.DecreeOptions.Length; d++)
            if (p.DecreeOptions[d] < 0 || p.DecreeOptions[d] >= Content.Decrees[d].Options.Length) throw StateReader.Bad($"decree option {p.DecreeOptions[d]}");
        r.Ints(p.ModifierTotals); r.Ints(p.BuildingTotals); r.Ints(p.UnitTotals); r.Ints(p.BuildingDamageTotals);
        r.Ints(p.MarketPrices);
        foreach (int price in p.MarketPrices)
            if (price < Content.Market.MinPrice || price > Content.Market.MaxPrice) throw StateReader.Bad($"market price {price}");
        p.AiPace = r.Int(0, Content.Ai.PacesPerMinute.Length); p.AiCapacityStep = r.Int(0, Content.Ai.CapacitySteps.Length);
        p.AiCapacity = r.Fixed(); p.AiAlignmentInvested = r.Fixed(); p.AiSpent = r.Fixed(); p.AiLevel = r.Int(0, Content.Ai.Levels.Length + 1);
        p.AiDriftRisk = r.Int(0, Content.Ai.DriftRiskFull + 1); p.AiDrifts = r.Int(0, int.MaxValue);
        r.Expect(_theatres.Count, "economies");
        var economies = new MapEconomy[_theatres.Count];
        for (int t = 0; t < economies.Length; t++)
            economies[t] = new MapEconomy
            {
                PopUsed = r.Int(), PopCap = r.Int(), EnergyProduced = r.Int(), EnergyConsumed = r.Int(),
                EnergyFossil = r.Int(), EnergyRenewable = r.Int(), EnergyFusion = r.Int(),
            };
        p.Economies = economies;
    }

    // Entities --------------------------------------------------------------------------------------------------------

    private static void WriteEntity(StateWriter w, Entity e)
    {
        w.Int(e.Id); w.Byte((byte)e.Kind); w.Int(e.DefIndex); w.Int(e.Owner); w.Int(e.Theatre);
        w.Vec(e.Position); w.Int(e.Hp); w.Vec(e.Facing);
        w.Byte((byte)e.Order); w.Int(e.TargetId); w.Vec(e.TargetPos); w.Vec(e.PatrolFrom);
        w.Int(e.Path.Count);
        foreach (var (x, y) in e.Path) { w.Int(x); w.Int(y); }
        w.Int(e.PathIndex); w.Int(e.RepathCooldown);
        w.Int(e.PendingOrders.Count);
        foreach (var q in e.PendingOrders) { w.Byte((byte)q.Type); w.Int(q.TargetId); w.Vec(q.TargetPos); }
        w.Byte((byte)e.CarryKind); w.Fix(e.CarryAmount); w.Int(e.GatherTargetId);
        w.Int(e.GatherSourceDef); w.Bool(e.GatherSourceIsFarm); w.Vec(e.GatherSourcePos);
        w.Vec(e.WorkSpot); w.Vec(e.DropSpot);
        w.Int(e.AttackCooldown); w.Int(e.LastAttackTick); w.Int(e.LastAttackTargetId);
        w.Byte((byte)e.Stance); w.Vec(e.Post); w.Bool(e.AutoEngaged); w.Fix(e.MarchSpeed); w.Int(e.LastHurtTick);
        w.Int(e.TileX); w.Int(e.TileY); w.Bool(e.IsComplete); w.Fix(e.BuildProgress);
        w.Ints(e.ProductionItems);
        w.Int(e.ProductionPaidItems.Count);
        foreach (var c in e.ProductionPaidItems) w.Cost(c);
        w.Fix(e.ProductionProgress); w.OptVec(e.RallyPoint);
        w.Bool(e.LoopsProduction); w.Ints(e.LoopWaitingItems); w.Cost(e.SitePaid);
        w.Ints(e.ResearchItems);
        w.Int(e.ResearchPaidItems.Count);
        foreach (var c in e.ResearchPaidItems) w.Cost(c);
        w.Fix(e.ResearchProgress); w.Int(e.StrikeUntilTick); w.Int(e.ShieldUntilTick); w.Int(e.Amount); w.Int(e.GateOpenTicks);
        w.Int(e.PortalEntry); w.Int(e.PortalExit); w.Int(e.TransitTicks);
        w.Int(e.Sheltered.Count);
        foreach (var o in e.Sheltered)
        {
            w.Int(o.UnitDef); w.Int(o.Hp); w.Byte((byte)o.Stance); w.Byte((byte)o.CarryKind); w.Fix(o.CarryAmount);
            w.Int(o.GatherTargetId); w.Int(o.GatherSourceDef); w.Bool(o.GatherSourceIsFarm); w.Vec(o.GatherSourcePos);
        }
    }

    private Entity ReadEntity(StateReader r)
    {
        int id = r.Int(1, int.MaxValue);
        var kind = r.Enum<EntityKind>();
        int defs = kind switch { EntityKind.Unit => Content.Units.Count, EntityKind.Building => Content.Buildings.Count, _ => Content.Nodes.Count };
        var e = new Entity
        {
            Id = id, Kind = kind, DefIndex = r.Index(defs), Owner = r.Int(kind == EntityKind.Unit ? RogueOwnerOf(_players.Count - 1) : NatureOwner, _players.Count), Theatre = r.Index(_theatres.Count),
        };
        // Only an autonomous unit can turn rogue (Simulation.AiDrift.cs); the rest of the rules index its owner's player.
        if (IsRogue(e.Owner) && !Content.Units[e.DefIndex].Autonomous) throw StateReader.Bad($"rogue {Content.Units[e.DefIndex].Key}");
        var map = _theatres[e.Theatre].Map;
        e.Position = OnMap(r.Vec(), map); e.Hp = r.Int(); e.Facing = r.Vec();
        e.Order = r.Enum<OrderKind>(); e.TargetId = r.Int(); e.TargetPos = r.Vec(); e.PatrolFrom = r.Vec();
        int steps = r.Count(map.Width * map.Height);
        for (int i = 0; i < steps; i++) e.Path.Add((r.Int(0, map.Width), r.Int(0, map.Height)));
        e.PathIndex = r.Int(0, int.MaxValue); e.RepathCooldown = r.Int();
        int queued = r.Count();
        for (int i = 0; i < queued; i++) e.PendingOrders.Add(new QueuedOrder(r.Enum<CommandType>(), r.Int(), r.Vec()));
        e.CarryKind = r.Enum<ResourceKind>(); e.CarryAmount = r.Fixed(); e.GatherTargetId = r.Int();
        int sourceDef = r.Int();
        e.GatherSourceIsFarm = r.Bool();
        e.GatherSourceDef = sourceDef == -1 || sourceDef >= 0 && sourceDef < (e.GatherSourceIsFarm ? Content.Buildings.Count : Content.Nodes.Count)
            ? sourceDef : throw StateReader.Bad($"gather source {sourceDef}");
        e.GatherSourcePos = r.Vec();
        e.WorkSpot = r.Vec(); e.DropSpot = r.Vec();
        e.AttackCooldown = r.Int(); e.LastAttackTick = r.Int(); e.LastAttackTargetId = r.Int();
        e.Stance = r.Enum<UnitStance>(); e.Post = r.Vec(); e.AutoEngaged = r.Bool(); e.MarchSpeed = r.Fixed(); e.LastHurtTick = r.Int();
        e.TileX = r.Int(); e.TileY = r.Int(); e.IsComplete = r.Bool(); e.BuildProgress = r.Fixed();
        int items = r.Count();
        for (int i = 0; i < items; i++) e.ProductionItems.Add(r.Index(Content.Units.Count));
        items = r.Count();
        for (int i = 0; i < items; i++) e.ProductionPaidItems.Add(r.Cost());
        e.ProductionProgress = r.Fixed(); e.RallyPoint = r.OptVec();
        e.LoopsProduction = r.Bool();
        items = r.Count(MaxQueue);
        for (int i = 0; i < items; i++) e.LoopWaitingItems.Add(r.Index(Content.Units.Count));
        e.SitePaid = r.Cost();
        items = r.Count();
        for (int i = 0; i < items; i++) e.ResearchItems.Add(r.Index(Content.Techs.Count));
        items = r.Count();
        for (int i = 0; i < items; i++) e.ResearchPaidItems.Add(r.Cost());
        e.ResearchProgress = r.Fixed(); e.StrikeUntilTick = r.Int(); e.ShieldUntilTick = r.Int(); e.Amount = r.Int();
        e.GateOpenTicks = r.Int(0, GateHoldTicks);
        e.PortalEntry = r.Int(0, int.MaxValue); e.PortalExit = r.Int(0, int.MaxValue); e.TransitTicks = r.Int(0, TransitTicks + 1);
        int sheltered = r.Count();
        for (int i = 0; i < sheltered; i++) e.Sheltered.Add(ReadOccupant(r));
        return e;
    }

    /// <summary>
    /// The units inside a Portal (Simulation.Portals.cs): units with a transit under way, each id unused by the entities
    /// and by one another, so that each comes back as one object.
    /// </summary>
    private void ReadTransits(StateReader r)
    {
        _inTransit.Clear();
        int count = r.Count();
        for (int i = 0; i < count; i++)
        {
            var e = ReadEntity(r);
            if (e.Kind != EntityKind.Unit || e.Owner < 0 || e.TransitTicks <= 0 || e.Id >= _nextId || _byId.ContainsKey(e.Id) || _inTransit.Exists(t => t.Id == e.Id))
                throw StateReader.Bad($"unit in transit {e.Id}");
            _inTransit.Add(e);
        }
    }

    /// <summary>A unit inside a shelter (Simulation.Garrison.cs), read with the same checks as an entity's gathering memory.</summary>
    private Occupant ReadOccupant(StateReader r)
    {
        int unitDef = r.Index(Content.Units.Count), hp = r.Int();
        var stance = r.Enum<UnitStance>();
        var carryKind = r.Enum<ResourceKind>();
        var carry = r.Fixed();
        int target = r.Int(), sourceDef = r.Int();
        bool farm = r.Bool();
        if (sourceDef != -1 && (sourceDef < 0 || sourceDef >= (farm ? Content.Buildings.Count : Content.Nodes.Count)))
            throw StateReader.Bad($"sheltered gather source {sourceDef}");
        return new Occupant(unitDef, hp, stance, carryKind, carry, target, sourceDef, farm, r.Vec());
    }

    /// <summary>A position on the map or on its edge: the rules turn positions into tiles of the map.</summary>
    private static FixVec2 OnMap(FixVec2 p, Map map) =>
        p.X >= Fix.Zero && p.Y >= Fix.Zero && p.X <= Fix.FromInt(map.Width) && p.Y <= Fix.FromInt(map.Height)
            ? p : throw StateReader.Bad($"position {p} off the map");

    // Objectives -----------------------------------------------------------------------------------------------------

    private static void WriteObjective(StateWriter w, Objective o)
    {
        w.Int(o.Holder); w.Int(o.CapturingTeam); w.Int(o.Progress); w.Bool(o.Contested); w.Bool(o.Emptied);
    }

    private void ReadObjective(StateReader r, Objective o)
    {
        o.Holder = r.Index(_players.Count, noneAllowed: true);
        o.CapturingTeam = r.Int(-1, MatchSetup.MaxPlayers);
        o.Progress = r.Int(0, ObjectiveDef(o).CaptureSeconds);
        o.Contested = r.Bool(); o.Emptied = r.Bool();
    }

    // Ruins and shells ------------------------------------------------------------------------------------------------

    private static void WriteRuin(StateWriter w, Ruin ruin)
    {
        w.Bool(ruin.Pillaged); w.Int(ruin.PillagedBy); w.Int(ruin.PillagedTick);
        w.Ints(ruin.StudyEnds); w.Ints(ruin.Workers); w.Ints(ruin.WorkTicks);
        foreach (bool plunder in ruin.Plunders) w.Bool(plunder);
    }

    private void ReadRuin(StateReader r, Ruin ruin)
    {
        ruin.Pillaged = r.Bool(); ruin.PillagedBy = r.Index(_players.Count, noneAllowed: true); ruin.PillagedTick = r.Int();
        r.Ints(ruin.StudyEnds); r.Ints(ruin.Workers); r.Ints(ruin.WorkTicks);
        for (int p = 0; p < ruin.Plunders.Length; p++) ruin.Plunders[p] = r.Bool();
    }

    private void WriteSiphons(StateWriter w)
    {
        w.Int(_siphons.Count);
        foreach (var s in _siphons) { w.Int(s.Theatre); w.Int(s.Star); w.Int(s.Player); w.Int(s.TicksLeft); w.Bool(s.Draining); }
    }

    /// <summary>Each siphon on a star of its map, by a player of the match, with a reserve it can hold; one per star.</summary>
    private void ReadSiphons(StateReader r)
    {
        _siphons.Clear();
        int count = r.Count();
        for (int i = 0; i < count; i++)
        {
            int theatre = r.Index(_theatres.Count);
            var s = new StarSiphon(theatre, r.Index(_theatres[theatre].Stars.Count), r.Index(_players.Count),
                r.Int(0, Content.SiphonReserveSeconds * TicksPerSecond + 1), r.Bool());
            if (SiphonOf(s.Theatre, s.Star) != null) throw StateReader.Bad($"star {s.Star} siphoned twice");
            _siphons.Add(s);
        }
    }

    /// <summary>
    /// A shell keeps its gun, which may be dead and gone from the entity list by now: a gun still listed is written as its
    /// id, so that both stay one object, and a gone one in full (two shells of the same gone gun then get a copy each,
    /// which nothing tells apart: a gone gun is only read).
    /// </summary>
    private void WriteShells(StateWriter w)
    {
        w.Int(_shells.Count);
        for (int i = 0; i < _shells.Count; i++)
        {
            var s = _shells[i];
            w.Int(s.Id); w.Int(s.GunId); w.Int(s.Owner); w.Int(s.UnitDef); w.Int(s.Theatre);
            w.Vec(s.From); w.Vec(s.To); w.Int(s.TargetId); w.Int(s.FireTick); w.Int(s.ImpactTick);
            var gun = _shellGuns[i];
            // A gun inside a Portal comes back into the world: it stays the same object as the unit in transit.
            bool listed = _byId.TryGetValue(gun.Id, out var same) && ReferenceEquals(same, gun) || _inTransit.Contains(gun);
            w.Bool(listed);
            if (listed) w.Int(gun.Id);
            else WriteEntity(w, gun);
        }
    }

    private Entity? ListedGun(int id) => _byId.TryGetValue(id, out var gun) ? gun : _inTransit.Find(u => u.Id == id);

    private void ReadShells(StateReader r)
    {
        _shells.Clear();
        _shellGuns.Clear();
        int count = r.Count();
        for (int i = 0; i < count; i++)
        {
            _shells.Add(new ShellFlight(r.Int(), r.Int(), r.Index(_players.Count), r.Index(Content.Units.Count), r.Index(_theatres.Count),
                                        r.Vec(), r.Vec(), r.Int(), r.Int(), r.Int()));
            _shellGuns.Add(r.Bool()
                ? ListedGun(r.Int()) ?? throw StateReader.Bad("shell of an unknown gun")
                : ReadEntity(r));
        }
    }
}
