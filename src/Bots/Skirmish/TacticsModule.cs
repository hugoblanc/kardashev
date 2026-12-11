using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What the army does: defend the base, gather at a staging point, attack in a group (regrouping
/// on the way), retreat from a lost fight, focus the right targets, spare wounded units and
/// raid enemy workers with a few scout cars, or drones without them.
/// </summary>
internal sealed class TacticsModule
{
    private enum Phase { Gather, Attack, Retreat }

    private Phase _phase = Phase.Gather;
    private int _phaseSince;
    private int _gatherWaitSince = -1;
    private readonly List<int> _harass = new();
    private readonly List<int> _resting = new();
    private int _harassCooldownUntil;
    private readonly List<Entity> _fighters = new();
    private readonly List<Entity> _threats = new();
    private readonly List<Entity> _local = new();
    /// <summary>Units of the current wave when the level sends only part of its army.</summary>
    private readonly List<int> _wave = new();
    private readonly List<Entity> _home = new();
    private int _lastLaunch = -1;
    private bool _partialWave;
    private bool _defending;
    /// <summary>Where the last leg of the wave's group march goes (Simulation.Formation.cs); null when the next leg is due.</summary>
    private FixVec2? _marchGoal;
    private int _marchSince;
    /// <summary>Population and launch time of each attack, for match summaries.</summary>
    public readonly List<(int Second, int Pop)> Waves = new();

    public string PhaseName => _phase.ToString();
    public int Attacks { get; private set; }

    /// <summary>Where the army waits: in front of the headquarters, toward the enemy; next to the spaceport while our Planetary project runs.</summary>
    public static FixVec2 StagingPoint(BotContext c)
    {
        if (c.Me.PlanetaryActive && c.OnEarth(c.Me.PlanetarySpaceportId) is { } port)
            return c.EnemyHq == null ? port.Position : BotContext.Toward(port.Position, c.EnemyHq.Position, 4);
        var home = c.Hq!.Position;
        return c.EnemyHq == null ? home : BotContext.Toward(home, c.EnemyHq.Position, 10);
    }

    public void Think(BotContext c)
    {
        if (c.Hq == null) return;
        Prune(c, _harass);
        Prune(c, _resting);
        Prune(c, _wave);
        // A partial wave wiped out entirely: the units kept home stay home.
        if (_phase == Phase.Attack && _partialWave && _wave.Count == 0) SetPhase(c, Phase.Gather);
        _fighters.Clear();
        _home.Clear();
        foreach (var u in c.Army)
        {
            if (_harass.Contains(u.Id) || _resting.Contains(u.Id)) continue;
            if (_phase == Phase.Attack && _wave.Count > 0 && !_wave.Contains(u.Id)) _home.Add(u);
            else _fighters.Add(u);
        }

        // An enemy Planetary project ends the match: everything goes for its spaceport.
        if (SystemsModule.EnemyPlanetarySpaceport(c) is { } port)
        {
            _fighters.AddRange(_home);
            foreach (var u in _fighters)
                if (u.TargetId != port.Id && !c.Busy.Contains(u.Id)) c.Issue(Command.Interact(c.Player, [u.Id], port.Id));
            return;
        }

        if (c.Profile.Harass) Harass(c);
        if (c.Profile.WoundedRetreat) SpareWounded(c);

        double threat = FindThreats(c);
        double armyValue = CombatModel.Total(CombatModel.Composition(c.Sim, _fighters));
        bool recall = c.Profile.RecallToDefend && threat > 0.35 * armyValue;
        if (_threats.Count > 0 && (_phase != Phase.Attack || recall))
        {
            if (_phase == Phase.Attack) { SetPhase(c, Phase.Gather); _fighters.AddRange(_home); _home.Clear(); }
            _defending = true;
            Defend(c);
        }
        else if (_threats.Count > 0 || !_defending || !CounterAttack(c, armyValue))
        {
            HoldHome(c);
            switch (_phase)
            {
                case Phase.Gather: Gather(c, armyValue); break;
                case Phase.Attack: Attack(c); break;
                case Phase.Retreat:
                    if (c.Second - _phaseSince > 15) SetPhase(c, Phase.Gather);
                    break;
            }
        }
        if (c.Profile.FocusFire) FocusFire(c);
    }

    private void SetPhase(BotContext c, Phase p)
    {
        _phase = p;
        _phaseSince = c.Second;
        _gatherWaitSince = -1;
        _marchGoal = null;
        if (p != Phase.Attack) { _wave.Clear(); _partialWave = false; return; }
        Attacks++;
        _lastLaunch = c.Second;
        // A beginner level sends a small wave (oldest units first) and keeps the rest home.
        _partialWave = c.Profile.MaxWavePop > 0;
        if (_partialWave)
        {
            // Waves grow by one population per minute after the first, so a long game still ends.
            int cap = WaveCap(c);
            int pop = 0;
            foreach (var u in _fighters)
            {
                if (pop >= cap) { _home.Add(u); continue; }
                _wave.Add(u.Id);
                pop += c.Sim.UnitDef(u).Pop;
            }
            _fighters.RemoveAll(u => !_wave.Contains(u.Id));
        }
        int sent = 0;
        foreach (var u in _fighters) sent += c.Sim.UnitDef(u).Pop;
        Waves.Add((c.Second, sent));
    }

    public static int WaveCap(BotContext c) =>
        c.Profile.MaxWavePop + System.Math.Max(0, c.Minute - c.Profile.FirstAttackMinute);

    /// <summary>
    /// The attack on our base is beaten off: if the army left is still stronger than the
    /// attacker's whole army, strike back at once, before the enemy rebuilds.
    /// </summary>
    private bool CounterAttack(BotContext c, double armyValue)
    {
        _defending = false;
        var p = c.Profile;
        if (p.CounterAttackMinute < 0 || c.Minute < p.CounterAttackMinute || c.EnemyHq == null || armyValue < 600) return false;
        var mine = CombatModel.Composition(c.Sim, _fighters);
        var theirs = CombatModel.Composition(c.Sim, c.TargetArmy);
        if (CombatModel.Strength(mine, theirs) < 1.2 * CombatModel.Strength(theirs, mine)) return false;
        SetPhase(c, Phase.Attack);
        Attack(c);
        return true;
    }

    /// <summary>Units kept home while a partial wave attacks wait at their staging slot.</summary>
    private void HoldHome(BotContext c)
    {
        if (_home.Count == 0) return;
        // Guards: an enemy scout must not lure them out of the base, and they walk back to their spot after a fight.
        c.SetStance(_home, UnitStance.Defensive);
        var staging = StagingPoint(c);
        foreach (var u in _home)
        {
            if (Engaged(c, u)) continue;
            var slot = Slot(c, staging, u.Id);
            if (!BotContext.Within(u.Position, slot, 2) && !(u.Order is OrderKind.AttackMove or OrderKind.Move && BotContext.Within(u.TargetPos, slot, 1)))
                c.Issue(Command.AttackMove(c.Player, [u.Id], slot));
        }
    }

    private static void Prune(BotContext c, List<int> ids) => ids.RemoveAll(id => c.OnEarth(id) == null);

    // Defense ---------------------------------------------------------------------------------------

    /// <summary>Enemy fighters near our buildings or workers. Returns their value.</summary>
    private double FindThreats(BotContext c)
    {
        _threats.Clear();
        foreach (var e in c.EnemyArmy)
        {
            bool near = false;
            foreach (var b in c.Buildings) if (BotContext.Within(e.Position, b.Position, 14)) { near = true; break; }
            if (!near)
                foreach (var w in c.Workers) if (BotContext.Within(e.Position, w.Position, 6)) { near = true; break; }
            if (near) _threats.Add(e);
        }
        return CombatModel.Total(CombatModel.Composition(c.Sim, _threats));
    }

    private void Defend(BotContext c)
    {
        foreach (var u in _fighters)
        {
            if (Engaged(c, u)) continue;
            var target = c.Nearest(_threats, u.Position)!;
            if (u.Order == OrderKind.AttackMove && BotContext.Within(u.TargetPos, target.Position, 3)) continue;
            c.Issue(Command.AttackMove(c.Player, [u.Id], target.Position));
        }
    }

    // Gathering and attack --------------------------------------------------------------------------

    private void Gather(BotContext c, double armyValue)
    {
        var staging = StagingPoint(c);
        c.SetStance(_fighters, UnitStance.Defensive);
        foreach (var u in _fighters)
        {
            if (Engaged(c, u)) continue;
            var slot = Slot(c, staging, u.Id);
            bool heading = u.Order is OrderKind.AttackMove or OrderKind.Move && BotContext.Within(u.TargetPos, slot, 1);
            if (!heading && !BotContext.Within(u.Position, slot, 2))
                c.Issue(Command.AttackMove(c.Player, [u.Id], slot));
        }

        if (!ReadyToAttack(c, armyValue)) { _gatherWaitSince = -1; return; }
        if (c.Profile.Regroup)
        {
            int near = 0;
            foreach (var u in _fighters) if (BotContext.Within(u.Position, staging, 9)) near++;
            if (_gatherWaitSince < 0) _gatherWaitSince = c.Second;
            if (near * 4 < _fighters.Count * 3 && c.Second - _gatherWaitSince < 30) return;
        }
        SetPhase(c, Phase.Attack);
        Attack(c);
    }

    /// <summary>
    /// Each unit's own spot in a 7 x 7 grid around the staging point (from its id), so the army
    /// waits spread out instead of jamming on one tile. Mirrored for the far corners.
    /// </summary>
    private static FixVec2 Slot(BotContext c, FixVec2 staging, int id)
    {
        int k = id * 17 % 49;
        int sign = staging.X < Fix.FromInt(c.Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width / 2) ? 1 : -1;
        var spacing = Fix.Cents(130) * sign;
        return new FixVec2(staging.X + spacing * (k % 7 - 3), staging.Y + spacing * (k / 7 - 3));
    }

    private bool ReadyToAttack(BotContext c, double armyValue)
    {
        var p = c.Profile;
        // Our Planetary project wins by itself: the army guards the spaceport instead.
        if (c.EnemyHq == null || c.Minute < p.FirstAttackMinute || _fighters.Count == 0 || c.Me.PlanetaryActive) return false;
        if (p.WaveIntervalSeconds > 0 && _lastLaunch >= 0 && c.Second - _lastLaunch < p.WaveIntervalSeconds) return false;
        // A full army goes: the ceiling, or the steady size the bot stops producing at (lot E3: at 500, the ceiling that
        // used to break the wait between two cautious bots is out of reach).
        if (c.Me.PopUsed >= c.Sim.Content.PopulationHardCap - 6 || ArmyModule.ArmyPop(c, _fighters) >= p.SteadyArmyPop) return true;
        // Once at age 2, an enemy without an army on the Earth (a capsule's lone Centre de gouvernement, or a base whose
        // army fell) is attacked with whatever is home: the Materials for the usual threshold may be gone from the map.
        if (OrbitModule.InPlay(c.Sim) && c.Me.PlanetaryDone && c.TargetArmy.Count == 0) return true;
        int threshold = p.AttackValueBase + p.AttackValuePerMinute * c.Minute;
        if (armyValue < threshold) return false;
        // A big enough army goes anyway: two cautious bots must not wait for each other forever.
        if (p.AttackAdvantage <= 0 || armyValue >= 1.8 * threshold) return true;
        var mine = CombatModel.Composition(c.Sim, _fighters);
        var theirs = CombatModel.Composition(c.Sim, c.TargetArmy);
        return CombatModel.Strength(mine, theirs) >= p.AttackAdvantage * CombatModel.Strength(theirs, mine);
    }

    private void Attack(BotContext c)
    {
        if (_fighters.Count == 0 || c.EnemyHq == null) { SetPhase(c, Phase.Gather); return; }
        var target = c.EnemyHq.Position;
        var center = GroupCenter(c);

        int pop = 0;
        foreach (var u in _fighters) pop += c.Sim.UnitDef(u).Pop;
        // A wave that lost three quarters of its population comes home to join the next one,
        // instead of trickling into the enemy base while the next wave waits forever.
        bool spent = Waves.Count > 0 && pop * 4 < Waves[^1].Pop;
        if (spent || c.Profile.RetreatRatio > 0 && LosingLocally(c, center))
        {
            var staging = StagingPoint(c);
            // One group order: the army falls back in formation instead of piling up on one point.
            c.Issue(Command.Move(c.Player, _fighters.ConvertAll(u => u.Id).ToArray(), staging, loose: true));
            SetPhase(c, Phase.Retreat);
            return;
        }

        c.SetStance(_fighters, UnitStance.Aggressive);
        bool fighting = NearestEnemyWithin(c, center, 12);
        if (c.Profile.Regroup && !fighting && March(c, center, target)) return;
        _marchGoal = null;

        // In a fight: the goal moves a few tiles ahead of the centre, and units running
        // ahead of it wait at the centre, so the army arrives together instead of in a trickle.
        var advance = c.Profile.Regroup ? BotContext.Toward(center, target, 8) : target;
        long centerToTarget = BotContext.Dist2(center, target);
        foreach (var u in _fighters)
        {
            if (Engaged(c, u)) continue;
            var def = c.Sim.UnitDef(u);
            if (def.Key == "artillery" && SiegeTarget(c, u) is { } building)
            {
                c.Issue(Command.Interact(c.Player, [u.Id], building.Id));
                continue;
            }
            var goal = advance;
            if (c.Profile.Regroup && !fighting && !BotContext.Within(u.Position, center, 6)
                && BotContext.Dist2(u.Position, target) < centerToTarget) goal = center;
            // The artillery keeps a few tiles behind the body: it outranges the front, and cannot fire at what reaches it.
            if (c.Profile.Regroup && def.MinRange > Fix.Zero && centerToTarget > BotContext.Tiles2(ArtilleryBehindTiles))
                goal = BotContext.Toward(center, target, -ArtilleryBehindTiles);
            // Re-issue only when the order changed meaningfully, so units keep their momentum.
            if (u.Order == OrderKind.AttackMove && BotContext.Within(u.TargetPos, goal, 3)) continue;
            c.Issue(Command.AttackMove(c.Player, [u.Id], goal));
        }
    }

    private const int MarchLegTiles = 20;
    private const int MarchLegSeconds = 30;
    private const int MarchBodyTiles = 12;
    private const int ArtilleryBehindTiles = 4;

    /// <summary>
    /// Out of a fight, the wave marches as one body: one group order (formation, the pace of the slowest, the artillery
    /// at the back) to a point a leg ahead, renewed once the body nears it or after <see cref="MarchLegSeconds"/>.
    /// Only the body marches: a group order paces everyone to arrive together, so a reinforcement still at home in it
    /// would hold the whole wave back; stragglers run to the centre on their own. False once the body is close enough to
    /// the target for the unit by unit approach.
    /// </summary>
    private bool March(BotContext c, FixVec2 center, FixVec2 target)
    {
        if (BotContext.Within(center, target, MarchLegTiles / 2)) return false;
        bool due = _marchGoal is not { } goal || BotContext.Within(center, goal, 6) || c.Second - _marchSince >= MarchLegSeconds;
        var leg = BotContext.Toward(center, target, MarchLegTiles);
        var body = new List<int>();
        foreach (var u in _fighters)
        {
            if (Engaged(c, u)) continue;
            if (BotContext.Within(u.Position, center, MarchBodyTiles)) { if (due) body.Add(u.Id); }
            else if (u.Order != OrderKind.AttackMove || !BotContext.Within(u.TargetPos, center, 6))
                c.Issue(Command.AttackMove(c.Player, [u.Id], center));
        }
        if (!due) return true;
        if (body.Count > 0) c.Issue(Command.AttackMove(c.Player, body.ToArray(), leg));
        _marchGoal = leg;
        _marchSince = c.Second;
        return true;
    }

    /// <summary>Centre of the main body: the centroid of the units closest to the overall centroid.</summary>
    private FixVec2 GroupCenter(BotContext c)
    {
        var all = BotContext.Centroid(_fighters);
        _local.Clear();
        foreach (var u in _fighters) if (BotContext.Within(u.Position, all, 15)) _local.Add(u);
        return _local.Count > 0 ? BotContext.Centroid(_local) : all;
    }

    private bool LosingLocally(BotContext c, FixVec2 center)
    {
        _local.Clear();
        foreach (var e in c.EnemyArmy) if (BotContext.Within(e.Position, center, 14)) _local.Add(e);
        if (_local.Count == 0) return false;
        var theirs = CombatModel.Composition(c.Sim, _local);
        _local.Clear();
        foreach (var u in _fighters) if (BotContext.Within(u.Position, center, 14)) _local.Add(u);
        var mine = CombatModel.Composition(c.Sim, _local);
        double hqBonus = c.EnemyHq != null && BotContext.Within(c.EnemyHq.Position, center, 10) ? 400 : 0;
        return CombatModel.Strength(mine, theirs) < c.Profile.RetreatRatio * (CombatModel.Strength(theirs, mine) + hqBonus);
    }

    private static bool NearestEnemyWithin(BotContext c, FixVec2 p, int tiles)
    {
        foreach (var e in c.EnemyArmy) if (BotContext.Within(e.Position, p, tiles)) return true;
        return false;
    }

    /// <summary>Artillery shoots buildings: the headquarters when in reach, otherwise the nearest building.</summary>
    private static Entity? SiegeTarget(BotContext c, Entity art)
    {
        // A Tourelle first: it shoots the wave, the other buildings do not.
        if (DefenseModule.NearestTower(c, art.Position, 14) is { } tower) return tower;
        if (c.EnemyHq != null && BotContext.Within(art.Position, c.EnemyHq.Position, 16)) return c.EnemyHq;
        Entity? best = null;
        long bestD = BotContext.Tiles2(14);
        foreach (var b in c.EnemyBuildings)
        {
            long d = BotContext.Dist2(b.Position, art.Position);
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    /// <summary>A unit shooting a live target is left alone; re-ordering it would reset its aim.</summary>
    private static bool Engaged(BotContext c, Entity u) =>
        c.Busy.Contains(u.Id) || u.Order is OrderKind.Attack or OrderKind.AttackMove && u.TargetId != 0 && c.OnEarth(u.TargetId) != null;

    // Micro -----------------------------------------------------------------------------------------

    /// <summary>Each unit in a fight switches to the enemy in reach it is best against, weakest first.</summary>
    private void FocusFire(BotContext c)
    {
        foreach (var u in _fighters)
        {
            if (c.Busy.Contains(u.Id) || u.Order is not (OrderKind.Attack or OrderKind.AttackMove)) continue;
            var def = c.Sim.UnitDef(u);
            // Medics have no weapon: they pick their patients themselves (Simulation.Medics.cs).
            if (def.Key == "artillery" || def.Damage <= 0) continue;
            var reach = def.Range + Fix.FromInt(2);
            long reach2 = (reach * reach).Raw;
            Entity? best = null;
            double bestScore = 0;
            foreach (var e in c.EnemyArmy)
            {
                if (BotContext.Dist2(e.Position, u.Position) > reach2) continue;
                var ed = c.Sim.UnitDef(e);
                double score = CombatModel.Preference(def.Key, ed.Key) * (1.5 - (double)e.Hp / c.Sim.MaxHp(e));
                if (score > bestScore) { bestScore = score; best = e; }
            }
            if (best == null || best.Id == u.TargetId) continue;
            var current = c.OnEarth(u.TargetId);
            if (current != null && current.Kind == EntityKind.Unit)
            {
                var cd = c.Sim.UnitDef(current);
                double currentScore = CombatModel.Preference(def.Key, cd.Key) * (1.5 - (double)current.Hp / c.Sim.MaxHp(current));
                if (currentScore * 1.3 >= bestScore) continue;
            }
            c.Issue(Command.Interact(c.Player, [u.Id], best.Id));
        }
    }

    /// <summary>Expensive units about to die walk back home; they join the next wave.</summary>
    private void SpareWounded(BotContext c)
    {
        if (_phase != Phase.Attack) return;
        var staging = StagingPoint(c);
        foreach (var u in _fighters)
        {
            var def = c.Sim.UnitDef(u);
            if (BotContext.Value(def.Cost) < 110 || u.Hp * 10 > c.Sim.MaxHp(u) * 3) continue;
            if (!NearestEnemyWithin(c, u.Position, 9)) continue;
            c.Issue(Command.Move(c.Player, [u.Id], staging));
            _resting.Add(u.Id);
        }
        _resting.RemoveAll(id => c.OnEarth(id) is { Order: OrderKind.Idle });
    }

    // Harassment ------------------------------------------------------------------------------------

    /// <summary>
    /// Three raiders hunt enemy workers far from the enemy army, and run when it shows up: scout cars, made for it,
    /// or drones when the bot has no scout cars to spare.
    /// </summary>
    private void Harass(BotContext c)
    {
        if (c.Minute < 7 || c.Second < _harassCooldownUntil) { _harass.Clear(); return; }
        if (_harass.Count == 0)
        {
            string? raider = Count(c, "recon") >= 3 ? "recon" : Count(c, "drone") >= 6 ? "drone" : null;
            if (raider == null) return;
            foreach (var u in _fighters)
                if (c.Sim.UnitDef(u).Key == raider && _harass.Count < 3 && !Engaged(c, u)) _harass.Add(u.Id);
            _fighters.RemoveAll(u => _harass.Contains(u.Id));
            if (_harass.Count == 0) return;
        }
        var squad = new List<Entity>();
        foreach (int id in _harass) squad.Add(c.OnEarth(id)!);
        var center = BotContext.Centroid(squad);
        bool hurt = false;
        foreach (var d in squad) if (d.Hp * 2 < c.Sim.MaxHp(d)) hurt = true;
        if (hurt || NearestEnemyWithin(c, center, 7))
        {
            var staging = StagingPoint(c);
            c.Issue(Command.Move(c.Player, squad.ConvertAll(d => d.Id).ToArray(), staging, loose: true));
            _harassCooldownUntil = c.Second + 60;
            _harass.Clear();
            return;
        }
        var prey = Prey(c, center);
        if (prey == null) return;
        foreach (var d in squad)
            if (d.TargetId != prey.Id && !c.Busy.Contains(d.Id)) c.Issue(Command.Interact(c.Player, [d.Id], prey.Id));
    }

    private int Count(BotContext c, string key)
    {
        int n = 0;
        foreach (var u in _fighters) if (c.Sim.UnitDef(u).Key == key) n++;
        return n;
    }

    private static Entity? Prey(BotContext c, FixVec2 from)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var w in c.EnemyWorkers)
        {
            if (c.EnemyHq != null && BotContext.Within(w.Position, c.EnemyHq.Position, 10)) continue;
            if (NearestEnemyWithin(c, w.Position, 10)) continue;
            long d = BotContext.Dist2(w.Position, from);
            if (d < bestD) { bestD = d; best = w; }
        }
        return best;
    }
}
