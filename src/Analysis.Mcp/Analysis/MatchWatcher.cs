using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Analysis;

/// <summary>
/// Watches a replayed match tick after tick: a row of every player each minute, totals added up each second, and the
/// moments worth telling. Reads the simulation only: it never steps it nor changes it.
/// </summary>
internal sealed class MatchWatcher
{
    private const int TicksPerSecond = Simulation.TicksPerSecond;
    private const int TicksPerMinute = 60 * TicksPerSecond;
    /// <summary>Two deaths further apart than this (in time) belong to two fights.</summary>
    private const int FightGapTicks = 20 * TicksPerSecond;
    private const int FightReachTiles = 25;
    /// <summary>A death this close to a building happened in its owner's base.</summary>
    private const int BaseReachTiles = 12;
    /// <summary>A fight longer than this is told as continuous fighting, not one battle.</summary>
    private const int LongFightTicks = 2 * TicksPerMinute;

    private sealed class Known
    {
        public EntityKind Kind;
        public int Def;
        public int Owner;
        public int Theatre;
        public int X, Y;
    }

    /// <param name="Base">Owner of the nearest building when it died (whose base it fell in), -1 when none was near.</param>
    private sealed record Death(int Tick, int Theatre, int X, int Y, int Owner, int Value, bool Worker, int Base);

    private sealed class Disaster(int tick, string name)
    {
        public int Tick { get; } = tick;
        public string Name { get; } = name;
        public SortedDictionary<int, (int Units, List<string> Buildings)> Losses { get; } = new();
    }

    private readonly Simulation _sim;
    private readonly int _players;
    private readonly Dictionary<int, Known> _known = new();
    private int _lastKnownId;
    /// <summary>Buildings standing at the last second: where each base is.</summary>
    private readonly List<(int Theatre, int X, int Y, int Owner)> _buildings = new();
    private readonly List<Death> _deaths = new();
    private readonly List<GameEvent> _events = new();
    private readonly List<(int Tick, int Owner, string Name)> _buildingsLost = new();
    private readonly HashSet<int> _disasterVictims = new();
    private readonly HashSet<int> _deleted = new();
    private readonly HashSet<(int Owner, int Tick)> _wiped = new();
    private readonly HashSet<(int Attacker, int Target)> _firstContacts = new();
    private readonly HashSet<(int Attacker, int Target)> _firstOnBuildings = new();
    private readonly bool[] _capped, _riots;
    private readonly int[] _ages, _buildingsLostCount;
    private readonly bool[] _armyUnit, _workerUnit, _workerProducer, _armyProducer, _defence;
    private Disaster? _disaster;

    public List<MinuteSample> Minutes { get; } = new();
    public PlayerTotals[] Totals { get; }

    public MatchWatcher(Simulation sim)
    {
        _sim = sim;
        _players = sim.Players.Count;
        Totals = Enumerable.Range(0, _players).Select(_ => new PlayerTotals()).ToArray();
        _capped = new bool[_players];
        _riots = new bool[_players];
        _ages = sim.Players.Select(p => p.Age).ToArray();
        _buildingsLostCount = new int[_players];
        var units = sim.Content.Units;
        _workerUnit = units.All.Select(u => u.CanGather).ToArray();
        _armyUnit = units.All.Select(u => !u.CanGather && (u.Damage > 0 || u.Heal > 0)).ToArray();
        (_workerProducer, _armyProducer, _defence) = Roles(sim.Content);
        LearnNewEntities();
        Sweep(minute: true);
    }

    /// <summary>
    /// What each building is for. One that trains soldiers is the army's, even when it trains a gatherer too (the orbital
    /// dock and its cargo ship); one that trains gatherers only, the economy's. A defence shoots and trains nothing: the
    /// headquarters and the anchors of the space maps shoot too, but every player has them.
    /// </summary>
    internal static (bool[] WorkerProducer, bool[] ArmyProducer, bool[] Defence) Roles(GameContent content)
    {
        var units = content.Units;
        bool Army(string key) => units.Contains(key) && units[key] is { CanGather: false } u && (u.Damage > 0 || u.Heal > 0);
        var buildings = content.Buildings.All;
        var army = buildings.Select(b => b.Trains.Any(Army)).ToArray();
        var workers = buildings.Select((b, i) => !army[i] && b.Trains.Any(k => units.Contains(k) && units[k].CanGather)).ToArray();
        var defence = buildings.Select(b => b.Damage > 0 && !b.IsHeadquarters && !b.Trains.Any()).ToArray();
        return (workers, army, defence);
    }

    public void AfterStep(IReadOnlyList<Command> commands)
    {
        // What a player destroys itself (Delete) was not lost in a fight.
        foreach (var cmd in commands)
            if (cmd.Type == CommandType.Delete) foreach (int id in cmd.Units) _deleted.Add(id);
        LearnNewEntities();
        foreach (var ev in _sim.Events) Read(ev);
        _deleted.Clear();
        if (_sim.Tick % TicksPerSecond == 0) Sweep(minute: _sim.Tick % TicksPerMinute == 0);
    }

    /// <summary>The last row: the state at the final tick, when it is not already a whole minute.</summary>
    public void Finish()
    {
        if (Minutes[^1].Tick != _sim.Tick) Sweep(minute: true, countSecond: false);
        if (_disaster != null) CloseDisaster(_sim.Tick);
    }

    // Entities are appended in id order: the new ones are at the end of the list.
    private void LearnNewEntities()
    {
        var all = _sim.Entities;
        int i = all.Count - 1;
        while (i >= 0 && all[i].Id > _lastKnownId) i--;
        for (i++; i < all.Count; i++)
        {
            var e = all[i];
            if (e.Kind != EntityKind.ResourceNode)
                _known[e.Id] = new Known { Kind = e.Kind, Def = e.DefIndex, Owner = e.Owner, Theatre = e.Theatre, X = e.Position.X.ToIntFloor(), Y = e.Position.Y.ToIntFloor() };
            _lastKnownId = e.Id;
        }
    }

    private void Read(SimEvent ev)
    {
        switch (ev.Type)
        {
            case SimEventType.Attack: OnAttack(ev.A, ev.B, ev.Tick); break;
            case SimEventType.EntityDied: OnDeath(ev.A, ev.B, ev.Tick); break;
            case SimEventType.UnitTrained: OnTrained(ev.A, ev.B, ev.Tick); break;
            case SimEventType.BuildingCompleted: OnBuilt(ev.A, ev.B, ev.Tick); break;
            case SimEventType.ResearchCompleted: OnResearch(ev.B, ev.C, ev.Tick); break;
            case SimEventType.PopulationCapped: if (Seat(ev.B)) _capped[ev.B] = true; break;
            case SimEventType.RiotsStarted:
                if (!Seat(ev.B)) break;
                _riots[ev.B] = true;
                Add(ev.Tick, "emeutes", [ev.B], $"J{ev.B} : émeutes, la cohésion est trop basse et la production d'unités s'arrête");
                break;
            case SimEventType.RiotsEnded:
                if (!Seat(ev.B)) break;
                _riots[ev.B] = false;
                Add(ev.Tick, "emeutes", [ev.B], $"J{ev.B} : fin des émeutes");
                break;
            case SimEventType.GeniusArrived:
                if (Seat(ev.B)) Add(ev.Tick, "genie", [ev.B], $"J{ev.B} accueille son génie : {(ev.C >= 0 && ev.C < _sim.Content.Geniuses.Count ? _sim.Content.Geniuses[ev.C].Name : "?")}");
                break;
            case SimEventType.PlanetaryProjectStarted:
                if (Seat(ev.B)) Add(ev.Tick, "projet", [ev.B], $"J{ev.B} lance le Projet planétaire");
                break;
            case SimEventType.PlanetaryProjectCancelled:
                if (Seat(ev.B)) Add(ev.Tick, "projet", [ev.B], $"J{ev.B} perd son Projet planétaire (spatioport détruit)");
                break;
            case SimEventType.TheatreOpened:
                if (Seat(ev.B) && ev.C > 0 && ev.C < _sim.Theatres.Count) Add(ev.Tick, "age", [ev.B], $"J{ev.B} arrive {_sim.Theatres[ev.C].Def.Where}");
                break;
            case SimEventType.TheatreLost:
                if (!Seat(ev.B)) break;
                _wiped.Add((ev.B, ev.Tick));
                if (ev.C >= 0 && ev.C < _sim.Theatres.Count) Add(ev.Tick, "defaite", [ev.B], $"J{ev.B} perd sa dernière base {_sim.Theatres[ev.C].Def.Where} : tout ce qu'il y avait est détruit");
                break;
            case SimEventType.PlayerDefeated:
                if (!Seat(ev.B)) break;
                _wiped.Add((ev.B, ev.Tick));
                Totals[ev.B].DefeatedTick = ev.Tick;
                Add(ev.Tick, "defaite", [ev.B], $"J{ev.B} est vaincu");
                break;
            case SimEventType.MatchOver:
                Add(ev.Tick, "fin", [], $"Fin de la partie : victoire de l'équipe {ev.B} ({string.Join(", ", _sim.Players.Where(p => p.Team == ev.B).Select(p => $"J{p.Index}"))})");
                break;
            case SimEventType.ClimateTierCrossed:
                Add(ev.Tick, "climat", [], $"Le réchauffement franchit son palier {ev.C + 1}");
                break;
            case SimEventType.DisasterStarted:
                if (_disaster != null) CloseDisaster(ev.Tick);
                _disaster = new Disaster(ev.Tick, ev.B >= 0 && ev.B < _sim.Content.Disasters.Count ? _sim.Content.Disasters[ev.B].Name : "?");
                break;
            case SimEventType.DisasterEnded:
                if (_disaster != null) CloseDisaster(ev.Tick);
                break;
            case SimEventType.DisasterKilled:
                // EntityDied follows for a building or a unit: it reads this to tell a disaster from a fight.
                _disasterVictims.Add(ev.A);
                break;
        }
    }

    private bool Seat(int player) => player >= 0 && player < _players;

    private void OnAttack(int attackerId, int targetId, int tick)
    {
        var attacker = _sim.Get(attackerId);
        if (attacker == null || attacker.Kind != EntityKind.Unit || !Seat(attacker.Owner)) return;
        // The target may have died of this very blow: its owner is then the one last seen.
        var live = _sim.Get(targetId);
        _known.TryGetValue(targetId, out var seen);
        int target = live?.Owner ?? seen?.Owner ?? -1;
        if (!Seat(target) || !_sim.AreEnemies(attacker.Owner, target)) return;
        var kind = live?.Kind ?? seen?.Kind ?? EntityKind.Unit;
        if (Totals[attacker.Owner].FirstAttackTick < 0) Totals[attacker.Owner].FirstAttackTick = tick;
        if (Totals[target].FirstAttackedTick < 0) Totals[target].FirstAttackedTick = tick;
        int x = attacker.Position.X.ToIntFloor(), y = attacker.Position.Y.ToIntFloor();
        if (_firstContacts.Add((attacker.Owner, target)))
            Add(tick, "attaque", [attacker.Owner, target], $"Premier coup de J{attacker.Owner} contre J{target} : {_sim.UnitDef(attacker).Name}, {Place(attacker.Theatre, BaseNear(attacker.Theatre, x, y))}");
        if (kind == EntityKind.Building && _firstOnBuildings.Add((attacker.Owner, target)))
            Add(tick, "attaque", [attacker.Owner, target], $"Première attaque de J{attacker.Owner} sur un bâtiment de J{target}, {Place(attacker.Theatre, BaseNear(attacker.Theatre, x, y))}");
    }

    private void OnDeath(int id, int owner, int tick)
    {
        if (!_known.TryGetValue(id, out var k) || !Seat(owner) || _deleted.Contains(id)) return;
        bool disaster = _disasterVictims.Remove(id);
        // A player wiped out at once (defeat, last base of a map lost) did not lose a fight.
        bool wiped = _wiped.Contains((owner, tick));
        if (k.Kind == EntityKind.Building)
        {
            _buildingsLostCount[owner]++;
            string name = _sim.Content.Buildings[k.Def].Name;
            if (disaster && _disaster != null) Loss(owner).Buildings.Add(name);
            else if (!disaster && !wiped) _buildingsLost.Add((tick, owner, name));
            return;
        }
        if (disaster)
        {
            if (_disaster != null) { var l = Loss(owner); _disaster.Losses[owner] = (l.Units + 1, l.Buildings); }
            return;
        }
        if (wiped) return;
        _deaths.Add(new Death(tick, k.Theatre, k.X, k.Y, owner, Value(_sim.Content.Units[k.Def].Cost), _workerUnit[k.Def], BaseNear(k.Theatre, k.X, k.Y)));
    }

    private (int Units, List<string> Buildings) Loss(int owner)
    {
        if (!_disaster!.Losses.TryGetValue(owner, out var l)) _disaster.Losses[owner] = l = (0, new List<string>());
        return l;
    }

    private void OnTrained(int id, int player, int tick)
    {
        if (!Seat(player) || _sim.Get(id) is not { Kind: EntityKind.Unit } unit) return;
        var t = Totals[player];
        int cost = Value(_sim.UnitDef(unit).Cost);
        if (_workerUnit[unit.DefIndex]) t.SpentWorkers += cost;
        else if (_armyUnit[unit.DefIndex])
        {
            t.SpentArmy += cost;
            if (t.FirstArmyTick < 0) t.FirstArmyTick = tick;
        }
        else t.SpentOtherUnits += cost;
    }

    private void OnBuilt(int id, int player, int tick)
    {
        if (!Seat(player) || _sim.Get(id) is not { Kind: EntityKind.Building } building) return;
        Totals[player].SpentBuildings += Value(_sim.BuildingDef(building).Cost);
        if (_defence[building.DefIndex] && Totals[player].FirstTowerTick < 0) Totals[player].FirstTowerTick = tick;
    }

    private void OnResearch(int player, int tech, int tick)
    {
        if (!Seat(player) || tech < 0 || tech >= _sim.Content.Techs.Count) return;
        var def = _sim.Content.Techs[tech];
        Totals[player].SpentResearch += Value(def.Cost);
        Add(tick, "recherche", [player], $"J{player} termine « {def.Name} »");
    }

    /// <summary>Once a second: counts every entity, adds up the totals; once a minute, keeps a row.</summary>
    private void Sweep(bool minute, bool countSecond = true)
    {
        var c = new Count[_players];
        _buildings.Clear();
        foreach (var e in _sim.Entities)
        {
            if (e.Kind == EntityKind.ResourceNode || !e.Alive) continue;
            // Before the seat filter: a unit that turned rogue (Simulation.AiDrift.cs) no longer belongs to its seat.
            if (_known.TryGetValue(e.Id, out var k)) { k.Owner = e.Owner; k.Theatre = e.Theatre; k.X = e.Position.X.ToIntFloor(); k.Y = e.Position.Y.ToIntFloor(); }
            if (!Seat(e.Owner)) continue;
            ref var n = ref c[e.Owner];
            if (e.Kind == EntityKind.Unit)
            {
                CountUnit(ref n, e.DefIndex, e.Hp);
                if (_workerUnit[e.DefIndex] && e.Order == OrderKind.Idle && e.OrderQueue.Count == 0) n.Idle++;
                continue;
            }
            _buildings.Add((e.Theatre, e.Position.X.ToIntFloor(), e.Position.Y.ToIntFloor(), e.Owner));
            foreach (var o in e.Occupants) CountUnit(ref n, o.UnitDef, o.Hp);
            if (!e.IsComplete) { n.Sites++; continue; }
            n.Buildings++;
            if (_defence[e.DefIndex]) n.Towers++;
            if (!countSecond) continue;
            bool idle = e.ProductionQueue.Count == 0;
            var t = Totals[e.Owner];
            if (_workerProducer[e.DefIndex]) { t.WorkerProducerSeconds++; if (idle) t.WorkerProducerIdleSeconds++; }
            else if (_armyProducer[e.DefIndex]) { t.ArmyProducerSeconds++; if (idle) t.ArmyProducerIdleSeconds++; }
        }

        var rows = new PlayerSample[_players];
        for (int i = 0; i < _players; i++)
        {
            var p = _sim.Players[i];
            var n = c[i];
            var t = Totals[i];
            var row = new PlayerSample
            {
                Workers = n.Workers, IdleWorkers = n.Idle, Army = n.Army, ArmyHp = n.ArmyHp, ArmyValue = n.ArmyValue, OtherUnits = n.Other,
                Buildings = n.Buildings, Sites = n.Sites, Towers = n.Towers,
                Food = p.Food.ToIntFloor(), Materials = p.Materials.ToIntFloor(), Credits = p.Credits.ToIntFloor(),
                SpaceStock = (p.Compute + p.AdvancedMaterials + p.OrbitalMass + p.Helium3 + p.Flux + p.ExoticMatter).ToIntFloor(),
                Gathered = p.TotalGathered.ToIntFloor(), Kills = p.UnitsKilled, Losses = p.UnitsLost, BuildingsLost = _buildingsLostCount[i],
                Age = p.Age, Techs = CountTechs(p), PopUsed = p.PopUsed, PopCap = p.PopCap, Defeated = p.Defeated,
            };
            rows[i] = row;
            if (p.Age != _ages[i])
            {
                _ages[i] = p.Age;
                if (p.Age == 2) t.Age2Tick = _sim.Tick; else if (p.Age == 3) t.Age3Tick = _sim.Tick; else if (p.Age == 4) t.Age4Tick = _sim.Tick;
                Add(_sim.Tick, "age", [i], $"J{i} passe à l'âge {p.Age}");
            }
            if (!countSecond || p.Defeated) continue;
            t.Seconds++;
            t.WorkerSeconds += n.Workers;
            t.IdleWorkerSeconds += n.Idle;
            t.BankSeconds += row.Bank;
            if (_capped[i]) t.PopCappedSeconds++;
            if (_riots[i]) t.RiotSeconds++;
            if (n.ArmyValue > t.PeakArmyValue) { t.PeakArmyValue = n.ArmyValue; t.PeakArmy = n.Army; t.PeakArmyTick = _sim.Tick; }
            _capped[i] = false;
        }
        if (minute) Minutes.Add(new MinuteSample(_sim.Tick, rows));
    }

    private struct Count
    {
        public int Workers, Idle, Army, ArmyHp, ArmyValue, Other, Buildings, Sites, Towers;
    }

    private void CountUnit(ref Count n, int def, int hp)
    {
        if (_workerUnit[def]) n.Workers++;
        else if (_armyUnit[def]) { n.Army++; n.ArmyHp += hp; n.ArmyValue += Value(_sim.Content.Units[def].Cost); }
        else n.Other++;
    }

    private int CountTechs(PlayerState p)
    {
        int n = 0;
        var techs = _sim.Content.Techs;
        for (int t = 0; t < techs.Count; t++)
            if (!techs[t].Repeatable && p.HasTech(t)) n++;
        return n;
    }

    private static int Value(Cost cost)
    {
        int sum = 0;
        foreach (var kind in Cost.Kinds) sum += cost[kind];
        return sum;
    }

    private void Add(int tick, string kind, IReadOnlyList<int> seats, string text) => _events.Add(new GameEvent(tick, kind, seats, text));

    private void CloseDisaster(int tick)
    {
        var d = _disaster!;
        _disaster = null;
        var losses = d.Losses.Select(kv =>
        {
            var parts = new List<string>();
            if (kv.Value.Buildings.Count > 0) parts.Add($"{Plural(kv.Value.Buildings.Count, "bâtiment")} ({Names(kv.Value.Buildings)})");
            if (kv.Value.Units > 0) parts.Add(Plural(kv.Value.Units, "unité"));
            return $"J{kv.Key} perd {string.Join(" et ", parts)}";
        }).ToList();
        Add(d.Tick, "catastrophe", d.Losses.Keys.ToList(),
            $"Catastrophe : {d.Name}, {Report.Duration(tick - d.Tick)}{(losses.Count > 0 ? " ; " + string.Join(" ; ", losses) : ", sans perte")}");
    }

    /// <summary>Whose base a point of a map is in: the owner of the nearest building within reach, or -1.</summary>
    private int BaseNear(int theatre, int x, int y)
    {
        int best = -1, bestDistance = BaseReachTiles + 1;
        foreach (var b in _buildings)
        {
            if (b.Theatre != theatre) continue;
            int d = System.Math.Max(System.Math.Abs(b.X - x), System.Math.Abs(b.Y - y));
            if (d < bestDistance) { bestDistance = d; best = b.Owner; }
        }
        return best;
    }

    private string Place(int theatre, int baseOwner)
    {
        string where = theatre >= 0 && theatre < _sim.Theatres.Count ? _sim.Theatres[theatre].Def.Where : "";
        return baseOwner >= 0 ? $"dans la base de J{baseOwner} ({where})" : $"hors des bases ({where})";
    }

    /// <summary>Every moment, fights and lost buildings included, in time order.</summary>
    public IReadOnlyList<GameEvent> Events()
    {
        var all = new List<GameEvent>(_events);
        all.AddRange(Fights());
        all.AddRange(LostBuildings());
        return all.OrderBy(e => e.Tick).ThenBy(e => e.Kind, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Deaths close in time and place make one fight; a fight is told when it killed 8 units or more, or 4 workers (a raid).
    /// </summary>
    private IEnumerable<GameEvent> Fights()
    {
        var open = new List<List<Death>>();
        var done = new List<List<Death>>();
        foreach (var d in _deaths)
        {
            for (int i = open.Count - 1; i >= 0; i--)
                if (d.Tick - open[i][^1].Tick > FightGapTicks) { done.Add(open[i]); open.RemoveAt(i); }
            var fight = open.FirstOrDefault(f => f[0].Theatre == d.Theatre && Near(f, d));
            if (fight != null) fight.Add(d); else open.Add([d]);
        }
        done.AddRange(open);
        foreach (var f in done.OrderBy(f => f[0].Tick))
        {
            int workers = f.Count(d => d.Worker);
            if (f.Count < 8 && workers < 4) continue;
            var seats = f.Select(d => d.Owner).Distinct().OrderBy(x => x).ToList();
            var losses = seats.Select(s =>
            {
                var mine = f.Where(d => d.Owner == s).ToList();
                int w = mine.Count(d => d.Worker);
                return $"J{s} perd {Plural(mine.Count, "unité")}{(w > 0 ? $" dont {Plural(w, "ouvrier")}" : "")} (valeur {Report.Number(mine.Sum(d => d.Value))})";
            });
            // The base most of the deaths fell in, if at least a third of them fell in one.
            var inBase = f.Where(d => d.Base >= 0).GroupBy(d => d.Base).OrderByDescending(g => g.Count()).FirstOrDefault();
            int baseOwner = inBase != null && inBase.Count() * 3 >= f.Count ? inBase.Key : -1;
            string what = f.Count < 8 ? "Raid sur des ouvriers" : f[^1].Tick - f[0].Tick > LongFightTicks ? "Combats continus" : "Bataille";
            yield return new GameEvent(f[0].Tick, "bataille", seats,
                $"{what} {Place(f[0].Theatre, baseOwner)}, de {Report.Clock(f[0].Tick)} à {Report.Clock(f[^1].Tick)} : {string.Join(" ; ", losses)}");
        }
    }

    private static bool Near(List<Death> fight, Death d)
    {
        double x = fight.Average(f => f.X), y = fight.Average(f => f.Y);
        return System.Math.Abs(x - d.X) <= FightReachTiles && System.Math.Abs(y - d.Y) <= FightReachTiles;
    }

    /// <summary>Buildings lost in fights, one line per player and minute (those of disasters are told with the disaster).</summary>
    private IEnumerable<GameEvent> LostBuildings()
    {
        foreach (var group in _buildingsLost.GroupBy(b => (b.Owner, Minute: b.Tick / TicksPerMinute)))
        {
            var list = group.ToList();
            yield return new GameEvent(list[0].Tick, "batiment_perdu", [group.Key.Owner],
                $"J{group.Key.Owner} perd {Plural(list.Count, "bâtiment")} : {Names(list.Select(b => b.Name))}");
        }
    }

    private static string Names(IEnumerable<string> names) =>
        string.Join(", ", names.GroupBy(n => n).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key));

    private static string Plural(int n, string word) => $"{n} {word}{(n > 1 ? "s" : "")}";
}
