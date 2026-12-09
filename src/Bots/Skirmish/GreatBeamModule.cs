using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The Great Beam (design-age3-stellaire.md, section 6.2), the wonder of age 3, on the model of <see cref="PetalModule"/>:
/// laid on the bot's own slot as soon as the simulation allows it (<see cref="Kardashev.Sim.Simulation.GreatBeamBlocker"/>:
/// 20 Segments standing, the system held, the slot free), its price (Arche or Conquest way, <see cref="Kardashev.Sim.Simulation.BuildingCost"/>)
/// saved for from then on; and an enemy one, rising or counting down, is the first target of the fleet.
/// </summary>
internal sealed class GreatBeamModule
{
    public void Think(BotContext c, SolarModule solar)
    {
        if (!c.Sim.Content.Buildings.Contains(GameContent.GreatBeamKey) || c.Sim.GreatBeamBlocker(c.Player) != null) return;
        var def = c.Sim.Content.Buildings[GameContent.GreatBeamKey];
        if (!c.Sim.MeetsRequirements(c.Player, def) || c.Sim.GreatBeamSite(c.Player) is not { } site) return;
        var cost = c.Sim.BuildingCost(c.Player, def);
        bool affordable = c.Me.CanAfford(cost) && c.CanAfford(cost);
        // Saved for from the 20th Segment: the fleet and the Substrats wait for the wonder.
        c.Reserve(cost);
        if (!affordable || solar.FreeSwarm(c, FixVec2.TileCenter(site.TileX, site.TileY)) is not { } builder) return;
        // Its site is then staffed like any other of the system (SolarModule.StaffSites).
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, site.TileX, site.TileY));
    }

    /// <summary>An enemy Great Beam among these enemy buildings of the system, counting down first, then rising; null when none.</summary>
    public static Entity? EnemyBeam(BotContext c, List<Entity> enemyBuildings)
    {
        Entity? rising = null;
        foreach (var b in enemyBuildings)
        {
            if (c.Sim.BuildingDef(b).Key != GameContent.GreatBeamKey || c.Sim.IsShielded(b)) continue;
            if (b.IsComplete) return b;
            rising ??= b;
        }
        return rising;
    }
}
