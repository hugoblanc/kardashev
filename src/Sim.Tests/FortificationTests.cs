using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Walls and gates (M2, Simulation.Fortifications.cs). Sandbox of 64 tiles: a wall of player 0 runs across the whole map
/// at x = 30 with a gate at y = 32, player 0 on the west side (headquarters at (2, 2)), player 1 on the east.
/// </summary>
public class FortificationTests
{
    private const int Second = Simulation.TicksPerSecond;
    private const int WallX = 30, GateY = 32;

    private static FixVec2 At(double x, double y) => new(Fix.Cents((long)(x * 100)), Fix.Cents((long)(y * 100)));

    /// <summary>The wall across the map and its gate; player 2, when there is one, is player 0's ally.</summary>
    private static (Simulation Sim, Entity Gate) Walled(int players = 2, bool gate = true)
    {
        var sim = Simulation.CreateSandbox(players, teams: players == 3 ? [0, 1, 0] : null);
        Entity? g = null;
        for (int y = 1; y < 63; y++)
        {
            if (gate && y == GateY) g = sim.SandboxSpawnBuilding(GameContent.GateKey, 0, WallX, y);
            else Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.WallKey, 0, WallX, y));
        }
        return (sim, g!);
    }

    private static bool West(Entity u) => u.Position.X < Fix.FromInt(WallX);

    [Fact]
    public void The_gate_opens_for_its_side_and_closes_behind()
    {
        var (sim, gate) = Walled();
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(24.5, 32.5));
        sim.Step([Command.Move(0, [soldier.Id], At(38.5, 32.5))]);
        bool opened = false;
        for (int t = 0; t < 15 * Second; t++) { sim.Step([]); opened |= sim.IsGateOpen(gate); }
        Assert.True(opened, "the gate opened");
        Assert.False(West(soldier), "through the gate");
        Assert.False(sim.IsGateOpen(gate), "closed again behind it");
        Assert.True(FixVec2.Distance(soldier.Position, At(38.5, 32.5)) < Fix.One);
    }

    [Fact]
    public void An_ally_walks_through_the_gate()
    {
        var (sim, _) = Walled(players: 3);
        var ally = sim.SandboxSpawnUnit("infantry", 2, At(38.5, 30.5));
        sim.Run(20 * Second, Command.Move(2, [ally.Id], At(20.5, 34.5)));
        Assert.True(West(ally), "the ally came in");
    }

    [Fact]
    public void An_enemy_cannot_walk_through_a_closed_gate()
    {
        var (sim, gate) = Walled();
        var enemy = sim.SandboxSpawnUnit(GameContent.WorkerKey, 1, At(38.5, 32.5));
        sim.Run(20 * Second, Command.Move(1, [enemy.Id], At(20.5, 32.5)));
        Assert.False(West(enemy), "kept out");
        Assert.False(sim.IsGateOpen(gate));
        Assert.True(gate.Alive);
    }

    [Fact]
    public void An_enemy_right_behind_an_ally_slips_in_while_the_gate_is_open()
    {
        var (sim, gate) = Walled();
        var mine = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(36.5, 32.5));
        var enemy = sim.SandboxSpawnUnit(GameContent.WorkerKey, 1, At(37.5, 32.5));
        var inside = At(20.5, 32.5);
        sim.Step([Command.Move(0, [mine.Id], inside), Command.Move(1, [enemy.Id], inside)]);
        // The enemy keeps clicking inside, as a player at the gate would.
        for (int t = 0; t < 20 * Second; t++) sim.Step(t % 5 == 0 ? [Command.Move(1, [enemy.Id], inside)] : []);
        Assert.True(West(mine));
        Assert.True(West(enemy), "in on the heels of the worker");
        Assert.True(gate.Alive);
    }

    [Fact]
    public void A_wave_shut_out_breaks_the_wall_and_comes_in()
    {
        var (sim, _) = Walled(gate: false);
        var guns = Enumerable.Range(0, 3).Select(i => sim.SandboxSpawnUnit("artillery", 1, At(40.5, 30.5 + i))).ToArray();
        var soldiers = Enumerable.Range(0, 8).Select(i => sim.SandboxSpawnUnit("infantry", 1, At(38.5 + i % 2, 28.5 + i / 2))).ToArray();
        var army = guns.Concat(soldiers).Select(u => u.Id).ToArray();
        sim.Step([Command.AttackMove(1, army, At(10.5, 30.5))]);
        sim.Run(10 * Second);
        Assert.True(soldiers.Any(s => sim.Get(s.TargetId) is { } t && sim.IsFortification(t)),
            string.Join("\n", soldiers.Select(s => $"{s} {s.Order} t={s.TargetId} path={s.Path.Count}/{s.PathIndex}")));
        sim.Run(90 * Second);
        Assert.True(sim.Entities.Any(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && West(e)),
            string.Join("\n", sim.Entities.Where(e => e.Kind == EntityKind.Unit || e.Hp < 1500).Select(s => $"{s} {s.Order} t={s.TargetId} path={s.Path.Count}/{s.PathIndex}")));
    }

    [Fact]
    public void An_attack_ordered_beyond_the_wall_breaks_it_then_goes_on()
    {
        var (sim, gate) = Walled();
        var target = sim.SandboxSpawnBuilding("housing", 0, 12, 30)!;
        var soldiers = Enumerable.Range(0, 6).Select(i => sim.SandboxSpawnUnit("infantry", 1, At(40.5, 28.5 + i))).Select(u => u.Id).ToArray();
        sim.Step([Command.Interact(1, soldiers, target.Id)]);
        sim.Run(3 * Second);
        var first = sim.Get(soldiers[0])!;
        Assert.True(sim.Get(first.TargetId) is { } wall && sim.IsFortification(wall), "on the wall first");
        Assert.Contains(first.OrderQueue, q => q.TargetId == target.Id);
    }

    [Fact]
    public void Small_arms_barely_scratch_a_wall_and_artillery_breaks_it()
    {
        var sim = Simulation.CreateSandbox();
        var a = sim.SandboxSpawnBuilding(GameContent.WallKey, 0, 30, 30)!;
        var b = sim.SandboxSpawnBuilding(GameContent.WallKey, 0, 30, 40)!;
        var soldiers = Enumerable.Range(0, 4).Select(i => sim.SandboxSpawnUnit("infantry", 1, At(33.5, 28.5 + i)).Id).ToArray();
        var gun = sim.SandboxSpawnUnit("artillery", 1, At(37.5, 40.5));
        sim.Run(20 * Second, Command.Interact(1, soldiers, a.Id), Command.Interact(1, [gun.Id], b.Id));
        int bySoldiers = sim.MaxHp(a) - a.Hp, byGun = sim.MaxHp(b) - b.Hp;
        Assert.True(byGun > 2 * bySoldiers, $"one gun {byGun}, four soldiers {bySoldiers}");
        // A soldier's shot: 6, halved against a building, halved again against a wall.
        Assert.InRange(bySoldiers, 1, 4 * 20 * 2);
    }

    [Fact]
    public void Walls_and_gates_are_never_picked_in_passing()
    {
        var sim = Simulation.CreateSandbox();
        var wall = sim.SandboxSpawnBuilding(GameContent.WallKey, 0, 30, 30)!;
        var soldier = sim.SandboxSpawnUnit("infantry", 1, At(32.5, 30.5));
        sim.Run(5 * Second);
        Assert.Equal(sim.MaxHp(wall), wall.Hp);
        Assert.Equal(OrderKind.Idle, soldier.Order);
    }

    // Building ------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_dragged_line_joins_its_tiles_by_their_sides()
    {
        var line = Simulation.WallLine(10, 10, 16, 13);
        Assert.Equal(6 + 3 + 1, line.Count);
        Assert.Equal((10, 10), line[0]);
        Assert.Equal((16, 13), line[^1]);
        for (int i = 1; i < line.Count; i++)
            Assert.Equal(1, System.Math.Abs(line[i].X - line[i - 1].X) + System.Math.Abs(line[i].Y - line[i - 1].Y));
        Assert.Equal(GameContent.MaxWallLine, Simulation.WallLine(1, 1, 60, 60).Count);
    }

    [Fact]
    public void Workers_lay_a_line_and_share_it()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxGive(0, new Cost(0, 1000, 0));
        var workers = Enumerable.Range(0, 3).Select(i => sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(20.5 + i, 18.5)).Id).ToArray();
        int wallDef = sim.Content.Buildings.IndexOf(GameContent.WallKey);
        var before = sim.Players[0].Materials;
        sim.Step([Command.BuildLine(0, workers, wallDef, 15, 20, 30, 20)]);
        var walls = sim.Entities.Where(e => e.Kind == EntityKind.Building && e.DefIndex == wallDef).ToList();
        Assert.Equal(16, walls.Count);
        Assert.Equal(before - Fix.FromInt(16 * 12), sim.Players[0].Materials);
        Assert.Equal(3, workers.Select(id => sim.Get(id)!.TargetId).Distinct().Count());
        sim.Run(60 * Second);
        Assert.All(walls, w => Assert.True(w.IsComplete));
    }

    [Fact]
    public void A_gate_replaces_a_stretch_of_wall()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxGive(0, new Cost(0, 1000, 0));
        var wall = sim.SandboxSpawnBuilding(GameContent.WallKey, 0, 20, 20)!;
        var worker = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(18.5, 20.5));
        int gateDef = sim.Content.Buildings.IndexOf(GameContent.GateKey);
        Assert.True(sim.CanBuildAt(0, Simulation.Ground, gateDef, 20, 20));
        Assert.False(sim.CanBuildAt(1, Simulation.Ground, gateDef, 20, 20), "not on someone else's wall");
        sim.Step([Command.Build(0, [worker.Id], gateDef, 20, 20)]);
        Assert.False(wall.Alive);
        var gate = sim.Entities.Single(e => e.Alive && e.DefIndex == gateDef);
        sim.Run(30 * Second);
        Assert.True(gate.IsComplete);
        Assert.True(sim.Theatres[0].Map.IsGate(20, 20));
    }

    [Fact]
    public void A_worker_crosses_the_gate_it_laid_in_its_line()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxGive(0, new Cost(0, 1000, 0));
        var workers = Enumerable.Range(0, 3).Select(i => sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(20.5 + i, 24.5)).Id).ToArray();
        int wallDef = sim.Content.Buildings.IndexOf(GameContent.WallKey), gateDef = sim.Content.Buildings.IndexOf(GameContent.GateKey);
        var before = sim.Players[0].Materials;
        sim.Step([Command.BuildLine(0, workers, wallDef, 17, 20, 23, 20), Command.Build(0, workers, gateDef, 20, 20).AsQueued()]);
        Assert.Equal(before - Fix.FromInt(6 * 12 + 50), sim.Players[0].Materials);  // the untouched site under the gate is given back
        sim.Run(60 * Second);
        var gate = sim.Entities.Single(e => e.Alive && e.DefIndex == gateDef);
        Assert.True(gate.IsComplete);
        var walker = sim.Get(workers[0])!;
        sim.Run(15 * Second, Command.Move(0, [walker.Id], At(20.5, 17.5)));
        Assert.Equal(17, walker.Position.Y.ToIntFloor());
        bool opened = false;
        sim.Step([Command.Move(0, [walker.Id], At(20.5, 23.5))]);
        for (int t = 0; t < 15 * Second; t++) { sim.Step([]); opened |= sim.IsGateOpen(gate); }
        Assert.True(opened);
        Assert.True(walker.Position.Y.ToIntFloor() == 23, $"walker at {walker.Position.X},{walker.Position.Y}, order {walker.Order}");
        Assert.False(sim.IsGateOpen(gate));
    }

    [Fact]
    public void One_of_ours_standing_in_the_gate_does_not_hold_it_open()
    {
        var (sim, gate) = Walled();
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(26.5, GateY + 0.5));
        sim.Run(10 * Second, Command.Move(0, [soldier.Id], At(WallX + 0.5, GateY + 0.5)));
        Assert.Equal(WallX, soldier.Position.X.ToIntFloor());
        Assert.False(sim.IsGateOpen(gate), "shut with our soldier standing in it");
        var enemy = sim.SandboxSpawnUnit(GameContent.WorkerKey, 1, At(38.5, GateY + 0.5));
        sim.Run(20 * Second, Command.Move(1, [enemy.Id], At(20.5, GateY + 0.5)));
        Assert.False(West(enemy), "no enemy walks in");
    }

    [Fact]
    public void A_line_from_far_off_coordinates_is_refused()
    {
        var sim = Simulation.CreateSandbox();
        sim.SandboxGive(0, new Cost(0, 1000, 0));
        var worker = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(20.5, 18.5));
        int wallDef = sim.Content.Buildings.IndexOf(GameContent.WallKey);
        sim.Step([Command.BuildLine(0, [worker.Id], wallDef, int.MinValue, int.MinValue, 20, 20)]);
        sim.Step([Command.BuildLine(0, [worker.Id], wallDef, 20, 20, 20, 20)]);
        Assert.Single(sim.Entities, e => e.Alive && e.DefIndex == wallDef);
        Assert.Equal(2, Simulation.WallLine(int.MaxValue - 1, 0, int.MaxValue, 0).Count);
    }

    [Fact]
    public void A_gate_built_in_play_gives_the_regions_a_resumed_match_finds()
    {
        var a = TestUtil.NewMatch(seed: 5);
        var hq = a.Hq(0);
        var workers = a.UnitsOf(0, GameContent.WorkerKey).Select(u => u.Id).ToArray();
        int gateDef = a.Content.Buildings.IndexOf(GameContent.GateKey);
        int x = hq.TileX + 6, y = hq.TileY - 3;
        a.Step([Command.Build(0, workers[..1], gateDef, x, y)]);
        for (int t = 0; t < 60 * Second && !a.Entities.Any(e => e.Alive && e.DefIndex == gateDef && e.IsComplete); t++) a.Step([]);
        var b = Simulation.Create(a.Setup);
        b.LoadState(a.SaveState());
        var pa = a.Theatres[0].Pathfinder;
        var pb = b.Theatres[0].Pathfinder;
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                Assert.Equal(pb.RegionOf(x + dx, y + dy, 0) == pb.RegionOf(x - 1, y, 0), pa.RegionOf(x + dx, y + dy, 0) == pa.RegionOf(x - 1, y, 0));
    }

    // State ---------------------------------------------------------------------------------------------------------

    /// <summary>A real match (snapshots need one): player 0 walls a line by its base with a gate, its workers come and go.</summary>
    private static Simulation WalledMatch()
    {
        var sim = TestUtil.NewMatch(seed: 5);
        var hq = sim.Hq(0);
        var workers = sim.UnitsOf(0, GameContent.WorkerKey).Select(u => u.Id).ToArray();
        int wallDef = sim.Content.Buildings.IndexOf(GameContent.WallKey), gateDef = sim.Content.Buildings.IndexOf(GameContent.GateKey);
        int x = hq.TileX + 6, y0 = hq.TileY - 3;
        sim.Step([Command.BuildLine(0, workers[..2], wallDef, x, y0, x, y0 + 9)]);
        sim.Run(40 * Second);
        var mid = sim.Entities.First(e => e.Alive && e.DefIndex == wallDef && e.TileY == y0 + 4 || e.Alive && e.DefIndex == wallDef && e.TileY == y0 + 5);
        sim.Step([Command.Build(0, workers[..1], gateDef, mid.TileX, mid.TileY)]);
        sim.Run(30 * Second);
        return sim;
    }

    [Fact]
    public void A_walled_match_resumes_from_a_snapshot_bit_for_bit()
    {
        var a = WalledMatch();
        Assert.Contains(a.Entities, e => e.Alive && a.IsGate(e) && e.IsComplete);
        var b = Simulation.Create(a.Setup);
        b.LoadState(a.SaveState());
        Assert.Empty(StateComparer.Differences(a, b));
        var workers = a.UnitsOf(0, GameContent.WorkerKey).Select(u => u.Id).ToArray();
        var gate = a.Entities.First(e => e.Alive && a.IsGate(e));
        var far = new FixVec2(gate.Position.X + Fix.FromInt(4), gate.Position.Y);
        for (int t = 0; t < 30 * Second; t++)
        {
            Command[] cmds = t == 0 ? [Command.Move(0, workers, far)] : [];
            a.Step(cmds);
            b.Step(cmds);
            if (t == 3 * Second) Assert.Empty(StateComparer.Differences(a, b));
        }
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        Assert.Empty(StateComparer.Differences(a, b));
    }

    [Fact]
    public void Walls_and_gates_play_the_same_twice()
    {
        var a = WalledMatch();
        var b = WalledMatch();
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
    }

    [Fact]
    public void Normal_bot_closes_its_base_with_a_wall_and_a_gate()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3 });
        var bots = new[] { new SkirmishBot(0, BotDifficulty.Normal, 3), new SkirmishBot(1, BotDifficulty.Normal, 3) };
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < 16 * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
        }
        for (int p = 0; p < 2; p++)
        {
            var forts = sim.Entities.Where(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Building && sim.IsFortification(e)).ToList();
            Assert.True(forts.Count(e => !sim.IsGate(e)) >= 6, $"joueur {p} : {forts.Count} murs et portes");
            Assert.Contains(forts, sim.IsGate);
        }
    }
}
