using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The First Petal (plan-technique-age2.md, lot 6c), minimal: without it no bot match of age 2 could end but by
/// conquest. It waits for the Earth's age 2 economy (Nanofabrique for Advanced materials, Pas de tir for Orbital mass, both
/// chosen by <see cref="OrbitModule.EarthWish"/> and raised by the Earth's construction) and raises the Centre de données the Petal's Compute needs, sends every Cargo to the bot's L1 slot
/// once the price is in stock, and throws the fleet at an enemy Petal or keeps it around its own, whichever would win first. Called before <see cref="OrbitModule"/>, so
/// that the orders it gives are not taken back in the same think. Inert in a match without orbit.
/// In a match of age 3 the Petal opens the solar system instead of winning (plan-technique-age3.md, lot 4): the race
/// is the same, but a Petal that has done so (<see cref="PlayerState.PetalDone"/>) is neither guarded nor struck.
/// </summary>
internal sealed class PetalModule
{
    private readonly Placement _placement = new();
    private readonly List<Entity> _cargos = new();
    private readonly List<Entity> _fleet = new();

    /// <summary>What the Petal's price needs on the Earth, in the order it is waited for; only the last is raised here.</summary>
    private static readonly string[] Chain = [GameContent.NanofactoryKey, GameContent.LaunchPadKey, GameContent.DataCenterKey];

    /// <summary>
    /// The enemy Petal, raised or rising, that would win first, or null: the first target of a fleet. With several
    /// enemies, the first one in seat order could be a bare site while another counts down to its victory.
    /// </summary>
    public static Entity? EnemyPetal(BotContext c)
    {
        Entity? soonest = null;
        int best = int.MaxValue;
        foreach (var p in c.Sim.Players)
        {
            if (!c.Sim.AreEnemies(c.Player, p.Index) || p.PetalDone || c.Sim.FindPetal(p.Index) is not { } petal) continue;
            int ticks = TicksToWin(c, petal);
            if (ticks < best) { best = ticks; soonest = petal; }
        }
        return soonest;
    }

    public void Think(BotContext c)
    {
        int orbit = c.Sim.TheatreIndex(GameContent.OrbitTheatre);
        if (orbit < 0 || !c.Me.PlanetaryDone || !c.Me.InTheatre(orbit)) return;
        Refresh(c, orbit);
        StrikeEnemyPetal(c);
        if (c.Me.PetalDone || BuildChain(c)) return;
        RaisePetal(c);
    }

    private void Refresh(BotContext c, int orbit)
    {
        _cargos.Clear(); _fleet.Clear();
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Owner != c.Player || e.Theatre != orbit || e.Kind != EntityKind.Unit) continue;
            var def = c.Sim.UnitDef(e);
            if (def.CanBuild) _cargos.Add(e);
            else if (FleetMath.IsWarship(def)) _fleet.Add(e);
        }
    }

    /// <summary>
    /// The missing link of the chain, one at a time; true while one is still missing or rising. The Nanofabrique and the
    /// Pas de tir are the Earth's construction's (<see cref="OrbitModule.EarthWish"/>): raising them here too was a second
    /// copy of that rule, which gave no order of its own in 27 bot matches of ages 2 and 3 (same end hashes without it).
    /// </summary>
    private bool BuildChain(BotContext c)
    {
        foreach (var key in Chain)
        {
            if (c.CountBuildings(key, completeOnly: true) > 0) continue;
            if (key == GameContent.DataCenterKey && c.CountBuildings(key) == 0) BuildOnEarth(c, c.Sim.Content.Buildings[key]);
            return true;
        }
        return false;
    }

    private void BuildOnEarth(BotContext c, BuildingDef def)
    {
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!c.Sim.MeetsRequirements(c.Player, def) || !c.Me.CanAfford(cost) || !c.CanAfford(cost)) { c.Reserve(cost); return; }
        var spot = _placement.Find(c, def.Size, c.Hq!.Position, 4, 26, 1, avoidResources: true);
        if (spot == null) return;
        foreach (var w in c.Workers)
        {
            if (c.Busy.Contains(w.Id) || w.Order == OrderKind.Build || w.CarryAmount > Fix.FromInt(5)) continue;
            c.Issue(Command.Build(c.Player, [w.Id], def.Index, spot.Value.X, spot.Value.Y));
            c.Reserve(cost);
            return;
        }
    }

    /// <summary>Saves for the Petal, then sends every Cargo to the slot; an unfinished Petal gets its idle Cargos back.</summary>
    private void RaisePetal(BotContext c)
    {
        var def = c.Sim.Content.Buildings[GameContent.PetalKey];
        var petal = c.Sim.FindPetal(c.Player);
        if (petal != null)
        {
            if (!petal.IsComplete) SendIdle(c, petal);
            return;
        }
        var cost = c.Sim.BuildingCost(c.Player, def);
        // A guard fleet first (lot 7c): saved for from the start, the Petal left the orbit without a single ship, so
        // nothing could stop an enemy Petal nor guard this one.
        if (FleetMath.Value(c, _fleet) < c.Profile.Orbit.AttackValue / 2) return;
        c.Reserve(cost);
        if (c.Sim.PetalBlocker(c.Player) != null || !c.Me.CanAfford(cost) || _cargos.Count == 0) return;
        var site = c.Sim.PetalSite(c.Player)!.Value;
        c.Issue(Command.Build(c.Player, FleetMath.Ids(_cargos), def.Index, site.TileX, site.TileY));
    }

    private void SendIdle(BotContext c, Entity petal)
    {
        var idle = new List<Entity>();
        foreach (var u in _cargos)
            if (u.Order == OrderKind.Idle && !c.Busy.Contains(u.Id)) idle.Add(u);
        if (idle.Count > 0) c.Issue(Command.Interact(c.Player, FleetMath.Ids(idle), petal.Id));
    }

    /// <summary>
    /// An enemy Petal wins the match if it stands four minutes: the whole fleet goes for it, unless the bot's own
    /// Petal would finish first, in which case the fleet guards it. Two bots that both only attacked would trade
    /// Petals forever.
    /// </summary>
    private void StrikeEnemyPetal(BotContext c)
    {
        var target = EnemyPetal(c);
        var own = c.Me.PetalDone ? null : c.Sim.FindPetal(c.Player);
        if (target != null && (own == null || TicksToWin(c, target) <= TicksToWin(c, own))) { Send(c, target, attack: true); return; }
        if (own != null && target != null) Send(c, own, attack: false);
    }

    /// <summary>Ticks before this Petal wins: what is left to build (as if one Cargo worked on it), then its countdown.</summary>
    private static int TicksToWin(BotContext c, Entity petal)
    {
        var owner = c.Sim.Players[petal.Owner];
        if (owner.PetalActive) return c.Sim.PetalTicksRemaining(petal.Owner);
        return c.Sim.BuildingDef(petal).BuildTicks - petal.BuildProgress.ToIntFloor() + c.Sim.Content.PetalCountdownTicks;
    }

    private void Send(BotContext c, Entity petal, bool attack)
    {
        var ships = new List<Entity>();
        foreach (var u in _fleet)
        {
            if (c.Busy.Contains(u.Id)) continue;
            if (attack ? u.TargetId != petal.Id : !BotContext.Within(u.Position, petal.Position, 8)) ships.Add(u);
        }
        if (ships.Count == 0) return;
        c.Issue(attack ? Command.Interact(c.Player, FleetMath.Ids(ships), petal.Id) : Command.AttackMove(c.Player, FleetMath.Ids(ships), petal.Position));
    }
}
