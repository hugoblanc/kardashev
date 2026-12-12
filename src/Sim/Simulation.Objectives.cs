using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// A neutral objective of the Earth (M18) and who holds it. Not an entity: its place comes from the map generator, and only
/// this state changes. Taken by presence: once a second, if the armed units in its zone all belong to one team, that team's
/// count goes up; at <see cref="ObjectiveDef.CaptureSeconds"/> the objective is that team's, given to its player with the
/// most units there. Two teams in the zone freeze the count, an empty zone lets it fall back, the holder's team in the zone
/// undoes it.
/// </summary>
public sealed class Objective
{
    public int Index { get; }
    public ObjectiveKind Kind { get; }
    /// <summary>Centre tile of its zone.</summary>
    public int TileX { get; }
    public int TileY { get; }
    public FixVec2 Centre { get; }
    /// <summary>Player who holds it, -1 for no one. For a Depot, the player who searched it, and it stays empty.</summary>
    public int Holder { get; internal set; } = -1;
    /// <summary>Team whose units are taking it, -1 for none.</summary>
    public int CapturingTeam { get; internal set; } = -1;
    /// <summary>Seconds of capture done by <see cref="CapturingTeam"/>.</summary>
    public int Progress { get; internal set; }
    /// <summary>Units of two teams or more stood in the zone at the last count: the capture is frozen.</summary>
    public bool Contested { get; internal set; }
    /// <summary>A Depot searched: nothing more to take, for anyone.</summary>
    public bool Emptied { get; internal set; }

    internal Objective(int index, ObjectiveSite site)
    {
        Index = index;
        Kind = site.Kind;
        TileX = site.X;
        TileY = site.Y;
        Centre = FixVec2.TileCenter(site.X, site.Y);
    }
}

public sealed partial class Simulation
{
    /// <summary>The neutral objectives of the Earth, as the generator laid them; empty in a sandbox.</summary>
    public IReadOnlyList<Objective> Objectives => _objectives;
    private readonly List<Objective> _objectives = new();

    private void AddObjectives(IReadOnlyList<ObjectiveSite> sites)
    {
        foreach (var s in sites) _objectives.Add(new Objective(_objectives.Count, s));
    }

    public ObjectiveDef ObjectiveDef(Objective o) => Content.Objective(o.Kind);

    /// <summary>Whether this point of the Earth lies in the objective's zone.</summary>
    public bool InObjectiveZone(Objective o, FixVec2 p)
    {
        var r = Fix.FromInt(Content.ObjectiveZoneTiles) + Fix.Half;
        return FixVec2.DistanceSquared(p, o.Centre) <= r * r;
    }

    /// <summary>The objective whose zone holds this point of the Earth, or null.</summary>
    public Objective? ObjectiveAt(FixVec2 p)
    {
        foreach (var o in _objectives)
            if (InObjectiveZone(o, p)) return o;
        return null;
    }

    /// <summary>A unit that counts in a zone: armed, and neither a worker nor a medic.</summary>
    public bool TakesObjectives(Entity u)
    {
        var def = UnitDef(u);
        return u.Kind == EntityKind.Unit && def.Damage > 0 && !def.CanGather && !def.CanBuild;
    }

    /// <summary>No building stands in a zone: a wall of buildings would hold an objective without a fight.</summary>
    private bool ObjectivesAllow(Theatre t, BuildingDef def, int tileX, int tileY)
    {
        if (t.Index != Ground) return true;
        int r = Content.ObjectiveZoneTiles;
        foreach (var o in _objectives)
            for (int y = tileY; y < tileY + def.Size; y++)
                for (int x = tileX; x < tileX + def.Size; x++)
                    if ((x - o.TileX) * (x - o.TileX) + (y - o.TileY) * (y - o.TileY) <= r * r + r) return false;
        return true;
    }

    /// <summary>
    /// What the objectives held by this player's team show it: a disk of sight around each (wide for an Antenne relais).
    /// Read by the client's fog and by the bots' sight, like <see cref="ConstellationSectors"/>.
    /// </summary>
    public IReadOnlyList<(FixVec2 Centre, int Radius)> ObjectiveSight(int player)
    {
        var shown = new List<(FixVec2, int)>();
        foreach (var o in _objectives)
        {
            int sight = ObjectiveDef(o).SightTiles;
            if (o.Holder < 0 || o.Emptied || sight <= 0 || AreEnemies(player, o.Holder)) continue;
            shown.Add((o.Centre, sight));
        }
        return shown;
    }

    private int[] _zoneCounts = [];

    /// <summary>Once a second: count the armed units in each zone, move the captures on, then pay the holders.</summary>
    private void UpdateObjectives()
    {
        if (_objectives.Count == 0 || Tick % TicksPerSecond != 0) return;
        int players = _players.Count;
        if (_zoneCounts.Length != _objectives.Count * players) _zoneCounts = new int[_objectives.Count * players];
        System.Array.Clear(_zoneCounts);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || e.Theatre != Ground || e.Owner < 0 || _players[e.Owner].Defeated || !TakesObjectives(e)) continue;
            foreach (var o in _objectives)
                if (InObjectiveZone(o, e.Position)) _zoneCounts[o.Index * players + e.Owner]++;
        }
        foreach (var o in _objectives)
        {
            if (o.Holder >= 0 && _players[o.Holder].Defeated && !o.Emptied) o.Holder = -1;
            if (!o.Emptied) Count(o, players);
            if (o.Holder >= 0 && !o.Emptied && ObjectiveDef(o).MaterialsPerMinute > 0)
                _players[o.Holder].AddResource(ResourceKind.Materials, Fix.Ratio(ObjectiveDef(o).MaterialsPerMinute, 60));
        }
    }

    private void Count(Objective o, int players)
    {
        int team = -1;
        bool several = false;
        for (int p = 0; p < players; p++)
        {
            if (_zoneCounts[o.Index * players + p] == 0) continue;
            int t = _players[p].Team;
            if (team >= 0 && t != team) several = true;
            team = t;
        }
        o.Contested = several;
        if (several) return;
        bool holderTeam = team >= 0 && o.Holder >= 0 && _players[o.Holder].Team == team;
        if (team < 0 || holderTeam)
        {
            // Nobody there lets a capture fall back slowly; the holder's own units undo it.
            if (o.Progress > 0) o.Progress--;
            if (o.Progress == 0) o.CapturingTeam = -1;
            return;
        }
        if (o.CapturingTeam != team)
        {
            o.CapturingTeam = team;
            o.Progress = 0;
            if (o.Holder >= 0) _events.Add(new SimEvent(SimEventType.ObjectiveThreatened, 0, o.Holder, Tick, o.Index, Ground));
        }
        if (++o.Progress >= ObjectiveDef(o).CaptureSeconds) Capture(o, Taker(o, team, players));
    }

    /// <summary>The player of the team with the most units in the zone; the lowest seat on a tie.</summary>
    private int Taker(Objective o, int team, int players)
    {
        int best = -1;
        for (int p = 0; p < players; p++)
            if (_players[p].Team == team && (best < 0 || _zoneCounts[o.Index * players + p] > _zoneCounts[o.Index * players + best])) best = p;
        return best;
    }

    private void Capture(Objective o, int player)
    {
        int lost = o.Holder;
        o.Holder = player;
        o.CapturingTeam = -1;
        o.Progress = 0;
        var def = ObjectiveDef(o);
        if (def.Loot != Cost.None)
        {
            o.Emptied = true;
            _players[player].Refund(def.Loot);
        }
        _events.Add(new SimEvent(SimEventType.ObjectiveCaptured, 0, player, Tick, o.Index, Ground));
        if (lost >= 0) _events.Add(new SimEvent(SimEventType.ObjectiveLost, 0, lost, Tick, o.Index, Ground));
    }
}
