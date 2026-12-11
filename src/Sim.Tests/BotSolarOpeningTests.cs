using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots in a match where the First Petal opened the real solar system (plan-technique-age3.md, lot 4); the system
/// itself is played by SolarModule (lot 7b, BotSolarTests). Their Earth lists sort workers from army by
/// <see cref="UnitDef.CanGather"/>: the Essaims of the system gather too, so the sort must stay on the Earth's map.
/// </summary>
public class BotSolarOpeningTests(ITestOutputHelper output)
{
    private static Simulation SystemStart(ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key });

    [Fact]
    public void The_earth_lists_of_a_bot_hold_no_swarm_cargo_nor_ship_of_another_map()
    {
        var sim = SystemStart();
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        // What would end up among the workers or the army if the sort read every map: Essaims and Cargos gather.
        Assert.Contains(sim.Entities, e => e.Theatre == solar && e.Kind == EntityKind.Unit && sim.UnitDef(e).CanGather);
        sim.SpawnUnit(sim.Content.Units.IndexOf(GameContent.CorvetteKey), 1, sim.Entities.First(e => e.Owner == 1 && e.Theatre == solar).Position, solar);

        var c = new BotContext();
        c.Refresh(sim, 0, new List<Command>());
        var lists = new[] { c.Workers, c.Army, c.Buildings, c.EnemyWorkers, c.EnemyArmy, c.Nodes };
        Assert.All(lists.SelectMany(l => l), e => Assert.Equal(Simulation.Ground, e.Theatre));
        Assert.All(c.EnemyBuildings, b => Assert.Equal(Simulation.Ground, sim.Get(b.Id)!.Theatre));
        Assert.All(c.TargetArmy, u => Assert.Equal(Simulation.Ground, sim.Get(u.Id)!.Theatre));
        bool Earth(Entity e, int owner, bool gathers) =>
            e.Alive && e.Owner == owner && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Unit && sim.UnitDef(e).CanGather == gathers;
        Assert.Equal(sim.Entities.Count(e => Earth(e, 0, true)), c.Workers.Count);
        Assert.Equal(sim.Entities.Count(e => Earth(e, 0, false)), c.Army.Count);
        // The enemy only as far as the bot sees it (Intel): never more than stands on the Earth.
        Assert.True(c.EnemyWorkers.Count <= sim.Entities.Count(e => Earth(e, 1, true)));
        Assert.True(c.EnemyArmy.Count <= sim.Entities.Count(e => Earth(e, 1, false)));
        Assert.NotEmpty(c.Workers);
    }

    /// <summary>
    /// The "systeme" start stands a done Petal on each L1 slot: it opened the system and wins nothing, so no fleet
    /// strikes it nor waits by it (PetalModule and OrbitModule.Fleet read PlayerState.PetalDone).
    /// </summary>
    [Theory]
    [InlineData(BotLevel.Normal)]
    [InlineData(BotLevel.Hard)]
    public void A_bot_neither_strikes_nor_guards_a_petal_that_opened_the_system(BotLevel level)
    {
        var sim = SystemStart();
        var petals = sim.Players.Select(p => sim.FindPetal(p.Index)!).ToList();
        var bots = new[] { BotFactory.CreateBot(level, 0), BotFactory.CreateBot(level, 1) };
        var commands = new List<Command>();
        int fleetOrders = 0;
        while (!sim.IsOver && sim.Tick < 6 * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                if (c.Units.Length > 0 && sim.Get(c.Units[0]) is { } u && u.Theatre == petals[0].Theatre && sim.UnitDef(u).Damage > 0) fleetOrders++;
                Assert.DoesNotContain(petals, p => c.TargetId == p.Id);
                // The scout's stop may pass near a Petal (lot E1): only an armed unit would strike or guard it.
                bool armed = c.Units.Length > 0 && sim.Get(c.Units[0]) is { } mover && sim.UnitDef(mover).Damage > 0;
                if (armed && c.Type is CommandType.Move or CommandType.AttackMove)
                    Assert.DoesNotContain(petals, p => Math.FixVec2.Distance(c.TargetPos, p.Position) < Math.Fix.FromInt(10));
            }
            sim.Step(commands);
        }
        output.WriteLine($"{level}: {fleetOrders} orders to orbital warships, tick {sim.Tick}");
        Assert.True(fleetOrders > 0, "the bots command a fleet in orbit");
    }

    /// <summary>The scripted reference bot keeps to the Earth and the orbit; the skirmish levels play the system (BotSolarTests).</summary>
    [Theory]
    [InlineData(BotLevel.Basic)]
    public void From_the_system_start_the_scripted_bot_orders_nothing_in_the_system(BotLevel level)
    {
        var sim = SystemStart();
        int solar = sim.TheatreIndex(GameContent.SolarTheatre), orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var bots = new[] { BotFactory.CreateBot(level, 0), BotFactory.CreateBot(level, 1) };
        var perTheatre = new int[3];
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < 5 * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                foreach (int id in c.Units)
                {
                    var e = sim.Get(id);
                    Assert.True(e != null, $"{level}: {c} at tick {sim.Tick} orders entity {id}, which does not exist");
                    Assert.True(e!.Theatre != solar, $"{level}: {c} at tick {sim.Tick} orders entity {id} in the system");
                    perTheatre[e.Theatre]++;
                }
                if (c.Type == CommandType.Interact)
                    Assert.True(sim.Get(c.TargetId) is { } t && t.Theatre != solar, $"{level}: {c} at tick {sim.Tick} targets entity {c.TargetId} in the system");
            }
            sim.Step(commands);
        }
        output.WriteLine($"{level}: ordered on the Earth {perTheatre[Simulation.Ground]}, in orbit {perTheatre[orbit]}, tick {sim.Tick}");
        Assert.True(perTheatre[Simulation.Ground] > 0, "the bots play their Earth");
        Assert.True(perTheatre[orbit] > 0, "the bots play their orbit");
    }
}
