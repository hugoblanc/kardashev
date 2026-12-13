using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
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
    /// <summary>Wait after no held star had room for the Cerveau, before the bot saves for it again.</summary>
    private const int NoSiteWaitTicks = 60 * Simulation.TicksPerSecond;

    private readonly List<int> _stars = new();
    private int _noSiteUntil;

    /// <summary>
    /// The Cerveau's definition when the bot goes for it now, costs aside; null otherwise. The cheap tests first: the
    /// simulation's own ones read every entity.
    /// </summary>
    public BuildingDef? Wanted(BotContext c, GalaxyModule galaxy)
    {
        if (c.Stance == BotProfile.Predator || c.Sim.Tick < _noSiteUntil || galaxy.Home() is not { } home) return null;
        if (!c.Sim.Content.Buildings.Contains(GameContent.LayeredBrainKey) || galaxy.MinutesIn(c) < c.Profile.Galaxy.ExpandFromMinute) return null;
        galaxy.BrainStars(c, home.Position, _stars);
        if (_stars.Count == 0) return null;
        var def = c.Sim.Content.Buildings[GameContent.LayeredBrainKey];
        return c.Sim.MeetsRequirements(c.Player, def) && c.Sim.LayeredBrainBlocker(c.Player) == null ? def : null;
    }

    /// <summary>Whether the bot keeps the Cerveau's price aside: most of its Compute is in stock.</summary>
    public static bool Saving(BotContext c, BuildingDef brain) =>
        c.Me.Compute >= Fix.FromInt((int)(c.Sim.BuildingCost(c.Player, brain).Compute * ComputeShareToSave));

    /// <summary>
    /// Lays the Cerveau once its price is in stock (saved for by <see cref="GalaxyModule.SaveForGalaxy"/>), in the nearest
    /// held star out of the start zones that has room; with none, the bot stops saving for it a while.
    /// </summary>
    public void Think(BotContext c, GalaxyModule galaxy, BuildingDef? def)
    {
        if (def == null || galaxy.Home() is not { } home || !c.Me.CanAfford(c.Sim.BuildingCost(c.Player, def))) return;
        foreach (int star in _stars)
        {
            if (galaxy.StarSpot(c, def, star, home.Position, avoidDanger: false) is not { } spot) continue;
            if (galaxy.FreeReplicator(c, FixVec2.TileCenter(spot.X, spot.Y)) is not { } builder) return;
            // Its site is then staffed like any other of the galaxy (GalaxyModule.StaffSites).
            c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.X, spot.Y));
            return;
        }
        _noSiteUntil = c.Sim.Tick + NoSiteWaitTicks;
    }
}
