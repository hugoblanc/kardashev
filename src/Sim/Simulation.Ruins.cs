using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// A ruin of the galaxy and what each player does with it (lot 6a of plan-technique-age4.md; design-age4-galactique.md,
/// section 4.3). Not an entity: its place is a site of the map (<see cref="TheatreSite"/>), and only this state changes.
/// Per player, in player order: the tick its study stops paying (-1: never studied), the Replicator at work on it (0: none),
/// whether that work is a plunder, and the ticks of work done.
/// </summary>
public sealed class Ruin
{
    public int Index { get; }
    public int Theatre { get; }
    /// <summary>Its site as the map shows it now: in the galaxy, its seat is the player who came out at its exit, once drawn.</summary>
    public TheatreSite Site => _map.Sites[_site];
    private readonly World.Theatre _map;
    private readonly int _site;
    /// <summary>The middle of its footprint, where its Replicator walks.</summary>
    public FixVec2 Centre { get; }
    public bool Pillaged { get; internal set; }
    public int PillagedBy { get; internal set; } = -1;
    public int PillagedTick { get; internal set; } = -1;
    internal readonly int[] StudyEnds;
    internal readonly int[] Workers;
    internal readonly bool[] Plunders;
    internal readonly int[] WorkTicks;

    internal Ruin(int index, World.Theatre map, int site, int players)
    {
        Index = index;
        Theatre = map.Index;
        _map = map;
        _site = site;
        var place = map.Sites[site];
        var half = Fix.Ratio(place.Size, 2);
        Centre = new FixVec2(Fix.FromInt(place.TileX) + half, Fix.FromInt(place.TileY) + half);
        StudyEnds = new int[players];
        System.Array.Fill(StudyEnds, -1);
        Workers = new int[players];
        Plunders = new bool[players];
        WorkTicks = new int[players];
    }

    /// <summary>The tick this player's study stops paying, -1 when it never studied this ruin.</summary>
    public int StudyEndsTick(int player) => StudyEnds[player];
    /// <summary>The Replicator of this player at work on the ruin (walking there or working), 0 when none.</summary>
    public int WorkerOf(int player) => Workers[player];
    public bool IsPlundering(int player) => Plunders[player];
    public int WorkTicksDone(int player) => WorkTicks[player];
}

public sealed partial class Simulation
{
    /// <summary>The ruins of the galaxy, in the order of its sites; empty in a match without it.</summary>
    public IReadOnlyList<Ruin> Ruins => _ruins;
    private readonly List<Ruin> _ruins = new();

    private void AddRuins(Theatre theatre)
    {
        for (int i = 0; i < theatre.Sites.Count; i++)
            if (theatre.Sites[i].Kind == SiteKind.Ruin) _ruins.Add(new Ruin(_ruins.Count, theatre, i, _players.Count));
    }

    /// <summary>Why this player may not study (or plunder) this ruin, or null: read by the screens and by the command.</summary>
    public string? RuinBlocker(int player, int ruin, bool pillage)
    {
        if (ruin < 0 || ruin >= _ruins.Count) return "Aucune ruine";
        var r = _ruins[ruin];
        if (r.Pillaged) return "Ruine déjà pillée";
        if (!_players[player].InTheatre(r.Theatre)) return "Vous n'êtes pas dans le bras galactique";
        // The ruin of a seat's start zone is that seat's (design, section 2.2), by the rule that keeps its buildings out.
        if (_theatres[r.Theatre].InOtherStartZone(player, r.Site.TileX, r.Site.TileY, r.Site.Size)) return "Ruine réservée au joueur de cette zone de départ";
        // Study or plunder, not both (design, sections 4.3 and 8): plundering stays a weapon against the others' studies.
        if (r.StudyEnds[player] >= 0) return pillage ? "Vous avez étudié cette ruine : vous ne pouvez plus la piller" : "Ruine déjà étudiée";
        return null;
    }

    /// <summary>Whether this unit stands close enough to the ruin to work on it.</summary>
    public bool InRuinReach(Entity unit, Ruin ruin)
    {
        if (unit.Theatre != ruin.Theatre) return false;
        var reach = Fix.Ratio(ruin.Site.Size, 2) + Fix.FromInt(Content.RuinReachTiles);
        return FixVec2.DistanceSquared(unit.Position, ruin.Centre) <= reach * reach;
    }

    /// <summary>The standing ruin nearest to this unit within its reach, or null: the screens offer its two buttons.</summary>
    public Ruin? RuinAt(Entity unit)
    {
        Ruin? best = null;
        foreach (var r in _ruins)
            if (!r.Pillaged && InRuinReach(unit, r) && (best == null || FixVec2.DistanceSquared(unit.Position, r.Centre) < FixVec2.DistanceSquared(unit.Position, best.Centre)))
                best = r;
        return best;
    }

    /// <summary>
    /// The first own unit of the command that can build, on the ruin's map, walks there to study or plunder it; it gives up
    /// what it worked on before. A refused order (<see cref="RuinBlocker"/>) is ignored.
    /// </summary>
    private void ApplyRuinWork(Command cmd)
    {
        bool pillage = cmd.DefIndex == 1;
        if (cmd.DefIndex is not (0 or 1) || RuinBlocker(cmd.Player, cmd.TargetId, pillage) != null) return;
        var ruin = _ruins[cmd.TargetId];
        Entity? worker = null;
        foreach (var u in OwnUnits(cmd))
            if (u.Theatre == ruin.Theatre && UnitDef(u).CanBuild) { worker = u; break; }
        if (worker == null) return;
        foreach (var r in _ruins)
            for (int p = 0; p < _players.Count; p++)
                if (r.Workers[p] == worker.Id) Release(r, p);
        int player = cmd.Player;
        // Another Replicator of the player already on this ruin goes idle: one worker per player and ruin.
        Release(ruin, player);
        ruin.Workers[player] = worker.Id;
        ruin.Plunders[player] = pillage;
        ruin.WorkTicks[player] = 0;
        worker.PendingOrders.Clear();
        ResetOrder(worker);
        worker.Order = OrderKind.Ruin;
        worker.TargetPos = _theatres[ruin.Theatre].Clamp(ruin.Centre);
        RequestPath(worker, worker.TargetPos, 0);
    }

    /// <summary>Each tick, ruin by ruin then player by player: the studies pay, the work goes on.</summary>
    private void UpdateRuins()
    {
        if (_ruins.Count == 0) return;
        var perTick = PerTick(Content.RuinStudyPerMinute, Fix.One);
        foreach (var ruin in _ruins)
            for (int p = 0; p < _players.Count; p++)
            {
                if (!ruin.Pillaged && Tick < ruin.StudyEnds[p] && !_players[p].Defeated) _players[p].AddResource(ResourceKind.ExoticMatter, perTick);
                WorkOn(ruin, p);
            }
    }

    private void WorkOn(Ruin ruin, int player)
    {
        int id = ruin.Workers[player];
        if (id == 0) return;
        var u = Get(id);
        if (u == null || !u.Alive || ruin.Pillaged || !StillOnRuin(u, ruin))
        {
            ruin.Workers[player] = 0;
            ruin.WorkTicks[player] = 0;
            return;
        }
        if (!InRuinReach(u, ruin)) return;
        int need = (ruin.Plunders[player] ? Content.RuinPillageSeconds : Content.RuinStudySeconds) * TicksPerSecond;
        if (++ruin.WorkTicks[player] < need) return;
        Release(ruin, player);
        if (ruin.Plunders[player]) Plunder(ruin, player, u);
        else
        {
            ruin.StudyEnds[player] = Tick + Content.RuinStudyMinutes * TicksPerMinute;
            Emit(SimEventType.RuinStudied, u, player, ruin.Index);
        }
    }

    /// <summary>The worker still walks to the ruin or stands there: any other order the player gave it ends the work.</summary>
    private bool StillOnRuin(Entity u, Ruin ruin) => u.Order == OrderKind.Ruin && u.TargetPos == _theatres[ruin.Theatre].Clamp(ruin.Centre);

    /// <summary>The work of this player on the ruin ends; its Replicator, if still on it, goes idle where it stands.</summary>
    private void Release(Ruin ruin, int player)
    {
        if (Get(ruin.Workers[player]) is { } u && StillOnRuin(u, ruin)) ResetOrderKeepCargo(u);
        ruin.Workers[player] = 0;
        ruin.WorkTicks[player] = 0;
    }

    /// <summary>The haul at once, and the ruin gone for everyone: the studies stop paying and the other works end.</summary>
    private void Plunder(Ruin ruin, int player, Entity worker)
    {
        ruin.Pillaged = true;
        ruin.PillagedBy = player;
        ruin.PillagedTick = Tick;
        _players[player].AddResource(ResourceKind.ExoticMatter, Fix.FromInt(Content.RuinPillageAmount));
        Emit(SimEventType.RuinPillaged, worker, player, ruin.Index);
        for (int p = 0; p < _players.Count; p++)
        {
            bool working = ruin.Workers[p] != 0;
            Release(ruin, p);
            if (p != player && (working || Tick < ruin.StudyEnds[p])) _events.Add(new SimEvent(SimEventType.RuinPillaged, 0, p, Tick, ruin.Index, ruin.Theatre));
        }
    }

    /// <summary>Cohesion target: + while a study pays, - for the length of a study after a plunder.</summary>
    private void AddRuinModifiers(PlayerState p)
    {
        int points = 0, span = Content.RuinStudyMinutes * TicksPerMinute;
        foreach (var r in _ruins)
        {
            if (!r.Pillaged && Tick < r.StudyEnds[p.Index]) points += Content.RuinStudyCohesion;
            if (r.PillagedBy == p.Index && Tick < r.PillagedTick + span) points += Content.RuinPillageCohesion;
        }
        p.ModifierTotals[(int)Stat.CohesionTarget] += points;
    }
}
