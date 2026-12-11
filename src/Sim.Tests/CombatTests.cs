using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The combat lot of manques-genre.md: stances and the post, the group march, and the artillery's shell (minimum range,
/// blast, flight time). Every fight is in the middle of a 64-tile sandbox, far from both headquarters.
/// </summary>
public class CombatTests
{
    private const int Second = Simulation.TicksPerSecond;

    private static FixVec2 At(double x, double y) => new(Fix.Cents((long)(x * 100)), Fix.Cents((long)(y * 100)));

    private static void Stance(Simulation sim, UnitStance stance, params Entity[] units) =>
        sim.Step([Command.SetStance(units[0].Owner, units.Select(u => u.Id).ToArray(), stance)]);

    private static double X(Entity e) => e.Position.X.ToDoubleForDisplay();

    /// <summary>Our soldier at (20, 32) and an enemy soldier that will not fight back at (26, 32), in sight, walking away east.</summary>
    private static (Simulation Sim, Entity Ours, Entity Runner) Chase(UnitStance stance)
    {
        var sim = Simulation.CreateSandbox();
        var ours = sim.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        var runner = sim.SandboxSpawnUnit("infantry", 1, At(26.5, 32.5));
        Stance(sim, UnitStance.Passive, runner);
        Stance(sim, stance, ours);
        sim.Step([Command.Move(1, [runner.Id], At(55.5, 32.5))]);
        return (sim, ours, runner);
    }

    [Fact]
    public void Defensive_unit_follows_an_enemy_a_few_tiles_then_walks_back_to_its_post()
    {
        var (sim, ours, _) = Chase(UnitStance.Defensive);
        double farthest = 0;
        for (int t = 0; t < 20 * Second; t++)
        {
            sim.Step([]);
            farthest = System.Math.Max(farthest, X(ours));
        }
        Assert.True(farthest > 21.5, $"it went after the enemy ({farthest})");
        Assert.True(farthest <= 20.5 + Simulation.DefensiveLeashTiles + 0.5, $"no farther than the leash ({farthest})");
        Assert.True(FixVec2.Distance(ours.Position, At(20.5, 32.5)) < Fix.FromInt(1), $"back at its post: {ours.Position}");
        Assert.Equal(OrderKind.Idle, ours.Order);
        Assert.False(ours.AutoEngaged);
    }

    [Fact]
    public void Aggressive_unit_chases_without_limit_and_stays_where_the_fight_ended()
    {
        var (sim, ours, _) = Chase(UnitStance.Aggressive);
        sim.Run(20 * Second);
        Assert.True(X(ours) > 20.5 + Simulation.DefensiveLeashTiles + 5, $"it kept chasing ({X(ours)})");
    }

    [Fact]
    public void Stand_ground_unit_never_moves_and_shoots_only_what_comes_in_range()
    {
        var sim = Simulation.CreateSandbox();
        var ours = sim.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        var enemy = sim.SandboxSpawnUnit("infantry", 1, At(27.5, 32.5));
        Stance(sim, UnitStance.Passive, enemy);
        Stance(sim, UnitStance.StandGround, ours);
        var start = ours.Position;
        sim.Run(5 * Second);
        Assert.Equal(start, ours.Position);
        Assert.Equal(60, enemy.Hp);

        sim.Run(5 * Second, Command.Move(1, [enemy.Id], At(23.5, 32.5)));
        Assert.True(enemy.Hp < 60, "in range, it is shot");
        Assert.Equal(start, ours.Position);
    }

    [Fact]
    public void Stand_ground_unit_is_not_shoved_off_its_spot_by_a_crowd_walking_through_it()
    {
        var sim = Simulation.CreateSandbox();
        var tank = sim.SandboxSpawnUnit("tank", 0, At(30.5, 32.5));
        var crowd = Enumerable.Range(0, 8).Select(i => sim.SandboxSpawnUnit("infantry", 0, At(24.5, 31 + i % 4 * 0.8))).ToArray();
        Stance(sim, UnitStance.StandGround, tank);
        var start = tank.Position;
        sim.Run(15 * Second, Command.Move(0, crowd.Select(u => u.Id).ToArray(), At(36.5, 32.5), loose: true));
        Assert.Equal(start, tank.Position);
        Assert.True(crowd.All(u => X(u) > 33), "the crowd went around it");
    }

    [Fact]
    public void Passive_unit_does_not_fight_back_but_obeys_an_attack_order()
    {
        var sim = Simulation.CreateSandbox();
        var ours = sim.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        var enemy = sim.SandboxSpawnUnit("infantry", 1, At(23.5, 32.5));
        Stance(sim, UnitStance.Passive, ours);
        sim.Run(3 * Second);
        Assert.True(ours.Hp < 60, "the enemy shoots it");
        Assert.Equal(60, enemy.Hp);

        sim.Run(2 * Second, Command.Interact(0, [ours.Id], enemy.Id));
        Assert.True(enemy.Hp < 60, "an order is carried out whatever the stance");
    }

    [Fact]
    public void A_new_stance_ends_a_fight_it_forbids_and_makes_the_spot_the_post()
    {
        var sim = Simulation.CreateSandbox();
        var ours = sim.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        var enemy = sim.SandboxSpawnUnit("infantry", 1, At(25.5, 32.5));
        Stance(sim, UnitStance.Passive, enemy);
        sim.Run(Second);
        Assert.Equal(OrderKind.Attack, ours.Order);
        Assert.True(ours.AutoEngaged);

        Stance(sim, UnitStance.Passive, ours);
        Assert.Equal(OrderKind.Idle, ours.Order);
        Assert.Equal(ours.Position, ours.Post);
        Assert.Equal(UnitStance.Passive, ours.Stance);
    }

    /// <summary>An artillery and a scout car three tiles apart, sent 40 tiles away: the tick each one stops.</summary>
    private static (int Artillery, int Recon, double GapMidway) MarchArrivals(bool loose)
    {
        var sim = Simulation.CreateSandbox();
        var art = sim.SandboxSpawnUnit("artillery", 0, At(10.5, 30.5));
        var recon = sim.SandboxSpawnUnit("recon", 0, At(10.5, 33.5));
        sim.Step([Command.Move(0, [art.Id, recon.Id], At(50.5, 32), loose)]);
        int artAt = -1, reconAt = -1;
        double gapMidway = 0;
        for (int t = 1; t < 60 * Second && (artAt < 0 || reconAt < 0); t++)
        {
            sim.Step([]);
            if (artAt < 0 && art.Order == OrderKind.Idle) artAt = t;
            if (reconAt < 0 && recon.Order == OrderKind.Idle) reconAt = t;
            if (t == 15 * Second) gapMidway = FixVec2.Distance(art.Position, recon.Position).ToDoubleForDisplay();
        }
        return (artAt, reconAt, gapMidway);
    }

    [Fact]
    public void A_group_sent_far_marches_at_the_pace_of_its_slowest_unit_and_arrives_together()
    {
        var (art, recon, gap) = MarchArrivals(loose: false);
        Assert.True(art > 0 && recon > 0);
        Assert.True(System.Math.Abs(art - recon) <= 2 * Second, $"arrived together: artillery {art}, scout car {recon}");
        Assert.True(gap < 5, $"side by side on the way ({gap} tiles)");

        var (artLoose, reconLoose, gapLoose) = MarchArrivals(loose: true);
        Assert.True(artLoose - reconLoose > 10 * Second, $"each at its own speed: artillery {artLoose}, scout car {reconLoose}");
        Assert.True(gapLoose > 10, $"the scout car ran ahead ({gapLoose} tiles)");
    }

    [Fact]
    public void A_short_move_or_a_single_unit_is_no_march()
    {
        var sim = Simulation.CreateSandbox();
        var art = sim.SandboxSpawnUnit("artillery", 0, At(20.5, 30.5));
        var recon = sim.SandboxSpawnUnit("recon", 0, At(20.5, 32.5));
        sim.Step([Command.Move(0, [art.Id, recon.Id], At(24.5, 31.5))]);
        Assert.Equal(Fix.Zero, recon.MarchSpeed);
        sim.Step([Command.Move(0, [recon.Id], At(55.5, 31.5))]);
        Assert.Equal(Fix.Zero, recon.MarchSpeed);
    }

    [Fact]
    public void Artillery_ordered_onto_a_large_building_too_close_backs_off_far_enough_to_shell_it()
    {
        var sim = Simulation.CreateSandbox();
        var hq = sim.Entities.First(e => e.Owner == 1 && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);
        var toward = new FixVec2(Fix.FromInt(32), Fix.FromInt(32)) - hq.Position;
        var side = toward.X > Fix.Zero ? 1 : -1;
        var art = sim.SandboxSpawnUnit("artillery", 0, hq.Position + new FixVec2(Fix.FromInt(side * 4), Fix.Zero));
        int hp = hq.Hp;
        sim.Run(30 * Second, Command.Interact(0, [art.Id], hq.Id));
        Assert.True(hq.Hp < hp, $"it shelled the headquarters ({hq.Hp} of {hp})");
    }

    [Fact]
    public void Defensive_unit_shelled_from_beyond_its_leash_goes_after_the_gun()
    {
        var sim = Simulation.CreateSandbox();
        var ours = sim.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        var gun = sim.SandboxSpawnUnit("artillery", 1, At(31, 32.5));
        Stance(sim, UnitStance.Defensive, ours);
        sim.Step([Command.Interact(1, [gun.Id], ours.Id)]);
        sim.Run(15 * Second);
        Assert.True(gun.Hp < sim.Content.Units["artillery"].Hp, $"it charged the gun beyond its leash ({X(ours)}, gun {gun.Hp})");
    }

    [Fact]
    public void Workers_and_medics_keep_no_stance()
    {
        var sim = Simulation.CreateSandbox();
        var worker = sim.SandboxSpawnUnit("worker", 0, At(20.5, 32.5));
        var medic = sim.SandboxSpawnUnit(GameContent.MedicKey, 0, At(22.5, 32.5));
        Stance(sim, UnitStance.StandGround, worker, medic);
        Assert.Equal(UnitStance.Aggressive, worker.Stance);
        Assert.Equal(UnitStance.Aggressive, medic.Stance);
    }

    [Fact]
    public void Artillery_does_not_fire_inside_its_minimum_range_and_backs_off_under_a_direct_order()
    {
        var sim = Simulation.CreateSandbox();
        var art = sim.SandboxSpawnUnit("artillery", 0, At(20.5, 32.5));
        var enemy = sim.SandboxSpawnUnit("infantry", 1, At(22.5, 32.5));
        Stance(sim, UnitStance.Passive, enemy);
        sim.Run(5 * Second);
        Assert.Equal(60, enemy.Hp);
        Assert.Empty(sim.Shells);
        Assert.Equal(OrderKind.Idle, art.Order);

        sim.Run(15 * Second, Command.Interact(0, [art.Id], enemy.Id));
        Assert.True(enemy.Hp < 60, "it backed off, then fired");
        Assert.True(FixVec2.Distance(art.Position, enemy.Position) > sim.Content.Units["artillery"].MinRange);
    }

    /// <summary>
    /// Five enemy soldiers who will not move, packed or three tiles apart, a soldier of ours beside the first one, and one
    /// shell at the first one. Returns the damage each enemy took, and ours.
    /// </summary>
    private static (int[] Enemies, int Ally) OneShell(bool packed)
    {
        var sim = Simulation.CreateSandbox();
        var art = sim.SandboxSpawnUnit("artillery", 0, At(20.5, 32.5));
        double step = packed ? 0.7 : 3;
        var enemies = Enumerable.Range(0, 5).Select(i => sim.SandboxSpawnUnit("infantry", 1, At(29.5 + (i % 2) * step, 30.5 + (i / 2) * step))).ToArray();
        var ally = sim.SandboxSpawnUnit("infantry", 0, At(29.5, 29.9));
        Stance(sim, UnitStance.Passive, enemies);
        Stance(sim, UnitStance.Passive, ally);
        sim.Step([Command.Interact(0, [art.Id], enemies[0].Id)]);
        while (sim.Shells.Count == 0) sim.Step([]);
        while (sim.Shells.Count > 0) sim.Step([]);
        return (enemies.Select(e => 60 - e.Hp).ToArray(), 60 - ally.Hp);
    }

    [Fact]
    public void A_shell_blasts_a_packed_group_less_at_the_rim_and_spares_allies()
    {
        var (packed, ally) = OneShell(packed: true);
        Assert.Equal(30, packed[0]);
        Assert.True(packed.Count(d => d > 0) >= 3, $"the blast hits the packed group: {string.Join(",", packed)}");
        Assert.True(packed.Skip(1).All(d => d < 30), $"less at the rim: {string.Join(",", packed)}");
        Assert.Equal(0, ally);

        var (spread, _) = OneShell(packed: false);
        Assert.Equal(1, spread.Count(d => d > 0));
        Assert.True(packed.Sum() >= 2 * spread.Sum(), $"a packed group loses far more: {packed.Sum()} against {spread.Sum()}");
    }

    [Fact]
    public void A_shell_misses_a_target_that_keeps_moving()
    {
        var sim = Simulation.CreateSandbox();
        var art = sim.SandboxSpawnUnit("artillery", 0, At(20.5, 32.5));
        var runner = sim.SandboxSpawnUnit("infantry", 1, At(30.5, 22.5));
        Stance(sim, UnitStance.Passive, runner);
        sim.Step([Command.Move(1, [runner.Id], At(30.5, 50.5)), Command.Interact(0, [art.Id], runner.Id)]);
        while (sim.Shells.Count == 0) sim.Step([]);
        var shell = sim.Shells[0];
        Assert.True(shell.ImpactTick - shell.FireTick >= Second, "a shell takes time to land");
        while (sim.Shells.Count > 0) sim.Step([]);
        Assert.Equal(60, runner.Hp);
    }

    [Fact]
    public void Artillery_never_aims_at_flying_units()
    {
        var sim = Simulation.CreateSandbox();
        var art = sim.SandboxSpawnUnit("artillery", 0, At(20.5, 32.5));
        var drone = sim.SandboxSpawnUnit("drone", 1, At(27.5, 32.5));
        Stance(sim, UnitStance.Passive, drone);
        sim.Run(5 * Second, Command.Interact(0, [art.Id], drone.Id));
        Assert.Equal(40, drone.Hp);
        Assert.Empty(sim.Shells);
    }

    [Fact]
    public void Reserved_commands_change_nothing_yet()
    {
        CommandType[] reserved = [CommandType.Garrison, CommandType.Ungarrison, CommandType.Trade, CommandType.Donate, CommandType.Guard, CommandType.SetFormation];
        var plain = Simulation.CreateSandbox();
        var sent = Simulation.CreateSandbox();
        var unit = sent.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        plain.SandboxSpawnUnit("infantry", 0, At(20.5, 32.5));
        var hq = sent.Hq(0);
        foreach (var type in reserved)
        {
            plain.Step([]);
            sent.Step([new Command { Type = type, Player = 0, Units = [unit.Id, hq.Id], TargetId = hq.Id, DefIndex = 1 }]);
        }
        Assert.Equal(plain.ComputeHash(), sent.ComputeHash());
    }

    [Fact]
    public void Two_machines_agree_on_a_battle_with_shells_tick_by_tick()
    {
        Simulation Battle()
        {
            var sim = Simulation.CreateSandbox();
            for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit("artillery", 0, At(14.5, 28.5 + 2 * i));
            for (int i = 0; i < 12; i++) sim.SandboxSpawnUnit("infantry", 1, At(40.5 + i % 3, 28.5 + i / 3));
            return sim;
        }
        var a = Battle();
        var b = Battle();
        var army = a.Entities.Where(e => e.Kind == EntityKind.Unit && e.Owner == 1).Select(e => e.Id).ToArray();
        var guns = a.Entities.Where(e => e.Kind == EntityKind.Unit && e.Owner == 0).Select(e => e.Id).ToArray();
        Command[] orders = [Command.AttackMove(1, army, At(14.5, 31.5)), Command.SetStance(0, guns, UnitStance.StandGround)];
        bool shells = false;
        for (int t = 0; t < 40 * Second; t++)
        {
            a.Step(t == 0 ? orders : []);
            b.Step(t == 0 ? orders : []);
            shells |= a.Shells.Count > 0;
            Assert.Equal(a.ComputeHash(), b.ComputeHash());
        }
        Assert.True(shells);
    }
}
