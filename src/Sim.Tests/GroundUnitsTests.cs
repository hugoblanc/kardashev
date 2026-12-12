using System.Linq;
using Kardashev.Bots.Balance;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The four ground units of 8 December 2026 (docs/design/unites-sol-age1.md): the medic's healing, and the counters
/// each unit was made for, at equal cost on the combat bench.
/// </summary>
public class GroundUnitsTests(ITestOutputHelper output)
{
    private const int Budget = 1500;

    private static FixVec2 At(int x, int y) => new(Fix.FromInt(x), Fix.FromInt(y));

    [Fact]
    public void New_units_come_after_every_older_unit_and_train_where_planned()
    {
        var c = GameContent.CreateDefault();
        int lastOlder = c.Units.IndexOf("return_capsule");
        foreach (var key in new[] { GameContent.SniperKey, GameContent.MedicKey, GameContent.ReconKey, GameContent.AntiAirKey })
            Assert.True(c.Units.IndexOf(key) > lastOlder, key);
        Assert.Equal(["infantry", "sniper", "medic"], c.Buildings["barracks"].Trains);
        Assert.Equal(["tank", "drone", "artillery", "recon", "antiair", GameContent.AutonomousSwarmKey, GameContent.CombatRobotKey],
            c.Buildings["factory"].Trains);
    }

    [Fact]
    public void Medic_heals_its_wounded_soldier_six_points_a_second_up_to_full_and_leaves_vehicles_alone()
    {
        var sim = Simulation.CreateSandbox();
        var medic = sim.SandboxSpawnUnit(GameContent.MedicKey, 0, At(30, 30));
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(32, 30));
        var tank = sim.SandboxSpawnUnit("tank", 0, At(30, 32));
        soldier.Hp = 20; tank.Hp = 100;

        sim.Run(Simulation.TicksPerSecond * 3);
        Assert.InRange(soldier.Hp, 20 + 2 * 6, 20 + 3 * 6);
        sim.Run(Simulation.TicksPerSecond * 10);
        Assert.Equal(60, soldier.Hp);
        Assert.Equal(100, tank.Hp);
    }

    [Fact]
    public void Medic_tends_the_most_wounded_soldier_first()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxSpawnUnit(GameContent.MedicKey, 0, At(30, 30));
        var scratched = sim.SandboxSpawnUnit("infantry", 0, At(31, 30));
        var sniper = sim.SandboxSpawnUnit(GameContent.SniperKey, 0, At(30, 31));
        scratched.Hp = 50; // 83 % left
        sniper.Hp = 20;    // 44 % left
        sim.Run(Simulation.TicksPerSecond * 2);
        Assert.Equal(50, scratched.Hp);
        Assert.True(sniper.Hp > 20);
    }

    [Fact]
    public void Idle_medic_walks_to_a_wounded_soldier_in_sight()
    {
        var sim = Simulation.CreateSandbox();
        var medic = sim.SandboxSpawnUnit(GameContent.MedicKey, 0, At(20, 30));
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(27, 30));
        soldier.Hp = 10;
        sim.Run(Simulation.TicksPerSecond * 8);
        Assert.True(medic.Position.X > Fix.FromInt(22), "the medic walked toward the wounded soldier");
        Assert.True(soldier.Hp > 10);
    }

    [Fact]
    public void Advancing_medic_holds_back_while_an_enemy_is_in_sight_and_nobody_is_wounded()
    {
        var sim = Simulation.CreateSandbox();
        var medic = sim.SandboxSpawnUnit(GameContent.MedicKey, 0, At(20, 30));
        sim.SandboxSpawnUnit("tank", 1, At(29, 30));
        sim.Step([Command.AttackMove(0, [medic.Id], At(45, 30))]);
        sim.Run(Simulation.TicksPerSecond * 6);
        Assert.True(medic.Position.X < Fix.FromInt(22), $"the medic stopped short of the enemy, at x = {medic.Position.X}");

        // Without an enemy in sight, it walks on to its destination.
        var calm = Simulation.CreateSandbox();
        var walker = calm.SandboxSpawnUnit(GameContent.MedicKey, 0, At(20, 30));
        calm.Step([Command.AttackMove(0, [walker.Id], At(32, 30))]);
        calm.Run(Simulation.TicksPerSecond * 8);
        Assert.True(walker.Position.X > Fix.FromInt(30));
    }

    [Fact]
    public void Advancing_medic_whose_patient_is_healed_meanwhile_plans_a_new_path_to_its_destination()
    {
        var sim = Simulation.CreateSandbox();
        var medic = sim.SandboxSpawnUnit(GameContent.MedicKey, 0, At(20, 30));
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(20, 37));
        soldier.Hp = 10;
        sim.Step([Command.AttackMove(0, [medic.Id], At(45, 30))]);
        sim.Run(Simulation.TicksPerSecond);
        Assert.Equal(soldier.Id, medic.TargetId);

        soldier.Hp = sim.UnitDef(soldier).Hp;
        sim.Run(12);
        Assert.Equal(0, medic.TargetId);
        Assert.True(medic.Path.Count > 0 && medic.Path[^1].X >= 44, $"the medic heads for its destination, path ends at {(medic.Path.Count > 0 ? medic.Path[^1] : default)}");
        sim.Run(Simulation.TicksPerSecond * 14);
        Assert.True(medic.Position.X > Fix.FromInt(43), $"the medic reached its destination, at x = {medic.Position.X}");
    }

    [Fact]
    public void Medics_tip_an_even_infantry_fight()
    {
        var c = GameContent.CreateDefault();
        int value = 21 * CombatBench.Value(c, "infantry");
        int medics = 5, soldiers = (value - medics * CombatBench.Value(c, GameContent.MedicKey)) / CombatBench.Value(c, "infantry");
        var r = CombatBench.Fight([("infantry", soldiers), (GameContent.MedicKey, medics)], [("infantry", 21)], c);
        output.WriteLine($"{r.A} vs {r.B}: left {r.ValueLeftA}/{r.ValueLeftB}");
        Assert.Equal(1, r.Winner);
    }

    [Theory]
    [InlineData("sniper", "infantry")]
    [InlineData("recon", "sniper")]
    [InlineData("recon", "artillery")]
    [InlineData("tank", "sniper")]
    [InlineData("infantry", "recon")]
    [InlineData("tank", "recon")]
    [InlineData("antiair", "drone")]
    [InlineData("infantry", "antiair")]
    [InlineData("tank", "antiair")]
    public void Counter_wins_clearly_at_equal_cost(string counter, string victim)
    {
        var r = CombatBench.EqualCost(counter, victim, Budget);
        output.WriteLine($"{r.A} x{r.CountA} vs {r.B} x{r.CountB}: left {r.ValueLeftA}/{r.ValueLeftB}");
        Assert.Equal(1, r.Winner);
        // Clearly: the loser is wiped out while the winner keeps at least a third of its value.
        Assert.True(r.ValueLeftB == 0 && r.ValueLeftA * 3 >= r.ValueA, $"{counter} must beat {victim} clearly");
    }

    [Fact]
    public void Anti_air_battery_is_the_hard_counter_of_drones()
    {
        double ratio = CombatBench.BreakEvenRatio("antiair", "drone", Budget);
        double infantry = CombatBench.BreakEvenRatio("infantry", "drone", Budget);
        output.WriteLine($"antiair > drone {ratio:0.00}, infantry > drone {infantry:0.00}");
        Assert.True(ratio > infantry, "the specialist beats drones better than the all-rounder");
    }
}
