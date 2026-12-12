using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The construction victories of the galaxy (design-age4-galactique.md, sections 6 and 10). The Type III needs no module of
/// its own: <see cref="GalaxyModule"/> takes stars up to the bot's share of the threshold, and the simulation counts down once
/// the team holds it. The Transcendance is laid here: the Cerveau en couches in the disk of a held star out of the start zone,
/// as soon as the simulation allows it (<see cref="Simulation.LayeredBrainBlocker"/>: three stars held), when the bot has the
/// economy and the Compute for it. A predator does not go for it (its Cohesion makes it the dearer Swallower path, design,
/// section 8): its way is the Type III and the conquest. Its price is saved for from then on, before the Earth and the
/// system spend (<see cref="GalaxyModule.SaveForGalaxy"/>). The fleet defends it and goes for the enemy's (GalaxyModule.Fleet.cs).
/// </summary>
internal sealed class GalaxyVictoryModule
{
    /// <summary>Share of the Cerveau's Compute the bot must hold before it saves for the rest: Compute it cannot make soon is no plan.</summary>
    private const double ComputeShareToSave = 0.6;

    /// <summary>The Cerveau's definition when the bot goes for it now, costs aside; null otherwise.</summary>
    public static BuildingDef? Wanted(BotContext c)
    {
        if (c.Stance == BotProfile.Predator || !c.Sim.Content.Buildings.Contains(GameContent.LayeredBrainKey)) return null;
        if (c.Sim.LayeredBrainBlocker(c.Player) != null) return null;
        int galaxy = c.Galaxy, at = c.Me.ArrivedAt(galaxy);
        if (at < 0 || (c.Sim.Tick - at) / (60 * Simulation.TicksPerSecond) < c.Profile.Galaxy.ExpandFromMinute) return null;
        var def = c.Sim.Content.Buildings[GameContent.LayeredBrainKey];
        return c.Sim.MeetsRequirements(c.Player, def) && HasSite(c, galaxy) ? def : null;
    }

    /// <summary>The Cerveau whose price the bot keeps aside, or null: wanted, and most of its Compute in stock.</summary>
    public static BuildingDef? Saving(BotContext c)
    {
        if (Wanted(c) is not { } def) return null;
        var cost = c.Sim.BuildingCost(c.Player, def);
        return c.Me.Compute >= Fix.FromInt((int)(cost.Compute * ComputeShareToSave)) ? def : null;
    }

    /// <summary>A star the bot's team holds out of every start zone: the only disks a Cerveau may stand in.</summary>
    private static bool HasSite(BotContext c, int galaxy)
    {
        var holders = c.Sim.StarHolders(galaxy);
        var stars = c.Sim.Theatres[galaxy].Stars;
        for (int s = 0; s < holders.Length; s++)
            if (holders[s] == c.Me.Team && stars[s].Seat < 0) return true;
        return false;
    }

    /// <summary>Lays the Cerveau once its price is in stock, in the held star out of the start zone nearest the home Citadel.</summary>
    public void Think(BotContext c, GalaxyModule galaxy, GalaxyProfile p)
    {
        if (Wanted(c) is not { } def || galaxy.Home() is not { } home) return;
        if (!c.Me.CanAfford(c.Sim.BuildingCost(c.Player, def))) return;
        var holders = c.Sim.StarHolders(c.Galaxy);
        var stars = c.Sim.Theatres[c.Galaxy].Stars;
        int best = -1;
        long bestD = long.MaxValue;
        for (int s = 0; s < holders.Length; s++)
        {
            if (holders[s] != c.Me.Team || stars[s].Seat >= 0) continue;
            long d = BotContext.Dist2(stars[s].Centre, home.Position);
            if (d < bestD) { bestD = d; best = s; }
        }
        if (best < 0 || galaxy.StarSpot(c, def, best, home.Position, avoidDanger: false) is not { } spot) return;
        if (galaxy.FreeReplicator(c, FixVec2.TileCenter(spot.X, spot.Y)) is not { } builder) return;
        // Its site is then staffed like any other of the galaxy (GalaxyModule.StaffSites).
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.X, spot.Y));
        c.Reserve(c.Sim.BuildingCost(c.Player, def));
    }
}
