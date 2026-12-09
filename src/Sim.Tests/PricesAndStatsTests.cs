using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Prices per player and the statistics of lot 6p (plan-technique-age3.md, section 3.3): every price paid, refunded,
/// planned by a bot or shown goes through <see cref="Simulation.UnitCost"/> and <see cref="Simulation.BuildingCost"/>,
/// and each new <see cref="Stat"/> does what the age 3 upgrades of the design need.
/// </summary>
public class PricesAndStatsTests
{
    private const string Test = "test_6p";

    /// <summary>The default content with one cheap HQ technology carrying <paramref name="modifiers"/>.</summary>
    private static GameContent With(params Modifier[] modifiers)
    {
        var content = GameContent.CreateDefault();
        content.Add(new TechDef
        {
            Key = Test, Name = "Test", Description = "Test.", Building = "hq", Cost = Cost.None, ResearchTicks = 1, Modifiers = modifiers,
        });
        return content;
    }

    /// <summary>A sandbox whose player 0 owns the test technology from the next step on.</summary>
    private static Simulation Granted(params Modifier[] modifiers)
    {
        var sim = Simulation.CreateSandbox(2, 64, With(modifiers));
        sim.GrantTech(0, Test);
        sim.Step([]);
        return sim;
    }

    private static Cost Stocks(PlayerState p) => new(p.Food.ToIntFloor(), p.Materials.ToIntFloor(), p.Credits.ToIntFloor());

    [Fact]
    public void A_25_percent_discount_is_paid_and_refunded_at_the_same_price()
    {
        var sim = Granted(new Modifier(Stat.UnitCost, -25, Unit: GameContent.WorkerKey));
        var worker = sim.Content.Units[GameContent.WorkerKey];
        Assert.Equal(new Cost(37, 0, 0), sim.UnitCost(0, worker));
        Assert.Equal(worker.Cost, sim.UnitCost(1, worker));

        var me = sim.Players[0];
        sim.Give(0, 100, 0, 0);
        var before = Stocks(me);
        var hq = sim.Hq(0);
        sim.Step([Command.Train(0, hq.Id, worker.Index)]);
        Assert.Equal(before.Food - 37, Stocks(me).Food);
        Assert.Equal(new Cost(37, 0, 0), hq.ProductionPaid.Single());

        // The discount is gone before the cancel: the refund is still what was paid, so a cancel never earns anything.
        me.TechTicks[sim.TechIndex(Test)] = PlayerState.NotResearched;
        sim.Step([]);
        Assert.Equal(worker.Cost, sim.UnitCost(0, worker));
        sim.Step([Command.CancelTrain(0, hq.Id)]);
        Assert.Equal(before, Stocks(me));
        Assert.Empty(hq.ProductionPaid);
    }

    [Fact]
    public void A_unit_bought_at_full_price_is_refunded_at_full_price_after_a_discount()
    {
        var sim = Simulation.CreateSandbox(2, 64, With(new Modifier(Stat.UnitCost, -25, Unit: GameContent.WorkerKey)));
        var worker = sim.Content.Units[GameContent.WorkerKey];
        sim.Give(0, 100, 0, 0);
        var hq = sim.Hq(0);
        sim.Step([Command.Train(0, hq.Id, worker.Index), Command.Train(0, hq.Id, worker.Index)]);
        Assert.Equal(0, sim.Players[0].Food.ToIntFloor());

        sim.GrantTech(0, Test);
        sim.Step([Command.CancelTrainAt(0, hq.Id, 1)]);
        Assert.Equal(50, sim.Players[0].Food.ToIntFloor());
        Assert.Equal(worker.Cost, hq.ProductionPaid.Single());
    }

    [Fact]
    public void A_discounted_return_with_no_room_to_land_gives_back_what_was_paid()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = Scenarios.ScenarioCatalog.Orbit.Key },
            With(new Modifier(Stat.UnitCost, -25, Unit: "return_capsule")));
        sim.GrantTech(0, Test);
        var hq = sim.Hq(0);
        int sx = hq.TileX, sy = hq.TileY;
        sim.RunCollect(2, Command.Delete(0, [hq.Id]));
        // The foe builds over the whole area where the capsule would land.
        var map = sim.Theatres[Simulation.Ground].Map;
        int house = sim.Content.Buildings.IndexOf("housing");
        for (int y = sy - 30; y <= sy + 30; y += 2)
            for (int x = sx - 30; x <= sx + 30; x += 2)
                if (map.CanPlace(x, y, 2)) sim.SpawnBuilding(house, 1, x, y, complete: true, Simulation.Ground);
        sim.Give(0, Each(5000));
        var capsule = sim.Content.Units["return_capsule"];
        Assert.NotEqual(capsule.Cost, sim.UnitCost(0, capsule));
        var me = sim.Players[0];
        var (advanced, helium) = (me.AdvancedMaterials, me.Helium3);
        var dock = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);

        var events = sim.RunCollect(capsule.TrainTicks + Seconds(2), Command.Train(0, dock.Id, capsule.Index));
        Assert.Single(events, e => e.Type == SimEventType.DeliveryFailed && e.B == 0);
        Assert.Equal(advanced, me.AdvancedMaterials);
        Assert.Equal(helium, me.Helium3);
    }

    [Fact]
    public void A_health_upgrade_also_raises_a_unit_trained_on_the_tick_it_ends()
    {
        var sim = Simulation.CreateSandbox(2, 64, With(new Modifier(Stat.UnitHealth, 50, Unit: GameContent.WorkerKey)));
        var hq = sim.Hq(0);
        sim.Give(0, 50, 0, 0);
        sim.Step([Command.Train(0, hq.Id, sim.Content.Units.IndexOf(GameContent.WorkerKey))]);
        while (hq.ProductionQueue.Count > 0) sim.Step([]);
        var worker = sim.Entities.Last(e => e.Owner == 0 && e.Kind == EntityKind.Unit);
        Assert.Equal(30, worker.Hp);
        // The technology lands on the tick this worker was born, before the totals hold it.
        sim.Players[0].TechTicks[sim.TechIndex(Test)] = sim.Tick - 1;
        sim.Step([]);
        Assert.Equal(45, worker.Hp);
        sim.Run(Seconds(1));
        Assert.Equal(45, worker.Hp);
    }

    [Fact]
    public void A_building_discount_of_its_key_is_paid_on_top_of_the_others()
    {
        var sim = Granted(new Modifier(Stat.BuildingCost, -15, Building: "housing"), new Modifier(Stat.BuildingCost, -10));
        var housing = sim.Content.Buildings["housing"];
        var barracks = sim.Content.Buildings["barracks"];
        Assert.Equal(new Cost(0, 75, 0), sim.BuildingCost(0, housing));
        Assert.Equal(barracks.Cost.Percent(90), sim.BuildingCost(0, barracks));
        Assert.Equal(housing.Cost, sim.BuildingCost(1, housing));

        var builder = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, new FixVec2(Fix.FromInt(12), Fix.FromInt(12)));
        sim.Give(0, 0, 200, 0);
        sim.Step([Command.Build(0, [builder.Id], housing.Index, 14, 14)]);
        Assert.Equal(125, sim.Players[0].Materials.ToIntFloor());
    }

    [Fact]
    public void A_bot_buys_at_the_price_the_simulation_takes()
    {
        var content = With(new Modifier(Stat.UnitCost, -40, Unit: GameContent.WorkerKey));
        int Queued(bool discount)
        {
            var sim = Simulation.Create(new MatchSetup { Seed = 1 }, content);
            if (discount) sim.GrantTech(0, Test);
            sim.Step([]);
            var me = sim.Players[0];
            me.Food = Fix.FromInt(30); // a worker costs 50, 30 with the discount
            var bot = new SkirmishBot(0, BotDifficulty.Normal, 1);
            for (int t = 0; t < Seconds(2); t++) sim.Step(bot.Think(sim));
            var hq = sim.Hq(0);
            if (discount) Assert.All(hq.ProductionPaid, paid => Assert.Equal(sim.UnitCost(0, sim.Content.Units[GameContent.WorkerKey]), paid));
            return hq.ProductionQueue.Count;
        }
        Assert.Equal(0, Queued(discount: false));
        Assert.Equal(1, Queued(discount: true));

        var priced = Simulation.CreateSandbox(2, 64, content);
        priced.GrantTech(0, Test);
        priced.Step([]);
        var context = new BotContext { Sim = priced, Player = 0, Me = priced.Players[0] };
        var worker = priced.Content.Units[GameContent.WorkerKey];
        Assert.Equal(priced.UnitCost(0, worker), context.Price(worker));
        Assert.Equal(new Cost(30, 0, 0), context.Price(worker));
    }

    [Fact]
    public void A_health_upgrade_raises_the_units_out_and_the_next_ones()
    {
        var sim = Simulation.CreateSandbox(2, 64, With(new Modifier(Stat.UnitHealth, -30, Unit: GameContent.WorkerKey), new Modifier(Stat.UnitHealth, 15)));
        var worker = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, new FixVec2(Fix.FromInt(12), Fix.FromInt(12)));
        var infantry = sim.SandboxSpawnUnit("infantry", 0, new FixVec2(Fix.FromInt(14), Fix.FromInt(12)));
        var enemy = sim.SandboxSpawnUnit("infantry", 1, new FixVec2(Fix.FromInt(50), Fix.FromInt(50)));
        sim.Step([Command.Research(0, sim.Hq(0).Id, sim.TechIndex(Test))]);
        sim.Run(Seconds(1));
        Assert.True(sim.HasTech(0, Test));

        // Worker 30 -15 % net (-30 % and +15 %); infantry 60 +15 %; the enemy's untouched.
        Assert.Equal(30 - 9 + 4, worker.Hp);
        Assert.Equal(69, infantry.Hp);
        Assert.Equal(60, enemy.Hp);
        Assert.Equal(25, sim.UnitMaxHp(0, sim.Content.Units[GameContent.WorkerKey]));
        Assert.Equal(69, sim.MaxHp(infantry));

        var fresh = sim.SandboxSpawnUnit("infantry", 0, new FixVec2(Fix.FromInt(16), Fix.FromInt(12)));
        Assert.Equal(69, fresh.Hp);
    }

    /// <summary>An enemy soldier standing at <paramref name="tiles"/> from the centre of player 0's HQ, its hit points after a few seconds.</summary>
    private static (int Lost, int FirstHit) ShotAt(GameContent content, bool upgraded, string unit, int tilesTenths)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        if (upgraded) sim.GrantTech(0, Test);
        var hq = sim.Hq(0);
        var target = sim.SandboxSpawnUnit(unit, 1, hq.Position + new FixVec2(Fix.Ratio(tilesTenths, 10), Fix.Zero));
        int hp = target.Hp, first = 0;
        for (int t = 0; t < Seconds(3) && target.Alive; t++)
        {
            sim.Step([Command.Stop(1, [target.Id])]);
            if (first == 0 && target.Hp < hp) first = hp - target.Hp;
        }
        return (hp - target.Hp, first);
    }

    [Fact]
    public void A_range_upgrade_reaches_further()
    {
        var content = With(new Modifier(Stat.BuildingRange, 20, Building: "hq"));
        var hq = content.Buildings["hq"];
        var sim = Simulation.CreateSandbox(2, 64, content);
        sim.GrantTech(0, Test);
        sim.Step([]);
        Assert.Equal(hq.Range * 120 / 100, sim.BuildingRange(0, hq));
        Assert.Equal(hq.Range, sim.BuildingRange(1, hq));

        // HQ reach 7 + 2 (half its size) = 9 tiles; upgraded 8.4 + 2 = 10.4.
        Assert.Equal(0, ShotAt(content, upgraded: false, "tank", 99).Lost);
        Assert.True(ShotAt(content, upgraded: true, "tank", 99).Lost > 0);
    }

    [Fact]
    public void A_damage_upgrade_hits_its_armour_class_only()
    {
        var content = With(new Modifier(Stat.BuildingDamage, 25, Building: "hq", Against: ArmorClass.Infantry));
        Assert.Equal(12, ShotAt(content, upgraded: false, "infantry", 50).FirstHit);
        Assert.Equal(15, ShotAt(content, upgraded: true, "infantry", 50).FirstHit);
        Assert.Equal(ShotAt(content, upgraded: false, "tank", 50).FirstHit, ShotAt(content, upgraded: true, "tank", 50).FirstHit);
    }

    /// <summary>Helium-3 a Cargo brings back from a regolith deposit next to its Dock, and what the deposit lost.</summary>
    private static (int Gathered, int Depleted) Scoop(bool quotas)
    {
        var sim = Simulation.CreateSandbox(2, 64, With(new Modifier(Stat.Helium3Depletion, -30)));
        int orbit = sim.SandboxAddOrbit(cargos: 1);
        if (quotas) sim.GrantTech(0, Test);
        var dock = sim.Entities.First(e => e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Building);
        var cargo = sim.Entities.First(e => e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Unit);
        Entity? node = null;
        for (int dx = 4; node == null && dx < 20; dx++) node = sim.SandboxSpawnNode("regolith", dock.TileX + dx, dock.TileY, orbit);
        int amount = node!.Amount;
        sim.Step([Command.Interact(0, [cargo.Id], node.Id)]);
        sim.Run(Minutes(3));
        return (sim.Players[0].Helium3.ToIntFloor(), amount - node.Amount);
    }

    [Fact]
    public void Scooping_quotas_deplete_the_helium_deposits_30_percent_slower()
    {
        var plain = Scoop(quotas: false);
        var quotas = Scoop(quotas: true);
        Assert.True(plain.Gathered > 50, $"the Cargo brought back only {plain.Gathered} Helium-3");
        Assert.Equal(plain.Gathered, quotas.Gathered);
        Assert.InRange(plain.Depleted, plain.Gathered, plain.Gathered + 20);
        Assert.InRange(quotas.Depleted * 100, plain.Depleted * 68, plain.Depleted * 72);
    }

    [Fact]
    public void Cohesion_grows_by_one_point_per_five_buildings_up_to_four()
    {
        var sim = Granted(new Modifier(Stat.CohesionPerBuildings, 1, Building: "housing"));
        var me = sim.Players[0];
        int Target() { sim.Step([]); return me.Modifier(Stat.CohesionTarget); }

        Assert.Equal(0, Target());
        for (int i = 0; i < 4; i++) sim.Place(0, "housing");
        Assert.Equal(0, Target());
        sim.Place(0, "housing");
        Assert.Equal(1, Target());
        for (int i = 0; i < 25; i++) sim.Place(0, "housing");
        Assert.Equal(sim.Content.Rules.CohesionFromBuildingsMax, Target());
        Assert.Equal(0, sim.Players[1].Modifier(Stat.CohesionTarget));
    }
}
