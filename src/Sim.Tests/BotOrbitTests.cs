using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lots 4 and 7b of plan-technique-age2.md: once the Planetary project has opened the orbit, the bots play both
/// maps, and no order ever mixes them: all its units on one map, its target on that map, a site on the map of its
/// builder. Once their project is done they stop saving for it and go back to building and fighting.
/// </summary>
public class BotOrbitTests(ITestOutputHelper output)
{
    /// <summary>Easy plays past minute 24, when it would commit to a project that can no longer run.</summary>
    [Theory]
    [InlineData(BotLevel.VeryEasy, 26)]
    [InlineData(BotLevel.Normal, 6)]
    [InlineData(BotLevel.Hard, 6)]
    [InlineData(BotLevel.Basic, 6)]
    public void Bots_play_on_after_the_orbit_opens(BotLevel level, int minutes)
    {
        // The orbit is open from tick 0 for both: in a race, Normal and Hard strike each other's spaceport first.
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        IBot[] bots = [BotFactory.CreateBot(level, 0, seed: 3), BotFactory.CreateBot(level, 1, seed: 3)];
        int trainedAfter = 0, builtAfter = 0, orbitOrders = 0;
        int orbit = sim.TheatreIndex(Kardashev.Sim.Content.GameContent.OrbitTheatre);
        var army = new int[2];
        var commands = new List<Command>();
        while (sim.Tick < Minutes(minutes) && !sim.IsOver)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var cmd in commands)
            {
                var maps = cmd.Units.Select(id => sim.Get(id)).OfType<Entity>().Select(e => e.Theatre).Distinct().ToList();
                if (maps.Count == 0) continue;
                Assert.True(maps.Count == 1, $"{level}: {cmd.Type} gives an order on maps {string.Join(",", maps)}");
                if (maps[0] == orbit) orbitOrders++;
                if (cmd.Type == CommandType.Interact && sim.Get(cmd.TargetId) is { } target)
                    Assert.True(target.Theatre == maps[0], $"{level}: an order on map {maps[0]} targets #{target.Id} on map {target.Theatre}");
                if (cmd.Type == CommandType.Build)
                    Assert.Equal(sim.TheatreIndex(sim.Content.Buildings[cmd.DefIndex].Theatre), maps[0]);
                if (cmd.Type == CommandType.Train) trainedAfter++;
                if (cmd.Type == CommandType.Build) builtAfter++;
            }
            sim.Step(commands);
            for (int p = 0; p < 2; p++)
                army[p] = System.Math.Max(army[p], sim.Entities.Count(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Unit && sim.UnitDef(e).Damage > 0 && !sim.UnitDef(e).CanGather));
        }
        foreach (var bot in bots.OfType<SkirmishBot>()) output.WriteLine($"  bot {bot.Player}: {bot.Attacks} attacks, phase {bot.Phase}, {bot.PlanetaryStatus}");
        output.WriteLine($"{level}: {trainedAfter} trainings, {builtAfter} sites, {orbitOrders} orders in orbit, biggest armies {army[0]} and {army[1]}, over={sim.IsOver} at {sim.Tick / Simulation.TicksPerSecond} s");
        Assert.True(trainedAfter > 0 && builtAfter > 0, $"{level}: the bots stopped training or building");
        Assert.True(orbitOrders > 0, $"{level}: the bots never played the orbit");
        Assert.All(sim.Players, p => Assert.False(p.PlanetaryActive));
        // A done project is no goal any more: nothing is saved or built for it.
        foreach (var bot in bots.OfType<SkirmishBot>()) Assert.StartsWith("-", bot.PlanetaryStatus);
    }
}
