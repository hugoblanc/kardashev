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
    /// <summary>Two buildings of one owner this close belong to the same group (a base, or an outpost).</summary>
    private const int LinkTiles = 8;
    /// <summary>
    /// A point this close to a building of a base is in that base: the gathering lines around it included (the start kit
    /// puts ore and wood 9 to 17 tiles from the Centre, MapGenerator.StartKit.cs).
    /// </summary>
    private const int BaseReachTiles = 10;
    /// <summary>
    /// The reach of a barracks, a factory or a tower of a base: they stand on its front, often well ahead (replay
    /// partie-2026-12-14_18-17-08: a Base militaire chained to its base by mines, a fight 8 tiles beyond it was not in the base).
    /// </summary>
    private const int FrontReachTiles = 6;
    /// <summary>Out of every base, a point this close to a building out of every base is near that outpost, or to a neutral objective near it.</summary>
    private const int LandmarkReachTiles = 12;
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

    /// <summary>
    /// Where a point of a map is: in the base of <paramref name="Base"/>, or out of every base (-1) <paramref name="Near"/>
    /// something. <paramref name="Key"/> is the kind of place (a base, an objective, an outpost, open ground on one side),
    /// what the places of a fight are grouped by, whatever the words.
    /// </summary>
    private sealed record Spot(string Key, int Base, string Near);

    private sealed record Death(int Tick, int Theatre, int X, int Y, int Owner, int Value, bool Worker, Spot Spot);

    /// <summary>A building standing at the last second. InBase: linked to an anchor (headquarters, dock...) of its owner by a chain of its buildings.</summary>
    private sealed class Standing(int theatre, int x, int y, int owner, int def, bool anchor, bool front)
    {
        public int Theatre { get; } = theatre;
        public int X { get; } = x;
        public int Y { get; } = y;
        public int Owner { get; } = owner;
        public int Def { get; } = def;
        public bool Anchor { get; } = anchor;
        /// <summary>Trains soldiers or defends: a base reaches only <see cref="FrontReachTiles"/> beyond it.</summary>
        public bool Front { get; } = front;
        public bool InBase { get; set; }
    }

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
    private readonly List<Standing> _buildings = new();
    /// <summary>Whether <see cref="Standing.InBase"/> is still to be worked out for the buildings of the last second.</summary>
    private bool _basesDirty;
    /// <summary>Anchor building of each map (TheatreDef.AnchorBuilding), -1 when the content has none.</summary>
    private readonly int[] _anchorDefs;
    /// <summary>Players who sent Resign in the step being read: their defeat of this tick is an abandon.</summary>
    private readonly HashSet<int> _resigning = new();
    /// <summary>Players defeated in the step being read, and whether they resigned: how the match ended.</summary>
    private readonly List<(int Seat, bool Resigned)> _defeatedNow = new();
    /// <summary>Every player at the last second: what a player who resigns still had.</summary>
    private PlayerSample[] _lastRows = [];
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
        _anchorDefs = sim.Theatres.Select(t => sim.Content.Buildings.Contains(t.Def.AnchorBuilding) ? sim.Content.Buildings.IndexOf(t.Def.AnchorBuilding) : -1).ToArray();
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
        // A Resign kills everything the player had at once, through the same defeat as a lost last Centre
        // (Simulation.Commands.cs): only the command tells the two apart.
        foreach (var cmd in commands)
        {
            if (cmd.Type == CommandType.Delete) foreach (int id in cmd.Units) _deleted.Add(id);
            else if (cmd.Type == CommandType.Resign && Seat(cmd.Player)) _resigning.Add(cmd.Player);
        }
        LearnNewEntities();
        foreach (var ev in _sim.Events) Read(ev);
        _deleted.Clear();
        _resigning.Clear();
        _defeatedNow.Clear();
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
                // Driven out of a map, the player loses everything there through EntityDied (Simulation.Theatres.cs): not a fight.
                // A defeat (Simulation.Defeat) and so a resign emit no EntityDied at all.
                _wiped.Add((ev.B, ev.Tick));
                if (ev.C >= 0 && ev.C < _sim.Theatres.Count) Add(ev.Tick, "defaite", [ev.B], $"J{ev.B} perd sa dernière base {_sim.Theatres[ev.C].Def.Where} : tout ce qu'il y avait est détruit");
                break;
            case SimEventType.PlayerDefeated:
                if (!Seat(ev.B)) break;
                Totals[ev.B].DefeatedTick = ev.Tick;
                bool resigned = _resigning.Contains(ev.B);
                _defeatedNow.Add((ev.B, resigned));
                if (resigned) OnResign(ev.B, ev.Tick);
                else Add(ev.Tick, "defaite", [ev.B], $"J{ev.B} est vaincu");
                break;
            case SimEventType.MatchOver:
                EndTick = ev.Tick;
                HowWon = WonHow();
                Add(ev.Tick, "fin", [], ev.B < 0
                    ? "Fin de la partie : aucun vainqueur"
                    : $"Fin de la partie : victoire de l'équipe {ev.B} ({string.Join(", ", _sim.Players.Where(p => p.Team == ev.B).Select(p => $"J{p.Index}"))}){(HowWon.Length > 0 ? " " + HowWon : "")}");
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

    private void OnResign(int seat, int tick)
    {
        Totals[seat].ResignedTick = tick;
        // What it had at the last whole second (all is gone by now): it vanishes, and none of it is a loss in a fight.
        var left = seat < _lastRows.Length ? _lastRows[seat] : new PlayerSample();
        var parts = new List<string> { Plural(left.Workers, "ouvrier"), $"{Plural(left.Army, "unité")} d'armée" };
        if (left.OtherUnits > 0) parts.Add($"{Plural(left.OtherUnits, "autre unité")}");
        parts.Add(Plural(left.Buildings + left.Sites, "bâtiment"));
        Add(tick, "defaite", [seat], $"J{seat} abandonne la partie : ce qui lui restait disparaît d'un coup ({string.Join(", ", parts)} à la dernière seconde), ce ne sont pas des pertes au combat");
    }

    /// <summary>Tick of the end of the match (its MatchOver), -1 while it runs.</summary>
    public int EndTick { get; private set; } = -1;
    /// <summary>"par abandon de J1", "par conquête", "par le Projet planétaire"..., "" while it runs or without a winner.</summary>
    public string HowWon { get; private set; } = "";

    /// <summary>
    /// How the match just ended, read at its MatchOver: the abandon of the players whose defeat ended it when they all
    /// resigned (the same Defeat as a lost last Centre in the simulation: only the command tells them apart), else the kind of victory.
    /// </summary>
    private string WonHow()
    {
        if (_sim.WinningTeam < 0) return "";
        if (_sim.Victory == VictoryKind.Conquest && _defeatedNow.Count > 0 && _defeatedNow.All(d => d.Resigned))
            return $"par abandon de {string.Join(", ", _defeatedNow.Select(d => $"J{d.Seat}"))}";
        return _sim.Victory switch
        {
            VictoryKind.Conquest => "par conquête",
            VictoryKind.Planetary => "par le Projet planétaire",
            VictoryKind.Petal => "par le Premier Pétale",
            VictoryKind.GreatBeam => "par le Grand Faisceau",
            VictoryKind.TypeIII => "par les étoiles du bras galactique",
            VictoryKind.Transcendence => "par la transcendance",
            _ => "",
        };
    }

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
            Add(tick, "attaque", [attacker.Owner, target], $"Premier coup de J{attacker.Owner} contre J{target} : {_sim.UnitDef(attacker).Name}, {Place(attacker.Theatre, [SpotAt(attacker.Theatre, x, y)])}");
        if (kind == EntityKind.Building && _firstOnBuildings.Add((attacker.Owner, target)))
            Add(tick, "attaque", [attacker.Owner, target], $"Première attaque de J{attacker.Owner} sur un bâtiment de J{target}, {Place(attacker.Theatre, [SpotAt(attacker.Theatre, x, y)])}");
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
        _deaths.Add(new Death(tick, k.Theatre, k.X, k.Y, owner, Value(_sim.Content.Units[k.Def].Cost), _workerUnit[k.Def], SpotAt(k.Theatre, k.X, k.Y)));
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
        _basesDirty = true;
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
            _buildings.Add(new Standing(e.Theatre, e.Position.X.ToIntFloor(), e.Position.Y.ToIntFloor(), e.Owner, e.DefIndex,
                e.DefIndex == _anchorDefs[e.Theatre] || _sim.BuildingDef(e).IsHeadquarters, _armyProducer[e.DefIndex] || _defence[e.DefIndex]));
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
        _lastRows = rows;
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

    /// <summary>
    /// Where a point of a map is. In a base: within reach of a building linked to its owner's headquarters (or the anchor
    /// of that map) by a chain of buildings, so that a lone barracks or tower far ahead is an outpost, not a base. Out of
    /// every base: near the nearest outpost or neutral objective, else on the side of the nearest headquarters.
    /// </summary>
    private Spot SpotAt(int theatre, int x, int y)
    {
        if (_basesDirty) FindBases();
        Standing? inBase = null, outpost = null;
        int baseDistance = BaseReachTiles + 1, landmarkDistance = LandmarkReachTiles + 1;
        foreach (var b in _buildings)
        {
            if (b.Theatre != theatre) continue;
            int d = Chebyshev(b.X, b.Y, x, y);
            if (b.InBase) { if (d <= (b.Front ? FrontReachTiles : BaseReachTiles) && d < baseDistance) { baseDistance = d; inBase = b; } }
            else if (d < landmarkDistance) { landmarkDistance = d; outpost = b; }
        }
        if (inBase != null) return new Spot($"base {inBase.Owner}", inBase.Owner, "");
        Objective? objective = null;
        if (theatre == Simulation.Ground)
            foreach (var o in _sim.Objectives)
            {
                int d = Chebyshev(o.TileX, o.TileY, x, y);
                if (d < landmarkDistance) { landmarkDistance = d; objective = o; }
            }
        if (objective != null)
        {
            string where = Direction(theatre, objective.TileX, objective.TileY) is { Length: > 0 } d ? $"du {d}" : "du centre";
            return new Spot($"objectif {objective.Index}", -1, $"près de l'objectif {_sim.ObjectiveDef(objective).Name} {where}");
        }
        if (outpost != null) return new Spot($"avant-poste {outpost.Owner}", -1, $"près d'un avant-poste de J{outpost.Owner} ({_sim.Content.Buildings[outpost.Def].Name})");
        return Side(theatre, x, y);
    }

    /// <summary>Marks the buildings of the last second that belong to a base: a flood from every anchor over buildings of the same owner.</summary>
    private void FindBases()
    {
        _basesDirty = false;
        // Cells of LinkTiles: two linked buildings are in the same cell or in neighbouring ones.
        var cells = new Dictionary<(int Theatre, int Owner, int X, int Y), List<Standing>>();
        var queue = new Queue<Standing>();
        foreach (var b in _buildings)
        {
            var key = (b.Theatre, b.Owner, b.X / LinkTiles, b.Y / LinkTiles);
            if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<Standing>();
            list.Add(b);
            b.InBase = b.Anchor;
            if (b.Anchor) queue.Enqueue(b);
        }
        while (queue.Count > 0)
        {
            var b = queue.Dequeue();
            for (int cx = b.X / LinkTiles - 1; cx <= b.X / LinkTiles + 1; cx++)
            for (int cy = b.Y / LinkTiles - 1; cy <= b.Y / LinkTiles + 1; cy++)
            {
                if (!cells.TryGetValue((b.Theatre, b.Owner, cx, cy), out var list)) continue;
                foreach (var n in list)
                    if (!n.InBase && Chebyshev(n.X, n.Y, b.X, b.Y) <= LinkTiles) { n.InBase = true; queue.Enqueue(n); }
            }
        }
    }

    /// <summary>
    /// "au nord-est de la carte, plus près de la base de J1", or "..., à mi-chemin entre les bases de J0 et J1" when the
    /// two nearest headquarters are about as far.
    /// </summary>
    private Spot Side(int theatre, int x, int y)
    {
        string area = Direction(theatre, x, y) is { Length: > 0 } d ? $"au {d} de la carte" : "au centre de la carte";
        var nearest = _buildings.Where(b => b.Theatre == theatre && b.Anchor)
            .GroupBy(b => b.Owner).Select(g => (Owner: g.Key, Distance: g.Min(b => Chebyshev(b.X, b.Y, x, y))))
            .OrderBy(h => h.Distance).ThenBy(h => h.Owner).Take(2).ToList();
        if (nearest.Count == 0) return new Spot("terrain", -1, area);
        if (nearest.Count == 2 && nearest[0].Distance * 4 >= nearest[1].Distance * 3)
            return new Spot("terrain", -1, $"{area}, à mi-chemin entre les bases de J{System.Math.Min(nearest[0].Owner, nearest[1].Owner)} et J{System.Math.Max(nearest[0].Owner, nearest[1].Owner)}");
        return new Spot($"terrain {nearest[0].Owner}", -1, $"{area}, plus près de la base de J{nearest[0].Owner}");
    }

    /// <summary>
    /// Where a point lies from the centre of its map, as the minimap shows it (north at the top, y growing downward):
    /// "nord-ouest", "est"..., or "" near the middle (a tenth of the map around it).
    /// </summary>
    private string Direction(int theatre, int x, int y)
    {
        var map = _sim.Theatres[theatre].Map;
        int dx = 2 * x - map.Width, dy = 2 * y - map.Height;
        int size = System.Math.Max(map.Width, map.Height);
        if (System.Math.Abs(dx) * 100 < size * 20 && System.Math.Abs(dy) * 100 < size * 20) return "";
        string ns = 2 * System.Math.Abs(dy) >= System.Math.Abs(dx) ? (dy < 0 ? "nord" : "sud") : "";
        string ew = 2 * System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx < 0 ? "ouest" : "est") : "";
        return ns.Length > 0 && ew.Length > 0 ? $"{ns}-{ew}" : ns + ew;
    }

    private static int Chebyshev(int ax, int ay, int bx, int by) => System.Math.Max(System.Math.Abs(ax - bx), System.Math.Abs(ay - by));

    /// <summary>The places of one moment, in the order they came: "dans la base de J0 (sur Terre)", or "hors des bases, près de..., puis ... (sur Terre)".</summary>
    private string Place(int theatre, IReadOnlyList<Spot> spots)
    {
        string where = theatre >= 0 && theatre < _sim.Theatres.Count ? _sim.Theatres[theatre].Def.Where : "";
        string text = spots.All(s => s.Base < 0)
            ? "hors des bases, " + string.Join(", puis ", spots.Select(s => s.Near))
            : string.Join(", puis ", spots.Select(s => s.Base >= 0 ? $"dans la base de J{s.Base}" : $"hors des bases, {s.Near}"));
        return $"{text} ({where})";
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
            string what = f.Count < 8 ? "Raid sur des ouvriers" : f[^1].Tick - f[0].Tick > LongFightTicks ? "Combats continus" : "Bataille";
            yield return new GameEvent(f[0].Tick, "bataille", seats,
                $"{what} {Place(f[0].Theatre, Spots(f))}, de {Report.Clock(f[0].Tick)} à {Report.Clock(f[^1].Tick)} : {string.Join(" ; ", losses)}");
        }
    }

    /// <summary>
    /// Where a fight took place: each kind of place that saw a fifth of its deaths or more, in the order the fight reached
    /// it (a fight that moves is told as it moved), or else the one that saw the most; each told in its most frequent words.
    /// </summary>
    private static IReadOnlyList<Spot> Spots(List<Death> fight)
    {
        var places = fight.GroupBy(d => d.Spot.Key).Select(g => (
            Spot: g.GroupBy(d => d.Spot).OrderByDescending(w => w.Count()).ThenBy(w => w.Min(d => d.Tick)).First().Key,
            Count: g.Count(), First: g.Min(d => d.Tick))).ToList();
        var main = places.Where(p => p.Count * 5 >= fight.Count).OrderBy(p => p.First).Take(3).ToList();
        if (main.Count == 0) main = places.OrderByDescending(p => p.Count).ThenBy(p => p.First).Take(1).ToList();
        return main.Select(p => p.Spot).ToList();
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
