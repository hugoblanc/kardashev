using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Entities;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Kept apart from MultiplayerTests: xUnit runs the tests of one class one after the other, and this
/// one and the four-bot match are the two longest of the suite.
/// </summary>
public class PlanetaryBotTests
{
    /// <summary>With the Planetary victory off, the bots spend nothing on it: no spaceport, no launch.</summary>
    [Fact]
    public void Bots_skip_a_disabled_planetary_victory()
    {
        Assert.True(Spaceports(planetary: true) > 0, "the bots build a spaceport when the Planetary victory is on");
        Assert.Equal(0, Spaceports(planetary: false));
    }

    private static int Spaceports(bool planetary)
    {
        var setup = MultiplayerTests.Setup([0, 1], seed: 4) with { PlanetaryVictory = planetary, Scenario = "militaire" };
        var sim = Simulation.Create(setup);
        // Peaceful: two Hard bots that rush can end the match by conquest before minute 12 (strategies drawn since
        // 2026-12-11); what is checked here is only whether they spend on the project.
        var bots = Enumerable.Range(0, 2).Select(p => (IBot)new SkirmishBot(p, BotDifficulty.Hard, setup.Seed) { Peaceful = true }).ToList();
        int spaceport = sim.Content.Buildings.IndexOf(sim.Content.Rules.SpaceportKey), seen = 0;
        // With the victory on, the first spaceport (about minute 12) settles it.
        for (int t = 0; t < Minutes(16) && !sim.IsOver && !(planetary && seen > 0); t++)
        {
            sim.Step(bots.SelectMany(b => b.Think(sim)).ToList());
            if (t % Seconds(10) == 0) seen = System.Math.Max(seen, sim.Entities.Count(e => e.Alive && e.Kind == EntityKind.Building && e.DefIndex == spaceport));
        }
        return seen;
    }
}
