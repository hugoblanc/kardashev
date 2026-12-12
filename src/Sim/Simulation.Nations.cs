using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim;

/// <summary>
/// The civilisations seen from the rules (GameContent.Nations.cs): what a building offers its owner, and why a unit may not
/// be trained yet. Screens, bots and the Train command all read these, so a unique unit needs no code of its own.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>The units this building offers its owner: the common ones, with its nation's versions and additions.</summary>
    public string[] Trains(Entity building)
    {
        var def = BuildingDef(building);
        if (building.Owner < 0) return def.Trains;
        var p = _players[building.Owner];
        return Content.TrainsFor(p.NationIndex, def, p.Age);
    }

    /// <summary>The unit a player trains for this common unit now: its nation's version when one replaces it.</summary>
    public string UnitFor(int player, string common) => Content.UnitFor(_players[player].NationIndex, common, _players[player].Age);

    /// <summary>Why this unit cannot be trained by this player now (another nation's, an age not reached, a return), or null.</summary>
    public string? TrainBlocker(int player, UnitDef unit)
    {
        var p = _players[player];
        if (!GameContent.ForNation(unit.Nation, p.Nation)) return "Réservée à une autre nation";
        if (unit.Age > p.Age) return AgeRequirement(unit.Age);
        if (unit.AiLevel > p.AiLevel) return AiLevelRequirement(unit.AiLevel);
        return DeliveryBlocker(player, unit);
    }
}
