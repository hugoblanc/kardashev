using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The Great Beam (design-age3-stellaire.md, section 6.2), the wonder of age 3, on the model of <see cref="PetalModule"/>:
/// laid on the best free spot of the capture disk on the bot's side (<see cref="SolarModule.CaptureSpot"/>) as soon as the
/// simulation allows it (<see cref="Kardashev.Sim.Simulation.GreatBeamBlocker"/>: 20 Segments standing, the system held), its price (Arche or Conquest way, <see cref="Kardashev.Sim.Simulation.BuildingCost"/>)
/// saved for from then on before the orbit and the rest of the system (not the Earth's construction, which thinks
/// first); and an enemy one, rising or counting down, is the first target of the fleet (one that waits for its enemies,
/// lot 0, only once the fleet is ready to strike).
/// </summary>
internal sealed class GreatBeamModule
{
    /// <summary>
    /// The Grand Faisceau's definition when the bot may lay it now, costs aside; null otherwise. Never again once it opened
    /// the galaxy (age 4, lot 7a of plan-technique-age4.md): the simulation would let a felled one be raised anew, but it
    /// would never count down.
    /// </summary>
    public static BuildingDef? Wanted(BotContext c)
    {
        if (c.Me.GreatBeamDone || !c.Sim.Content.Buildings.Contains(GameContent.GreatBeamKey) || c.Sim.GreatBeamBlocker(c.Player) != null) return null;
        var def = c.Sim.Content.Buildings[GameContent.GreatBeamKey];
        return c.Sim.MeetsRequirements(c.Player, def) ? def : null;
    }

    /// <summary>Lays the Grand Faisceau once its price, kept aside since <see cref="SolarModule.SaveForSolar"/>, is in stock.</summary>
    public void Think(BotContext c, SolarModule solar, Entity? home)
    {
        if (Wanted(c) is not { } def || home is null) return;
        if (!c.Me.CanAfford(c.Sim.BuildingCost(c.Player, def))) return;
        if (solar.CaptureSpot(c, def, home.Position) is not { } spot) return;
        if (solar.FreeSwarm(c, FixVec2.TileCenter(spot.X, spot.Y)) is not { } builder) return;
        // Its site is then staffed like any other of the system (SolarModule.StaffSites).
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.X, spot.Y));
    }

    /// <summary>Time a fleet needs to cross the system to a Great Beam: within it, a waiting countdown is as good as running.</summary>
    private const int AlarmSeconds = 90;

    /// <summary>
    /// This player's complete Great Beam still waits more than <see cref="AlarmSeconds"/> for its enemies (lot 0 of
    /// plan-technique-age4.md), or the match has the galaxy, which its countdown opens instead of winning (lot 7a): no
    /// victory is near, so the bot keeps its usual priorities rather than throw its fleet at it.
    /// </summary>
    public static bool FarFromCountdown(BotContext c, int owner) =>
        c.Galaxy >= 0 || c.Sim.GreatBeamWaitLeft(owner) > AlarmSeconds * Kardashev.Sim.Simulation.TicksPerSecond;

    /// <summary>
    /// An enemy Great Beam among these enemy buildings of the system: near its countdown first, then complete and waiting,
    /// then rising; null when none. One that already opened the galaxy threatens nothing any more (lot 7a): it is left
    /// standing, or the fleet would throw itself at it as at a countdown.
    /// </summary>
    public static Entity? EnemyBeam(BotContext c, List<Entity> enemyBuildings)
    {
        Entity? waiting = null, rising = null;
        foreach (var b in enemyBuildings)
        {
            if (c.Sim.BuildingDef(b).Key != GameContent.GreatBeamKey || c.Sim.IsShielded(b) || c.Sim.Players[b.Owner].GreatBeamDone) continue;
            if (!b.IsComplete) rising ??= b;
            else if (FarFromCountdown(c, b.Owner)) waiting ??= b;
            else return b;
        }
        return waiting ?? rising;
    }
}
