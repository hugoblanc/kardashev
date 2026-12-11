using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots stay out of the solar system (plan-technique-age3.md, lot 7a): in a match with the Earth, the orbit and a
/// map of age 3, they neither order nor target anything on the age 3 map, and content of age 3 changes none of their
/// choices. Until the real solar system exists (lot 3), a test map of age 3 stands in for it, as in lot 1's hash test.
/// </summary>
public class BotAge3TheatreTests(ITestOutputHelper output)
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    /// <summary>Earth headquarters of the sandbox: player 0 at tile (2, 2), player 1 at (58, 58).</summary>
    private static readonly (int X, int Y)[] EarthHq = [(2, 2), (58, 58)];

    private static void EarthEconomy(Simulation sim)
    {
        foreach (var p in sim.Players)
        {
            p.Food = Fix.FromInt(3000); p.Materials = Fix.FromInt(3000); p.Credits = Fix.FromInt(3000);
            p.AdvancedMaterials = Fix.FromInt(2000); p.OrbitalMass = Fix.FromInt(2000);
        }
        for (int p = 0; p < 2; p++)
        {
            int sign = p == 0 ? 1 : -1;
            var (hx, hy) = (EarthHq[p].X + 2, EarthHq[p].Y + 2);
            Assert.NotNull(sim.SandboxSpawnNode("ore", hx + 8 * sign, hy));
            Assert.NotNull(sim.SandboxSpawnNode("forest", hx, hy + 8 * sign));
            for (int i = 0; i < 6; i++) sim.SandboxSpawnUnit("worker", p, At(hx + 4 * sign, hy + i * sign));
            int soldiers = p == 0 ? 40 : 4;
            for (int i = 0; i < soldiers; i++) sim.SandboxSpawnUnit(i % 4 == 3 ? "tank" : "infantry", p, At(hx + 6 * sign + i % 6 * sign, hy + 6 * sign + i / 6 * sign));
        }
    }

    /// <summary>
    /// The Earth with a working economy, the real orbit opened to both players, and a map of age 3 that both hold
    /// (a Dock, its anchor, for each), full of what the bots know: Cargos, warships, workers and soldiers of their own,
    /// the enemy's in the opposite corner, an enemy headquarters, orbit and Earth resources. An order there can only come
    /// from reading it. Nothing there is within reach of an enemy: a fight would draw on the simulation's random numbers
    /// and change the other maps, which the test without these entities compares against.
    /// </summary>
    private static (Simulation Sim, int Orbit, int Solar) Setup(bool populateSolar = true)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        EarthEconomy(sim);
        int orbit = sim.SandboxAddOrbit(cargos: 3);
        foreach (var p in sim.Players) sim.SandboxCompletePlanetary(p.Index);
        var def = new TheatreDef { Key = "age3-test", Name = "Système de test", Age = 3, AnchorBuilding = GameContent.OrbitalDockKey };
        int solar = sim.AddTheatre(def, new World.Map(64, 64)).Index;
        var c = sim.Content;
        for (int p = 0; p < 2; p++)
        {
            int sign = p == 0 ? 1 : -1, enemy = 1 - p;
            var (hx, hy) = (p == 0 ? 8 : 52, p == 0 ? 8 : 52);
            sim.SpawnBuilding(c.Buildings.IndexOf(GameContent.OrbitalDockKey), p, hx, hy, complete: true, solar);
            sim.SpawnBuilding(c.Buildings.IndexOf("hq"), enemy, hx, 60 - hy, complete: true, solar);
            sim.SpawnBuilding(c.Buildings.IndexOf("barracks"), p, hx + 14 * sign, hy, complete: true, solar);
            sim.SpawnNode(c.Nodes.IndexOf("asteroid"), hx + 6 * sign, hy + 2 * sign, solar);
            sim.SpawnNode(c.Nodes.IndexOf("regolith"), hx + 2 * sign, hy + 6 * sign, solar);
            sim.SpawnNode(c.Nodes.IndexOf("ore"), hx + 8 * sign, hy + 8 * sign, solar);
            foreach (var key in new[] { GameContent.CargoKey, GameContent.FighterKey, GameContent.FrigateKey, "worker", "infantry" })
                for (int i = 0; i < 3; i++) sim.SpawnUnit(c.Units.IndexOf(key), p, At(hx + 4 * sign + i, hy + 4 * sign), solar);
        }
        // Entered as the real opening will (lot 4): from then on, losing that Dock would drive the player out of the map.
        if (populateSolar) foreach (var p in sim.Players) p.EnteredTheatres |= 1 << solar;
        // Emptied rather than never filled: the entities trained later get the same ids either way, and the bots
        // spread ships by id (OrbitModule.Wait), so a shift of ids alone would change their orders.
        else foreach (var e in sim.Entities.Where(e => e.Theatre == solar)) e.Hp = 0;
        sim.Step([]);
        Assert.All(sim.Players, p => Assert.True(p.InTheatre(solar) == populateSolar && p.InTheatre(orbit) && p.InTheatre(Simulation.Ground)));
        return (sim, orbit, solar);
    }

    [Theory]
    [InlineData(BotLevel.VeryEasy)]
    [InlineData(BotLevel.Normal)]
    [InlineData(BotLevel.Hard)]
    [InlineData(BotLevel.Basic)]
    public void A_bot_neither_orders_nor_targets_anything_on_a_map_of_age_3(BotLevel level)
    {
        var (sim, orbit, solar) = Setup();
        var bots = new[] { BotFactory.CreateBot(level, 0), BotFactory.CreateBot(level, 1) };
        var perTheatre = new int[3];
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < 8 * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                foreach (int id in c.Units)
                {
                    var e = sim.Get(id);
                    Assert.True(e != null, $"{level}: {c} at tick {sim.Tick} orders entity {id}, which does not exist");
                    Assert.True(e!.Theatre != solar, $"{level}: {c} at tick {sim.Tick} orders entity {id} on the map of age 3");
                    perTheatre[e.Theatre]++;
                }
                if (c.Type == CommandType.Interact)
                    Assert.True(sim.Get(c.TargetId) is { } t && t.Theatre != solar, $"{level}: {c} at tick {sim.Tick} targets entity {c.TargetId} on the map of age 3");
            }
            sim.Step(commands);
        }
        output.WriteLine($"{level}: entities ordered on the Earth {perTheatre[Simulation.Ground]}, on the orbit {perTheatre[orbit]}, tick {sim.Tick}, winner {sim.WinningTeam}");
        // Not vacuous: the bots played the Earth and the orbit (the scripted bot through the skirmish bot's orbit module).
        Assert.True(perTheatre[Simulation.Ground] > 0, "the bots order their Earth");
        Assert.True(perTheatre[orbit] > 0, "the bots order their orbit");
        Assert.All(sim.Entities.Where(e => e.Theatre == solar && e.Kind == EntityKind.Unit), u => Assert.NotEqual(OrderKind.Gather, u.Order));
    }

    /// <summary>Nested so that xUnit runs these matches beside the others of the class.</summary>
    public class WhatStands
    {
        /// <summary>
        /// Nor does a bot read them: with or without the entities of the map of age 3, the bots give the same orders on the
        /// Earth and the orbit.
        /// </summary>
        [Theory]
        [InlineData(BotLevel.Normal)]
        [InlineData(BotLevel.Hard)]
        [InlineData(BotLevel.Basic)]
        public void What_stands_on_a_map_of_age_3_changes_no_choice_of_a_bot(BotLevel level)
        {
            var empty = Run(Setup(populateSolar: false).Sim, level, BotProfile.Balanced);
            var full = Run(Setup().Sim, level, BotProfile.Balanced);
            Assert.DoesNotContain(Setup(populateSolar: false).Sim.Entities, e => e.Theatre == 2);
            // The entered age 3 map keeps a player beaten on the Earth in the match: compared while both matches run.
            AssertSame(empty, full, whole: false);
        }
    }

    /// <summary>Nested so that xUnit runs these matches beside the others of the class.</summary>
    public class AddedContent
    {
        /// <summary>
        /// Content of age 3 the bots could pick by mistake: a power plant of age 3 unlocked by an age 1 technology, which
        /// would raise that technology's worth (SystemValuation.Unlocks). A bot's orders are the same, order for order,
        /// with and without it, at age 1 and with the orbit open.
        /// </summary>
        [Theory]
        [InlineData(BotLevel.VeryEasy, BotProfile.Balanced, false)]
        [InlineData(BotLevel.Hard, BotProfile.Virtuous, false)]
        [InlineData(BotLevel.Hard, BotProfile.Predator, false)]
        [InlineData(BotLevel.Basic, BotProfile.Virtuous, false)]
        [InlineData(BotLevel.Normal, BotProfile.Balanced, true)]
        [InlineData(BotLevel.Hard, BotProfile.Virtuous, true)]
        public void Content_of_age_3_changes_no_choice_of_a_bot(BotLevel level, BotProfile stance, bool orbit)
        {
            var plain = Orders(GameContent.CreateDefault(), level, stance, orbit);
            var withAge3 = GameContent.CreateDefault();
            foreach (var tech in new[] { "agroecology", "fracking" })
                withAge3.Add(new BuildingDef
                {
                    Key = $"age3_test_plant_{tech}", Name = "Centrale de test", Cost = new(0, 10, 0), Hp = 100, Size = 2, BuildTicks = 60,
                    EnergyDelta = 5000, RequiresTech = tech, Age = 3, Source = EnergySource.Renewable,
                });
            AssertSame(plain, Orders(withAge3, level, stance, orbit), whole: true);
        }
    }

    private static void AssertSame(List<string> expected, List<string> actual, bool whole)
    {
        Assert.True(System.Math.Min(expected.Count, actual.Count) > 30, $"only {expected.Count} and {actual.Count} orders");
        for (int i = 0; i < System.Math.Min(expected.Count, actual.Count); i++) Assert.Equal(expected[i], actual[i]);
        if (whole) Assert.Equal(expected.Count, actual.Count);
    }

    private static List<string> Orders(GameContent content, BotLevel level, BotProfile stance, bool orbit)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        EarthEconomy(sim);
        if (orbit)
        {
            sim.SandboxAddOrbit(cargos: 3);
            foreach (var p in sim.Players) sim.SandboxCompletePlanetary(p.Index);
        }
        return Run(sim, level, stance);
    }

    /// <summary>Every order of both bots over eight minutes, as text, tick by tick.</summary>
    private static List<string> Run(Simulation sim, BotLevel level, BotProfile stance)
    {
        var bots = new[] { BotFactory.CreateBot(level, 0, stance), BotFactory.CreateBot(level, 1, stance) };
        var log = new List<string>();
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < 8 * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands) log.Add($"{sim.Tick} {c}");
            sim.Step(commands);
        }
        return log;
    }
}
