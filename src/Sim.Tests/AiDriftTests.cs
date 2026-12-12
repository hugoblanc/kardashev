using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The drift of an unbridled AI (phase 2, Simulation.AiDrift.cs): a risk without any draw that only the unbridled AI runs,
/// its warning, the rogue faction it releases, who that faction goes for, and the counters.
/// </summary>
public class AiDriftTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    /// <summary>Player 0 at the third level with a Centre de données and the given choice; its gauge at 0 (no alignment).</summary>
    private static (Simulation Sim, Entity Centre) Exposed(string? choice = GameContent.UnbridledAiKey, int level = 3)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var centre = sim.Place(0, GameContent.DataCenterKey);
        if (choice != null) sim.GrantTech(0, choice);
        var p = sim.Players[0];
        p.AiCapacity = Fix.FromInt(sim.Content.Ai.Levels[level - 1].Threshold);
        p.AiLevel = level;
        return (sim, centre);
    }

    private static Entity[] Rogues(Simulation sim) =>
        sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.Unit && Simulation.IsRogue(e.Owner)).ToArray();

    [Fact]
    public void Only_the_unbridled_ai_runs_a_risk()
    {
        foreach (var choice in new[] { null, GameContent.AlignedAiKey })
        {
            var (sim, _) = Exposed(choice);
            Assert.InRange(sim.AiAlignment(0), 0, 10);
            sim.Run(Minutes(10));
            Assert.Equal(0, sim.Players[0].AiDriftRisk);
            Assert.Equal(-1, sim.AiDriftSecondsLeft(0));
        }
        var (unbridled, _) = Exposed();
        unbridled.Run(Seconds(10));
        // Gauge 0, 35 points missing: 35 hundredths a second.
        Assert.Equal(35 * 10, unbridled.Players[0].AiDriftRisk);
    }

    [Fact]
    public void The_risk_warns_halfway_then_the_ai_breaks_free_with_half_its_drones_and_a_wave_from_its_centre()
    {
        var (sim, centre) = Exposed();
        var mine = Enumerable.Range(0, 5).Select(i => sim.SandboxSpawnUnit(GameContent.AutonomousSwarmKey, 0, At(10 + i, 40))).ToArray();
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(56, 8));
        sim.Run(1);
        int seconds = sim.AiDriftSecondsLeft(0);
        Assert.InRange(seconds, 280, 290);

        var events = sim.RunCollect(Seconds(seconds / 2 + 2));
        var warning = Assert.Single(events, e => e.Type == SimEventType.AiDriftWarning);
        Assert.Equal(0, warning.B);
        Assert.InRange(warning.C, 130, 150);
        Assert.Empty(Rogues(sim));

        events = sim.RunCollect(Seconds(seconds / 2 + 2));
        var drift = Assert.Single(events, e => e.Type == SimEventType.AiDrifted);
        Assert.Equal(centre.Id, drift.A);
        var rogue = Simulation.RogueOwnerOf(0);
        // The first, third and fifth swarm in Id order, never the soldier, and four swarms out of the Centre.
        Assert.Equal([true, false, true, false, true], mine.Select(u => u.Owner == rogue).ToArray());
        Assert.Equal(0, soldier.Owner);
        Assert.Equal(3 + sim.Content.Ai.DriftSwarmsPerCentre, drift.C);
        // Back to zero at the drift, a few seconds of growth since.
        Assert.InRange(sim.Players[0].AiDriftRisk, 0, 35 * 4);
        Assert.Equal(1, sim.Players[0].AiDrifts);
        // The rogue units are no longer the player's: out of its population, its orders ignored.
        Assert.Equal(2 + 1, sim.Players[0].PopUsed);
        var turned = mine[0];
        sim.Run(1, Command.Move(0, [turned.Id], At(60, 60)));
        Assert.NotEqual(At(60, 60), turned.TargetPos);
    }

    [Fact]
    public void A_superintelligence_drifts_twice_as_fast_and_robots_break_out()
    {
        var (sim, _) = Exposed(level: 4);
        sim.Run(Seconds(1) + 1);
        Assert.Equal(70, sim.AiDriftGainPerSecond(0));
        sim.Run(Seconds(150));
        Assert.Equal(1, sim.Players[0].AiDrifts);
        var robot = sim.Content.Units.IndexOf(GameContent.CombatRobotKey);
        Assert.Equal(sim.Content.Ai.DriftRobotsPerSuperCentre, Rogues(sim).Count(u => u.DefIndex == robot));
    }

    [Fact]
    public void Alignment_back_above_the_line_or_no_centre_left_lets_the_risk_fall()
    {
        var (sim, centre) = Exposed();
        sim.Run(Minutes(2));
        int risk = sim.Players[0].AiDriftRisk;
        Assert.True(risk > 3000, $"{risk}");
        // A gauge of 36: 100 x 2 x 1080 / (1500 + 2160) = 59, capped at 40, above 35.
        sim.Players[0].AiAlignmentInvested = Fix.FromInt(1080);
        sim.Run(Seconds(10));
        Assert.Equal(0, sim.AiDriftGainPerSecond(0));
        Assert.Equal(risk - 10 * sim.Content.Ai.DriftDecayPerSecond, sim.Players[0].AiDriftRisk);

        var (other, otherCentre) = Exposed();
        other.Run(Minutes(4));
        other.Run(Seconds(30), Command.Delete(0, [otherCentre.Id]));
        Assert.Equal(0, other.AiDriftGainPerSecond(0));
        other.Run(Minutes(5));
        Assert.Equal(0, other.Players[0].AiDrifts);
    }

    [Fact]
    public void A_rogue_unit_is_everyones_enemy_and_goes_for_its_creator_first()
    {
        var sim = Simulation.CreateSandbox(3, 64);
        var rogue = Simulation.RogueOwnerOf(0);
        Assert.True(sim.AreEnemies(rogue, 0));
        Assert.True(sim.AreEnemies(1, rogue));
        Assert.False(sim.AreEnemies(rogue, Simulation.RogueOwnerOf(1)));
        Assert.False(sim.AreEnemies(rogue, Simulation.NatureOwner));

        // Nearer to player 1's base than to its creator's, it still sets off for its creator.
        var creatorHq = sim.Hq(0);
        var otherHq = sim.Hq(1);
        var start = otherHq.Position + (creatorHq.Position - otherHq.Position) / 4;
        var swarm = sim.SandboxSpawnUnit(GameContent.AutonomousSwarmKey, rogue, start);
        sim.Run(Seconds(3));
        Assert.Equal(OrderKind.AttackMove, swarm.Order);
        Assert.True(FixVec2.DistanceSquared(swarm.TargetPos, creatorHq.Position) < FixVec2.DistanceSquared(swarm.TargetPos, otherHq.Position));

        // The creator gone, it turns on whoever is left.
        sim.Run(1, Command.Resign(0));
        sim.Run(Seconds(4));
        Assert.False(sim.IsOver);
        var far = Fix.FromInt(10);
        Assert.True(FixVec2.DistanceSquared(swarm.TargetPos, creatorHq.Position) > far * far, $"{swarm.TargetPos} {creatorHq.Position}");
    }

    [Fact]
    public void Rogue_units_fight_every_player_and_the_jamming_downs_them()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var rogue = Simulation.RogueOwnerOf(1);
        var robot = sim.SandboxSpawnUnit(GameContent.CombatRobotKey, rogue, At(30, 30));
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(33, 30));
        sim.Run(Seconds(4));
        Assert.True(soldier.Hp < sim.MaxHp(soldier) || !soldier.Alive);
        Assert.True(robot.Hp < sim.MaxHp(robot));

        var swarm = sim.SandboxSpawnUnit(GameContent.AutonomousSwarmKey, rogue, At(50, 50));
        var battery = sim.SandboxSpawnUnit(GameContent.AntiAirKey, 1, At(46, 50));
        sim.Run(1, Command.SetStance(1, [battery.Id], UnitStance.Passive));
        Assert.True(sim.IsJammed(swarm));
        int killed = sim.Players[0].UnitsKilled;
        sim.Run(Seconds(5));
        Assert.False(swarm.Alive);
        // A rogue death is nobody's loss.
        Assert.Equal(0, sim.Players[1].UnitsLost);
        Assert.True(sim.Players[0].UnitsKilled >= killed);
    }

    [Fact]
    public void The_drift_and_the_rogues_survive_a_snapshot()
    {
        var setup = new MatchSetup { Seed = 5, Players = [new PlayerSetup("france", 0), new PlayerSetup("russia", 1)] };
        var sim = Simulation.Create(setup);
        var p = sim.Players[0];
        p.AiDriftRisk = 4321;
        p.AiDrifts = 2;
        var hq = sim.Hq(1);
        sim.SpawnUnit(sim.Content.Units.IndexOf(GameContent.AutonomousSwarmKey), Simulation.RogueOwnerOf(1), hq.Position + new FixVec2(Fix.FromInt(6), Fix.Zero), Simulation.Ground);
        sim.Run(Seconds(3));
        var copy = Simulation.Create(setup);
        copy.LoadState(sim.SaveState());
        Assert.Equal(p.AiDriftRisk, copy.Players[0].AiDriftRisk);
        Assert.Equal(2, copy.Players[0].AiDrifts);
        Assert.Single(copy.Entities, e => e.Alive && e.Owner == Simulation.RogueOwnerOf(1));
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
        for (int i = 0; i < Seconds(5); i++) { sim.Step([]); copy.Step([]); }
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
    }
}
