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

    /// <summary>
    /// The upgrades of one stock's gathering, on every unit of it gathered: the Station's Helium-3 (as the Quotas of lot 6p),
    /// the Raffinerie's Exotic matter (age 4, lot 6e).
    /// </summary>
    private Fix StockGatherAmount(PlayerState p, Entity source, Fix amount)
    {
        if (source.Kind != EntityKind.ResourceNode) return amount;
        int percent = NodeDef(source).Gives switch
        {
            ResourceKind.Helium3 => p.Modifier(Stat.Helium3Gather),
            ResourceKind.ExoticMatter => p.Modifier(Stat.ExoticMatterGather),
            _ => 0,
        };
        return percent == 0 ? amount : amount * System.Math.Max(0, 100 + percent) / 100;
    }

    /// <summary>Production speed of one unit at one building: the military upgrades, then those of the building (Coques modulaires).</summary>
    internal static int ProductionPercent(PlayerState player, BuildingDef building, UnitDef unit) =>
        System.Math.Max(0, MilitaryPercent(player, unit) + player.BuildingModifier(building.Index, Stat.UnitProductionSpeed));
}
