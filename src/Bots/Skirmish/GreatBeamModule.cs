using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The Great Beam (design-age3-stellaire.md, section 6.2), the wonder of age 3, on the model of <see cref="PetalModule"/>:
/// raised on the bot's own slot once 20 Segments stand, and the first target of the fleet when an enemy raises one.
/// Inert until lot 6c adds the building to the content: the key and the slots exist from lot 3, nothing else does. Lot 6c's
/// own rules (its blocker, the countdown, the price of each way) plug in at <see cref="Think"/>, which only checks the
/// Segments, the requirements and the price today.
/// </summary>
internal sealed class GreatBeamModule
{
    /// <summary>Segments the design asks standing before the site may be laid (section 6.2).</summary>
    public const int SegmentsNeeded = SolarMapGenerator.SegmentsPerSeat;

    public void Think(BotContext c, SolarModule solar)
    {
        if (!c.Sim.Content.Buildings.Contains(GameContent.GreatBeamKey)) return;
        var def = c.Sim.Content.Buildings[GameContent.GreatBeamKey];
        // Its site is staffed like any other of the system (SolarModule.StaffSites).
        if (solar.Count(c, GameContent.GreatBeamKey) > 0) return;
        if (solar.CompleteSegments < SegmentsNeeded || !c.Sim.MeetsRequirements(c.Player, def)) return;
        var cost = c.Sim.BuildingCost(c.Player, def);
        bool affordable = c.Me.CanAfford(cost) && c.CanAfford(cost);
        // Saved for from the 20th Segment: the fleet and the Substrats wait for the wonder.
        c.Reserve(cost);
        // One slot per seat: where the search starts does not matter.
        if (!affordable || solar.NearestFreeSite(c, SiteKind.GreatBeam, def, FixVec2.Zero) is not { } site) return;
        if (solar.FreeSwarm(c, FixVec2.TileCenter(site.TileX, site.TileY)) is not { } builder) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, site.TileX, site.TileY));
    }

    /// <summary>An enemy Great Beam, rising or counting down, among these enemy buildings of the system; null when none.</summary>
    public static Entity? EnemyBeam(BotContext c, List<Entity> enemyBuildings)
    {
        foreach (var b in enemyBuildings)
            if (c.Sim.BuildingDef(b).Key == GameContent.GreatBeamKey && !c.Sim.IsShielded(b)) return b;
        return null;
    }
}
