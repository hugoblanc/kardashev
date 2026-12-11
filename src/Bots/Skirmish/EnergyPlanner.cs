using Kardashev.Sim.Content;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Which power plant to build, read from the content: every building that produces MW is a
/// candidate, priced per MW with its fuel and build time, then filtered by the stance (the
/// virtuous burn fossil fuel only when no clean plant is available, the predator leans on it) and,
/// once the Planetary project is the goal, by the project's path (a clean grid makes it cheaper).
/// </summary>
internal static class EnergyPlanner
{
    /// <summary>Value of one minute of a construction site: a worker away from gathering, plus the delay.</summary>
    private const double SiteMinute = 60;

    /// <summary>
    /// The same once the Planetary project is the goal: the grid is the race, a minute late on it is a minute late on the
    /// project. Valued at 60, a cheaper renewable plant (China's genius) drew its bot into many slow sites and lost the
    /// mirror 7 times out of 10 (docs/design/civilisations/usa.md, section Équilibre).
    /// </summary>
    private const double RaceSiteMinute = 1000;

    /// <summary>What the next minutes look like for the grid, for valuing energy modifiers.</summary>
    public readonly record struct EnergyOutlook(double RenewableMw, double FossilMw, double MwValue, double RenewableSpend);

    public static EnergyOutlook Outlook(BotContext c)
    {
        double future = MwToBuild(c);
        var plant = PowerPlant(c);
        var source = plant == null ? EnergySource.Grid : c.Sim.Content.Buildings[plant].Source;
        double renewable = c.Me.EnergyRenewable + (source == EnergySource.Renewable ? future : 0);
        double fossil = c.Me.EnergyFossil + (source == EnergySource.Fossil ? future : 0);
        double spend = 0;
        if (source == EnergySource.Renewable && plant != null)
        {
            var def = c.Sim.Content.Buildings[plant];
            spend = SystemValuation.Value(def.Cost) * future / System.Math.Max(1, def.EnergyDelta);
        }
        return new EnergyOutlook(renewable, fossil, c.PlanetaryCommitted ? 1.5 : 0.5, spend);
    }

    /// <summary>MW the bot expects to add soon: up to the Planetary requirement once committed, else a few plants.</summary>
    public static double MwToBuild(BotContext c) =>
        c.PlanetaryCommitted ? System.Math.Max(0, c.Sim.Content.Rules.RequiredMegawatts - c.Me.EnergyProduced) : 40;

    /// <summary>Key of the power plant to build next, or null when the content has none available.</summary>
    public static string? PowerPlant(BotContext c)
    {
        string? best = null, bestClean = null;
        double bestScore = double.MaxValue, bestCleanScore = double.MaxValue;
        foreach (var def in c.Sim.Content.Buildings.All)
        {
            // An age 2 plant (the Étoile captive) is paid in Advanced materials and burns Helium-3: the orbit's
            // economy decides on it, not the age 1 grid planner, which would save Advanced materials the fleet needs.
            if (def.EnergyDelta <= 0 || def.IsHeadquarters || def.Age > 1 || !c.Sim.MeetsRequirements(c.Player, def)) continue;
            double score = CostPerMw(c, def) + PathPenalty(c, def);
            if (def.Source == EnergySource.Fossil && c.Stance == BotProfile.Predator) score *= 0.7;
            if (score < bestScore) { bestScore = score; best = def.Key; }
            if (def.Source != EnergySource.Fossil && score < bestCleanScore) { bestCleanScore = score; bestClean = def.Key; }
        }
        return c.Stance == BotProfile.Virtuous && bestClean != null ? bestClean : best;
    }

    /// <summary>Resources per effective MW: price, fuel over the horizon and construction time.</summary>
    public static double CostPerMw(BotContext c, BuildingDef def)
    {
        double mw = EffectiveMw(c, def);
        if (mw <= 0) return double.MaxValue;
        double fuel = def.FuelCentiPerSecond * 0.6 * SystemValuation.Horizon;
        // A nation that builds faster (BuildSpeed) spends less of its minutes on each site.
        double minutes = def.BuildTicks / (60.0 * Kardashev.Sim.Simulation.TicksPerSecond) * 100 / (100 + c.Me.Modifier(Stat.BuildSpeed));
        double time = minutes * (c.PlanetaryCommitted ? RaceSiteMinute : SiteMinute);
        return (SystemValuation.Value(c.Sim.BuildingCost(c.Player, def)) + fuel + time) / mw;
    }

    private static double EffectiveMw(BotContext c, BuildingDef def)
    {
        int pct = def.Source switch
        {
            EnergySource.Renewable => c.Me.Modifier(Stat.RenewableOutput),
            EnergySource.Fossil => c.Me.Modifier(Stat.FossilOutput),
            EnergySource.Fusion => c.Me.Modifier(Stat.FusionOutput),
            _ => 0,
        };
        return def.EnergyDelta * (100 + pct) / 100.0;
    }

    /// <summary>
    /// Once the Planetary project is the goal, a fossil plant costs the gap between the two paths
    /// whenever the clean path is still within reach.
    /// </summary>
    private static double PathPenalty(BotContext c, BuildingDef def)
    {
        if (!c.PlanetaryCommitted || def.Source != EnergySource.Fossil) return 0;
        var r = c.Sim.Content.Rules;
        int dirty = c.Me.EnergyFossil;
        int allowed = r.RequiredMegawatts * (100 - r.TransitionCleanPercent) / 100;
        if (dirty >= allowed) return 0;
        double gap = SystemValuation.Value(r.PowerCost) - SystemValuation.Value(r.TransitionCost);
        return gap / System.Math.Max(40, MwToBuild(c));
    }

    /// <summary>Value per minute of unlocking a plant: what it saves on the MW still to build, plus a clean grid when it counts.</summary>
    public static double UnlockValue(BotContext c, BuildingDef plant)
    {
        if (c.Stance == BotProfile.Virtuous && plant.Source == EnergySource.Fossil) return 0;
        var current = PowerPlant(c);
        double now = current == null ? 20 : CostPerMw(c, c.Sim.Content.Buildings[current]) + PathPenalty(c, c.Sim.Content.Buildings[current]);
        double saving = System.Math.Max(0, now - CostPerMw(c, plant) - PathPenalty(c, plant)) * MwToBuild(c);
        return saving / SystemValuation.Horizon;
    }
}
