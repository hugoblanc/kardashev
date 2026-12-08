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
    /// enemy ships, an enemy Dock and headquarters, orbit and Earth resources. An order there can only come from reading it.
    /// </summary>
    private static (Simulation Sim, int Orbit, int Solar) Setup()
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
            sim.SpawnBuilding(c.Buildings.IndexOf("hq"), enemy, hx + 4 * sign, hy + 14 * sign, complete: true, solar);
            sim.SpawnBuilding(c.Buildings.IndexOf("barracks"), p, hx + 14 * sign, hy, complete: true, solar);
            sim.SpawnNode(c.Nodes.IndexOf("asteroid"), hx + 6 * sign, hy + 2 * sign, solar);
            sim.SpawnNode(c.Nodes.IndexOf("regolith"), hx + 2 * sign, hy + 6 * sign, solar);
            sim.SpawnNode(c.Nodes.IndexOf("ore"), hx + 8 * sign, hy + 8 * sign, solar);
            foreach (var key in new[] { GameContent.CargoKey, GameContent.FighterKey, GameContent.FrigateKey, "worker", "infantry" })
                for (int i = 0; i < 3; i++)
                {
                    sim.SpawnUnit(c.Units.IndexOf(key), p, At(hx + 4 * sign + i, hy + 4 * sign), solar);
                    sim.SpawnUnit(c.Units.IndexOf(key), enemy, At(hx + 10 * sign + i, hy + 10 * sign), solar);
                }
        }
        // Entered as the real opening will (lot 4): from then on, losing that Dock would drive the player out of the map.
        foreach (var p in sim.Players) p.EnteredTheatres |= 1 << solar;
        sim.Step([]);
        Assert.All(sim.Players, p => Assert.True(p.InTheatre(solar) && p.InTheatre(orbit) && p.InTheatre(Simulation.Ground)));
        return (sim, orbit, solar);
    }

    [Theory]
    [InlineData(BotLevel.Easy)]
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
                    Assert.True(e != null && e.Theatre != solar, $"{level}: {c} at tick {sim.Tick} orders entity {id} on the map of age 3");
                    perTheatre[e!.Theatre]++;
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

    /// <summary>
    /// Content of age 3 the bots could pick by mistake: a technology at the headquarters worth far more than any other,
    /// and a power plant of age 3 unlocked by an age 1 technology, which would raise that technology's worth. A bot's
    /// orders are the same, order for order, with and without it.
    /// </summary>
    [Theory]
    [InlineData(BotLevel.Easy, BotProfile.Balanced)]
    [InlineData(BotLevel.Hard, BotProfile.Virtuous)]
    [InlineData(BotLevel.Hard, BotProfile.Predator)]
    public void Content_of_age_3_changes_no_choice_of_a_bot(BotLevel level, BotProfile stance)
    {
        var plain = Orders(GameContent.CreateDefault(), level, stance);
        var withAge3 = GameContent.CreateDefault();
        withAge3.Add(new TechDef
        {
            Key = "age3_test_tech", Name = "Technologie de test", Description = "Âge 3.", Age = 3, Tag = EthicsTag.Virtuous,
            Cost = new(0, 10, 10), ResearchTicks = 60, Building = "hq",
            Modifiers = [new Modifier(Stat.FarmYield, 500), new Modifier(Stat.CohesionTarget, 50)],
        });
        foreach (var tech in new[] { "agroecology", "fracking" })
            withAge3.Add(new BuildingDef
            {
                Key = $"age3_test_plant_{tech}", Name = "Centrale de test", Cost = new(0, 10, 0), Hp = 100, Size = 2, BuildTicks = 60,
                EnergyDelta = 5000, RequiresTech = tech, Age = 3, Source = EnergySource.Renewable,
            });
        var changed = Orders(withAge3, level, stance);
        Assert.True(plain.Count > 100, $"only {plain.Count} orders");
        for (int i = 0; i < System.Math.Min(plain.Count, changed.Count); i++) Assert.Equal(plain[i], changed[i]);
        Assert.Equal(plain.Count, changed.Count);
    }

    /// <summary>Every order of both bots over eight minutes on the Earth, as text, tick by tick.</summary>
    private static List<string> Orders(GameContent content, BotLevel level, BotProfile stance)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        EarthEconomy(sim);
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
