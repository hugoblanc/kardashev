using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The road to the Planetary victory, in two stages. Preparation (spaceport, required research,
/// launches) starts at the level's minute and costs little. Commitment (power up to the
/// requirement, resources saved for each next step) is decided by level: Easy commits at a fixed
/// minute, Normal and Hard when the estimated time to the Planetary victory beats the estimated
/// time to a conquest. Every requirement is read from <see cref="SystemRules"/>.
/// </summary>
internal sealed class PlanetaryPlan
{
    private const int ReviewSeconds = 30;
    private const double ProjectShareOfIncome = 0.7;
    /// <summary>Minutes the developing strategy moves the preparation and the commitment forward.</summary>
    internal const int EagerMinutes = 3;

    private bool _committed;
    private int _lastReview = -1000;

    /// <summary>Last estimates, in minutes from now (for match summaries and tests).</summary>
    public double EtaPlanetary { get; private set; } = double.PositiveInfinity;
    public double EtaConquest { get; private set; } = double.PositiveInfinity;
    public bool Committed => _committed;

    public void Update(BotContext c)
    {
        var p = c.Profile;
        if (!c.Sim.Setup.PlanetaryVictory || c.Me.PlanetaryDone)
        {
            // Menu option: no Planetary victory in this match, so no spaceport or launches for it. Or the project is
            // done in a match beyond age 1: it opened the orbit and never runs again, so nothing is saved for it.
            c.PlanetaryCommitted = c.PlanetaryPrep = _committed = false;
            return;
        }
        bool hasGenius = c.Sim.GeniusOf(c.Player) != null;
        if (c.Me.PlanetaryActive) _committed = true;
        else if (c.Second - _lastReview >= ReviewSeconds)
        {
            _lastReview = c.Second;
            Review(c, hasGenius);
        }
        c.PlanetaryCommitted = _committed;
        // The spaceport is a big expense: a racing level only starts it when its army holds its own. The developing
        // strategy starts it sooner (<see cref="StrategyPlan.Eager"/>).
        int prep = p.PlanetaryPrepMinute + VictoryDelay(c) - (c.Strategy.Eager ? EagerMinutes : 0);
        c.PlanetaryPrep = _committed || hasGenius && c.Minute >= prep && c.Workers.Count * 10 >= p.MaxWorkers * 7
                          && (!p.PlanetaryRace || ArmyRatio(c) >= 0.9 || c.Minute >= prep + 6);
    }

    private void Review(BotContext c, bool hasGenius)
    {
        var p = c.Profile;
        int eager = c.Strategy.Eager ? EagerMinutes : 0;
        if (!hasGenius || p.PlanetaryCommitMinute < 0 || c.Minute < p.PlanetaryCommitMinute + VictoryDelay(c) - eager) { _committed = false; return; }
        bool was = c.PlanetaryCommitted;
        c.PlanetaryCommitted = true; // estimate the road as if committed: power planned up to the requirement
        EtaPlanetary = PlanetaryMinutes(c);
        c.PlanetaryCommitted = was;
        EtaConquest = ConquestMinutes(c);
        if (!p.PlanetaryRace) _committed = true;
        // Saving for the project slows the army down: only when the enemy army is not the stronger one.
        else if (!_committed) _committed = EtaPlanetary < EtaConquest && ArmyRatio(c) >= (eager > 0 ? 0.8 : 1);
        else if (EtaPlanetary > 2 * EtaConquest + 5 || ArmyRatio(c) < 0.6) _committed = false;
    }

    /// <summary>The level's delay when the project wins the match instead of opening the orbit.</summary>
    private static int VictoryDelay(BotContext c) =>
        c.Sim.Setup.MaxAge == Kardashev.Sim.MatchSetup.FirstAge ? c.Profile.PlanetaryVictoryDelayMinutes : 0;

    /// <summary>Our army strength over the targeted team's, headquarters left out (1 = even).</summary>
    private static double ArmyRatio(BotContext c)
    {
        var mine = CombatModel.Composition(c.Sim, c.Army);
        var theirs = CombatModel.Composition(c.Sim, c.TargetArmy);
        return (CombatModel.Strength(mine, theirs) + 100) / (CombatModel.Strength(theirs, mine) + 100);
    }

    // Estimates -------------------------------------------------------------------------------------

    /// <summary>Minutes to win by the project: the slowest of saving the money, the build chain and the genius, plus the countdown.</summary>
    public static double PlanetaryMinutes(BotContext c)
    {
        var r = c.Sim.Content.Rules;
        double materials = 0, credits = 0, chainTicks = 0;
        void Add(Cost cost, double times = 1) { materials += cost.Materials * times; credits += cost.Credits * times; }
        if (!c.Sim.HasCompletedBuilding(c.Player, r.SpaceportKey))
        {
            var port = c.Sim.Content.Buildings[r.SpaceportKey];
            Add(c.Sim.BuildingCost(c.Player, port));
            chainTicks += port.BuildTicks;
        }
        var required = c.Sim.Content.Techs[r.RequiredTech];
        if (!c.Me.HasTech(required.Index))
        {
            Add(c.Sim.TechCost(c.Player, required));
            chainTicks += required.ResearchTicks;
        }
        if (LaunchTech(c) is { } launch)
        {
            int left = System.Math.Max(0, r.RequiredLaunches - c.Me.Launches);
            Add(c.Sim.TechCost(c.Player, launch), left);
            chainTicks += left * launch.ResearchTicks;
        }
        var plants = MissingPlants(c);
        if (plants.Plants < 0) return double.PositiveInfinity;
        if (plants.Plants > 0)
        {
            Add(c.Sim.BuildingCost(c.Player, plants.Def!), plants.Plants);
            // Plants rise two at a time, alongside the research chain.
            chainTicks = System.Math.Max(chainTicks, plants.Def!.BuildTicks * System.Math.Ceiling(plants.Plants / 2.0));
        }
        Add(c.Sim.PlanetaryCost(c.Player, ExpectedPath(c)));

        // Each resource on its own: banked credits do not pay for missing materials.
        var e = SystemValuation.Estimate(c);
        double materialsIncome = System.Math.Max(20, (e.Gather - e.Farm) * ProjectShareOfIncome);
        double creditsIncome = System.Math.Max(20, e.Credits * ProjectShareOfIncome);
        double saving = System.Math.Max(
            System.Math.Max(0, materials - c.Me.Materials.ToIntFloor()) / materialsIncome,
            System.Math.Max(0, credits - c.Me.Credits.ToIntFloor()) / creditsIncome);
        double ticksPerMinute = 60.0 * Kardashev.Sim.Simulation.TicksPerSecond;
        double wait = System.Math.Max(saving, System.Math.Max(chainTicks / ticksPerMinute, GeniusMinutes(c)));
        return wait + r.PlanetaryTicks / ticksPerMinute;
    }

    /// <summary>
    /// Minutes to win by conquest, from the balance of armies (the enemy headquarters counts as an
    /// army) and of economies. A heuristic: a clear edge ends a match within minutes, an even
    /// match drags on, a weaker army with a weaker economy never wins by force.
    /// </summary>
    public static double ConquestMinutes(BotContext c)
    {
        if (!c.EnemyOnEarth) return 0;
        // Only the team we attack: in a free-for-all the sum of every enemy made conquest look endless.
        var mine = CombatModel.Composition(c.Sim, c.Army);
        var theirs = CombatModel.Composition(c.Sim, c.TargetArmy);
        double ratio = CombatModel.Strength(mine, theirs) / System.Math.Max(1, CombatModel.Strength(theirs, mine) + HqDefenseValue);
        double economy = (c.Workers.Count + 1.0) / (c.TargetWorkers + 1.0);
        return OneConquestMinutes(ratio, economy) * EnemyTeamsAlive(c);
    }

    /// <summary>Conquest means beating every enemy team, one after the other.</summary>
    private static int EnemyTeamsAlive(BotContext c)
    {
        int teams = 0;
        var players = c.Sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].Defeated || !c.Sim.AreEnemies(c.Player, i)) continue;
            bool counted = false;
            for (int j = 0; j < i; j++) counted |= !players[j].Defeated && players[j].Team == players[i].Team;
            if (!counted) teams++;
        }
        return System.Math.Max(1, teams);
    }

    private static double OneConquestMinutes(double ratio, double economy)
    {
        if (ratio >= 1.5) return 4;
        if (ratio >= 1) return 8;
        if (economy >= 1.15) return 14;
        return ratio >= 0.6 ? 25 : 45;
    }

    /// <summary>What a defended headquarters is worth in army value (5000 HP, a strong gun).</summary>
    private const double HqDefenseValue = 1500;

    private static double GeniusMinutes(BotContext c)
    {
        var r = c.Sim.Content.Rules;
        var genius = c.Sim.GeniusOf(c.Player);
        if (genius == null) return double.PositiveInfinity;
        if (c.Sim.GeniusRequirementMet(c.Player)) return 0;
        double left = r.GeniusGaugeMax - c.Me.GeniusGauge.ToIntFloor();
        bool fast = c.Sim.GeniusAccelerated(c.Player) || genius.Accelerator == GeniusCondition.HasSpaceport;
        double ticks = left * r.GeniusTicksPerPoint / (fast ? 2.0 : 1.0);
        double minutes = ticks / (60.0 * Kardashev.Sim.Simulation.TicksPerSecond);
        return c.Sim.GeniusBrainDrain(c.Player) ? minutes + 5 : minutes;
    }

    /// <summary>Plants still to build to reach the requirement, with the one the bot would build (-1 plants: none available).</summary>
    private static (BuildingDef? Def, int Plants) MissingPlants(BotContext c)
    {
        int missing = c.Sim.Content.Rules.RequiredMegawatts - PlannedMw(c);
        if (missing <= 0) return (null, 0);
        var plant = EnergyPlanner.PowerPlant(c);
        if (plant == null) return (null, -1);
        var def = c.Sim.Content.Buildings[plant];
        return (def, (missing + def.EnergyDelta - 1) / def.EnergyDelta);
    }

    /// <summary>MW produced once every plant standing or under construction works.</summary>
    public static int PlannedMw(BotContext c)
    {
        int mw = 0;
        foreach (var b in c.Buildings)
        {
            int delta = c.Sim.BuildingDef(b).EnergyDelta;
            if (delta > 0) mw += delta;
        }
        return System.Math.Max(mw, c.Me.EnergyProduced);
    }

    private static PlanetaryPath ExpectedPath(BotContext c)
    {
        var plant = EnergyPlanner.PowerPlant(c);
        bool clean = plant != null && c.Sim.Content.Buildings[plant].Source != EnergySource.Fossil;
        var r = c.Sim.Content.Rules;
        int dirtyAllowed = r.RequiredMegawatts * (100 - r.TransitionCleanPercent) / 100;
        return clean && c.Me.EnergyFossil <= dirtyAllowed ? PlanetaryPath.Transition : c.Sim.PlanetaryPathFor(c.Player);
    }

    public static TechDef? LaunchTech(BotContext c)
    {
        foreach (var t in c.Sim.Content.Techs.All)
            if (t.IsLaunch) return t;
        return null;
    }
}
