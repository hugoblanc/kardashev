using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The Planetary project (passage to Kardashev type I): launched at the Spaceport, it ends after a countdown
/// during which every opponent is warned and can destroy the Spaceport to cancel it. It wins an age 1 match
/// and opens the orbit in a match that goes further.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// Kardashev index of a player: from its standing Swarm segments when it has one, otherwise from its producing MW
    /// (see <see cref="KardashevScale"/>). A single Segment outweighs every MW of the Earth and the orbit by eight
    /// orders of magnitude, so they are left out rather than summed (plan-technique-age3.md, section 3.4).
    /// </summary>
    public Fix KardashevIndex(int player)
    {
        int segments = CountCompleteBuildings(player, GameContent.SwarmSegmentKey);
        return segments > 0 ? KardashevScale.IndexOfSegments(segments) : KardashevScale.Index(_players[player].TotalEnergyProduced);
    }

    private int CountCompleteBuildings(int player, string key)
    {
        if (!Content.Buildings.Contains(key)) return 0;
        int def = Content.Buildings.IndexOf(key), n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def && e.IsComplete) n++;
        return n;
    }

    /// <summary>Transition when enough of the grid is clean (cheaper), otherwise Power.</summary>
    public PlanetaryPath PlanetaryPathFor(int player) =>
        _players[player].CleanEnergyPercent >= Content.Rules.TransitionCleanPercent ? PlanetaryPath.Transition : PlanetaryPath.Power;

    /// <summary>The first missing prerequisite in French, or null when the project can start (costs aside).</summary>
    public string? PlanetaryBlocker(int player)
    {
        var p = _players[player];
        var rules = Content.Rules;
        if (!Setup.PlanetaryVictory) return "Victoire planétaire désactivée pour cette partie";
        if (p.PlanetaryDone) return "Projet déjà achevé";
        if (p.PlanetaryActive) return "Projet déjà en cours";
        if (!HasCompletedBuilding(player, rules.SpaceportKey)) return "Centre spatial requis";
        if (!HasTech(player, rules.RequiredTech)) return "Lanceurs réutilisables requis";
        if (!p.GeniusHosted) return "Un génie doit être accueilli";
        if (p.Launches < rules.RequiredLaunches) return $"{rules.RequiredLaunches} lancements de satellites requis";
        if (p.TotalEnergyProduced < rules.RequiredMegawatts) return $"Indice Kardashev 0,80 requis ({rules.RequiredMegawatts} MW)";
        return null;
    }

    /// <summary>Progress of the player's project, 0 to 100.</summary>
    public int PlanetaryProgressPercent(int player) =>
        _players[player].PlanetaryTicksDone * 100 / Content.Rules.PlanetaryTicks;

    public int PlanetaryTicksRemaining(int player) =>
        _players[player].PlanetaryActive ? Content.Rules.PlanetaryTicks - _players[player].PlanetaryTicksDone : 0;

    private void ApplyStartPlanetary(Command cmd)
    {
        var spaceport = OwnBuilding(cmd);
        if (spaceport == null || !spaceport.IsComplete || BuildingDef(spaceport).Key != Content.Rules.SpaceportKey) return;
        if (PlanetaryBlocker(cmd.Player) != null) return;
        var p = _players[cmd.Player];
        var path = PlanetaryPathFor(cmd.Player);
        var cost = PlanetaryCost(cmd.Player, path);
        if (!p.CanAfford(cost))
        {
            Emit(SimEventType.NotEnoughResources, spaceport, cmd.Player);
            return;
        }
        p.Pay(cost);
        p.PlanetaryPath = path;
        p.PlanetarySpaceportId = spaceport.Id;
        p.PlanetaryTicksDone = 0;
        Emit(SimEventType.PlanetaryProjectStarted, spaceport, cmd.Player, (int)path);
    }

    private void UpdatePlanetary()
    {
        foreach (var p in _players)
        {
            if (!p.PlanetaryActive || IsOver) continue;
            var spaceport = Get(p.PlanetarySpaceportId);
            if (spaceport == null) { CancelPlanetary(p); continue; }
            if (spaceport.IsOnStrike(Tick)) continue;
            p.PlanetaryTicksDone++;
            if (p.PlanetaryTicksDone >= Content.Rules.PlanetaryTicks) CompletePlanetary(p);
        }
    }

    private void CancelPlanetary(PlayerState p)
    {
        _events.Add(new SimEvent(SimEventType.PlanetaryProjectCancelled, p.PlanetarySpaceportId, p.Index, Tick, 0, TheatreOfId(p.PlanetarySpaceportId)));
        p.PlanetaryPath = PlanetaryPath.None;
        p.PlanetarySpaceportId = 0;
        p.PlanetaryTicksDone = 0;
    }

    /// <summary>
    /// With <see cref="MatchSetup.MaxAge"/> 1 the project wins the match; beyond, it opens the orbit to the player
    /// (plan-technique-age2.md, section 3.8) and stays done.
    /// </summary>
    private void CompletePlanetary(PlayerState p)
    {
        _events.Add(new SimEvent(SimEventType.PlanetaryProjectCompleted, p.PlanetarySpaceportId, p.Index, Tick, 0, TheatreOfId(p.PlanetarySpaceportId)));
        if (Setup.MaxAge > MatchSetup.FirstAge)
        {
            p.PlanetaryDone = true;
            OpenTheatre(p, GameContent.OrbitTheatre, _events);
            return;
        }
        IsOver = true;
        WinningTeam = p.Team;
        Victory = VictoryKind.Planetary;
        _events.Add(new SimEvent(SimEventType.MatchOver, 0, p.Team, Tick));
    }
}
