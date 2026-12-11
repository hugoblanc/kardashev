using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// How fast a building's queues advance: the step adds these to the progress each tick, and the screens read the same
/// numbers to say why a countdown runs slow (energy deficit, cohesion, modifiers). A strike or a riot stops the queue
/// before it gets here (<see cref="UpdateBuildings"/>).
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Research progress the building gains per tick: the research speed modifiers times its map's grid ratio.</summary>
    public Fix ResearchPace(Entity building)
    {
        var player = _players[building.Owner];
        return player.Scale(Stat.ResearchSpeed, player.EconomyIn(building.Theatre).EnergyRatio);
    }

    /// <summary>Production progress the building gains per tick on this unit: the production speed modifiers, the unit's own, times the grid ratio.</summary>
    public Fix ProductionPace(Entity building, UnitDef unit)
    {
        var player = _players[building.Owner];
        return player.Scale(Stat.UnitProductionSpeed, player.EconomyIn(building.Theatre).EnergyRatio) * ProductionPercent(player, BuildingDef(building), unit) / 100;
    }

    /// <summary>Percent of the unit's own production speed at this building (military upgrades, building upgrades), for the screens.</summary>
    public int UnitProductionPercent(int player, BuildingDef building, UnitDef unit) => ProductionPercent(_players[player], building, unit);
}
