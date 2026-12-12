using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The bot's AI programme (Simulation.ArtificialIntelligence.cs): a Centre de données once its economy stands (later and
/// fewer at the beginner levels), a pace that grows with the level, a slider that follows its ethics and its nation's place
/// in the AI race, and at the third level the choice its ethics dictates: the predator unbridles its AI, the virtuous one
/// aligns it, the balanced one follows its nation. The units it unlocks are trained by the army module like the others
/// (<see cref="CombatModel"/>), which also counters them.
/// </summary>
internal sealed class AiModule
{
    private readonly record struct Plan(int FromMinute, int MinWorkers, int DataCenters, int Pace);

    /// <summary>Paces are indexes in AiRules.PacesPerMinute (0, 30, 60, 120, 240 Compute a minute).</summary>
    private static Plan PlanOf(BotDifficulty level) => level switch
    {
        BotDifficulty.VeryEasy => new(18, 14, 1, 1),
        BotDifficulty.Easy => new(16, 16, 1, 2),
        BotDifficulty.Normal => new(13, 18, 1, 3),
        BotDifficulty.Hard => new(11, 18, 2, 3),
        _ => new(10, 18, 3, 4),
    };

    /// <summary>
    /// At age 2 and beyond the Compute pays the fleet and the wonders first (the Petal, the Torpilleurs): the programme
    /// takes the slowest pace, and only out of a stock above this.
    /// </summary>
    private const int SpaceReserve = 800;

    /// <summary>A Centre de données to raise on the Earth, or null: after the core buildings, once the economy stands.</summary>
    public static string? Wish(BotContext c)
    {
        var plan = PlanOf(c.Profile.Level);
        if (c.Minute < plan.FromMinute || c.Workers.Count < plan.MinWorkers) return null;
        if (c.CountBuildings("business", completeOnly: true) == 0 || c.CountBuildings("factory", completeOnly: true) == 0) return null;
        int wanted = plan.DataCenters;
        return c.CountBuildings(GameContent.DataCenterKey) < wanted ? GameContent.DataCenterKey : null;
    }

    public void Think(BotContext c)
    {
        if (c.CountBuildings(GameContent.DataCenterKey, completeOnly: true) == 0) return;
        SetPolicy(c);
        Choose(c);
    }

    private static void SetPolicy(BotContext c)
    {
        int pace = PlanOf(c.Profile.Level).Pace;
        if (c.Me.Age >= 2) pace = c.Me.Compute > Kardashev.Sim.Math.Fix.FromInt(SpaceReserve) ? 1 : 0;
        // Once the AI's units are open, at most half the Compute its Centres de données make: the rest pays the units.
        if (c.Me.AiLevel >= 2)
        {
            var paces = c.Sim.Content.Ai.PacesPerMinute;
            int made = c.CountBuildings(GameContent.DataCenterKey, completeOnly: true)
                       * c.Sim.Content.Buildings[GameContent.DataCenterKey].ProducesPerMinute.Compute;
            while (pace > 1 && paces[pace] * 2 > made) pace--;
        }
        int step = CapacityStep(c);
        if (pace != c.Me.AiPace || step != c.Me.AiCapacityStep) c.Issue(Command.SetAiPolicy(c.Player, pace, step));
    }

    /// <summary>The predator puts everything into capacity, the virtuous one half; a nation that leans to safety gives it a quarter more.</summary>
    private static int CapacityStep(BotContext c)
    {
        int step = c.Stance switch { BotProfile.Predator => 4, BotProfile.Virtuous => 2, _ => 3 };
        if (Nation(c) is { } n && n.AiAlignmentPercent > n.AiCapacityPercent && step > 2) step--;
        // Unbridled, the alignment is capped anyway: every Compute goes to capacity.
        if (c.Sim.AiChoiceOf(c.Player) == AiChoice.Unbridled) step = c.Sim.Content.Ai.CapacitySteps.Length - 1;
        return step;
    }

    private static void Choose(BotContext c)
    {
        var rules = c.Sim.Content.Ai;
        if (c.Me.AiLevel < rules.ChoiceLevel || c.Sim.AiChoiceOf(c.Player) != AiChoice.None) return;
        bool unbridled = c.Stance == BotProfile.Predator
                         || c.Stance == BotProfile.Balanced && Nation(c) is { } n && n.AiAlignmentPercent < 0;
        var tech = c.Sim.Content.Techs[unbridled ? rules.UnbridledTech : rules.AlignedTech];
        foreach (var b in c.Buildings)
        {
            if (c.Sim.BuildingDef(b).Key != GameContent.DataCenterKey || !b.IsComplete) continue;
            var cost = c.Sim.TechCost(c.Player, tech);
            if (!c.CanAfford(cost)) { c.Reserve(c.InStock(cost)); return; }
            if (c.Sim.ResearchBlocker(c.Player, b, tech) != null) continue;
            c.Issue(Command.Research(c.Player, b.Id, tech.Index));
            c.Reserve(cost);
            return;
        }
    }

    private static NationDef? Nation(BotContext c) =>
        c.Me.NationIndex >= 0 ? c.Sim.Content.Nations[c.Me.NationIndex] : null;
}
