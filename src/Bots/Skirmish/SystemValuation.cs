using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What a technology, a decree option or a power plant is worth to the bot, read from the content
/// only (modifiers, costs, tags), so that new content is valued without touching the bot.
/// Values are in resources per minute (food + materials + credits); a choice pays when its value
/// per minute repays its cost within the level's horizon. Rough on purpose: the bot needs to rank
/// options, not to predict the economy.
/// </summary>
internal static class SystemValuation
{
    /// <summary>Minutes over which drifting modifiers (soil depletion, social strain) are averaged.</summary>
    public const int Horizon = 10;
    /// <summary>Resources gathered per worker and per minute, walking included (measured around 30).</summary>
    private const double PerWorker = 30;
    /// <summary>Spending of one production building per minute.</summary>
    private const double PerProductionBuilding = 40;

    /// <summary>The bot's economy at this think, the base every percentage applies to.</summary>
    public readonly record struct Economy(double Gather, double Farm, double Business, double Production, double Credits, double ArmyValue)
    {
        /// <summary>Everything a percentage of "the whole country" (cohesion bonus or malus) applies to.</summary>
        public double Total => Gather + Business + Production;
        /// <summary>Resources per minute the bot can spend, credits included.</summary>
        public double Income => Gather + Credits;
    }

    public static Economy Estimate(BotContext c)
    {
        int farmSlots = 0, production = 0;
        double business = 0, passive = 0;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete) continue;
            var def = c.Sim.BuildingDef(b);
            if (def.IsFarm) farmSlots += def.FarmWorkerSlots;
            if (def.Trains.Length > 0 && !def.IsHeadquarters && !Supplies.OnlySupplies(c.Sim, def)) production++;
            passive += def.CreditsPerSecond * 60;
            if (!def.IsHeadquarters) business += def.CreditsPerSecond * 60;
        }
        double army = 0;
        foreach (var u in c.Army) army += c.Value(u);
        int workers = c.Workers.Count;
        double credits = passive + c.Me.Modifier(Stat.CreditsCentiPerSecond) * 0.6;
        return new Economy(workers * PerWorker, System.Math.Min(farmSlots, workers / 2) * PerWorker, business,
                           production * PerProductionBuilding, credits, army);
    }

    /// <summary>Value of a cost: one point per unit of any stock.</summary>
    public static double Value(Cost cost) => BotContext.Value(cost);

    /// <summary>Average of a modifier over the horizon, drift included.</summary>
    public static double Average(Modifier m)
    {
        if (m.PerMinute == 0) return m.Value;
        double drift = m.PerMinute * Horizon / 2.0;
        drift = m.PerMinute < 0 ? System.Math.Max(drift, m.Cap) : System.Math.Min(drift, m.Cap);
        return m.Value + drift;
    }

    /// <summary>Value of a modifier as it stands now, for one already active since <paramref name="sinceTick"/>.</summary>
    public static int Current(BotContext c, Modifier m, int sinceTick)
    {
        int minutes = System.Math.Max(0, c.Sim.Tick - sinceTick) / (60 * Kardashev.Sim.Simulation.TicksPerSecond);
        int drift = m.PerMinute * minutes;
        drift = m.PerMinute < 0 ? System.Math.Max(drift, m.Cap) : System.Math.Min(drift, m.Cap);
        return m.Value + drift;
    }

    /// <summary>Value per minute of a set of modifiers, cohesion left aside (see <see cref="Cohesion"/>).</summary>
    public static double Modifiers(BotContext c, Modifier[] mods, Economy e)
    {
        double v = 0;
        EnergyPlanner.EnergyOutlook? energy = null; // computed once, only if a modifier needs it
        foreach (var m in mods)
            if (m.Stat != Stat.CohesionTarget) v += StatValue(c, m.Stat, Average(m), m.Building, e, energy ??= EnergyPlanner.Outlook(c));
        return v;
    }

    /// <summary>Cohesion points a set of modifiers adds to the target (averaged, or as it stands now).</summary>
    public static double CohesionPoints(Modifier[] mods, BotContext? now = null, int sinceTick = 0)
    {
        double v = 0;
        foreach (var m in mods)
            if (m.Stat == Stat.CohesionTarget) v += now == null ? Average(m) : Current(now, m, sinceTick);
        return v;
    }

    /// <summary>
    /// The cohesion target to plan with: today's, plus what is already on its way (technologies in
    /// research, whose effect only starts when they end) and minus the bills to come (the climate
    /// tiers not crossed yet, the genius' own cohesion effect before hosting it). Without it the bot
    /// starts several predatory upgrades at once, each judged on the same target, and falls into
    /// strikes.
    /// </summary>
    public static double PlanningTarget(BotContext c)
    {
        double target = c.Me.CohesionTarget.ToIntFloor();
        foreach (var b in c.Buildings)
            foreach (int t in b.ResearchQueue) target += CohesionPoints(c.Sim.Content.Techs[t].Modifiers);
        var tiers = c.Sim.Content.ClimateTiers;
        for (int t = c.Sim.ClimateTier; t < tiers.Count; t++) target += System.Math.Min(0, CohesionPoints(tiers[t].Modifiers));
        if (!c.Me.GeniusHosted && c.Sim.GeniusOf(c.Player) is { } genius) target += System.Math.Min(0, CohesionPoints(genius.Modifiers));
        return target;
    }

    /// <summary>
    /// Worth of a cohesion target, from the rules' thresholds: the bonus above, the malus, strikes,
    /// riots and the brain drain below. Each threshold counts over a band of ten points around it,
    /// so a target sitting on a threshold is worth half its effect and small changes do not flip
    /// a decision. Compare two targets to value a change.
    /// </summary>
    public static double Cohesion(BotContext c, double target, Economy e)
    {
        var r = c.Sim.Content.Rules;
        double t = System.Math.Clamp(target, 0, 100), country = e.Total, v = 0;
        // The predator shrugs off the bonus of a united country, not the bill of a divided one. The
        // bonus' army part is its home defense, which wins the battles fought at home: valued lower,
        // a balanced bot chose it or not by the nation's small differences, and one nation won 4 in 5.
        if (c.Stance != BotProfile.Predator) v += Above(t, r.CohesionBonusAbove) * (r.CohesionBonusPercent / 100.0 * country + e.ArmyValue / 10);
        v -= Below(t, r.CohesionMalusBelow) * r.CohesionMalusPercent / 100.0 * country;
        v -= System.Math.Max(0, r.StrikesBelow + Band / 2 - t) * r.StrikeChancePerPoint / 100.0 * country * 0.5;
        v -= Below(t, r.RiotsBelow) * (country + e.ArmyValue / 10);
        if (!c.Me.GeniusHosted && c.Sim.GeniusOf(c.Player) != null) v -= Below(t, r.GeniusBlockedBelowCohesion) * 0.3 * country;
        if (c.Stance == BotProfile.Virtuous) v += t * 0.5;
        return v;
    }

    private const double Band = 10;
    private static double Above(double t, int threshold) => System.Math.Clamp((t - threshold + Band / 2) / Band, 0, 1);
    private static double Below(double t, int threshold) => System.Math.Clamp((threshold + Band / 2 - t) / Band, 0, 1);

    /// <summary>
    /// The stance's view of an ethical tag: the virtuous never pick a predatory option and the
    /// predator never a virtuous one; each leans toward its own. Balanced only weighs the numbers.
    /// </summary>
    public static double Bias(BotContext c, EthicsTag tag, Economy e) => (c.Stance, tag) switch
    {
        (BotProfile.Virtuous, EthicsTag.Predatory) or (BotProfile.Predator, EthicsTag.Virtuous) => double.NegativeInfinity,
        (BotProfile.Virtuous, EthicsTag.Virtuous) or (BotProfile.Predator, EthicsTag.Predatory) => 0.15 * e.Total + 10,
        _ => 0,
    };

    private static double StatValue(BotContext c, Stat stat, double pct, string? building, Economy e, EnergyPlanner.EnergyOutlook energy)
    {
        double k = pct / 100;
        return stat switch
        {
            Stat.GatherRate => k * e.Gather,
            Stat.FarmYield => k * e.Farm,
            Stat.BusinessIncome => k * e.Business,
            Stat.CreditsCentiPerSecond => pct * 0.6,
            Stat.RenewableCost => -k * energy.RenewableSpend / Horizon,
            Stat.RenewableOutput => k * energy.RenewableMw * energy.MwValue,
            Stat.FossilOutput => k * energy.FossilMw * energy.MwValue,
            Stat.Emissions => -k * c.Me.EnergyFossil * EmissionWeight(c),
            Stat.UnitProductionSpeed => k * e.Production,
            Stat.ResearchSpeed => k * 10,
            Stat.BuildSpeed => k * 15,
            Stat.VehicleUpkeep => -k * VehicleUpkeep(c) * energy.MwValue,
            Stat.LaunchCost => -k * RemainingLaunchSpend(c) / Horizon,
            Stat.PlanetaryCost => c.PlanetaryPrep ? -k * Value(c.Sim.Content.Rules.TransitionCost) / Horizon : 0,
            Stat.ClimateFarmResilience => k * FarmPenaltyPercent(c) / 100.0 * e.Farm,
            Stat.HomeDefense => k * e.ArmyValue / 30,
            Stat.MaterialsGather => k * (e.Gather - e.Farm),
            Stat.FossilFuel => -k * FuelPerMinute(c),
            Stat.FusionOutput => k * c.Me.EnergyFusion * energy.MwValue,
            Stat.MilitaryProductionSpeed => k * e.Production,
            Stat.InfantryArmor => k * ArmyValue(c, ArmorClass.Infantry) / 30,
            Stat.VehicleArmor => k * ArmyValue(c, ArmorClass.Vehicle) / 30,
            // Scoped to a building type, in absolute units per building (the next one counted too):
            // MW, then population (a house slot is worth about 1 per minute).
            Stat.BuildingEnergy => pct * (c.CountBuildings(building ?? "") + 1) * energy.MwValue,
            Stat.BuildingPop => pct * (c.CountBuildings(building ?? "") + 1),
            // A lower price helps; a slower Helium-3 depletion helps every player alike, so it buys nothing over them.
            Stat.UnitCost or Stat.BuildingCost => -k * e.Gather * 0.2,
            Stat.Helium3Depletion => 0,
            // A stat added after this bot was written: assume a positive number helps a little.
            _ => k * e.Gather * 0.2,
        };
    }

    private static double EmissionWeight(BotContext c) => c.Stance switch
    {
        BotProfile.Virtuous => 1,
        BotProfile.Balanced => 0.2,
        _ => 0,
    };

    private static double FuelPerMinute(BotContext c)
    {
        double fuel = 0;
        // Only the fossil plants' fuel takes the fossil fuel upgrades (Simulation.UpdateBuildings).
        foreach (var b in c.Buildings)
            if (c.Sim.BuildingDef(b).Source == EnergySource.Fossil) fuel += c.Sim.BuildingDef(b).FuelCentiPerSecond * 0.6;
        return fuel;
    }

    private static double ArmyValue(BotContext c, ArmorClass armor)
    {
        double v = 0;
        foreach (var u in c.Army) if (c.Sim.UnitDef(u).Armor == armor) v += c.Value(u);
        return v;
    }

    private static double VehicleUpkeep(BotContext c)
    {
        double mw = 0;
        foreach (var u in c.Army) mw += c.Sim.UnitDef(u).EnergyUpkeep;
        return mw;
    }

    private static double RemainingLaunchSpend(BotContext c)
    {
        if (!c.PlanetaryPrep) return 0;
        int left = System.Math.Max(0, c.Sim.Content.Rules.RequiredLaunches - c.Me.Launches);
        foreach (var t in c.Sim.Content.Techs.All)
            if (t.IsLaunch) return left * Value(t.Cost);
        return 0;
    }

    /// <summary>Farm penalty of the climate tiers crossed, plus half of the next one when it is close.</summary>
    private static double FarmPenaltyPercent(BotContext c)
    {
        double penalty = 0;
        var tiers = c.Sim.Content.ClimateTiers;
        for (int t = 0; t < tiers.Count; t++)
        {
            if (t < c.Sim.ClimateTier) penalty += tiers[t].FarmPenalty;
            else if (t == c.Sim.ClimateTier) { penalty += tiers[t].FarmPenalty * 0.5; break; }
        }
        return penalty;
    }

    /// <summary>Value per minute of unlocking a building (the fusion plant), by what it brings.</summary>
    public static double Unlocks(BotContext c, TechDef tech)
    {
        double v = 0;
        foreach (var b in c.Sim.Content.Buildings.All)
        {
            if (b.RequiresTech != tech.Key || b.Age > BotContext.LastAge) continue;
            if (b.EnergyDelta > 0) v += EnergyPlanner.UnlockValue(c, b);
            else v += 20;
        }
        return v;
    }
}
