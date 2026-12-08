using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The Centre de recyclage (rapport-materiaux.md): once the Materials around a base run out, it turns the larger of
/// the Food and Credits stocks into Materials. The sandbox has no nation, so the figures are the content's.
/// </summary>
public class RecyclingTests
{
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;

    private static void Near(int expected, Fix actual) =>
        Assert.True(Fix.Abs(actual - Fix.FromInt(expected)) <= Fix.One, $"expected about {expected}, got {actual}");

    [Fact]
    public void A_recycling_centre_turns_the_largest_of_food_and_credits_into_materials()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var twin = Simulation.CreateSandbox(2, 64);
        var def = sim.Content.Buildings[GameContent.RecyclingKey];
        var p = sim.Players[0];
        sim.Place(0, GameContent.RecyclingKey);
        sim.Give(0, 500, 0, 1000);
        twin.Give(0, 500, 0, 1000);
        sim.Run(TicksPerMinute);
        twin.Run(TicksPerMinute);
        Assert.Equal(Fix.One, p.EconomyIn(Simulation.Ground).EnergyRatio);
        Near(GameContent.RecyclingMaterialsPerMinute, p.Materials);
        // Credits were the larger stock: they paid it all, and the Food was left alone.
        Near(def.ConsumesPerMinute.Credits, twin.Players[0].Credits - p.Credits);
        Assert.Equal(twin.Players[0].Food, p.Food);

        // Now Food is the larger stock: it pays, and the Credits rise again with the Centre de gouvernement's tax.
        sim.Give(0, 3000, 0, 0);
        var food = p.Food;
        var credits = p.Credits;
        sim.Run(TicksPerMinute);
        Near(def.ConsumesPerMinute.Food, food - p.Food);
        Assert.True(p.Credits > credits);
        Near(2 * GameContent.RecyclingMaterialsPerMinute, p.Materials);
    }

    [Fact]
    public void On_a_tie_the_recycling_centre_draws_food()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var p = sim.Players[0];
        p.Food = p.Credits = Fix.FromInt(500);
        var def = sim.Content.Buildings[GameContent.RecyclingKey];
        Assert.Equal(Cost.Of(ResourceKind.Food, def.ConsumesPerMinute.Food), Simulation.Inputs(p, def));
    }

    [Fact]
    public void A_recycling_centre_out_of_food_and_credits_runs_only_on_the_tax_trickle()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var p = sim.Players[0];
        sim.Place(0, GameContent.RecyclingKey);
        p.Food = p.Credits = p.Materials = Fix.Zero;
        sim.Run(Seconds(30));
        // The Centre de gouvernement pays 60 Credits a minute, half of what the Centre de recyclage asks.
        Assert.True(p.Materials <= Fix.FromInt(GameContent.RecyclingMaterialsPerMinute / 4 + 1), $"{p.Materials}");
        Assert.True(p.Credits < Fix.One);
    }

    [Fact]
    public void A_recycling_centre_needs_a_business_centre_and_pays_worse_than_mining()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7 });
        var def = sim.Content.Buildings[GameContent.RecyclingKey];
        Assert.Equal(1, def.Age);
        Assert.False(sim.MeetsRequirements(0, def));
        sim.Place(0, "business");
        Assert.True(sim.MeetsRequirements(0, def));
        // Worse than mining: a Material costs three Credits or four Food, the stocks a miner gets for free.
        Assert.True(def.ConsumesPerMinute.Credits >= 3 * GameContent.RecyclingMaterialsPerMinute);
        Assert.True(def.ConsumesPerMinute.Food >= 4 * GameContent.RecyclingMaterialsPerMinute);
    }

    /// <summary>A base with no Materials left to mine, Food and Credits piling up: the bot raises Centres de recyclage.</summary>
    [Theory]
    [InlineData(BotLevel.Normal)]
    [InlineData(BotLevel.Hard)]
    public void A_bot_on_a_dry_map_recycles_its_surplus(BotLevel level)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var hq = sim.Hq(0);
        for (int i = 0; i < 6; i++) sim.SandboxSpawnUnit("worker", 0, hq.Position + new FixVec2(Fix.FromInt(-2), Fix.FromInt(i - 2)));
        sim.Place(0, "business");
        sim.Place(0, "housing");
        sim.Give(0, 3000, 400, 3000);
        var bot = BotFactory.CreateBot(level, 0, BotProfile.Balanced, 1);
        var commands = new List<Command>();
        var p = sim.Players[0];
        bool recycled = false;
        for (int t = 0; t < 4 * TicksPerMinute && !recycled; t++)
        {
            commands.Clear();
            commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            recycled = sim.Entities.Any(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.IsComplete
                                             && sim.BuildingDef(e).Key == GameContent.RecyclingKey);
        }
        Assert.True(recycled, "no Centre de recyclage after 4 minutes on a dry map");
        var materials = p.Materials;
        sim.Run(TicksPerMinute);
        Assert.True(p.Materials > materials, "the Centre de recyclage makes Materials");
    }
}
