using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The neutral objectives of the Earth (M18): a small squad leaves the army to take them, one after the other, and comes
/// back to retake one an enemy is taking from the bot. Like a human, the bot knows an objective's holder only as it last
/// saw it, except its own, whose loss its alerts tell it (<see cref="Simulation.ObjectiveSight"/> shows it around them).
/// It sends the squad only where the enemy it knows is weaker than the squad, never near an enemy base, gives up a fight
/// it loses, and hands its units back while the base is attacked; no squad leaves while the army attacks.
/// </summary>
internal sealed class ObjectivesModule
{
    /// <summary>Weight of each kind on the walk there: a Depot pays at once, an Antenne relais only shows.</summary>
    private static readonly double[] KindWeight = [1.0, 1.4, 0.8];
    /// <summary>A retake goes before any new objective.</summary>
    private const double RetakeWeight = 0.4;
    /// <summary>Tiles from a known enemy building within which an objective is the enemy's base, not a neutral place.</summary>
    private const int EnemyBaseTiles = 20;
    /// <summary>Known enemies within this many tiles of the objective or of the squad weigh on its decision.</summary>
    private const int DangerTiles = 10;
    private const int CooldownSeconds = 60;

    private readonly List<int> _squad = new();
    private int _target = -1;
    private int _cooldownUntil;
    /// <summary>Holder of each objective as the bot last saw it (-1 no one), and whether it saw it emptied.</summary>
    private int[] _seenHolder = [];
    private bool[] _seenEmptied = [];

    /// <summary>Objectives taken by the squad so far, for match summaries.</summary>
    public int Captures { get; private set; }
    /// <summary>Times the squad left for an objective.</summary>
    public int Sorties { get; private set; }
    public bool Out => _squad.Count > 0;

    /// <param name="attacking">The army is out on an attack: no new squad leaves it (one already out carries on).</param>
    /// <param name="defending">The base is attacked: the squad goes back to the army.</param>
    /// <param name="tactics">Units the tactics already use (harassment, rest, healing): never taken, and a squad unit sent home to heal leaves the squad.</param>
    public void Think(BotContext c, bool attacking, bool defending, System.Func<int, bool> tactics)
    {
        var objectives = c.Sim.Objectives;
        if (objectives.Count == 0 || c.Hq == null) return;
        Remember(c);
        bool wasOut = _squad.Count > 0;
        _squad.RemoveAll(id => c.OnEarth(id) == null || tactics(id));
        // A squad wiped out waits like one that ran away: the next one does not walk into the same guns at once.
        if (wasOut && _squad.Count == 0) { _target = -1; _cooldownUntil = c.Second + CooldownSeconds; }
        var p = c.Profile;
        if (p.ObjectiveSquadPop <= 0 || c.Minute < p.ObjectiveFromMinute || defending || c.Me.PlanetaryActive)
        {
            Release();
            return;
        }
        if (_squad.Count > 0 && (_target < 0 || Done(c, objectives[_target])))
        {
            if (_target >= 0 && Ours(c, objectives[_target])) Captures++;
            _target = Pick(c, SquadValue(c));
        }
        if (_squad.Count == 0 && !attacking && c.Second >= _cooldownUntil) Form(c, tactics);
        if (_squad.Count == 0) return;
        if (_target < 0) { Release(); return; }
        Lead(c, objectives[_target]);
        foreach (int id in _squad) c.Detached.Add(id);
    }

    /// <summary>What the bot sees of each objective now, or knows as its holder.</summary>
    private void Remember(BotContext c)
    {
        var objectives = c.Sim.Objectives;
        if (_seenHolder.Length != objectives.Count)
        {
            _seenHolder = new int[objectives.Count];
            System.Array.Fill(_seenHolder, -1);
            _seenEmptied = new bool[objectives.Count];
        }
        foreach (var o in objectives)
        {
            bool ours = o.Holder >= 0 && !c.Sim.AreEnemies(c.Player, o.Holder);
            bool wasOurs = _seenHolder[o.Index] >= 0 && !c.Sim.AreEnemies(c.Player, _seenHolder[o.Index]);
            if (!c.Intel.Visible(o.Centre) && !ours && !wasOurs) continue;
            _seenHolder[o.Index] = o.Holder;
            _seenEmptied[o.Index] = o.Emptied;
        }
    }

    /// <summary>Taken by the bot's team (and not being taken back), or seen emptied: nothing more to do there.</summary>
    private bool Done(BotContext c, Objective o) =>
        _seenEmptied[o.Index] || Ours(c, o) && !Threatened(c, o);

    private bool Ours(BotContext c, Objective o) => _seenHolder[o.Index] >= 0 && !c.Sim.AreEnemies(c.Player, _seenHolder[o.Index]);

    /// <summary>An enemy team is taking an objective of the bot's team: its alert says so.</summary>
    private static bool Threatened(BotContext c, Objective o) =>
        o.Holder >= 0 && !c.Sim.AreEnemies(c.Player, o.Holder) && o.CapturingTeam >= 0 && o.CapturingTeam != c.Me.Team;

    /// <summary>The objective most worth the walk from the headquarters that the squad can take, -1 for none.</summary>
    private int Pick(BotContext c, double squadValue)
    {
        int best = -1;
        double bestScore = double.MaxValue;
        foreach (var o in c.Sim.Objectives)
        {
            bool retake = Threatened(c, o);
            if (_seenEmptied[o.Index] || Ours(c, o) && !retake || NearEnemyBase(c, o.Centre)) continue;
            if (KnownEnemyValue(c, o.Centre) >= squadValue) continue;
            double walk = System.Math.Sqrt(BotContext.Dist2(c.Hq!.Position, o.Centre) / (double)BotContext.Tiles2(1));
            double score = walk * KindWeight[(int)o.Kind] * (retake ? RetakeWeight : 1.0);
            if (score < bestScore) { bestScore = score; best = o.Index; }
        }
        return best;
    }

    private static bool NearEnemyBase(BotContext c, FixVec2 at)
    {
        foreach (var b in c.EnemyBuildings)
            if (BotContext.Within(b.Position, at, EnemyBaseTiles)) return true;
        return false;
    }

    /// <summary>Value of the enemy fighters the bot saw lately near this point.</summary>
    private static double KnownEnemyValue(BotContext c, FixVec2 at)
    {
        var near = new List<KnownUnit>();
        foreach (var u in c.KnownEnemyArmy)
            if (BotContext.Within(u.Position, at, DangerTiles)) near.Add(u);
        return near.Count == 0 ? 0 : CombatModel.Total(CombatModel.Composition(c.Sim, near));
    }

    /// <summary>
    /// A squad of the level's size leaves the army for the best objective, if the army left home keeps the level's share:
    /// the units nearest the objective that can take one, not in a fight.
    /// </summary>
    private void Form(BotContext c, System.Func<int, bool> tactics)
    {
        var p = c.Profile;
        var free = new List<Entity>();
        int armyPop = 0;
        foreach (var u in c.Army)
        {
            armyPop += c.Sim.UnitDef(u).Pop;
            if (!c.Busy.Contains(u.Id) && !tactics(u.Id) && c.Sim.TakesObjectives(u) && u.Order is OrderKind.Idle or OrderKind.Move or OrderKind.AttackMove && !Fighting(c, u)) free.Add(u);
        }
        if (armyPop < p.ObjectiveSquadPop + p.ObjectiveArmyLeftPop) return;
        // The squad's value is not known before it is formed: the army's typical unit stands in for it.
        double perPop = CombatModel.Total(CombatModel.Composition(c.Sim, c.Army)) / System.Math.Max(1, armyPop);
        int target = Pick(c, perPop * p.ObjectiveSquadPop);
        if (target < 0) return;
        var at = c.Sim.Objectives[target].Centre;
        free.Sort((a, b) => BotContext.Dist2(a.Position, at).CompareTo(BotContext.Dist2(b.Position, at)) is var d and not 0 ? d : a.Id.CompareTo(b.Id));
        int pop = 0;
        foreach (var u in free)
        {
            if (pop >= p.ObjectiveSquadPop) break;
            _squad.Add(u.Id);
            pop += c.Sim.UnitDef(u).Pop;
        }
        if (pop < p.ObjectiveSquadPop) { _squad.Clear(); return; }
        _squad.Sort();
        _target = target;
        Sorties++;
    }

    /// <summary>
    /// The squad walks to its spot in the zone and stands there; a fight it loses sends it home, and the objective waits a
    /// minute. A capture moves it on to the next objective.
    /// </summary>
    private void Lead(BotContext c, Objective o)
    {
        var units = new List<Entity>(_squad.Count);
        foreach (int id in _squad) units.Add(c.OnEarth(id)!);
        var centre = BotContext.Centroid(units);
        double enemy = 0;
        var near = new List<Entity>();
        foreach (var e in c.EnemyArmy)
            if (BotContext.Within(e.Position, centre, DangerTiles)) near.Add(e);
        if (near.Count > 0) enemy = CombatModel.Total(CombatModel.Composition(c.Sim, near));
        if (enemy > 1.3 * SquadValue(c))
        {
            c.Issue(Command.Move(c.Player, _squad.ToArray(), TacticsModule.StagingPoint(c), loose: true));
            _cooldownUntil = c.Second + CooldownSeconds;
            _squad.Clear();
            _target = -1;
            return;
        }
        c.SetStance(units, UnitStance.Defensive);
        for (int i = 0; i < units.Count; i++)
        {
            var u = units[i];
            if (c.Busy.Contains(u.Id) || Fighting(c, u)) continue;
            var spot = Spot(o, i, units.Count);
            bool heading = u.Order is OrderKind.AttackMove or OrderKind.Move && BotContext.Within(u.TargetPos, spot, 1);
            if (!heading && !BotContext.Within(u.Position, spot, 1)) c.Issue(Command.AttackMove(c.Player, [u.Id], spot));
        }
    }

    /// <summary>Each unit's place on a small ring inside the zone, so the squad stands spread rather than on one tile.</summary>
    private static FixVec2 Spot(Objective o, int i, int count)
    {
        long angle = 360_000L * i / System.Math.Max(1, count);
        var r = Fix.FromInt(2);
        return o.Centre + new FixVec2(r * FixTrig.Cos(angle), r * FixTrig.Sin(angle));
    }

    private static bool Fighting(BotContext c, Entity u) =>
        u.Order == OrderKind.Attack && u.TargetId != 0 && c.OnEarth(u.TargetId) is { } t && c.Intel.Visible(t.Position);

    private double SquadValue(BotContext c)
    {
        var units = new List<Entity>(_squad.Count);
        foreach (int id in _squad) if (c.OnEarth(id) is { } u) units.Add(u);
        return units.Count == 0 ? 0 : CombatModel.Total(CombatModel.Composition(c.Sim, units));
    }

    /// <summary>The squad goes back to the army, whose module gives it its orders from now on.</summary>
    private void Release()
    {
        _squad.Clear();
        _target = -1;
    }
}
