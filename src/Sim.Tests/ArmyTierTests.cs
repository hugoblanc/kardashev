using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The army tiers of age 1 (manques-genre.md, element 8; GameContent.ArmyTiers.cs): three attack and three armour tiers
/// per family, sold by the building that trains it, the third behind a Centre spatial; what they change in a fight, in a
/// shelter, and what the bots buy.
/// </summary>
public class ArmyTierTests
{
    private const int Second = Simulation.TicksPerSecond;

    private static FixVec2 At(double x, double y) => new(Fix.Cents((long)(x * 100)), Fix.Cents((long)(y * 100)));

    private static string Key(string family, bool attack, int tier) => GameContent.ArmyTierKey(family, attack, tier);

    private static void GrantLine(Simulation sim, int player, string family, bool attack, int upTo)
    {
        for (int t = 1; t <= upTo; t++) sim.GrantTech(player, Key(family, attack, t));
    }

    // Content -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Each_family_has_an_attack_and_an_armour_line_of_three_tiers_dearer_and_longer_each_time()
    {
        var c = GameContent.CreateDefault();
        foreach (var f in GameContent.ArmyFamilies)
            foreach (bool attack in new[] { true, false })
            {
                TechDef? previous = null;
                for (int tier = 1; tier <= 3; tier++)
                {
                    var t = c.Techs[Key(f.Key, attack, tier)];
                    Assert.Equal(tier, t.Tier);
                    Assert.Equal(f.Building, t.Building);
                    Assert.Equal(1, t.Age);
                    Assert.False(t.IsUpgrade);
                    Assert.Equal(previous?.Key, t.Requires);
                    Assert.Equal(tier == 3 ? "spaceport" : null, t.RequiresBuilding);
                    if (previous != null)
                    {
                        Assert.True(BotContextValue(t.Cost) > BotContextValue(previous.Cost), t.Key);
                        Assert.True(t.ResearchTicks > previous.ResearchTicks, t.Key);
                    }
                    previous = t;
                }
            }
        Assert.Equal(12, c.Techs.All.Count(t => t.Tier > 0));
    }

    private static int BotContextValue(Cost c) => c.Food + c.Materials + c.Credits;

    [Fact]
    public void A_tier_reaches_the_units_its_building_trains_attack_the_armed_ones_armour_all()
    {
        var c = GameContent.CreateDefault();
        foreach (var f in GameContent.ArmyFamilies)
        {
            var trains = c.Buildings[f.Building].Trains;
            var attack = c.Techs[Key(f.Key, true, 1)].Modifiers;
            var armor = c.Techs[Key(f.Key, false, 1)].Modifiers;
            Assert.All(attack, m => Assert.Equal(Stat.UnitDamage, m.Stat));
            Assert.All(armor, m => Assert.Equal(Stat.UnitArmor, m.Stat));
            Assert.Equal(trains.Where(u => c.Units[u].Damage > 0).Order(), attack.Select(m => m.Unit!).Order());
            Assert.Equal(trains.Order(), armor.Select(m => m.Unit!).Order());
        }
        // The medic heals, it does not shoot: armour only.
        Assert.DoesNotContain(c.Techs[Key("infantry", true, 1)].Modifiers, m => m.Unit == GameContent.MedicKey);
        Assert.Contains(c.Techs[Key("infantry", false, 1)].Modifiers, m => m.Unit == GameContent.MedicKey);
        Assert.Contains("fantassins, tireurs d'élite et infirmiers", c.Techs[Key("infantry", false, 1)].Description);
    }

    // Research ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_tier_needs_the_one_before_and_the_third_a_centre_spatial()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 5000, 5000, 5000);
        var barracks = sim.Place(0, "barracks");
        var second = sim.Content.Techs[Key("infantry", true, 2)];
        var third = sim.Content.Techs[Key("infantry", true, 3)];
        Assert.Equal("Nécessite Armement d'infanterie I", sim.ResearchBlocker(0, barracks, second));
        Assert.Equal("Pas dans ce bâtiment", sim.ResearchBlocker(0, sim.Hq(0), sim.Content.Techs[Key("infantry", true, 1)]));

        var events = sim.RunCollect(Seconds(41), Command.Research(0, barracks.Id, sim.TechIndex(Key("infantry", true, 1))));
        Assert.True(sim.HasTech(0, Key("infantry", true, 1)));
        Assert.Contains(events, e => e.Type == SimEventType.ResearchCompleted && e.C == sim.TechIndex(Key("infantry", true, 1)));
        Assert.Null(sim.ResearchBlocker(0, barracks, second));

        sim.GrantTech(0, second.Key);
        Assert.Equal("Nécessite : Centre spatial", sim.ResearchBlocker(0, barracks, third));
        sim.Place(0, "spaceport");
        Assert.Null(sim.ResearchBlocker(0, barracks, third));
    }

    [Fact]
    public void Vehicle_tiers_are_sold_at_the_complexe_industriel_only()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 5000, 5000, 5000);
        var barracks = sim.Place(0, "barracks");
        var factory = sim.Place(0, "factory");
        var tier = sim.Content.Techs[Key("vehicles", false, 1)];
        Assert.Equal("Pas dans ce bâtiment", sim.ResearchBlocker(0, barracks, tier));
        Assert.Null(sim.ResearchBlocker(0, factory, tier));
    }

    // Damage ------------------------------------------------------------------------------------------------------------

    /// <summary>Damage of one shot of <paramref name="attacker"/> on <paramref name="target"/> at each of <paramref name="shots"/> ticks, the target healed between shots.</summary>
    private static List<int> Shots(Simulation sim, Entity attacker, Entity target, int shots)
    {
        var def = sim.UnitDef(attacker);
        var hits = new List<int>();
        for (int i = 0; i < shots; i++)
        {
            target.Hp = 10_000;
            sim.DealDamage(attacker, def.Damage, def.Bonuses, target);
            hits.Add(10_000 - target.Hp);
            sim.Step([]);
        }
        return hits;
    }

    /// <summary>A soldier of player 0 and one of player 1, far apart, on a sandbox.</summary>
    private static (Simulation Sim, Entity Ours, Entity Theirs) Duel(string ours = "infantry", string theirs = "infantry")
    {
        var sim = Simulation.CreateSandbox();
        var a = sim.SandboxSpawnUnit(ours, 0, At(20.5, 20.5));
        var b = sim.SandboxSpawnUnit(theirs, 1, At(44.5, 44.5));
        // Passive: a shot unit would otherwise walk up to the other and the duel would change the hit points measured.
        sim.Run(1, Command.SetStance(0, [a.Id], UnitStance.Passive), Command.SetStance(1, [b.Id], UnitStance.Passive));
        return (sim, a, b);
    }

    [Fact]
    public void Without_any_tier_every_shot_is_what_it_was()
    {
        var (sim, ours, theirs) = Duel();
        Assert.All(Shots(sim, ours, theirs, 200), d => Assert.Equal(6, d));
    }

    [Theory]
    [InlineData(1, 6.9)]
    [InlineData(2, 7.8)]
    [InlineData(3, 9.0)]
    public void An_attack_tier_adds_its_percent_on_average_even_to_a_six_point_shot(int tiers, double expected)
    {
        var (sim, ours, theirs) = Duel();
        GrantLine(sim, 0, "infantry", attack: true, tiers);
        sim.Step([]);
        var hits = Shots(sim, ours, theirs, 2000);
        Assert.InRange(hits.Average(), expected - 0.08, expected + 0.08);
        // Rounded up or down, never further: 6.9 is 6 or 7.
        Assert.All(hits, d => Assert.InRange(d, (int)expected, (int)expected + 1));
    }

    [Fact]
    public void An_armour_tier_takes_its_percent_off_the_shots_a_unit_receives()
    {
        var (sim, ours, theirs) = Duel();
        GrantLine(sim, 1, "infantry", attack: false, 2);
        sim.Step([]);
        Assert.Equal(20, sim.UnitArmorPercent(1, sim.UnitDef(theirs)));
        Assert.InRange(Shots(sim, ours, theirs, 2000).Average(), 4.8 - 0.08, 4.8 + 0.08);
    }

    [Fact]
    public void Armour_tiers_add_to_the_bulletproof_vests_under_one_cap_of_fifty()
    {
        var (sim, ours, theirs) = Duel();
        sim.GrantTech(1, "barracks_vests");
        GrantLine(sim, 1, "infantry", attack: false, 3);
        sim.Step([]);
        var def = sim.UnitDef(theirs);
        Assert.Equal(50, sim.UnitArmorPercent(1, def));
        // The fight takes off what the sheet says, in one step: 6 x (1 - 0.5) = 3 on every shot, the vests' 20 and the
        // tiers' 30 added rather than taken one after the other (6 x 0.8 x 0.7 = 3.4).
        Assert.All(Shots(sim, ours, theirs, 500), d => Assert.Equal(3, d));
        // The sheet reads the same number for every unit of the family, the medic included; a drone has none of it.
        Assert.Equal(50, sim.UnitArmorPercent(1, sim.Content.Units[GameContent.MedicKey]));
        Assert.Equal(0, sim.UnitArmorPercent(1, sim.Content.Units["drone"]));
    }

    [Fact]
    public void A_tier_of_one_family_leaves_the_other_untouched()
    {
        var (sim, tank, theirs) = Duel("tank");
        GrantLine(sim, 0, "infantry", attack: true, 3);
        sim.Step([]);
        Assert.Equal(0, sim.UnitDamagePercent(0, sim.UnitDef(tank)));
        Assert.All(Shots(sim, tank, theirs, 50), d => Assert.Equal(14 * 250 / 100, d));
    }

    [Fact]
    public void An_artillery_shell_carries_the_vehicle_attack_tier()
    {
        int Blast(bool tiers)
        {
            var sim = Simulation.CreateSandbox();
            var target = sim.SandboxSpawnBuilding("barracks", 1, 30, 30)!;
            var gun = sim.SandboxSpawnUnit("artillery", 0, At(31.5, 40.5));
            if (tiers) GrantLine(sim, 0, "vehicles", attack: true, 3);
            int hp = target.Hp;
            sim.Run(1, Command.Interact(0, [gun.Id], target.Id));
            while (target.Hp == hp && sim.Tick < 20 * Second) sim.Step([]);
            return hp - target.Hp;
        }
        Assert.Equal(120, Blast(false));
        Assert.Equal(180, Blast(true));
    }

    // Towers and shelters -----------------------------------------------------------------------------------------------

    [Fact]
    public void Soldiers_in_a_tower_fire_with_their_attack_tier_and_workers_without()
    {
        var sim = Simulation.CreateSandbox();
        var tower = sim.SandboxSpawnBuilding(GameContent.TowerKey, 0, 12, 8)!;
        var soldiers = new[] { sim.SandboxSpawnUnit("infantry", 0, At(15.5, 8.5)), sim.SandboxSpawnUnit("infantry", 0, At(16.5, 8.5)) };
        var worker = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(15.5, 9.5));
        sim.Run(10 * Second, Command.Garrison(0, [soldiers[0].Id, soldiers[1].Id, worker.Id], tower.Id));
        Assert.Equal(3, tower.Occupants.Count);
        Assert.Equal(3 * 4, sim.GarrisonFire(tower));
        GrantLine(sim, 0, "infantry", attack: true, 2);
        sim.Step([]);
        // Two soldiers at +30 % and one worker: 4 x 1.3 x 2 + 4 = 14.4, shown truncated.
        Assert.Equal(14, sim.GarrisonFire(tower));
    }

    [Fact]
    public void A_lone_soldier_in_a_tower_still_fires_with_his_first_tier_on_average()
    {
        var sim = Simulation.CreateSandbox();
        var tower = sim.SandboxSpawnBuilding(GameContent.TowerKey, 0, 12, 8)!;
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(15.5, 8.5));
        var target = sim.SandboxSpawnUnit("infantry", 1, At(40.5, 40.5));
        sim.Run(10 * Second, Command.Garrison(0, [soldier.Id], tower.Id));
        Assert.Single(tower.Occupants);
        double Average() => Enumerable.Range(0, 2000).Select(_ => { sim.Step([]); return sim.GarrisonShot(tower, target); }).Average();
        Assert.Equal(4.0, Average());
        GrantLine(sim, 0, "infantry", attack: true, 1);
        sim.Step([]);
        // 4 x 1.15 = 4.6: 4 or 5 a shot, 4.6 on average, where a truncation would leave 4.
        Assert.InRange(Average(), 4.6 - 0.08, 4.6 + 0.08);
    }

    [Fact]
    public void A_tower_takes_no_tier_neither_on_its_gun_nor_on_its_walls()
    {
        var sim = Simulation.CreateSandbox();
        var tower = sim.SandboxSpawnBuilding(GameContent.TowerKey, 0, 30, 30)!;
        var soldier = sim.SandboxSpawnUnit("infantry", 1, At(31.5, 40.5));
        foreach (var f in GameContent.ArmyFamilies)
        {
            GrantLine(sim, 0, f.Key, attack: true, 3);
            GrantLine(sim, 0, f.Key, attack: false, 3);
        }
        sim.Step([]);
        soldier.Hp = 10_000;
        sim.DealDamage(tower, sim.BuildingDef(tower).Damage, [], soldier);
        Assert.Equal(10_000 - sim.BuildingDef(tower).Damage, soldier.Hp);
        int before = tower.Hp;
        sim.DealDamage(soldier, 6, sim.UnitDef(soldier).Bonuses, tower);
        Assert.Equal(3, before - tower.Hp);
    }

    // Bots --------------------------------------------------------------------------------------------------------------

    /// <summary>Tier research orders a peaceful, rich bot sends over <paramref name="minutes"/>.</summary>
    private static List<string> TiersBought(BotDifficulty level, int minutes, System.Action<Simulation>? setup = null) =>
        TierOrders(level, minutes, setup).Bought;

    /// <summary>Tier orders, and how many of them came while another tier was still being researched.</summary>
    private static (List<string> Bought, int Overlaps) TierOrders(BotDifficulty level, int minutes, System.Action<Simulation>? setup = null)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7 });
        sim.Give(0, 20_000, 20_000, 20_000);
        setup?.Invoke(sim);
        var bot = new SkirmishBot(0, level, 7) { Peaceful = true };
        var bought = new List<string>();
        int overlaps = 0;
        for (int t = 0; t < minutes * 60 * Second; t++)
        {
            var commands = bot.Think(sim).ToList();
            foreach (var c in commands)
            {
                if (c.Type != CommandType.Research || sim.Content.Techs[c.DefIndex].Tier == 0) continue;
                bought.Add(sim.Content.Techs[c.DefIndex].Key);
                if (sim.Entities.Any(e => e.Owner == 0 && e.ResearchQueue.Any(r => sim.Content.Techs[r].Tier > 0))) overlaps++;
            }
            sim.Step(commands);
        }
        return (bought, overlaps);
    }

    [Theory]
    [InlineData(BotDifficulty.VeryEasy)]
    [InlineData(BotDifficulty.Easy)]
    public void Below_normal_a_bot_never_buys_a_tier(BotDifficulty level) =>
        Assert.Empty(TiersBought(level, 14));

    [Theory]
    [InlineData(BotDifficulty.Normal)]
    [InlineData(BotDifficulty.Hard)]
    public void From_normal_a_bot_with_an_army_buys_its_first_tiers_one_at_a_time(BotDifficulty level)
    {
        var (bought, overlaps) = TierOrders(level, 12);
        Assert.NotEmpty(bought);
        Assert.Equal(0, overlaps);
        Assert.EndsWith("_1", bought[0]);
        Assert.DoesNotContain(bought, k => k.EndsWith("_3"));
        Assert.Equal(bought.Count, bought.Distinct().Count());
    }

    [Fact]
    public void A_normal_bot_stops_at_the_second_tier_even_with_a_centre_spatial()
    {
        var bought = TiersBought(BotDifficulty.Normal, 12, sim =>
        {
            sim.Place(0, "spaceport");
            foreach (var f in GameContent.ArmyFamilies)
            {
                GrantLine(sim, 0, f.Key, attack: true, 2);
                GrantLine(sim, 0, f.Key, attack: false, 2);
            }
        });
        Assert.Empty(bought);
    }

    [Fact]
    public void A_bot_alternates_attack_and_armour_rather_than_rushing_one_line()
    {
        var bought = TiersBought(BotDifficulty.Hard, 14);
        Assert.True(bought.Count(k => k.StartsWith("tier_infantry_")) >= 2, string.Join(", ", bought));
        foreach (var f in GameContent.ArmyFamilies)
        {
            // At every step the two lines of a family stand level or one tier apart.
            int attack = 0, armor = 0;
            foreach (var k in bought.Where(k => k.StartsWith($"tier_{f.Key}_")))
            {
                if (k.Contains("_attack_")) attack++; else armor++;
                Assert.True(System.Math.Abs(attack - armor) <= 1, string.Join(", ", bought));
            }
        }
    }

    [Fact]
    public void Without_a_centre_spatial_a_bot_whose_infantry_waits_for_tier_three_turns_to_its_vehicles()
    {
        var bought = TiersBought(BotDifficulty.Hard, 14, sim =>
        {
            GrantLine(sim, 0, "infantry", attack: true, 2);
            GrantLine(sim, 0, "infantry", attack: false, 2);
        });
        Assert.DoesNotContain(bought, k => k.StartsWith("tier_infantry"));
        Assert.Contains(bought, k => k.StartsWith("tier_vehicles"));
    }

}
