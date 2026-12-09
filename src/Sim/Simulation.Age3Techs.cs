using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The rules the age 3 upgrades need beyond the stats of lot 6p (plan-technique-age3.md, lot 6c): the Light curtain's
/// shade on the other players, the gathering of one unit type and of Helium-3, and the production speed of one building
/// type. Each leaves a value untouched when no modifier is there, so ages 1 and 2 keep their exact numbers.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// <see cref="Stat.OthersFluxYield"/>: each player holding the system takes the strongest shade of the others still
    /// there (one Light curtain is enough, two do not darken twice). Runs once the totals of every player are summed.
    /// </summary>
    private void ApplyLightShade()
    {
        if (TheatreIndex(GameContent.SolarTheatre) < 0) return;
        foreach (var p in _players) p.ModifierTotals[(int)Stat.FluxYield] += LightShade(p.Index);
    }

    /// <summary>The strongest shade the other players in the system cast on this one, in percent (0 or negative).</summary>
    public int LightShade(int player)
    {
        int solar = TheatreIndex(GameContent.SolarTheatre), shade = 0;
        if (solar < 0) return 0;
        foreach (var other in _players)
            if (other.Index != player && !other.Defeated && other.InTheatre(solar))
                shade = System.Math.Min(shade, other.Modifier(Stat.OthersFluxYield));
        return shade;
    }

    /// <summary>The Forge's Fonderie (<see cref="Stat.GatherRate"/> scoped to a unit) and the Station's Helium-3 upgrades.</summary>
    internal Fix Age3GatherAmount(PlayerState p, UnitDef def, Entity source, Fix amount)
    {
        int unit = p.UnitModifier(def.Index, Stat.GatherRate);
        if (unit != 0) amount = amount * System.Math.Max(0, 100 + unit) / 100;
        int helium = p.Modifier(Stat.Helium3Gather);
        if (helium != 0 && source.Kind == EntityKind.ResourceNode && NodeDef(source).Gives == ResourceKind.Helium3)
            amount = amount * System.Math.Max(0, 100 + helium) / 100;
        return amount;
    }

    /// <summary>Production speed of one unit at one building: the military upgrades, then those of the building (Coques modulaires).</summary>
    internal static int ProductionPercent(PlayerState player, BuildingDef building, UnitDef unit) =>
        System.Math.Max(0, MilitaryPercent(player, unit) + player.BuildingModifier(building.Index, Stat.UnitProductionSpeed));
}
