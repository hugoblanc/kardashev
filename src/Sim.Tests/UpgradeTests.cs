using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>Building upgrades: bought on the building, prerequisites, exclusive choices and each new effect.</summary>
public class UpgradeTests
{
    /// <summary>
    /// A modifier's scope must fit its stat: an unknown key throws at every step on every machine, and a scope the stat
    /// does not read (a damage bonus without its armour class, a unit key on a building stat) does nothing silently.
    /// </summary>
    [Fact]
    public void Every_modifier_has_the_scope_its_stat_reads()
    {
        var c = GameContent.CreateDefault();
        var all = c.Techs.All.SelectMany(t => t.Modifiers)
            .Concat(c.Nations.All.SelectMany(n => n.Modifiers))
            .Concat(c.Decrees.All.SelectMany(d => d.Options.SelectMany(o => o.Modifiers)))
            .Concat(c.Geniuses.All.SelectMany(g => g.Modifiers.Concat(g.SignatureModifiers).Concat(g.Age3Modifiers).Concat(g.Age4Modifiers)))
            .Concat(c.ClimateTiers.SelectMany(t => t.Modifiers));
        foreach (var m in all)
        {
            bool buildingOnly = m.Stat is Stat.BuildingEnergy or Stat.BuildingPop or Stat.BuildingOutput or Stat.BuildingInput
                or Stat.BuildingRange or Stat.BuildingDamage or Stat.CohesionPerBuildings or Stat.BuildingHealth;
            // Emissions, building prices, production and building speed may be national or scoped to one building type.
            bool buildingMay = buildingOnly || m.Stat is Stat.Emissions or Stat.BuildingCost or Stat.UnitProductionSpeed or Stat.BuildSpeed;
            bool unitMay = m.Stat is Stat.UnitCost or Stat.UnitHealth or Stat.GatherRate or Stat.UnitDamage or Stat.UnitArmor;
            Assert.True(buildingMay || m.Building == null, $"{m.Stat} does not read a building key");
            Assert.True(!buildingOnly || m.Building != null, $"{m.Stat} needs a building key");
            Assert.True(unitMay || m.Unit == null, $"{m.Stat} does not read a unit key");
            Assert.Equal(m.Stat == Stat.BuildingDamage, m.Against != null);
            if (m.Building != null) Assert.True(c.Buildings.Contains(m.Building), m.Building);
            if (m.Unit != null) Assert.True(c.Units.Contains(m.Unit), m.Unit);
        }
    }

    [Fact]
    public void Every_upgradable_building_offers_two_or_three_upgrades_with_one_exclusive_pair()
    {
        var c = GameContent.CreateDefault();
        var byBuilding = c.Techs.All.Where(t => t.IsUpgrade).GroupBy(t => t.Building).ToList();
        // Nine of age 1, five of age 2 (the Dock and the four age 2 buildings of the Earth, lot 6c), and every age 3
        // building but the Grand Faisceau (design-age3-stellaire.md, section 4; the fleet's two when lot 6b is there) and
        // the plain support buildings of lot E2 (Anneau d'habitat, Fonderie solaire).
        Assert.Equal(9, byBuilding.Count(g => g.All(t => t.Age == 1)));
        Assert.Equal(5, byBuilding.Count(g => g.All(t => t.Age == 2)));
        var age3 = c.Buildings.All.Where(b => b.Age == 3 && b.Key is not (GameContent.GreatBeamKey or GameContent.SolarHabitatKey or GameContent.SolarFoundryKey)).Select(b => b.Key).Order();
        Assert.Equal(age3, byBuilding.Where(g => g.All(t => t.Age == 3)).Select(g => g.Key).Order());
        // Age 4 (lot 6e): every galaxy building but the Habitat and the Cerveau en couches.
        var age4 = c.Buildings.All.Where(b => b.Age == 4 && b.Key is not (GameContent.GalacticHabitatKey or GameContent.LayeredBrainKey)).Select(b => b.Key).Order();
        Assert.Equal(age4, byBuilding.Where(g => g.All(t => t.Age == 4)).Select(g => g.Key).Order());
        // No natural ethical path (design-age4-galactique.md, section 4.1): the Condenseur and the Portail have one neutral upgrade.
        string[] single = [GameContent.CondenserKey, GameContent.PortalKey];
        foreach (var g in byBuilding)
        {
            bool one = single.Contains(g.Key);
            Assert.InRange(g.Count(), one ? 1 : 2, one ? 1 : 3);
            Assert.True(c.Buildings.Contains(g.Key));
            // A defense has no natural ethical path: the Lance-faisceau's and the Bastion's upgrades are all neutral.
            if (one || g.Key is "beam_lance" or GameContent.BastionKey) Assert.All(g, t => Assert.Equal(EthicsTag.Neutral, t.Tag));
            else Assert.Single(g, t => t.Excludes != null);
        }
        foreach (var t in c.Techs.All)
        {
            if (t.Requires != null) Assert.True(c.Techs.Contains(t.Requires));
            if (t.Excludes != null) Assert.True(c.Techs.Contains(t.Excludes));
        }
    }

    [Fact]
    public void An_upgrade_is_bought_on_its_building_and_applies_to_every_building_of_the_type()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 0, 500, 500);
        var farm = sim.Place(0, "farm");
        int harvesters = sim.TechIndex("farm_harvesters");

        Assert.Equal("Pas dans ce bâtiment", sim.ResearchBlocker(0, sim.Hq(0), sim.Content.Techs[harvesters]));
        var events = sim.RunCollect(Seconds(36), Command.Research(0, farm.Id, harvesters));

        Assert.True(sim.HasTech(0, "farm_harvesters"));
        Assert.Contains(events, e => e.Type == SimEventType.ResearchCompleted && e.A == farm.Id && e.C == harvesters);
        Assert.Equal(15, sim.Players[0].Modifier(Stat.FarmYield));
        Assert.Equal(0, sim.Players[1].Modifier(Stat.FarmYield));
    }

    [Fact]
    public void A_prerequisite_blocks_until_researched()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 0, 2000, 2000);
        var plant = sim.Place(0, "thermal");
        var capture = sim.Content.Techs["thermal_capture"];

        Assert.Equal("Nécessite Turbines à cycle combiné", sim.ResearchBlocker(0, plant, capture));
        sim.Run(1, Command.Research(0, plant.Id, capture.Index));
        Assert.Empty(plant.ResearchQueue);

        sim.GrantTech(0, "thermal_combined");
        Assert.Null(sim.ResearchBlocker(0, plant, capture));
    }

    [Fact]
    public void Virtuous_and_predatory_upgrades_of_a_building_exclude_each_other_even_while_queued()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 0, 2000, 2000);
        var mine = sim.Place(0, "mine");
        var safety = sim.Content.Techs["mine_safety"];
        var tailings = sim.Content.Techs["mine_tailings"];

        sim.Run(1, Command.Research(0, mine.Id, tailings.Index));
        Assert.Equal("Incompatible avec Barrage de résidus économique", sim.ResearchBlocker(0, mine, safety));

        sim.Run(1, Command.CancelResearch(0, mine.Id));
        Assert.Null(sim.ResearchBlocker(0, mine, safety));

        sim.GrantTech(0, "mine_safety");
        Assert.Equal("Incompatible avec Normes de sûreté indépendantes", sim.ResearchBlocker(0, mine, tailings));
    }

    [Fact]
    public void Building_scoped_energy_changes_only_that_building_type()
    {
        var sim = TestUtil.NewMatch();
        sim.Place(0, "farm"); sim.Place(0, "farm"); sim.Place(0, "housing");
        sim.Run(1);
        int before = sim.Players[0].EnergyConsumed;

        sim.GrantTech(0, "farm_harvesters"); // farms: +1 MW each
        sim.GrantTech(0, "housing_insulation"); // housing: 1 MW instead of 2
        sim.Run(1);

        Assert.Equal(before + 2 - 1, sim.Players[0].EnergyConsumed);
        Assert.Equal(-2, sim.BuildingEnergy(0, sim.Content.Buildings["farm"]));
        Assert.Equal(-1, sim.BuildingEnergy(0, sim.Content.Buildings["housing"]));
        Assert.Equal(-1, sim.BuildingEnergy(1, sim.Content.Buildings["farm"]));

        sim.GrantTech(0, "housing_cheap"); // both rival cuts, forced: the bill falls to zero and never below
        sim.Run(1);
        Assert.Equal(0, sim.BuildingEnergy(0, sim.Content.Buildings["housing"]));
    }

    [Fact]
    public void Raised_housing_gives_more_population()
    {
        var sim = TestUtil.NewMatch();
        sim.Place(0, "housing");
        sim.Run(1);
        int before = sim.Players[0].PopCap;
        sim.GrantTech(0, "housing_raise");
        sim.Run(1);
        Assert.Equal(before + 5, sim.Players[0].PopCap);
    }

    [Fact]
    public void Electric_mining_gathers_more_materials()
    {
        int baseline = GatheredMaterials(null), upgraded = GatheredMaterials("mine_electric");
        // 15% more per tick; trips to the drop-off are the same, so the gain is under 15%.
        Assert.InRange(upgraded * 100 / baseline, 105, 115);
    }

    private static int GatheredMaterials(string? tech)
    {
        var sim = TestUtil.NewMatch();
        if (tech != null) sim.GrantTech(0, tech);
        var worker = sim.UnitsOf(0, "worker")[0];
        var ore = sim.NearestNode(worker, "ore");
        int start = sim.Players[0].Materials.ToIntFloor();
        sim.Run(Seconds(120), Command.Interact(0, [worker.Id], ore.Id));
        return sim.Players[0].Materials.ToIntFloor() - start + worker.CarryAmount.ToIntFloor();
    }

    [Fact]
    public void Relaxed_standards_cut_fuel_and_raise_emissions()
    {
        long baseEmitted = 0;
        int baseCredits = 0;
        foreach (bool relaxed in new[] { false, true })
        {
            var sim = TestUtil.NewMatch();
            sim.Place(0, "thermal");
            if (relaxed) sim.GrantTech(0, "thermal_relaxed");
            sim.Run(Seconds(100));
            int credits = sim.Players[0].Credits.ToIntFloor();
            long emitted = sim.Players[0].EmittedNanoDeg;
            if (!relaxed) { baseCredits = credits; baseEmitted = emitted; continue; }
            // 100 s of fuel: 60 Cr normally, 36 Cr relaxed.
            Assert.InRange(credits - baseCredits, 23, 25);
            Assert.InRange(emitted * 100 / baseEmitted, 124, 126);
        }
    }

    [Fact]
    public void Superconducting_magnets_raise_fusion_output()
    {
        var sim = TestUtil.NewMatch();
        sim.Place(0, "fusion");
        sim.Run(1);
        Assert.Equal(120, sim.Players[0].EnergyFusion);
        sim.GrantTech(0, "fusion_magnets");
        sim.Run(1);
        Assert.Equal(150, sim.Players[0].EnergyFusion);
    }

    [Fact]
    public void Military_contractors_speed_up_combat_units_but_not_workers()
    {
        foreach (bool contractors in new[] { false, true })
        {
            // China: the United States train the Marine in place of the Fantassin.
            var sim = Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96, Players = [new("china", 0), new("usa", 1)] });
            sim.Give(0, 500, 500, 500);
            var barracks = sim.Place(0, "barracks");
            if (contractors) sim.GrantTech(0, "barracks_contractors");
            int workers = sim.UnitsOf(0, "worker").Count;
            // Infantry takes 15 s, 12 s with +25%. Workers take 13 s either way.
            sim.Run(Seconds(12) + 2, Command.Train(0, barracks.Id, sim.Content.Units.IndexOf("infantry")), Command.Train(0, sim.Hq(0).Id, sim.Content.Units.IndexOf("worker")));
            Assert.Equal(contractors ? 1 : 0, sim.UnitsOf(0, "infantry").Count);
            Assert.Equal(workers, sim.UnitsOf(0, "worker").Count);
        }
    }

    [Fact]
    public void Armour_upgrades_reduce_damage_taken_by_their_class_only()
    {
        var sim = TestUtil.NewMatch();
        var enemy = sim.UnitsOf(1, "worker")[0];
        var soldier = sim.SpawnUnit(sim.Content.Units.IndexOf("infantry"), 0, sim.UnitsOf(0, "worker")[0].Position, Simulation.Ground);
        var tank = sim.SpawnUnit(sim.Content.Units.IndexOf("tank"), 0, sim.UnitsOf(0, "worker")[1].Position, Simulation.Ground);
        sim.GrantTech(0, "barracks_vests");
        sim.Run(1);

        int soldierHp = soldier.Hp, tankHp = tank.Hp;
        sim.DealDamage(enemy, 10, [], soldier);
        sim.DealDamage(enemy, 10, [], tank);
        Assert.Equal(8, soldierHp - soldier.Hp);
        Assert.Equal(10, tankHp - tank.Hp);

        sim.GrantTech(0, "factory_armor");
        sim.Run(1);
        tankHp = tank.Hp;
        sim.DealDamage(enemy, 10, [], tank);
        Assert.Equal(8, tankHp - tank.Hp);
    }

    [Fact]
    public void Predatory_upgrades_cost_cohesion_and_virtuous_ones_raise_it()
    {
        var sim = TestUtil.NewMatch();
        sim.GrantTech(0, "business_offshore");
        sim.GrantTech(1, "business_social");
        sim.Run(1);
        Assert.Equal(54, sim.Players[0].CohesionTarget.ToIntFloor());
        Assert.Equal(65, sim.Players[1].CohesionTarget.ToIntFloor());
        Assert.Equal(30, sim.Players[0].Modifier(Stat.BusinessIncome));
    }
}
