using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Scouting of the Earth: the bot only knows what it saw (<see cref="Intel"/>), so it goes and looks. Early on a worker
/// tours the ring the starts sit on (the opposite point first, as a human guesses), until it sees the enemy base, then
/// circles it out of its guns to count the army. Later a scout car, else a drone, goes round the target's base again,
/// at the level's pace, and whenever the tactics want a fresh look before an attack. The scout is left out of the
/// workers and the army while it is out (<see cref="BotContext.Refresh"/>), and comes back to them once home or hurt.
/// </summary>
internal sealed class ScoutModule
{
    /// <summary>Distance of the circle around an enemy base: beyond its headquarters' guns (7 tiles), close enough to see in.</summary>
    private const int CircleTiles = 12;
    private const int RingStops = 8;
    /// <summary>The ring's points a little toward the middle: the start itself is a headquarters, not a place to walk to.</summary>
    private const int RingInsetTiles = 3;
    /// <summary>A scout lost: the next one goes out after this, not after the level's whole interval.</summary>
    private const int AfterLossSeconds = 45;
    /// <summary>Workers scout only in the opening: later a worker is worth more at home.</summary>
    private const int WorkerScoutUntilMinute = 10;

    private readonly List<int> _ids = new();
    private readonly List<FixVec2> _route = new();
    private int _leg;
    private bool _circling;
    private int _nextTrip = -1;
    private int _lastTripEnd = -1000;

    /// <summary>Own units out scouting now (none or one).</summary>
    public IReadOnlyCollection<int> Ids => _ids;
    public int Trips { get; private set; }

    public void Think(BotContext c)
    {
        if (c.Hq == null) { _ids.Clear(); return; }
        if (_ids.Count > 0)
        {
            if (c.OnEarth(_ids[0]) is { } scout) { c.Busy.Add(scout.Id); Steer(c, scout); }
            else End(c, AfterLossSeconds);
            return;
        }
        bool due = c.Second >= (_nextTrip < 0 ? c.Profile.FirstScoutSecond : _nextTrip);
        if (due || c.Strategy.ScoutRequested && c.Second - _lastTripEnd >= 20) Start(c);
    }

    private void Start(BotContext c)
    {
        var unit = Pick(c);
        if (unit == null) return;
        c.Strategy.ScoutRequested = false;
        c.Workers.Remove(unit);
        c.Army.Remove(unit);
        c.Busy.Add(unit.Id);
        _ids.Add(unit.Id);
        Trips++;
        if (_nextTrip < 0) _nextTrip = 0;
        PlanRoute(c, unit);
        _leg = 0;
        c.Issue(Command.Move(c.Player, [unit.Id], _route[0]));
    }

    /// <summary>A scout car, else a drone, else in the opening a worker; else a scout car is ordered at a factory.</summary>
    private static Entity? Pick(BotContext c)
    {
        foreach (var key in new[] { GameContent.ReconKey, "drone" })
            foreach (var u in c.Army)
                if ((c.Sim.UnitDef(u).BaseUnit ?? c.Sim.UnitDef(u).Key) == key && u.Hp * 10 >= c.Sim.MaxHp(u) * 7 && !c.Busy.Contains(u.Id)) return u;
        if (c.Minute < WorkerScoutUntilMinute && c.Workers.Count >= 6)
        {
            Entity? best = null;
            foreach (var w in c.Workers)
            {
                if (c.Busy.Contains(w.Id) || w.Order == OrderKind.Build || w.CarryAmount > Fix.FromInt(5)) continue;
                if (best == null || BotContext.Dist2(w.Position, c.Hq!.Position) < BotContext.Dist2(best.Position, c.Hq.Position)) best = w;
            }
            return best;
        }
        TrainRecon(c);
        return null;
    }

    private static void TrainRecon(BotContext c)
    {
        // The nation's own scout car when it has one (GameContent.UnitFor).
        var recon = c.Sim.Content.Units[c.Sim.UnitFor(c.Player, GameContent.ReconKey)];
        if (c.Queued(recon.Key) > 0 || !c.CanAfford(c.Price(recon)) || !c.PopRoom(recon.Pop)) return;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || b.ProductionQueue.Count >= c.Profile.UnitQueue || System.Array.IndexOf(c.Sim.Trains(b), recon.Key) < 0) continue;
            c.Issue(Command.Train(c.Player, b.Id, recon.Index));
            c.Reserve(c.Price(recon));
            return;
        }
    }

    /// <summary>Round the target's base when every enemy has been located, else the ring of the starts; home at the end.</summary>
    private void PlanRoute(BotContext c, Entity unit)
    {
        _route.Clear();
        _circling = c.EnemyHq != null && EveryEnemyLocated(c);
        if (_circling) Circle(c, c.EnemyHq!.Position, unit.Position);
        else Ring(c);
        _route.Add(c.Hq!.Position);
    }

    private void Steer(BotContext c, Entity scout)
    {
        // Hurt: home, and the trip is over.
        if (scout.Hp * 2 < c.Sim.MaxHp(scout)) { c.Issue(Command.Move(c.Player, [scout.Id], c.Hq!.Position)); End(c); return; }
        // On the ring, the base just found: round it now, then home.
        if (!_circling && c.EnemyHq != null && BotContext.Within(scout.Position, c.EnemyHq.Position, CircleTiles + 6))
        {
            _route.Clear();
            Circle(c, c.EnemyHq.Position, scout.Position);
            _route.Add(c.Hq!.Position);
            _circling = true;
            _leg = 0;
            c.Issue(Command.Move(c.Player, [scout.Id], _route[0]));
            return;
        }
        if (scout.Order != OrderKind.Idle && !BotContext.Within(scout.Position, _route[_leg], 3)) return;
        if (++_leg >= _route.Count) { End(c); return; }
        c.Issue(Command.Move(c.Player, [scout.Id], _route[_leg]));
    }

    private void End(BotContext c, int nextInSeconds = -1)
    {
        _ids.Clear();
        _lastTripEnd = c.Second;
        _nextTrip = c.Second + (nextInSeconds >= 0 ? nextInSeconds : c.Profile.ScoutIntervalSeconds);
    }

    private static bool EveryEnemyLocated(BotContext c)
    {
        foreach (var p in c.Sim.Players)
        {
            if (p.Defeated || !c.Sim.AreEnemies(c.Player, p.Index)) continue;
            bool known = false;
            foreach (var b in c.EnemyBuildings) if (b.Owner == p.Index) { known = true; break; }
            if (!known) return false;
        }
        return true;
    }

    /// <summary>Four points round a base, the nearest to the scout first, going round.</summary>
    private void Circle(BotContext c, FixVec2 center, FixVec2 from)
    {
        double angle = System.Math.Atan2(from.TileY - center.TileY, from.TileX - center.TileX);
        for (int k = 0; k < 4; k++) _route.Add(Point(c, center.TileX + 0.5, center.TileY + 0.5, CircleTiles, angle + k * System.Math.PI / 2));
    }

    /// <summary>
    /// The starts sit on a ring round the middle of the map: our own start tells its radius. By the flank first, then the
    /// point opposite ours, then on round the ring: an enemy army waits between its base and the middle, where a scout
    /// coming straight dies before it sees anything (a worker met a Tireur d'élite at minute 2, 2026-12-11 measures).
    /// </summary>
    private void Ring(BotContext c)
    {
        var map = c.Sim.Theatres[Simulation.Ground].Map;
        double cx = map.Width / 2.0, cy = map.Height / 2.0;
        double hx = c.Hq!.Position.TileX + 0.5 - cx, hy = c.Hq.Position.TileY + 0.5 - cy;
        double radius = System.Math.Max(4, System.Math.Sqrt(hx * hx + hy * hy) - RingInsetTiles), home = System.Math.Atan2(hy, hx);
        int[] order = [3, 4, 5, 2, 6, 1, 7];
        foreach (int k in order) _route.Add(Point(c, cx, cy, radius, home + k * 2 * System.Math.PI / RingStops));
    }

    private static FixVec2 Point(BotContext c, double cx, double cy, double radius, double angle)
    {
        var map = c.Sim.Theatres[Simulation.Ground].Map;
        int x = System.Math.Clamp((int)(cx + radius * System.Math.Cos(angle)), 3, map.Width - 4);
        int y = System.Math.Clamp((int)(cy + radius * System.Math.Sin(angle)), 3, map.Height - 4);
        return FixVec2.TileCenter(x, y);
    }
}
