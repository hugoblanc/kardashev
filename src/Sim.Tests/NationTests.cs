using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The civilisations' common rules (GameContent.Nations.cs, Simulation.Nations.cs): what a building offers each nation,
/// what the Train command refuses, the upgrades a nation's version takes from its common unit, and the bots using them.
/// </summary>
public class NationTests
{
    private static readonly Cost Plenty = new(5000, 5000, 5000);

    /// <summary>A real 1v1 start with the sandbox helpers allowed, and a finished Base militaire for each seat.</summary>
    private static (Simulation Sim, Entity[] Barracks) Bench(string a, string b)
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new(a, 0), new(b, 1)] });
        var barracks = new Entity[2];
        for (int p = 0; p < 2; p++)
        {
            sim.SandboxGive(p, Plenty);
            barracks[p] = SpawnNearHq(sim, p, "barracks");
        }
        return (sim, barracks);
    }

    private static Entity SpawnNearHq(Simulation sim, int player, string key)
    {
        var hq = sim.Entities.First(e => e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);
        for (int dx = -12; dx <= 12; dx += 4)
            for (int dy = -12; dy <= 12; dy += 4)
                if (System.Math.Abs(dx) + System.Math.Abs(dy) >= 8 && sim.SandboxSpawnBuilding(key, player, hq.Position.TileX + dx, hq.Position.TileY + dy) is { } b)
                    return b;
        throw new System.InvalidOperationException("no room for " + key);
    }

    private static int Unit(Simulation sim, string key) => sim.Content.Units.IndexOf(key);

    [Fact]
    public void Each_nation_gets_its_own_barracks_and_the_common_list_stays_for_the_others()
    {
        var c = GameContent.CreateDefault();
        var barracks = c.Buildings["barracks"];
        Assert.Equal(["infantry", "sniper", "medic"], barracks.Trains);
        Assert.Equal([GameContent.MarineKey, "sniper", "medic"], c.TrainsFor(c.Nations.IndexOf("usa"), barracks, 1));
        Assert.Equal(["infantry", "sniper", "medic", GameContent.ExosoldierKey], c.TrainsFor(c.Nations.IndexOf("china"), barracks, 1));
        Assert.Equal(barracks.Trains, c.TrainsFor(-1, barracks, 1));
        Assert.Equal(c.Buildings["factory"].Trains, c.TrainsFor(c.Nations.IndexOf("usa"), c.Buildings["factory"], 1));
        Assert.Equal(GameContent.MarineKey, c.UnitFor(c.Nations.IndexOf("usa"), "infantry", 1));
        Assert.Equal("infantry", c.UnitFor(c.Nations.IndexOf("china"), "infantry", 1));
    }

    [Fact]
    public void Unique_units_come_after_every_common_unit_and_each_belongs_to_a_family()
    {
        var c = GameContent.CreateDefault();
        int lastCommon = c.Units.All.Where(u => u.Nation == null).Max(u => u.Index);
        foreach (var nation in c.Nations.All)
            foreach (var nu in nation.UniqueUnits)
            {
                var u = c.Units[nu.Unit];
                Assert.True(u.Index > lastCommon, $"{u.Key} doit venir après les unités communes (index stables)");
                Assert.Equal(nation.Key, u.Nation);
                // Its family: the army upgrades scoped to the common unit reach it, and it fights as one of its armour.
                var family = c.Units[u.BaseUnit!];
                Assert.Null(family.Nation);
                Assert.Equal(family.Armor, u.Armor);
                Assert.Contains(u.Index, c.VersionsOf(family.Index));
                Assert.False(string.IsNullOrWhiteSpace(u.Description));
            }
    }

    [Fact]
    public void Train_refuses_a_unit_of_another_nation_and_the_common_unit_a_version_replaces()
    {
        var (sim, barracks) = Bench("usa", "china");
        sim.Run(1,
            Command.Train(0, barracks[0].Id, Unit(sim, "infantry")),
            Command.Train(0, barracks[0].Id, Unit(sim, GameContent.ExosoldierKey)),
            Command.Train(1, barracks[1].Id, Unit(sim, GameContent.MarineKey)));
        Assert.Empty(barracks[0].ProductionQueue);
        Assert.Empty(barracks[1].ProductionQueue);

        sim.Run(1,
            Command.Train(0, barracks[0].Id, Unit(sim, GameContent.MarineKey)),
            Command.Train(1, barracks[1].Id, Unit(sim, GameContent.ExosoldierKey)),
            Command.Train(1, barracks[1].Id, Unit(sim, "infantry")));
        Assert.Equal([Unit(sim, GameContent.MarineKey)], barracks[0].ProductionQueue);
        Assert.Equal([Unit(sim, GameContent.ExosoldierKey), Unit(sim, "infantry")], barracks[1].ProductionQueue);
        Assert.Equal("Réservée à une autre nation", sim.TrainBlocker(0, sim.Content.Units[GameContent.ExosoldierKey]));
        Assert.Null(sim.TrainBlocker(1, sim.Content.Units[GameContent.ExosoldierKey]));
    }

    [Fact]
    public void A_unique_unit_trains_and_walks_out_like_any_other()
    {
        var (sim, barracks) = Bench("usa", "china");
        sim.Run(1, Command.Train(0, barracks[0].Id, Unit(sim, GameContent.MarineKey)));
        sim.Run(GameContent.TicksPerSecond * 25);
        var marine = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.MarineKey);
        Assert.Equal(sim.Content.Units[GameContent.MarineKey].Hp, marine.Hp);
    }

    [Fact]
    public void A_version_takes_every_upgrade_of_its_common_unit()
    {
        // A nation of test whose bonus is scoped to the Fantassin: the Marine and the Exosoldat, its versions, take it too.
        var content = GameContent.CreateDefault();
        content.Add(new NationDef
        {
            Key = "test", Name = "Test", Description = "", Genius = "usa_genius",
            Modifiers = [new(Stat.UnitCost, -50, Unit: "infantry"), new(Stat.UnitHealth, 50, Unit: "infantry")],
        });
        var sim = Simulation.Create(new MatchSetup { Seed = 1, Players = [new("test", 0), new("usa", 1)] }, content);
        sim.Run(1);
        foreach (var key in new[] { "infantry", GameContent.MarineKey, GameContent.ExosoldierKey })
        {
            var def = content.Units[key];
            Assert.Equal(def.Cost.Percent(50), sim.UnitCost(0, def));
            Assert.Equal(def.Hp * 3 / 2, sim.UnitMaxHp(0, def));
            Assert.Equal(def.Cost, sim.UnitCost(1, def));
        }
        Assert.Equal(content.Units["sniper"].Cost, sim.UnitCost(0, content.Units["sniper"]));
    }

    [Theory]
    [InlineData("worker", "hq", false, "seule une unité de combat")]
    [InlineData("fighter", "orbital_dock", false, "remplace une unité commune")]
    [InlineData("infantry", "barracks", true, null)]
    public void The_framework_refuses_at_start_what_the_bots_could_not_play(string family, string building, bool replaces, string? refusal)
    {
        var c = GameContent.CreateDefault();
        var common = c.Units[family];
        c.Add(new UnitDef
        {
            Key = "probe_unit", Name = "Essai", Nation = "test", BaseUnit = family, Description = "Essai.", Theatre = common.Theatre,
            Cost = common.Cost, Hp = common.Hp, Armor = common.Armor, Speed = common.Speed, Damage = common.Damage, TrainTicks = common.TrainTicks,
            CanGather = common.CanGather, CanBuild = common.CanBuild,
        });
        c.Add(new NationDef { Key = "test", Name = "Test", Description = "", Genius = "usa_genius", UniqueUnits = [new("probe_unit", building, replaces)] });
        if (refusal == null) GameContent.CheckNations(c);
        else Assert.Contains(refusal, Assert.Throws<System.InvalidOperationException>(() => GameContent.CheckNations(c)).Message);
    }

    [Fact]
    public void Every_unique_unit_passes_its_bench_at_equal_cost()
    {
        // GABARIT.md, section 4: against its family, its targets and its counters (Kardashev.Bots.Balance.NationUnitBench).
        var c = GameContent.CreateDefault();
        foreach (var nation in c.Nations.All)
            foreach (var nu in nation.UniqueUnits)
                if (Kardashev.Bots.Balance.NationUnitBench.Lines(c, c.Units[nu.Unit]) is { } lines)
                    foreach (var l in lines)
                        Assert.True(l.Pass, $"{nu.Unit} contre {l.Opponent} ({l.Role}) : {l.Ratio:0.00} / {l.Reverse:0.00}, attendu {l.Rule}");
    }

    [Fact]
    public void Army_tiers_of_the_family_reach_its_nation_versions()
    {
        // The tiers list the family's common units (GameContent.ArmyTiers.cs); a version inherits them through BaseUnit.
        var sim = Simulation.Create(new MatchSetup { Seed = 1, Players = [new("usa", 0), new("china", 1)] });
        foreach (var p in new[] { 0, 1 })
        {
            sim.GrantTech(p, GameContent.ArmyTierKey("infantry", attack: true, 1));
            sim.GrantTech(p, GameContent.ArmyTierKey("infantry", attack: false, 1));
        }
        sim.Run(1);
        foreach (var (p, key) in new[] { (0, GameContent.MarineKey), (1, GameContent.ExosoldierKey), (1, "infantry") })
        {
            int unit = sim.Content.Units.IndexOf(key);
            Assert.Equal(GameContent.AttackTierPercent[0], sim.Players[p].UnitModifier(unit, Stat.UnitDamage));
            Assert.Equal(GameContent.ArmorTierPercent[0], sim.Players[p].UnitModifier(unit, Stat.UnitArmor));
        }
        // The vehicles' tiers stay off the infantry, versions included.
        sim.GrantTech(0, GameContent.ArmyTierKey("vehicles", attack: true, 1));
        sim.Run(1);
        Assert.Equal(GameContent.AttackTierPercent[0], sim.Players[0].UnitModifier(sim.Content.Units.IndexOf(GameContent.MarineKey), Stat.UnitDamage));
    }

    [Fact]
    public void A_replacement_of_a_later_age_keeps_the_common_unit_until_then_and_an_addition_waits_greyed()
    {
        var c = new GameContent();
        c.Add(new UnitDef { Key = "a", Name = "A", Cost = Cost.None, Hp = 1, Armor = ArmorClass.Infantry, Speed = Fix.One, TrainTicks = 1 });
        c.Add(new UnitDef { Key = "b", Name = "B", Cost = Cost.None, Hp = 1, Armor = ArmorClass.Infantry, Speed = Fix.One, TrainTicks = 1 });
        c.Add(new UnitDef { Key = "a2", Name = "A2", Cost = Cost.None, Hp = 1, Armor = ArmorClass.Infantry, Speed = Fix.One, TrainTicks = 1, Nation = "n", BaseUnit = "a", Age = 2 });
        c.Add(new UnitDef { Key = "c3", Name = "C3", Cost = Cost.None, Hp = 1, Armor = ArmorClass.Infantry, Speed = Fix.One, TrainTicks = 1, Nation = "n", BaseUnit = "b", Age = 3 });
        c.Add(new BuildingDef { Key = "camp", Name = "Camp", Cost = Cost.None, Hp = 1, Size = 2, BuildTicks = 1, Trains = ["a", "b"] });
        c.Add(new NationDef { Key = "n", Name = "N", Description = "", Genius = "g", UniqueUnits = [new("a2", "camp", Replaces: true), new("c3", "camp", Replaces: false)] });
        var camp = c.Buildings["camp"];
        Assert.Equal(["a", "b", "c3"], c.TrainsFor(0, camp, 1));
        Assert.Equal(["a2", "b", "c3"], c.TrainsFor(0, camp, 2));
        Assert.Equal(["a2", "b", "c3"], c.TrainsFor(0, camp, 4));
        Assert.Equal("a", c.UnitFor(0, "a", 1));
        Assert.Equal("a2", c.UnitFor(0, "a", 3));
    }

    [Fact]
    public void An_addition_of_a_later_age_is_refused_until_its_age()
    {
        // A nation of test with a barracks unit of age 2, beside the common ones.
        var content = GameContent.CreateDefault();
        content.Add(new UnitDef
        {
            Key = "veteran", Name = "Vétéran", Nation = "test", BaseUnit = "infantry", Age = 2, Description = "Test.",
            Cost = new(10, 0, 0), Hp = 70, Armor = ArmorClass.Infantry, Speed = Fix.One / 10, TrainTicks = 20,
        });
        content.Add(new NationDef { Key = "test", Name = "Test", Description = "", Genius = "usa_genius", UniqueUnits = [new("veteran", "barracks", Replaces: false)] });
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("test", 0), new("usa", 1)] }, content);
        sim.SandboxGive(0, Plenty);
        var barracks = SpawnNearHq(sim, 0, "barracks");
        var veteran = content.Units["veteran"];

        Assert.Contains("veteran", sim.Trains(barracks));
        Assert.Equal(Simulation.AgeRequirement(2), sim.TrainBlocker(0, veteran));
        sim.Run(1, Command.Train(0, barracks.Id, veteran.Index));
        Assert.Empty(barracks.ProductionQueue);

        sim.SandboxCompletePlanetary(0);
        Assert.Null(sim.TrainBlocker(0, veteran));
        sim.Run(1, Command.Train(0, barracks.Id, veteran.Index));
        Assert.Equal([veteran.Index], barracks.ProductionQueue);
    }

    [Fact]
    public void A_nation_profile_weighs_the_level_strategies_and_its_bots_draw_them_accordingly()
    {
        Assert.Equal([20, 30, 39, 18], Kardashev.Bots.Skirmish.StrategyPlan.Weighted([25, 30, 30, 20], new NationAi(Rush: 80, Timing: 130, Boom: 90)));
        Assert.Equal([25, 30, 30, 20], Kardashev.Bots.Skirmish.StrategyPlan.Weighted([25, 30, 30, 20], null));

        // A nation that never rushes nor booms: over many seeds its bots draw only harassment and timing.
        var never = new NationAi(Rush: 0, Boom: 0);
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var kind = new Kardashev.Bots.Skirmish.StrategyPlan(seed, 0, Kardashev.Bots.Skirmish.BotDifficulty.Normal, never).Drawn;
            Assert.True(kind is Kardashev.Bots.Skirmish.StrategyKind.Harass or Kardashev.Bots.Skirmish.StrategyKind.Timing, $"graine {seed} : {kind}");
        }
    }

    [Fact]
    public void Bots_train_their_nation_units_and_never_the_common_one_it_replaced()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 4, Players = [new("usa", 0), new("china", 1)] });
        var bots = new[] { BotFactory.CreateBot(BotLevel.Normal, 0, seed: 4), BotFactory.CreateBot(BotLevel.Normal, 1, seed: 4) };
        var trained = new System.Collections.Generic.List<(int Owner, string Key)>();
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int t = 0; t < 14 * 60 * Simulation.TicksPerSecond && !sim.IsOver; t++)
        {
            sim.Step(bots.SelectMany(b => b.Think(sim)).ToList());
            if (t % 20 != 0) continue;
            foreach (var e in sim.Entities)
                if (e.Alive && e.Kind == EntityKind.Unit && e.Owner >= 0 && seen.Add(e.Id)) trained.Add((e.Owner, sim.UnitDef(e).Key));
        }
        Assert.Contains((0, GameContent.MarineKey), trained);
        Assert.DoesNotContain((0, "infantry"), trained);
        Assert.Contains((1, GameContent.ExosoldierKey), trained);
        Assert.Contains((1, "infantry"), trained);
        Assert.DoesNotContain((1, GameContent.MarineKey), trained);
    }
}
