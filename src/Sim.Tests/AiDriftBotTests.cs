using System.Linq;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots and the drift (AiModule): unbridled with a gauge at 0 and Compute to spare, the hard levels never let their
/// AI break free, the Normal one turns to safety once the risk has grown, the very easy one never does.
/// </summary>
public class AiDriftBotTests
{
    /// <summary>Player 0, a bot of this level, unbridled at the third level with its gauge at 0, played that many minutes.</summary>
    private static (Simulation Sim, int StepWhenScared) Play(BotDifficulty level, int minutes)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 11, Players = [new PlayerSetup("france", 0), new PlayerSetup("china", 1)] });
        sim.Place(0, GameContent.DataCenterKey);
        sim.GrantTech(0, GameContent.UnbridledAiKey);
        var p = sim.Players[0];
        p.AiCapacity = Fix.FromInt(sim.Content.Ai.Levels[2].Threshold);
        p.AiLevel = 3;
        p.Compute = Fix.FromInt(4000);
        var bot = new SkirmishBot(0, level, 11) { Peaceful = true };
        int step = -1;
        for (int t = 0; t < minutes * 60 * Simulation.TicksPerSecond; t++)
        {
            sim.Step(bot.Think(sim).ToList());
            if (step < 0 && p.AiDriftRisk >= 4_500) step = p.AiCapacityStep;
        }
        return (sim, step);
    }

    [Theory]
    [InlineData(BotDifficulty.Hard)]
    [InlineData(BotDifficulty.Extreme)]
    public void The_hard_levels_never_let_their_ai_break_free(BotDifficulty level)
    {
        var (sim, _) = Play(level, 10);
        Assert.Equal(0, sim.Players[0].AiDrifts);
        Assert.True(sim.AiAlignment(0) >= sim.Content.Ai.DriftSafeAlignment || sim.AiDriftGainPerSecond(0) == 0, $"{sim.AiAlignment(0)}");
    }

    [Fact]
    public void Normal_turns_its_compute_to_safety_once_scared_and_very_easy_never()
    {
        var (_, normal) = Play(BotDifficulty.Normal, 4);
        Assert.Equal(0, normal);
        var (veryEasy, never) = Play(BotDifficulty.VeryEasy, 7);
        Assert.Equal(veryEasy.Content.Ai.CapacitySteps.Length - 1, never);
        Assert.True(veryEasy.Players[0].AiDrifts >= 1);
    }
}
