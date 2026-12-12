using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>One player's threatened area of the Earth during a disaster: a disc of <see cref="Radius"/> tiles.</summary>
public readonly record struct DisasterZone(int Player, FixVec2 Centre, int Radius);

/// <summary>
/// Climate disasters of the Earth (biomes v2, rapport-biomes-v2.md). One at a time for the whole match: a warning names it
/// and draws one zone around a building of every player still on the Earth, the same rule for each, then it strikes for a
/// while. The shared climate sets how often (<see cref="DisasterRules.IntervalTicks"/>) and how hard
/// (<see cref="DisasterRules.SeverityPercent"/>), so that a polluter punishes every player, itself included, and itself the
/// most: each player takes a share of the harm by its own emissions (<see cref="DisasterLiabilityPercent"/>). A disaster
/// damages, slows and kills workers, but never the Centre de gouvernement nor the Centre spatial: it cannot eliminate a player.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Tick the wait for the next warning began (end of the last disaster, 0 at the start), -1 before the first step.</summary>
    private int _disasterWaitFrom = -1;
    private int _disasterDef = -1;
    private int _lastDisasterDef = -1;
    private int _disasterWarnTick, _disasterStartTick, _disasterEndTick, _disasterSeverity;
    private readonly List<DisasterZone> _disasterZones = new();
    private int _sheltersTick = -1;
    private readonly List<(int Owner, int Def, FixVec2 At)> _shelters = new();

    /// <summary>The disaster announced or striking now, or null.</summary>
    public DisasterDef? Disaster => _disasterDef < 0 ? null : Content.Disasters[_disasterDef];
    public int DisasterWarnTick => _disasterWarnTick;
    public int DisasterStartTick => _disasterStartTick;
    public int DisasterEndTick => _disasterEndTick;
    /// <summary>Percent of the definition's damage this disaster deals (by the climate tier when it was announced).</summary>
    public int DisasterSeverity => _disasterSeverity;
    public bool DisasterStriking => _disasterDef >= 0 && Tick >= _disasterStartTick;
    public IReadOnlyList<DisasterZone> DisasterZones => _disasterZones;
    /// <summary>
    /// Tick of the next warning while none is under way (-1 during one, before the first step, or on a map without disasters):
    /// the interval of the climate reached now, so a tier crossed during the wait brings the next one closer.
    /// </summary>
    public int NextDisasterTick => _disasterDef >= 0 || _disasterWaitFrom < 0 ? -1 : _disasterWaitFrom + Content.DisasterRules.Interval(ClimateTier);

    /// <summary>The kinds of disaster that strike this match's Earth (none when the content turns them off).</summary>
    public IEnumerable<DisasterDef> DisastersOfMap
    {
        get
        {
            if (!Content.DisasterRules.Enabled) yield break;
            foreach (var d in Content.Disasters.All)
                if (System.Array.IndexOf(d.Maps, Setup.MapType) >= 0) yield return d;
        }
    }

    /// <summary>The zone of this player in the current disaster, or null.</summary>
    public DisasterZone? DisasterZoneOf(int player)
    {
        foreach (var z in _disasterZones) if (z.Player == player) return z;
        return null;
    }

    /// <summary>A countermeasure (building or technology key) that no disaster of this map calls for: offered nowhere.</summary>
    public bool DisasterCounterUseless(string key)
    {
        bool isCounter = false;
        foreach (var d in Content.Disasters.All)
        {
            if (d.CounterBuilding != key && d.CounterTech != key) continue;
            isCounter = true;
            if (Content.DisasterRules.Enabled && System.Array.IndexOf(d.Maps, Setup.MapType) >= 0) return false;
        }
        return isCounter;
    }

    private void HashDisasters(ref StateHasher h)
    {
        h.Add(_disasterWaitFrom); h.Add(_disasterDef); h.Add(_lastDisasterDef);
        h.Add(_disasterWarnTick); h.Add(_disasterStartTick); h.Add(_disasterEndTick); h.Add(_disasterSeverity);
        h.Add(_disasterZones.Count);
        foreach (var z in _disasterZones) { h.Add(z.Player); h.Add(z.Centre); h.Add(z.Radius); }
    }

    private void UpdateDisasters()
    {
        var rules = Content.DisasterRules;
        if (!rules.Enabled) return;
        if (_disasterDef < 0)
        {
            if (_disasterWaitFrom < 0)
            {
                if (!AnyDisasterOnMap()) return;
                _disasterWaitFrom = 0;
            }
            if (Tick >= NextDisasterTick) WarnDisaster();
            return;
        }
        var def = Content.Disasters[_disasterDef];
        if (Tick == _disasterStartTick)
        {
            _events.Add(new SimEvent(SimEventType.DisasterStarted, 0, def.Index, Tick, 0, Ground));
            PayDisasterIncome();
        }
        if (Tick >= _disasterStartTick && Tick < _disasterEndTick)
        {
            int elapsed = Tick - _disasterStartTick;
            if (elapsed % rules.PulseTicks == 0) DisasterPulse(def, elapsed / rules.PulseTicks);
            if (def.DeathChancePercent > 0 && elapsed % rules.DeathPulseTicks == 0) HeatDeaths(def);
        }
        if (Tick < _disasterEndTick) return;
        _events.Add(new SimEvent(SimEventType.DisasterEnded, 0, def.Index, Tick, 0, Ground));
        _lastDisasterDef = _disasterDef;
        _disasterDef = -1;
        _disasterZones.Clear();
        _disasterWaitFrom = Tick;
    }

    private bool AnyDisasterOnMap()
    {
        foreach (var _ in DisastersOfMap) return true;
        return false;
    }

    /// <summary>A generator of its own for each draw, from the seed and the tick: the disasters never shift the match's other draws.</summary>
    private DetRandom DisasterRandom(int salt) =>
        new(Setup.Seed * 0x9E3779B97F4A7C15UL ^ (ulong)Tick * 0xD1B54A32D192ED03UL ^ (ulong)salt * 0x94D049BB133111EBUL);

    /// <summary>Picks a kind of this map (not the last one when there is a choice), draws every player's zone, and announces it.</summary>
    private void WarnDisaster()
    {
        var rng = DisasterRandom(1);
        var kinds = new List<DisasterDef>();
        foreach (var d in DisastersOfMap) if (d.Index != _lastDisasterDef) kinds.Add(d);
        if (kinds.Count == 0) foreach (var d in DisastersOfMap) kinds.Add(d);
        if (kinds.Count == 0) return;
        var def = kinds[rng.Next(kinds.Count)];
        Announce(def, DrawZones(def, rng));
    }

    private List<DisasterZone> DrawZones(DisasterDef def, DetRandom rng)
    {
        var zones = new List<DisasterZone>();
        foreach (var p in _players)
            if (!p.Defeated && ZoneCentre(p.Index, def, rng) is { } centre)
                zones.Add(new DisasterZone(p.Index, centre, def.RadiusTiles));
        return zones;
    }

    /// <summary>
    /// Sandbox only: this disaster announced now, its zones drawn as for a real warning; with <paramref name="strikeNow"/>
    /// it strikes from the next step (the client's captures and self-test).
    /// </summary>
    public void SandboxAnnounceDisaster(string key, bool strikeNow = false)
    {
        RequireSandbox();
        var def = Content.Disasters[key];
        Announce(def, DrawZones(def, DisasterRandom(1)));
        if (!strikeNow) return;
        _disasterStartTick = Tick;
        _disasterEndTick = _disasterStartTick + def.DurationTicks;
    }

    /// <summary>Announces a disaster in these zones now (tests: a chosen disaster in chosen zones).</summary>
    internal void Announce(DisasterDef def, IEnumerable<DisasterZone> zones)
    {
        var rules = Content.DisasterRules;
        _disasterDef = def.Index;
        _disasterWarnTick = Tick;
        _disasterStartTick = Tick + rules.WarningTicks;
        _disasterEndTick = _disasterStartTick + def.DurationTicks;
        _disasterSeverity = rules.Severity(ClimateTier);
        _disasterZones.Clear();
        _disasterZones.AddRange(zones);
        _events.Add(new SimEvent(SimEventType.DisasterWarning, 0, def.Index, Tick, rules.WarningTicks, Ground));
    }

    /// <summary>
    /// Around one of the player's complete buildings of the Earth near its Centre de gouvernement: where the disaster comes from when the kind has a source
    /// (the nearest water for a flood, the nearest forest for a fire) and a building has one near, else on the building.
    /// </summary>
    private FixVec2? ZoneCentre(int player, DisasterDef def, DetRandom rng)
    {
        var withSource = new List<FixVec2>();
        var all = new List<FixVec2>();
        var anchors = new List<FixVec2>();
        foreach (var b in _entities)
            if (b.Alive && b.Owner == player && b.Kind == EntityKind.Building && b.Theatre == Ground && BuildingDef(b).IsHeadquarters) anchors.Add(b.Position);
        var reach = Fix.FromInt(Content.DisasterRules.AnchorReachTiles);
        foreach (var b in _entities)
        {
            if (!b.Alive || b.Owner != player || b.Kind != EntityKind.Building || !b.IsComplete || b.Theatre != Ground) continue;
            if (anchors.Count > 0 && !Near(b.Position, anchors, reach)) continue;
            all.Add(b.Position);
            if (SourceNear(def.Kind, b.Position) is { } source) withSource.Add(source);
        }
        if (withSource.Count > 0) return withSource[rng.Next(withSource.Count)];
        if (all.Count == 0) return null;
        var at = all[rng.Next(all.Count)];
        return new FixVec2(at.X + Fix.FromInt(rng.Range(-2, 3)), at.Y + Fix.FromInt(rng.Range(-2, 3)));
    }

    private static bool Near(FixVec2 at, List<FixVec2> points, Fix reach)
    {
        foreach (var p in points) if (FixVec2.DistanceSquared(p, at) <= reach * reach) return true;
        return false;
    }

    private FixVec2? SourceNear(DisasterKind kind, FixVec2 at)
    {
        int reach = Content.DisasterRules.SourceSearchTiles;
        if (kind == DisasterKind.Flood) return NearestWater(at, reach);
        if (kind != DisasterKind.Wildfire) return null;
        Entity? best = null;
        var bestD = Fix.FromInt(reach * reach);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.ResourceNode || e.Theatre != Ground || NodeDef(e).Kind != NodeKind.Forest) continue;
            var d = FixVec2.DistanceSquared(e.Position, at);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best?.Position;
    }

    private FixVec2? NearestWater(FixVec2 at, int reach)
    {
        var map = _theatres[Ground].Map;
        int cx = at.TileX, cy = at.TileY, bestD = int.MaxValue;
        FixVec2? best = null;
        for (int dy = -reach; dy <= reach; dy++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                int x = cx + dx, y = cy + dy, d = dx * dx + dy * dy;
                if (d >= bestD || d > reach * reach || !map.InBounds(x, y)) continue;
                if (map.GetTerrain(x, y) != Terrain.Water && !map.Has(x, y, TileFeature.Ford | TileFeature.Freezes)) continue;
                bestD = d;
                best = FixVec2.TileCenter(x, y);
            }
        return best;
    }

    private bool InDisasterZone(FixVec2 at)
    {
        foreach (var z in _disasterZones)
        {
            var r = Fix.FromInt(z.Radius);
            if (FixVec2.DistanceSquared(z.Centre, at) <= r * r) return true;
        }
        return false;
    }

    /// <summary>Complete countermeasure buildings of the Earth, listed once per tick.</summary>
    private List<(int Owner, int Def, FixVec2 At)> Shelters()
    {
        if (_sheltersTick == Tick) return _shelters;
        _sheltersTick = Tick;
        _shelters.Clear();
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Building && e.IsComplete && e.Theatre == Ground && IsCounterBuilding(e.DefIndex))
                _shelters.Add((e.Owner, e.DefIndex, e.Position));
        return _shelters;
    }

    private bool IsCounterBuilding(int defIndex)
    {
        var key = Content.Buildings[defIndex].Key;
        foreach (var d in Content.Disasters.All) if (d.CounterBuilding == key) return true;
        return false;
    }

    /// <summary>Whether a countermeasure building of this owner covers this point against this disaster.</summary>
    public bool ShieldedFrom(DisasterDef def, int owner, FixVec2 at)
    {
        if (def.CounterBuilding == null || owner < 0) return false;
        int counter = Content.Buildings.IndexOf(def.CounterBuilding);
        var r = Fix.FromInt(def.CounterRadiusTiles);
        foreach (var s in Shelters())
            if (s.Owner == owner && s.Def == counter && FixVec2.DistanceSquared(s.At, at) <= r * r) return true;
        return false;
    }

    /// <summary>
    /// Percent of the disaster's damage that reaches this owner: what its countermeasure technology leaves, times its own
    /// resistance (<see cref="Stat.DisasterDamage"/>) and its share of the blame (<see cref="DisasterLiabilityPercent"/>).
    /// </summary>
    internal int DamageShare(DisasterDef def, int owner)
    {
        if (owner < 0) return 100;
        int share = def.CounterTech == null || !HasTech(owner, def.CounterTech) ? 100 : 100 - def.CounterTechPercent;
        return share * OwnDisasterPercent(owner) * DisasterLiabilityPercent(owner) / 10000;
    }

    /// <summary>Percent of the disasters' harm this player takes by its own rules (<see cref="Stat.DisasterDamage"/>), never below zero.</summary>
    private int OwnDisasterPercent(int owner) => System.Math.Max(0, 100 + _players[owner].Modifier(Stat.DisasterDamage));

    /// <summary>A disaster strikes the Earth: the players who live off the rebuilding are paid (<see cref="Stat.DisasterIncome"/>).</summary>
    private void PayDisasterIncome()
    {
        foreach (var p in _players)
        {
            int credits = p.Modifier(Stat.DisasterIncome);
            if (credits > 0 && !p.Defeated) p.Credits += Fix.FromInt(credits);
        }
    }

    /// <summary>The unit stands where a disaster strikes now, unsheltered: the rule behind its slowdown and its losses.</summary>
    private bool Exposed(Entity u, out DisasterDef def)
    {
        def = null!;
        if (_disasterDef < 0 || Tick < _disasterStartTick || u.Theatre != Ground) return false;
        def = Content.Disasters[_disasterDef];
        return InDisasterZone(u.Position) && !ShieldedFrom(def, u.Owner, u.Position);
    }

    /// <summary>Percent of its speed a ground unit keeps where a disaster strikes (100 elsewhere): the slowdown shrinks with its owner's share of the blame.</summary>
    private int DisasterSpeedPercent(Entity u) =>
        Exposed(u, out var def) ? 100 - (100 - def.SpeedPercent) * DisasterLiabilityPercent(u.Owner) / 100 : 100;

    /// <summary>A worker's gathering in a heatwave, unsheltered: the loss shrinks with its owner's share of the blame.</summary>
    private Fix DisasterGather(Entity worker, Fix amount)
    {
        if (!Exposed(worker, out var def) || def.GatherPercent >= 100) return amount;
        int lost = (100 - def.GatherPercent) * DisasterLiabilityPercent(worker.Owner) / 100;
        return amount * (100 - lost) / 100;
    }

    /// <summary>One pulse of damage to the buildings and forests of the zones; each one is hit once even where zones overlap.</summary>
    private void DisasterPulse(DisasterDef def, int pulse)
    {
        int pulses = System.Math.Max(1, def.DurationTicks / Content.DisasterRules.PulseTicks);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Theatre != Ground || !InDisasterZone(e.Position)) continue;
            if (e.Kind == EntityKind.Building && def.BuildingDamagePercent > 0) DamageBuilding(e, def, pulses);
            else if (e.Kind == EntityKind.ResourceNode && def.ForestBurnPercent > 0 && NodeDef(e).Kind == NodeKind.Forest) BurnForest(e, def, pulses, pulse);
        }
    }

    private void DamageBuilding(Entity b, DisasterDef def, int pulses)
    {
        var bdef = BuildingDef(b);
        if (bdef.IsHeadquarters || bdef.Key == Content.Rules.SpaceportKey || bdef.Key == def.CounterBuilding) return;
        if (ShieldedFrom(def, b.Owner, b.Position)) return;
        long total = (long)bdef.Hp * def.BuildingDamagePercent * _disasterSeverity / 100 / 100 * DamageShare(def, b.Owner) / 100;
        int damage = (int)System.Math.Min(b.Hp, System.Math.Max(1, total / pulses));
        b.Hp -= damage;
        Emit(SimEventType.DisasterDamaged, b, b.Owner, damage);
        if (b.Hp > 0) return;
        b.Hp = 0;
        Emit(SimEventType.DisasterKilled, b, b.Owner, (int)EntityKind.Building);
        Emit(SimEventType.EntityDied, b, b.Owner);
    }

    /// <summary>A fire takes a share of the wood a forest started with; the firebreaks of the zone's owner spare most of it.</summary>
    private void BurnForest(Entity forest, DisasterDef def, int pulses, int pulse)
    {
        int share = 100;
        foreach (var z in _disasterZones)
        {
            var r = Fix.FromInt(z.Radius);
            if (FixVec2.DistanceSquared(z.Centre, forest.Position) <= r * r) share = System.Math.Min(share, DamageShare(def, z.Player));
        }
        long total = (long)NodeDef(forest).Amount * def.ForestBurnPercent * _disasterSeverity / 100 / 100 * share / 100;
        // Spread evenly over the pulses, remainder included: a small forest's burn is not rounded up to one unit a pulse,
        // which would erase the gap between a polluter's forest and a clean player's.
        int burnt = (int)(total * (pulse + 1) / pulses - total * pulse / pulses);
        if (burnt <= 0) return;
        forest.Amount -= burnt;
        if (forest.Amount > 0) return;
        forest.Amount = 0;
        forest.Hp = 0;
        MapOf(forest).Free(forest.TileX, forest.TileY, 1, forest.Id);
        Emit(SimEventType.DisasterKilled, forest, -1, (int)EntityKind.ResourceNode);
    }

    /// <summary>
    /// Heatwave: every exposed worker may die, a chance per draw scaled by the severity. Soldiers only slow down: deaths drawn
    /// one by one in a fight would let luck decide it.
    /// </summary>
    private void HeatDeaths(DisasterDef def)
    {
        var rng = DisasterRandom(2);
        int perMille = def.DeathChancePercent * 10 * _disasterSeverity / 100;
        foreach (var u in _entities)
        {
            if (!u.Alive || u.Kind != EntityKind.Unit || u.Owner < 0) continue;
            var udef = UnitDef(u);
            if (udef.Flying || udef.Armor != ArmorClass.Civilian || !Exposed(u, out _)) continue;
            // The draw comes first, for every exposed worker: a resistance changes who dies, never the draws of the others.
            if (rng.Next(1000) >= perMille * OwnDisasterPercent(u.Owner) * DisasterLiabilityPercent(u.Owner) / 10000) continue;
            u.Hp = 0;
            _players[u.Owner].UnitsLost++;
            Emit(SimEventType.DisasterKilled, u, u.Owner, (int)EntityKind.Unit);
            Emit(SimEventType.EntityDied, u, u.Owner);
        }
    }
}
