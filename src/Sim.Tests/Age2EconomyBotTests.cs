using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The age 2 economy played by the bots themselves (lot 6a, then lot 7c): Nanofabriques and Pas de tir on the Earth,
/// Cargos on asteroids and the Moon, Frégates paid in Orbital mass and Advanced materials. The minute by minute table
/// is the balance check of the lot reports. The Étoile captive has no bot use: its flows are covered by Age2EconomyTests.
/// </summary>
public class Age2EconomyBotTests(ITestOutputHelper output)
{
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;

    private static int Count(Simulation sim, int player, string key) =>
        sim.Entities.Count(e => e.Alive && e.Owner == player && (e.Kind != EntityKind.Building || e.IsComplete)
                                && (e.Kind == EntityKind.Unit ? sim.UnitDef(e).Key : e.Kind == EntityKind.Building ? sim.BuildingDef(e).Key : "") == key);

    [Theory]
    [InlineData(1UL, BotLevel.Normal)]
    [InlineData(4UL, BotLevel.Hard)]
    public void The_bots_run_the_age_2_economy(ulong seed, BotLevel level)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        var bots = Enumerable.Range(0, 2).Select(p => BotFactory.CreateBot(level, p, BotProfile.Balanced, seed)).ToArray();
        var inv = CultureInfo.InvariantCulture;
        output.WriteLine("min joueur matériaux matav masse he3 nanofab pas-de-tir MW-terre thermique frégates climat");
        var commands = new List<Command>();
        int launchedPads = 0;
        var raised = new bool[2];
        bool captiveStar = false;
        var helium = new bool[2];
        int frigates = 0;
        for (int minute = 1; minute <= 15 && !sim.IsOver; minute++)
        {
            for (int t = 0; t < TicksPerMinute && !sim.IsOver; t++)
            {
                commands.Clear();
                foreach (var bot in bots) commands.AddRange(bot.Think(sim));
                sim.Step(commands);
            }
            frigates = System.Math.Max(frigates, Count(sim, 0, "frigate") + Count(sim, 1, "frigate"));
            foreach (var p in sim.Players)
            {
                launchedPads = System.Math.Max(launchedPads, Count(sim, p.Index, GameContent.LaunchPadKey));
                helium[p.Index] |= p.Helium3 > Fix.Zero;
                captiveStar |= Count(sim, p.Index, GameContent.CaptiveStarKey) > 0;
                raised[p.Index] |= Count(sim, p.Index, GameContent.NanofactoryKey) > 0 && Count(sim, p.Index, GameContent.LaunchPadKey) > 0;
                output.WriteLine(string.Create(inv, $"{minute,3} p{p.Index} {p.Materials.ToIntFloor(),6} {p.AdvancedMaterials.ToIntFloor(),5} {p.OrbitalMass.ToIntFloor(),5} {p.Helium3.ToIntFloor(),4} " +
                    $"{Count(sim, p.Index, GameContent.NanofactoryKey),2} {Count(sim, p.Index, GameContent.LaunchPadKey),2} {p.EconomyIn(Simulation.Ground).EnergyProduced,5} {sim.ThermalLoad(p.Index),3} {Count(sim, p.Index, "frigate"),3} {sim.ClimateDeg}"));
            }
        }

        // At some point: the other bot's army may raze them later.
        Assert.All(sim.Players, p => Assert.True(raised[p.Index], $"p{p.Index} raised its Nanofabrique and its Pas de tir"));
        // The energy planner of the age 1 would take the Étoile captive for a power plant and spend the fleet's materials on it.
        Assert.False(captiveStar, "no bot raises an Étoile captive");
        // Lot E2: the orbit's asteroids give its Orbital mass; one Pas de tir is enough while they last.
        Assert.True(launchedPads >= 1, "a bot raises its Pas de tir for the way back");
        Assert.All(sim.Players, p => Assert.True(helium[p.Index], $"p{p.Index} brings Helium-3 back from the Moon"));
        Assert.True(frigates >= 2, $"the orbit is fed: Frégates paid in Orbital mass and Advanced materials (peak {frigates})");
    }
}
