using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Age 1 systems for every stance and level: decrees, research, the genius, launches and the
/// Planetary project. Choices come from the content (<see cref="SystemValuation"/>), so new
/// technologies, decrees or plants are used without code changes. The stance filters by ethical
/// tag; the level sets when the bot starts, how often it reviews its decrees, how far ahead a
/// technology must pay back, and when it goes for the Planetary victory (<see cref="PlanetaryPlan"/>).
/// Runs before army production, so what it buys is not spent on units first.
/// Separately, every level but Easy sends its whole army at an enemy spaceport whose Planetary
/// project has started.
/// </summary>
internal sealed class SystemsModule
{
    private readonly PlanetaryPlan _plan = new();
    private int _lastDecreeReview = -1000;

    /// <summary>Updated by the bot before construction, which reads the plan's stage.</summary>
    public PlanetaryPlan Plan => _plan;

    public void Think(BotContext c)
    {
        if (c.Minute < c.Profile.SystemsFromMinute) return;
        var economy = SystemValuation.Estimate(c);
        if (c.Second - _lastDecreeReview >= c.Profile.SystemsReviewSeconds)
        {
            _lastDecreeReview = c.Second;
            ChooseDecrees(c, economy);
        }
        if (c.Sim.GeniusCanBeHosted(c.Player)) Buy(c, Command.HostGenius(c.Player), c.Sim.GeniusOf(c.Player)!.HostCost);
        // Once the gauge is full, the army must not spend the Credits the genius waits for.
        else if (GeniusWaitsForCredits(c)) c.Reserve(c.Sim.GeniusOf(c.Player)!.HostCost);
        if (c.PlanetaryPrep) AdvancePlanetary(c);
        ResearchBest(c, economy);
    }

    // Buildings ---------------------------------------------------------------------------------

    /// <summary>Next building toward the Planetary project: the spaceport, then power up to the requirement once committed.</summary>
    public static string? NextBuilding(BotContext c)
    {
        if (!c.PlanetaryPrep) return null;
        var rules = c.Sim.Content.Rules;
        if (c.CountBuildings(rules.SpaceportKey) == 0) return rules.SpaceportKey;
        if (c.PlanetaryCommitted && PlanetaryPlan.PlannedMw(c) < rules.RequiredMegawatts) return EnergyPlanner.PowerPlant(c);
        return null;
    }

    /// <summary>
    /// The enemy spaceport running a Planetary project, if any: it must fall before the project ends. The project is
    /// announced to all, its spaceport's place is not: one never seen sends the scout first.
    /// </summary>
    public static Entity? EnemyPlanetarySpaceport(BotContext c)
    {
        if (c.Profile.Level == BotDifficulty.VeryEasy) return null;
        foreach (var p in c.Sim.Players)
        {
            if (!p.PlanetaryActive || !c.Sim.AreEnemies(c.Player, p.Index)) continue;
            if (!c.Intel.Knows(p.PlanetarySpaceportId)) { c.Strategy.ScoutRequested = true; continue; }
            if (c.OnEarth(p.PlanetarySpaceportId) is { } port) return port;
        }
        return null;
    }

    // Decrees -----------------------------------------------------------------------------------

    /// <summary>
    /// Each decree takes the option worth most: its modifiers, the cohesion it leads to (bonus,
    /// malus, strikes, riots, brain drain), and the stance. A change must beat the current option
    /// by a margin, so the bot does not flip-flop on noise.
    /// </summary>
    private static void ChooseDecrees(BotContext c, SystemValuation.Economy e)
    {
        double target = SystemValuation.PlanningTarget(c);
        int bestDecree = -1, bestOption = 0;
        double bestGain = 0;
        foreach (var decree in c.Sim.Content.Decrees.All)
        {
            if (c.Sim.DecreeCooldownRemaining(c.Player, decree.Index) > 0) continue;
            int current = c.Me.DecreeOption(decree.Index);
            var active = decree.Options[current];
            // The option in force keeps its drift so far; another one would start fresh and drift over the horizon.
            double activePoints = SystemValuation.CohesionPoints(active.Modifiers, c, c.Me.DecreeChangedTick(decree.Index));
            double baseTarget = target - activePoints;
            double currentScore = OptionScore(c, active, target, e) + 0.05 * e.Total + 5;
            for (int o = 0; o < decree.Options.Length; o++)
            {
                if (o == current) continue;
                var option = decree.Options[o];
                double gain = OptionScore(c, option, baseTarget + SystemValuation.CohesionPoints(option.Modifiers), e) - currentScore;
                if (gain > bestGain) { bestGain = gain; bestDecree = decree.Index; bestOption = o; }
            }
        }
        // One change per review: decrees interact through cohesion, so each change is judged on the last one's outcome.
        if (bestDecree >= 0) c.Issue(Command.SetDecree(c.Player, bestDecree, bestOption));
    }

    /// <summary>Worth of a decree option leading to <paramref name="target"/> cohesion; a forbidden tag is worth far less than anything allowed.</summary>
    private static double OptionScore(BotContext c, DecreeOption option, double target, SystemValuation.Economy e)
    {
        double bias = SystemValuation.Bias(c, option.Tag, e);
        return SystemValuation.Modifiers(c, option.Modifiers, e) + SystemValuation.Cohesion(c, target, e)
               + (double.IsNegativeInfinity(bias) ? -1e6 : bias);
    }

    // Research ----------------------------------------------------------------------------------

    /// <summary>
    /// The technology with the shortest payback among those the idle research buildings offer,
    /// if it pays back within the level's horizon and can start now. One purchase per think.
    /// </summary>
    private static void ResearchBest(BotContext c, SystemValuation.Economy e)
    {
        TechDef? best = null;
        Entity? where = null;
        double bestPayback = c.Profile.ResearchHorizonMinutes;
        double target = SystemValuation.PlanningTarget(c);
        double cohesionNow = SystemValuation.Cohesion(c, target, e);
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || b.ResearchQueue.Count > 0) continue;
            var key = c.Sim.BuildingDef(b).Key;
            foreach (var tech in c.Sim.Content.Techs.All)
            {
                // The army tiers have their own module (ArmyTierModule): a payback in resources per minute cannot value them.
                // The AI's choice is the AI module's (AiModule), read from the bot's ethics rather than a payback.
                if (tech.Building != key || tech.IsLaunch || tech.Tier > 0 || tech.RequiresAiLevel > 0 || tech.Age > BotContext.LastAge || tech.Key == c.Sim.Content.Rules.RequiredTech
                    || c.Me.HasTech(tech.Index) || QueuedAnywhere(c, tech.Index)
                    || System.Array.IndexOf(c.ForbiddenTechs, tech.Key) >= 0
                    // Giving up the genius and its income for materials now: only a predator makes that trade (brazil.md, section 6).
                    || tech.ExcludesGenius && (c.Stance != BotProfile.Predator || c.Me.GeniusHosted)) continue;
                double bias = SystemValuation.Bias(c, tech.Tag, e);
                if (double.IsNegativeInfinity(bias)) continue;
                // Never knowingly into the strikes: a bot left in peace (Normal's ramp, decision 123) piles up enough to buy
                // every predatory upgrade within a minute, and the climate bills to come then end below the threshold.
                double points = SystemValuation.CohesionPoints(tech.Modifiers);
                if (points < 0 && target + points < c.Sim.Content.Rules.StrikesBelow) continue;
                double value = SystemValuation.Modifiers(c, tech.Modifiers, e) + SystemValuation.Unlocks(c, tech) + bias
                               + SystemValuation.Cohesion(c, target + points, e) - cohesionNow;
                if (value <= 0) continue;
                double payback = SystemValuation.Value(c.Sim.TechCost(c.Player, tech)) / value;
                // Only what can start now: the bot cannot tell a missing prerequisite from a missing
                // price, so it never saves for a technology that may still be locked.
                if (payback >= bestPayback || !c.CanAfford(c.Sim.TechCost(c.Player, tech))
                    || c.Sim.ResearchBlocker(c.Player, b, tech) != null) continue;
                bestPayback = payback;
                best = tech;
                where = b;
            }
        }
        if (best == null) return;
        Buy(c, Command.Research(c.Player, where!.Id, best.Index), c.Sim.TechCost(c.Player, best));
    }

    private static bool QueuedAnywhere(BotContext c, int tech)
    {
        foreach (var b in c.Buildings) if (b.ResearchQueue.Contains(tech)) return true;
        return false;
    }

    // Planetary project -------------------------------------------------------------------------

    /// <summary>Research the required technology, launch satellites, then start the project, saving for each step once committed.</summary>
    private void AdvancePlanetary(BotContext c)
    {
        var rules = c.Sim.Content.Rules;
        if (c.Me.PlanetaryActive) return;
        var required = c.Sim.Content.Techs[rules.RequiredTech];
        if (!c.Me.HasTech(required.Index)) { Step(c, required); return; }
        if (PlanetaryPlan.LaunchTech(c) is { } launch && c.Me.Launches + QueuedLaunches(c) < rules.RequiredLaunches)
        {
            // Before committing, satellites only take what the army leaves unspent.
            if (c.PlanetaryCommitted || Floating(c, c.Sim.TechCost(c.Player, launch))) Step(c, launch);
            if (c.Me.Launches + QueuedLaunches(c) < rules.RequiredLaunches) return;
        }
        if (!c.PlanetaryCommitted && c.Sim.PlanetaryBlocker(c.Player) != null) return;
        if (PlanetaryPlan.PlannedMw(c) < rules.RequiredMegawatts || c.Me.Launches + QueuedLaunches(c) < rules.RequiredLaunches) return;
        var cost = c.Sim.PlanetaryCost(c.Player, c.Sim.PlanetaryPathFor(c.Player));
        if (c.Sim.PlanetaryBlocker(c.Player) == null && c.CanAfford(cost))
        {
            foreach (var b in c.Buildings)
                if (b.IsComplete && c.Sim.BuildingDef(b).Key == rules.SpaceportKey)
                {
                    Buy(c, Command.StartPlanetaryProject(c.Player, b.Id), cost);
                    return;
                }
        }
        else if (c.PlanetaryCommitted) c.Reserve(cost);
    }

    /// <summary>Queues one planetary step where it is researched; once committed, saves for it when short.</summary>
    private static void Step(BotContext c, TechDef tech)
    {
        var cost = c.Sim.TechCost(c.Player, tech);
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || c.Sim.BuildingDef(b).Key != tech.Building) continue;
            if (b.ResearchQueue.Contains(tech.Index) && !tech.Repeatable) return;
            if (b.ResearchQueue.Count > 0) continue;
            if (c.CanAfford(cost) && c.Sim.ResearchBlocker(c.Player, b, tech) == null) { Buy(c, Command.Research(c.Player, b.Id, tech.Index), cost); return; }
            if (c.PlanetaryCommitted) c.Reserve(cost);
            return;
        }
    }

    /// <summary>Enough banked to pay three times the cost: the army is not short of it.</summary>
    private static bool Floating(BotContext c, Cost cost) =>
        c.CanAfford(cost.Percent(300));

    private static int QueuedLaunches(BotContext c)
    {
        int n = 0;
        foreach (var b in c.Buildings)
            foreach (int t in b.ResearchQueue)
                if (c.Sim.Content.Techs[t].IsLaunch) n++;
        return n;
    }

    private static bool GeniusWaitsForCredits(BotContext c) =>
        c.Sim.GeniusOf(c.Player) != null && !c.Me.GeniusHosted && c.Sim.GeniusRefusedBy(c.Player) == null && c.Me.GeniusGauge >= Kardashev.Sim.Math.Fix.FromInt(c.Sim.Content.Rules.GeniusGaugeMax);

    /// <summary>Issues a purchase and keeps its cost away from the modules that run after this one.</summary>
    private static void Buy(BotContext c, Command command, Cost cost)
    {
        c.Issue(command);
        c.Reserve(cost);
    }
}
