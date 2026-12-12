using System.Collections.Generic;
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
/// The generic rules the eight designed civilisations ask for (docs/design/civilisations/GABARIT.md, section 11): each one
/// declared by the content, so any nation plugs it with data. The test units and nations below exist only here.
/// </summary>
public class GenericRulesTests
{
    private static FixVec2 At(int x, int y) => new(Fix.FromInt(x), Fix.FromInt(y));

    /// <summary>A copy of a common unit under a new key, with the generic rules given.</summary>
    private static UnitDef Variant(UnitDef b, string key, int regen = 0, int regenDelay = 0, int repair = 0, int repairRange = 0,
        ArmorClass[]? healArmor = null, int camouflage = 0, int damage = -1, int pop = -1, Fix? range = null) => new()
    {
        Key = key, Name = key, Cost = b.Cost, Hp = b.Hp, Armor = b.Armor, Speed = b.Speed, Radius = b.Radius, SightTiles = b.SightTiles,
        Damage = damage < 0 ? b.Damage : damage, Range = range ?? b.Range, AttackCooldownTicks = b.AttackCooldownTicks,
        TrainTicks = b.TrainTicks, Pop = pop < 0 ? b.Pop : pop, Theatre = b.Theatre,
        RegenPerSecond = regen, RegenDelayTicks = regenDelay, RepairPerSecond = repair, RepairRange = Fix.FromInt(repairRange), HealArmor = healArmor,
        CamouflageForestTiles = camouflage > 0 ? 2 : 0, CamouflageSpotTiles = camouflage, CamouflageRevealTicks = camouflage > 0 ? 3 * Simulation.TicksPerSecond : 0,
    };

    private static GameContent Content(params UnitDef[] units)
    {
        var c = GameContent.CreateDefault();
        foreach (var u in units) c.Add(u);
        return c;
    }

    /// <summary>A real match where player 0 plays a test nation with these modifiers and this genius (the USA's when none).</summary>
    private static Simulation NationMatch(Modifier[]? modifiers = null, GeniusDef? genius = null, GameContent? content = null, MapType map = MapType.Lakes)
    {
        var c = content ?? GameContent.CreateDefault();
        if (genius != null) c.Add(genius);
        c.Add(new NationDef { Key = "essai", Name = "Essai", Description = "", Genius = genius?.Key ?? "usa_genius", Modifiers = modifiers ?? [] });
        return Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96, MapType = map, Players = [new("essai", 0), new("china", 1)] }, c);
    }

    private static GeniusDef Genius(GeniusCondition condition = GeniusCondition.None, int count = 0, string? building = null,
        EnergySource source = EnergySource.Grid, int signatureWorkers = 0, string? signatureTech = null) => new()
    {
        Key = "essai_genius", Name = "Essai", Title = "", Inspiration = "", Description = "", HostCost = Cost.None,
        Accelerator = condition, AcceleratorCount = count, AcceleratorBuilding = building, AcceleratorSource = source,
        SignatureWorkers = signatureWorkers, SignatureTech = signatureTech,
        SignatureModifiers = [new Modifier(Stat.GatherRate, 7)],
    };

    // Regeneration ---------------------------------------------------------------------------------

    [Fact]
    public void A_regenerating_unit_heals_itself_only_after_its_delay_without_damage()
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["tank"], "swarm", regen: 3, regenDelay: 8 * Simulation.TicksPerSecond));
        var sim = Simulation.CreateSandbox(2, 64, c);
        sim.Run(Seconds(10));
        var swarm = sim.SandboxSpawnUnit("swarm", 0, At(30, 30));
        swarm.Hp = 100;
        swarm.LastHurtTick = sim.Tick;
        sim.Run(Seconds(7));
        Assert.Equal(100, swarm.Hp);
        sim.Run(Seconds(5));
        Assert.InRange(swarm.Hp, 100 + 3 * 3, 100 + 5 * 3);
        sim.Run(Seconds(60));
        Assert.Equal(sim.MaxHp(swarm), swarm.Hp);
    }

    [Fact]
    public void A_hit_restarts_the_regeneration_delay_and_a_common_unit_never_regenerates()
    {
        var tank = GameContent.CreateDefault().Units["tank"];
        var c = Content(Variant(tank, "swarm", regen: 3, regenDelay: 8 * Simulation.TicksPerSecond));
        var sim = Simulation.CreateSandbox(2, 64, c);
        var swarm = sim.SandboxSpawnUnit("swarm", 0, At(30, 30));
        var common = sim.SandboxSpawnUnit("tank", 0, At(30, 34));
        common.Hp = 100;
        sim.SandboxSpawnUnit("infantry", 1, At(31, 30));
        sim.Run(Seconds(3));
        Assert.True(swarm.Hp < sim.MaxHp(swarm));
        Assert.InRange(swarm.LastHurtTick, sim.Tick - Seconds(2), sim.Tick);
        Assert.Equal(0, common.LastHurtTick); // only kept for the units that regenerate
        sim.Run(Seconds(30));
        Assert.Equal(100, common.Hp);
    }

    // Repair ---------------------------------------------------------------------------------------

    [Fact]
    public void A_repair_unit_tends_the_classes_it_is_given_at_most_two_on_one_target_never_itself()
    {
        var b = GameContent.CreateDefault().Units["tank"];
        var c = Content(Variant(b, "workshop", repair: 8, repairRange: 4, healArmor: [ArmorClass.Vehicle], damage: 0));
        var sim = Simulation.CreateSandbox(2, 64, c);
        var shops = new[] { sim.SandboxSpawnUnit("workshop", 0, At(30, 30)), sim.SandboxSpawnUnit("workshop", 0, At(30, 32)), sim.SandboxSpawnUnit("workshop", 0, At(30, 34)) };
        foreach (var s in shops) s.Hp = 50;
        var tank = sim.SandboxSpawnUnit("tank", 0, At(32, 32));
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(32, 30));
        tank.Hp = 10;
        soldier.Hp = 10;
        int before = tank.Hp;
        sim.Run(1); // tick 0: one pass of repairs (once a second)
        // Three workshops in reach: two on the tank (the most wounded), the third on another workshop, none on itself.
        Assert.Equal(before + 2 * 8, tank.Hp);
        Assert.Equal(10, soldier.Hp);
        Assert.Equal(50 * 3 + 8, shops.Sum(s => s.Hp));
    }

    [Fact]
    public void An_armed_repair_unit_repairs_while_it_fires_and_a_weaponless_one_walks_to_the_wounded()
    {
        var b = GameContent.CreateDefault().Units["tank"];
        var c = Content(Variant(b, "yard", repair: 6, repairRange: 5, healArmor: [ArmorClass.Vehicle]),
                        Variant(b, "workshop", repair: 8, repairRange: 4, healArmor: [ArmorClass.Vehicle], damage: 0));
        var sim = Simulation.CreateSandbox(2, 64, c);
        var yard = sim.SandboxSpawnUnit("yard", 0, At(30, 30));
        var tank = sim.SandboxSpawnUnit("tank", 0, At(30, 33));
        tank.Hp = 100;
        var enemy = sim.SandboxSpawnUnit("infantry", 1, At(31, 30));
        sim.Run(Seconds(2) + 1);
        Assert.True(enemy.Hp < sim.MaxHp(enemy), "the yard fires");
        Assert.True(tank.Hp >= 100 + 6, $"the yard repairs while firing ({tank.Hp})");

        var shop = sim.SandboxSpawnUnit("workshop", 0, At(10, 40));
        var far = sim.SandboxSpawnUnit("tank", 0, At(17, 40));
        far.Hp = 50;
        sim.Run(Seconds(6));
        Assert.True(shop.Position.X > Fix.FromInt(11), $"the workshop walked to the wounded tank ({shop.Position.X})");
        Assert.True(far.Hp > 50);
    }

    // Market commission ----------------------------------------------------------------------------

    [Theory]
    [InlineData(-6, 24)]   // Nigeria: a fifth of the commission off
    [InlineData(-10, 20)]  // Saudi Arabia: ten points off
    [InlineData(-25, 10)]  // never below the floor
    public void A_nation_trade_fee_moves_the_commission_and_a_round_trip_still_loses(int fee, int commission)
    {
        var sim = NationMatch([new Modifier(Stat.TradeFee, fee)]);
        sim.Run(1);
        var rules = sim.Content.Market;
        Assert.Equal(commission, sim.MarketCommission(0));
        Assert.Equal(rules.CommissionPercent, sim.MarketCommission(1));
        Assert.Equal(rules.BasePrice * (100 + commission) / 100, sim.MarketBuyCost(0, ResourceKind.Materials));

        var p = sim.Players[0];
        p.Credits = Fix.FromInt(5000);
        p.Materials = Fix.Zero;
        sim.Run(1, Command.Trade(0, ResourceKind.Materials, 10));
        sim.Run(1, Command.Trade(0, ResourceKind.Materials, -10));
        Assert.Equal(Fix.Zero, p.Materials);
        Assert.True(p.Credits < Fix.FromInt(5000 - 10 * rules.BasePrice * 2 * commission / 100 + 10), $"left with {p.Credits}");
    }

    [Fact]
    public void Nigeria_trades_at_twenty_four_percent_six_points_under_the_common_commission()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96, Players = [new("nigeria", 0), new("usa", 1)] });
        sim.Run(1);
        var rules = sim.Content.Market;
        Assert.Equal(-6, sim.TradeFee(0));
        Assert.Equal(24, sim.MarketCommission(0));
        Assert.Equal(30, sim.MarketCommission(1));
        Assert.Equal(rules.BasePrice * 124 / 100, sim.MarketBuyCost(0, ResourceKind.Materials));
        Assert.Equal(rules.BasePrice * 76 / 100, sim.MarketSellGain(0, ResourceKind.Materials));
    }

    // Camouflage -----------------------------------------------------------------------------------

    private static (Simulation Sim, Entity Scout) Camouflaged(int enemyDistance, bool forest = true, bool enemyHolds = false)
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["infantry"], "ranger", camouflage: 4));
        var sim = Simulation.CreateSandbox(2, 64, c);
        if (forest) sim.SandboxSpawnNode("forest", 31, 29);
        var ranger = sim.SandboxSpawnUnit("ranger", 0, At(30, 30));
        var enemy = sim.SandboxSpawnUnit("infantry", 1, At(30 + enemyDistance, 30));
        // An ambush: it holds its ground instead of running at what it sees.
        sim.Step(enemyHolds ? [Command.SetStance(0, [ranger.Id], UnitStance.StandGround), Command.SetStance(1, [enemy.Id], UnitStance.StandGround)]
            : [Command.SetStance(0, [ranger.Id], UnitStance.StandGround)]);
        sim.Run(Seconds(4));
        return (sim, ranger);
    }

    [Fact]
    public void A_camouflaged_unit_by_the_trees_is_hidden_from_an_enemy_outside_its_spotting_distance()
    {
        var (sim, ranger) = Camouflaged(6);
        Assert.True(sim.InCover(ranger));
        Assert.True(sim.HiddenFrom(1, ranger));
        Assert.False(sim.HiddenFrom(0, ranger));
        Assert.Equal(sim.MaxHp(ranger), ranger.Hp);

        // The same unit in the open is seen and attacked.
        var (open, exposed) = Camouflaged(6, forest: false);
        Assert.False(open.HiddenFrom(1, exposed));
        open.Run(Seconds(6));
        Assert.True(exposed.Hp < open.MaxHp(exposed));
    }

    [Fact]
    public void A_camouflaged_unit_is_seen_up_close_when_it_moves_and_for_a_while_after_it_fires()
    {
        var (near, spotted) = Camouflaged(3);
        Assert.False(near.HiddenFrom(1, spotted));

        var (sim, ranger) = Camouflaged(6);
        sim.Run(1, Command.Move(0, [ranger.Id], At(30, 40)));
        Assert.False(sim.HiddenFrom(1, ranger));

        var (fired, shooter) = Camouflaged(6, enemyHolds: true);
        shooter.LastAttackTick = fired.Tick;
        fired.Run(1);
        Assert.False(fired.HiddenFrom(1, shooter));
        fired.Run(Seconds(3) + 1);
        Assert.True(fired.HiddenFrom(1, shooter));
    }

    [Fact]
    public void An_enemy_that_was_chasing_a_unit_loses_it_once_it_hides()
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["infantry"], "ranger", camouflage: 4));
        var sim = Simulation.CreateSandbox(2, 64, c);
        sim.SandboxSpawnNode("forest", 31, 29);
        var ranger = sim.SandboxSpawnUnit("ranger", 0, At(30, 30));
        var hunter = sim.SandboxSpawnUnit("infantry", 1, At(38, 30));
        // Ordered at it before it hides: the first step still sees it.
        sim.Run(1, Command.SetStance(0, [ranger.Id], UnitStance.StandGround), Command.Interact(1, [hunter.Id], ranger.Id));
        sim.Run(Seconds(1));
        Assert.True(sim.HiddenFrom(1, ranger));
        Assert.NotEqual(ranger.Id, hunter.TargetId);
        Assert.True(FixVec2.Distance(hunter.Position, ranger.Position) > Fix.FromInt(4), "the hunter stopped short of the spotting distance");
    }

    [Fact]
    public void A_bot_does_not_see_a_camouflaged_unit_and_the_hiding_survives_a_snapshot()
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["infantry"], "ranger", camouflage: 4));
        var sim = Simulation.Create(new MatchSetup { Seed = 1 }, c);
        var map = sim.Theatres[Simulation.Ground].Map;
        var spot = sim.CoverNear(Simulation.Ground, At(map.Width / 2, map.Height / 2), 30, 2);
        Assert.NotNull(spot);
        var ranger = sim.SpawnUnit(c.Units.IndexOf("ranger"), 0, spot!.Value, Simulation.Ground);
        var watcher = sim.SpawnUnit(c.Units.IndexOf(GameContent.ReconKey), 1, spot.Value + new FixVec2(Fix.FromInt(6), Fix.Zero), Simulation.Ground);
        sim.Step([Command.SetStance(0, [ranger.Id], UnitStance.StandGround), Command.SetStance(1, [watcher.Id], UnitStance.StandGround)]);
        sim.Run(Seconds(4));
        Assert.True(sim.HiddenFrom(1, ranger));

        var ctx = new BotContext();
        ctx.Refresh(sim, 1, new List<Command>());
        Assert.True(ctx.Intel.Visible(ranger.Position), "the tile is in the bot's sight");
        Assert.DoesNotContain(ranger, ctx.EnemyArmy);

        var copy = Simulation.Create(new MatchSetup { Seed = 1 }, c);
        copy.LoadState(sim.SaveState());
        Assert.Equal(ranger.HiddenFrom, copy.Get(ranger.Id)!.HiddenFrom);

        // Up close, the bot sees it.
        watcher.Position = ranger.Position + new FixVec2(Fix.FromInt(2), Fix.Zero);
        sim.Run(1);
        ctx.Refresh(sim, 1, new List<Command>());
        Assert.Contains(ranger, ctx.EnemyArmy);
    }

    // Disasters ------------------------------------------------------------------------------------

    [Fact]
    public void A_nation_resistant_to_disasters_takes_less_damage_and_one_that_rebuilds_is_paid_at_each_disaster()
    {
        var sim = NationMatch([new Modifier(Stat.DisasterDamage, -50), new Modifier(Stat.DisasterIncome, 150)], map: MapType.Tundra);
        sim.Run(1);
        var a = sim.Place(0, "barracks");
        var b = sim.Place(1, "barracks");
        var def = sim.Content.Disasters["thaw"];
        sim.Announce(def, [new DisasterZone(0, a.Position, def.RadiusTiles), new DisasterZone(1, b.Position, def.RadiusTiles)]);
        var credits0 = sim.Players[0].Credits;
        var credits1 = sim.Players[1].Credits;
        var events = sim.RunCollect(sim.Content.DisasterRules.WarningTicks + 1);
        Assert.Contains(events, e => e.Type == SimEventType.DisasterStarted);
        // Both earn their headquarters' income; player 0 the 150 credits more.
        Assert.InRange((sim.Players[0].Credits - credits0 - (sim.Players[1].Credits - credits1)).ToIntRound(), 145, 155);
        sim.Run(sim.Disaster!.DurationTicks + 2);
        int hp = sim.BuildingDef(a).Hp;
        int lostA = hp - sim.Get(a.Id)!.Hp, lostB = hp - sim.Get(b.Id)!.Hp;
        Assert.True(lostB > 0);
        Assert.InRange(lostA, lostB / 2 - 15, lostB / 2 + 15);
    }

    // Geniuses -------------------------------------------------------------------------------------

    [Fact]
    public void A_genius_condition_counts_buildings_of_a_key_or_of_an_energy_source()
    {
        var sim = NationMatch(genius: Genius(GeniusCondition.Buildings, 2, building: "factory"));
        sim.Place(0, "factory");
        sim.Run(1);
        Assert.False(sim.GeniusAccelerated(0));
        sim.Place(0, "factory");
        sim.Run(1);
        Assert.True(sim.GeniusAccelerated(0));

        var thermal = NationMatch(genius: Genius(GeniusCondition.Buildings, 3, source: EnergySource.Fossil));
        string plant = thermal.Content.Buildings.All.First(d => d.Source == EnergySource.Fossil && d.Age == 1).Key;
        for (int i = 0; i < 2; i++) thermal.Place(0, plant);
        thermal.Run(1);
        Assert.False(thermal.GeniusAccelerated(0));
        thermal.Place(0, plant);
        thermal.Run(1);
        Assert.True(thermal.GeniusAccelerated(0));
    }

    [Fact]
    public void A_genius_condition_counts_living_workers_and_a_signature_holds_once_the_workers_were_reached()
    {
        var sim = NationMatch(genius: Genius(GeniusCondition.Workers, 25, signatureWorkers: 40));
        int worker = sim.Content.Units.IndexOf(GameContent.WorkerKey);
        int start = sim.LivingWorkers(0);
        for (int i = start; i < 25; i++) sim.SpawnUnitNear(worker, 0, sim.Hq(0));
        sim.Run(Seconds(1) + 1);
        Assert.True(sim.GeniusAccelerated(0));
        Assert.False(sim.Content.Geniuses["essai_genius"].SignatureInService(sim.Players[0], sim.Content));

        for (int i = 25; i < 40; i++) sim.SpawnUnitNear(worker, 0, sim.Hq(0));
        sim.Run(Seconds(1) + 1);
        Assert.Equal(40, sim.Players[0].PeakWorkers);
        foreach (var w in sim.UnitsOf(0, GameContent.WorkerKey).Skip(10)) w.Hp = 0;
        sim.Run(Seconds(1) + 1);
        Assert.False(sim.GeniusAccelerated(0));
        var p = sim.Players[0];
        Assert.True(sim.Content.Geniuses["essai_genius"].SignatureInService(p, sim.Content));
        p.GeniusHosted = true;
        sim.Run(1);
        Assert.Equal(7, p.Modifier(Stat.GatherRate) - sim.Players[1].Modifier(Stat.GatherRate) + sim.Setup.Players[1].GatherBonusPercent - sim.Setup.Players[0].GatherBonusPercent);
    }

    [Fact]
    public void A_genius_signature_can_wait_for_a_technology()
    {
        var sim = NationMatch(genius: Genius(signatureTech: "launch"));
        var genius = sim.Content.Geniuses["essai_genius"];
        Assert.False(genius.SignatureInService(sim.Players[0], sim.Content));
        sim.GrantTech(0, "launch");
        Assert.True(genius.SignatureInService(sim.Players[0], sim.Content));
    }

    // Technologies tied to the climate -------------------------------------------------------------

    [Fact]
    public void A_technology_can_wait_for_a_climate_tier()
    {
        var c = GameContent.CreateDefault();
        c.Add(new TechDef { Key = "essai_tech", Name = "Essai", Description = "", Cost = Cost.None, ResearchTicks = 20, Building = "hq", RequiresClimateTier = 2 });
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96 }, c);
        sim.Run(1);
        var tech = c.Techs["essai_tech"];
        Assert.Contains(c.ClimateTiers[1].Name, sim.ResearchBlocker(0, sim.Hq(0), tech));
        sim.ClimateNanoDeg = c.ClimateTiers[1].ThresholdNanoDeg;
        sim.Run(1);
        Assert.Equal(2, sim.ClimateTier);
        Assert.Null(sim.ResearchBlocker(0, sim.Hq(0), tech));
    }

    // Predatory choices ----------------------------------------------------------------------------

    [Fact]
    public void A_nation_can_pay_more_cohesion_for_its_predatory_choices()
    {
        var tech = GameContent.CreateDefault().Techs.All.First(t => t.Tag == EthicsTag.Predatory
            && t.Modifiers.Any(m => m.Stat == Stat.CohesionTarget && m.Value < 0 && m.PerMinute == 0 && m.Building == null && m.Unit == null));
        int penalty = tech.Modifiers.Where(m => m.Stat == Stat.CohesionTarget && m.Value < 0 && m.Building == null && m.Unit == null).Sum(m => m.Value);
        var plain = NationMatch();
        var harsh = NationMatch([new Modifier(Stat.PredatoryCohesion, 50)]);
        foreach (var s in new[] { plain, harsh }) { s.GrantTech(0, tech.Key); s.Run(1); }
        Assert.Equal(penalty / 2, harsh.Players[0].Modifier(Stat.CohesionTarget) - plain.Players[0].Modifier(Stat.CohesionTarget));
    }

    // Population ------------------------------------------------------------------------------------

    [Fact]
    public void A_unit_without_population_is_trained_when_the_houses_are_full()
    {
        var b = GameContent.CreateDefault().Units["tank"];
        var c = Content(Variant(b, "robot", pop: 0));
        c.Add(new BuildingDef { Key = "robot_works", Name = "Atelier", Cost = Cost.None, Hp = 500, Size = 2, BuildTicks = 1, Trains = ["robot", "tank"] });
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96 }, c);
        sim.Run(1);
        var works = sim.Place(0, "robot_works");
        var grid = sim.Players[0].EconomyIn(Simulation.Ground);
        int tank = c.Units.IndexOf("tank");
        while (grid.PopUsed < grid.PopCap) { sim.SpawnUnitNear(tank, 0, sim.Hq(0)); sim.Run(1); }
        sim.Give(0, 5000, 5000, 5000);
        sim.Run(b.TrainTicks * 3, Command.Train(0, works.Id, c.Units.IndexOf("robot")));
        Assert.Single(sim.UnitsOf(0, "robot"));
        int tanks = sim.UnitsOf(0, "tank").Count;
        sim.Run(b.TrainTicks * 3, Command.Train(0, works.Id, tank));
        Assert.Equal(tanks, sim.UnitsOf(0, "tank").Count);
    }

    // Bots -----------------------------------------------------------------------------------------

    [Fact]
    public void A_bot_sends_a_badly_wounded_regenerating_unit_home_until_it_is_whole()
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["tank"], "swarm", regen: 3, regenDelay: 8 * Simulation.TicksPerSecond));
        var sim = Simulation.Create(new MatchSetup { Seed = 3 }, c);
        var bot = BotFactory.CreateBot(BotLevel.Normal, 0);
        var hq = sim.Hq(0);
        var swarm = sim.SpawnUnit(c.Units.IndexOf("swarm"), 0, hq.Position + new FixVec2(Fix.FromInt(14), Fix.FromInt(14)), Simulation.Ground);
        swarm.Hp = sim.MaxHp(swarm) / 4;
        bool sentHome = false;
        for (int t = 0; t < Seconds(20) && !sentHome; t++)
        {
            var orders = bot.Think(sim).ToArray();
            sentHome = orders.Any(o => o.Type == CommandType.Move && o.Units.Contains(swarm.Id));
            sim.Step(orders);
        }
        Assert.True(sentHome, "the bot sends its wounded swarm home");
    }

    [Fact]
    public void The_retreat_holds_a_wounded_regenerating_unit_until_it_is_almost_whole()
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["tank"], "swarm", regen: 3, regenDelay: 8 * Simulation.TicksPerSecond));
        var sim = Simulation.CreateSandbox(2, 64, c);
        var swarm = sim.SandboxSpawnUnit("swarm", 0, At(30, 30));
        var plain = sim.SandboxSpawnUnit("tank", 0, At(32, 30));
        swarm.Hp = sim.MaxHp(swarm) / 4;
        plain.Hp = sim.MaxHp(plain) / 4;
        var ctx = new BotContext();
        var retreat = new RegenerationRetreat();
        var army = new List<Entity> { swarm, plain };
        ctx.Refresh(sim, 0, new List<Command>());
        retreat.Think(ctx, army, At(10, 10));
        Assert.True(retreat.Resting(swarm.Id));
        Assert.False(retreat.Resting(plain.Id)); // it would never heal
        Assert.Contains(ctx.Out, o => o.Type == CommandType.Move && o.Units.Contains(swarm.Id));

        swarm.Hp = sim.MaxHp(swarm) * 9 / 10;
        retreat.Think(ctx, army, At(10, 10));
        Assert.True(retreat.Resting(swarm.Id));
        swarm.Hp = sim.MaxHp(swarm);
        retreat.Think(ctx, army, At(10, 10));
        Assert.False(retreat.Resting(swarm.Id));
    }

    // Review of 12 December ------------------------------------------------------------------------

    [Fact]
    public void A_sale_bought_back_at_once_loses_too_even_at_the_lowest_commission()
    {
        var sim = NationMatch([new Modifier(Stat.TradeFee, -25)]);
        sim.Run(1);
        var p = sim.Players[0];
        p.Credits = Fix.FromInt(1000);
        p.Food = Fix.FromInt(1000);
        sim.Run(1, Command.Trade(0, ResourceKind.Food, -10));
        sim.Run(1, Command.Trade(0, ResourceKind.Food, 10));
        Assert.Equal(Fix.FromInt(1000), p.Food);
        // The Centre de gouvernement's income of two ticks is far below one credit: the trades alone lose.
        Assert.True(p.Credits < Fix.FromInt(999), $"a sale bought back left {p.Credits} credits of 1000");
    }

    [Fact]
    public void An_ally_that_spots_a_camouflaged_unit_shows_it_to_the_whole_team_and_a_tower_never_shoots_it_hidden()
    {
        var c = Content(Variant(GameContent.CreateDefault().Units["infantry"], "ranger", camouflage: 4));
        var sim = Simulation.Create(new MatchSetup { Seed = 1, Players = [new("usa", 0), new("china", 1), new("china", 1)] }, c);
        var map = sim.Theatres[Simulation.Ground].Map;
        var spot = sim.CoverNear(Simulation.Ground, At(map.Width / 2, map.Height / 2), 30, 2)!.Value;
        var ranger = sim.SpawnUnit(c.Units.IndexOf("ranger"), 0, spot, Simulation.Ground);
        var recon = c.Units.IndexOf(GameContent.ReconKey);
        var far = sim.SpawnUnit(recon, 1, spot + new FixVec2(Fix.FromInt(6), Fix.Zero), Simulation.Ground);
        sim.Step([Command.SetStance(0, [ranger.Id], UnitStance.StandGround), Command.SetStance(1, [far.Id], UnitStance.StandGround)]);
        sim.Run(Seconds(4));
        Assert.True(sim.HiddenFrom(1, ranger) && sim.HiddenFrom(2, ranger));

        var near = sim.SpawnUnit(recon, 2, spot + new FixVec2(Fix.Zero, Fix.FromInt(2)), Simulation.Ground);
        sim.Step([Command.SetStance(2, [near.Id], UnitStance.Passive)]);
        Assert.False(sim.HiddenFrom(1, ranger));
        Assert.False(sim.HiddenFrom(2, ranger));
        Assert.True(sim.HiddenFrom(0, ranger) == false);

        // A tower within its range but beyond the spotting distance does not fire at it.
        var sandbox = Simulation.CreateSandbox(2, 64, c);
        sandbox.SandboxSpawnNode("forest", 31, 29);
        var hidden = sandbox.SandboxSpawnUnit("ranger", 0, At(30, 30));
        sandbox.SandboxSpawnBuilding(GameContent.TowerKey, 1, 36, 30);
        sandbox.Run(1, Command.SetStance(0, [hidden.Id], UnitStance.StandGround));
        sandbox.Run(Seconds(6));
        Assert.True(sandbox.HiddenFrom(1, hidden));
        Assert.Equal(sandbox.MaxHp(hidden), hidden.Hp);
    }

    [Fact]
    public void A_nation_resistant_to_disasters_loses_fewer_workers_to_a_heatwave()
    {
        int Lost(Modifier[] modifiers)
        {
            var sim = NationMatch(modifiers, map: MapType.Desert);
            sim.ClimateNanoDeg = 2_600_000_000;
            sim.Run(1);
            var farm = sim.Place(0, "farm");
            int worker = sim.Content.Units.IndexOf(GameContent.WorkerKey);
            for (int i = 0; i < 60; i++) sim.SpawnUnitNear(worker, 0, farm);
            int before = sim.UnitsOf(0, GameContent.WorkerKey).Count;
            var def = sim.Content.Disasters["heatwave"];
            sim.Announce(def, [new DisasterZone(0, farm.Position, def.RadiusTiles)]);
            sim.Run(sim.Content.DisasterRules.WarningTicks + def.DurationTicks + 2);
            return before - sim.UnitsOf(0, GameContent.WorkerKey).Count;
        }
        int plain = Lost([]), sturdy = Lost([new Modifier(Stat.DisasterDamage, -100)]);
        Assert.True(plain > 0);
        Assert.Equal(0, sturdy);
    }

    [Fact]
    public void A_predatory_decree_also_costs_more_cohesion()
    {
        var content = GameContent.CreateDefault();
        int decree = -1, option = -1, penalty = 0;
        for (int d = 0; d < content.Decrees.Count && decree < 0; d++)
            for (int o = 0; o < content.Decrees[d].Options.Length; o++)
            {
                var opt = content.Decrees[d].Options[o];
                int sum = opt.Modifiers.Where(m => m.Stat == Stat.CohesionTarget && m.Value < 0 && m.PerMinute == 0 && m.Building == null && m.Unit == null).Sum(m => m.Value);
                if (opt.Tag == EthicsTag.Predatory && sum < 0) { decree = d; option = o; penalty = sum; break; }
            }
        Assert.True(decree >= 0, "a predatory decree with a cohesion penalty");
        var plain = NationMatch();
        var harsh = NationMatch([new Modifier(Stat.PredatoryCohesion, 50)]);
        foreach (var s in new[] { plain, harsh }) s.Run(2, Command.SetDecree(0, decree, option));
        Assert.Equal(penalty * 50 / 100, harsh.Players[0].Modifier(Stat.CohesionTarget) - plain.Players[0].Modifier(Stat.CohesionTarget));
    }
}
