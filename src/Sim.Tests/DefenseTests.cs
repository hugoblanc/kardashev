using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Defending a base at age 1 (manques-genre.md, elements 2 and 3): the Tourelle de défense, and the shelter of the
/// Centre de gouvernement and the Tourelle. Sandbox of 64 tiles: our headquarters at (2, 2), the enemy's at (58, 58).
/// </summary>
public class DefenseTests
{
    private const int Second = Simulation.TicksPerSecond;

    private static FixVec2 At(double x, double y) => new(Fix.Cents((long)(x * 100)), Fix.Cents((long)(y * 100)));

    private static Entity Tower(Simulation sim, int owner, int x, int y) => sim.SandboxSpawnBuilding(GameContent.TowerKey, owner, x, y)!;

    private static Entity[] Spawn(Simulation sim, string key, int owner, int count, double x, double y) =>
        Enumerable.Range(0, count).Select(i => sim.SandboxSpawnUnit(key, owner, At(x + i % 4, y + i / 4))).ToArray();

    private static int[] Ids(params Entity[] units) => units.Select(u => u.Id).ToArray();

    private static int Alive(Simulation sim, int owner, string key) => sim.UnitsOf(owner, key).Count;

    // The Tourelle ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Ten_soldiers_break_on_a_lone_tower()
    {
        var sim = Simulation.CreateSandbox();
        var tower = Tower(sim, 0, 30, 30);
        var soldiers = Spawn(sim, "infantry", 1, 10, 44.5, 29.5);
        sim.Run(90 * Second, Command.AttackMove(1, Ids(soldiers), tower.Position));
        Assert.True(tower.Alive, "the tower stands");
        Assert.Equal(0, Alive(sim, 1, "infantry"));
    }

    [Fact]
    public void Artillery_breaks_a_tower_from_beyond_its_reach_without_a_loss()
    {
        var sim = Simulation.CreateSandbox();
        var tower = Tower(sim, 0, 30, 30);
        var guns = Spawn(sim, "artillery", 1, 2, 42.5, 30.5);
        // Two tiles out of the tower's reach (8 tiles from its edge), within the guns' (11).
        Assert.True(FixVec2.Distance(guns[0].Position, tower.Position) > Fix.FromInt(GameContent.TowerRangeTiles + 3));
        sim.Run(60 * Second, Command.Interact(1, Ids(guns), tower.Id));
        Assert.False(tower.Alive, "the tower fell");
        Assert.All(guns, g => Assert.Equal(sim.MaxHp(g), g.Hp));
    }

    [Fact]
    public void A_tower_shoots_what_comes_within_its_reach()
    {
        var sim = Simulation.CreateSandbox();
        var tower = Tower(sim, 0, 30, 30);
        var soldier = sim.SandboxSpawnUnit("infantry", 1, At(31, 41.5));
        sim.Run(3 * Second);
        Assert.Equal(60, soldier.Hp);
        sim.Run(4 * Second, Command.Move(1, [soldier.Id], At(31, 39.5)));
        Assert.True(soldier.Hp < 60, "in reach, shot");
    }

    [Fact]
    public void A_tower_needs_a_barracks_and_a_player_raises_six_at_most()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxGive(0, new Cost(0, 5000, 5000));
        var worker = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(10.5, 10.5));
        var def = sim.Content.Buildings[GameContent.TowerKey];
        sim.Step([Command.Build(0, [worker.Id], def.Index, 12, 12)]);
        Assert.DoesNotContain(sim.Entities, e => e.Kind == EntityKind.Building && e.DefIndex == def.Index);

        sim.SandboxSpawnBuilding("barracks", 0, 20, 4);
        for (int i = 0; i < GameContent.MaxTowers + 1; i++)
            sim.Step([Command.Build(0, [worker.Id], def.Index, 10 + 3 * i, 16).AsQueued()]);
        Assert.Equal(GameContent.MaxTowers, sim.Entities.Count(e => e.Kind == EntityKind.Building && e.DefIndex == def.Index));
        Assert.NotNull(sim.BuildLimitBlocker(0, def));
    }

    // Shelter ---------------------------------------------------------------------------------------------------------

    /// <summary>Five workers gathering ore beside our headquarters.</summary>
    private static (Simulation Sim, Entity[] Workers, Entity Ore) Miners(int count = 5)
    {
        var sim = Simulation.CreateSandbox();
        var ore = sim.SandboxSpawnNode("ore", 10, 4)!;
        var workers = Spawn(sim, GameContent.WorkerKey, 0, count, 8.5, 8.5);
        sim.Run(10 * Second, Command.Interact(0, Ids(workers), ore.Id));
        Assert.All(workers, w => Assert.True(w.Order is OrderKind.Gather or OrderKind.ReturnCargo));
        return (sim, workers, ore);
    }

    [Fact]
    public void The_general_alert_shelters_the_workers_and_the_all_clear_sends_them_back_to_their_work()
    {
        var (sim, workers, ore) = Miners();
        var hq = sim.Hq(0);
        int pop = sim.Players[0].PopUsed;
        sim.Run(10 * Second, Command.Garrison(0, Ids(workers)));
        Assert.Equal(5, hq.Occupants.Count);
        Assert.Equal(0, Alive(sim, 0, GameContent.WorkerKey));
        Assert.Equal(pop, sim.Players[0].PopUsed);
        Assert.Equal(0, sim.Players[0].UnitsLost);

        sim.Run(5 * Second, Command.AllClearAlert(0));
        Assert.Empty(hq.Occupants);
        var back = sim.UnitsOf(0, GameContent.WorkerKey);
        Assert.Equal(5, back.Count);
        Assert.All(back, w => Assert.True(w.Order is OrderKind.Gather or OrderKind.ReturnCargo && (w.TargetId == ore.Id || w.TargetId == hq.Id), $"{w.Order} {w.TargetId}"));
        Assert.All(back, w => Assert.Equal(30, w.Hp));
    }

    [Fact]
    public void The_general_alert_spreads_the_workers_over_the_shelters_with_room()
    {
        var (sim, workers, _) = Miners(14);
        var hq = sim.Hq(0);
        var tower = Tower(sim, 0, 14, 10);
        sim.Run(15 * Second, Command.Garrison(0, Ids(workers)));
        Assert.Equal(10, hq.Occupants.Count);
        Assert.Equal(4, tower.Occupants.Count);
    }

    [Fact]
    public void Each_occupant_adds_to_every_shot_of_its_building()
    {
        var plain = Simulation.CreateSandbox();
        var (sheltered, workers, _) = Miners(10);
        sheltered.Run(10 * Second, Command.Garrison(0, Ids(workers)));
        Assert.Equal(10, sheltered.Hq(0).Occupants.Count);
        var hqDef = plain.BuildingDef(plain.Hq(0));
        Assert.Equal(10 * hqDef.GarrisonShotDamage, sheltered.GarrisonFire(sheltered.Hq(0)));

        int Shot(Simulation sim)
        {
            var target = sim.SandboxSpawnUnit("tank", 1, At(9.5, 3.5));
            sim.Run(2 * Second);
            return sim.MaxHp(target) - target.Hp;
        }
        int alone = Shot(plain), helped = Shot(sheltered);
        Assert.True(helped > alone * 2, $"{alone} alone, {helped} with ten workers inside");
    }

    [Fact]
    public void A_medic_inside_adds_nothing_to_the_shots()
    {
        var sim = Simulation.CreateSandbox();
        var medics = Spawn(sim, "medic", 0, 3, 8.5, 8.5);
        sim.Run(10 * Second, Command.Garrison(0, Ids(medics)));
        Assert.Equal(3, sim.Hq(0).Occupants.Count);
        Assert.Equal(0, sim.GarrisonFire(sim.Hq(0)));
    }

    [Fact]
    public void The_all_clear_lets_the_workers_out_and_keeps_the_soldiers_at_their_post()
    {
        var (sim, workers, _) = Miners(3);
        var tower = Tower(sim, 0, 12, 8);
        var soldiers = Spawn(sim, "infantry", 0, 2, 14.5, 8.5);
        sim.Run(10 * Second, Command.Garrison(0, Ids(soldiers), tower.Id), Command.Garrison(0, Ids(workers), tower.Id));
        Assert.Equal(5, tower.Occupants.Count);
        sim.Run(2 * Second, Command.AllClearAlert(0));
        Assert.Equal(2, tower.Occupants.Count);
        Assert.All(tower.Occupants, o => Assert.Equal(sim.Content.Units.IndexOf("infantry"), o.UnitDef));
        sim.Run(2 * Second, Command.Ungarrison(0, [tower.Id]));
        Assert.Empty(tower.Occupants);
    }

    [Fact]
    public void Occupants_come_out_when_their_building_falls()
    {
        var (sim, workers, _) = Miners();
        var tower = Tower(sim, 0, 14, 10);
        sim.Run(15 * Second, Command.Garrison(0, Ids(workers), tower.Id));
        Assert.Equal(5, tower.Occupants.Count);
        sim.Step([Command.Delete(0, [tower.Id])]);
        var out_ = sim.UnitsOf(0, GameContent.WorkerKey);
        Assert.Equal(5, out_.Count);
        Assert.All(out_, w => Assert.Equal(OrderKind.Idle, w.Order));
        Assert.All(out_, w => Assert.True(FixVec2.Distance(w.Position, tower.Position) < Fix.FromInt(4), $"beside the ruin: {w.Position}"));
    }

    [Fact]
    public void Only_workers_and_foot_soldiers_take_shelter_and_a_right_click_sends_them_in()
    {
        var sim = Simulation.CreateSandbox();
        var tower = Tower(sim, 0, 14, 10);
        var tank = sim.SandboxSpawnUnit("tank", 0, At(18.5, 18.5));
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(19.5, 18.5));
        sim.Run(10 * Second, Command.Garrison(0, [tank.Id], tower.Id), Command.Interact(0, [soldier.Id], tower.Id));
        Assert.True(tank.Alive);
        Assert.Single(tower.Occupants);
        Assert.Equal(sim.Content.Units.IndexOf("infantry"), tower.Occupants[0].UnitDef);
        Assert.False(soldier.Alive);
        Assert.Equal(tower.Id, soldier.ShelteredIn);
        Assert.Contains(sim.Entities, e => e == tank);
        Assert.DoesNotContain(sim.Entities, e => e == soldier);
    }

    [Fact]
    public void A_full_shelter_turns_the_next_ones_away()
    {
        var (sim, workers, _) = Miners(7);
        var tower = Tower(sim, 0, 14, 10);
        sim.Run(15 * Second, Command.Garrison(0, Ids(workers), tower.Id));
        Assert.Equal(5, tower.Occupants.Count);
        // The two left over went to the next shelter with room: the headquarters.
        Assert.Equal(2, sim.Hq(0).Occupants.Count);
    }

    [Fact]
    public void A_shelter_lets_its_occupants_out_on_order_and_the_enemy_cannot_empty_it()
    {
        var (sim, workers, _) = Miners();
        var hq = sim.Hq(0);
        sim.Run(10 * Second, Command.Garrison(0, Ids(workers)));
        sim.Step([Command.Ungarrison(1, [hq.Id])]);
        Assert.Equal(5, hq.Occupants.Count);
        sim.Step([Command.Ungarrison(0, [hq.Id])]);
        Assert.Empty(hq.Occupants);
        Assert.Equal(5, Alive(sim, 0, GameContent.WorkerKey));
    }

    [Fact]
    public void Two_machines_agree_on_a_raid_beaten_off_from_shelters()
    {
        ulong Raid()
        {
            var (sim, workers, _) = Miners(12);
            Tower(sim, 0, 14, 10);
            var raiders = Spawn(sim, "recon", 1, 4, 30.5, 30.5);
            sim.Run(3 * Second, Command.AttackMove(1, Ids(raiders), At(9.5, 8.5)), Command.Garrison(0, Ids(workers)));
            for (int t = 0; t < 40 * Second; t++) sim.Step(t == 30 * Second ? [Command.AllClearAlert(0)] : []);
            return sim.ComputeHash();
        }
        Assert.Equal(Raid(), Raid());
    }
}
