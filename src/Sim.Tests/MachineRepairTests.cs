using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>Workers repair the machines of the Earth (M13, Simulation.MachineRepair.cs).</summary>
public class MachineRepairTests(ITestOutputHelper output)
{
    private static Entity Tank(Simulation sim, int owner = 0)
    {
        var hq = sim.Hq(owner);
        return sim.SpawnUnitNear(sim.Content.Units.IndexOf("tank"), owner, hq);
    }

    [Fact]
    public void A_worker_repairs_a_damaged_tank_for_half_its_materials_at_its_training_pace()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var tank = Tank(sim);
        int max = sim.MaxHp(tank);
        tank.Hp = max / 2;
        var materials = sim.Players[0].Materials;
        var expected = sim.MachineRepairCost(tank).Materials;
        sim.Step([Command.Interact(0, [w.Id], tank.Id)]);
        Assert.Equal(OrderKind.Repair, w.Order);
        int ticks = 0;
        for (; ticks < 60 * 20 && w.Order == OrderKind.Repair; ticks++) sim.Step([]);
        var paid = materials - sim.Players[0].Materials;
        output.WriteLine($"repaired in {ticks / 20} s, paid {paid} Materials (expected about {expected})");
        Assert.Equal(max, tank.Hp);
        Assert.Equal(OrderKind.Idle, w.Order);
        Assert.InRange(paid.ToIntRound(), expected - 2, expected + 1);
        // Half the health of a 24 s unit, plus the walk: neither instant nor endless.
        Assert.InRange(ticks / 20, 10, 25);
    }

    [Fact]
    public void Workers_repair_neither_soldiers_nor_enemy_nor_unharmed_machines()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var soldier = sim.SpawnUnitNear(sim.Content.Units.IndexOf("infantry"), 0, sim.Hq(0));
        soldier.Hp = 10;
        sim.Step([Command.Interact(0, [w.Id], soldier.Id)]);
        Assert.NotEqual(OrderKind.Repair, w.Order);
        Assert.Equal(10, soldier.Hp);

        var enemy = Tank(sim, 1);
        enemy.Hp = 10;
        Assert.False(sim.NeedsMachineRepair(0, enemy));
        var full = Tank(sim);
        Assert.False(sim.NeedsMachineRepair(0, full));
        sim.Step([Command.Interact(0, [w.Id], full.Id)]);
        Assert.NotEqual(OrderKind.Repair, w.Order);
    }

    [Fact]
    public void The_worker_follows_a_tank_that_drives_away()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var tank = Tank(sim);
        tank.Hp = sim.MaxHp(tank) / 3;
        sim.Step([Command.Interact(0, [w.Id], tank.Id)]);
        var away = tank.Position + new FixVec2(Fix.FromInt(6), Fix.Zero);
        sim.Step([Command.Move(0, [tank.Id], away)]);
        for (int t = 0; t < 60 * 20 && w.Order == OrderKind.Repair; t++) sim.Step([]);
        Assert.Equal(sim.MaxHp(tank), tank.Hp);
    }

    [Fact]
    public void Repair_stops_when_materials_run_out()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var tank = Tank(sim);
        tank.Hp = 50;
        sim.Players[0].Materials = Fix.Zero;
        sim.Step([Command.Interact(0, [w.Id], tank.Id)]);
        for (int t = 0; t < 20 * 20 && w.Order == OrderKind.Repair; t++) sim.Step([]);
        Assert.Equal(OrderKind.Idle, w.Order);
        Assert.Equal(50, tank.Hp);
    }

    /// <summary>Two workers double the pace; a third one waits: a crowd of workers cannot outheal any fire.</summary>
    [Fact]
    public void At_most_two_workers_repair_one_machine_at_a_time()
    {
        int Gain(int workers)
        {
            var sim = TestUtil.NewMatch();
            var tank = Tank(sim);
            tank.Hp = 20;
            var ids = sim.UnitsOf(0, "worker").Take(workers).Select(w => w.Id).ToArray();
            foreach (int id in ids) sim.Get(id)!.Position = tank.Position + new FixVec2(Fix.One, Fix.Zero);
            sim.Step([Command.Interact(0, ids, tank.Id)]);
            for (int t = 0; t < 8 * 20; t++) sim.Step([]);
            return tank.Hp - 20;
        }
        int one = Gain(1), two = Gain(2), four = Gain(4);
        output.WriteLine($"hit points back in 8 s: 1 worker {one}, 2 workers {two}, 4 workers {four}");
        Assert.True(one > 0);
        Assert.True(two > one * 3 / 2, "a second worker helps");
        Assert.Equal(two, four);
    }

    [Fact]
    public void A_worker_does_not_repair_itself_and_only_ground_machines_count()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        w.Hp = 5;
        sim.Step([Command.Interact(0, [w.Id], w.Id)]);
        Assert.NotEqual(OrderKind.Repair, w.Order);
        Assert.False(Simulation.IsMachine(sim.UnitDef(w)));
        Assert.True(Simulation.IsMachine(sim.Content.Units["tank"]));
        Assert.False(Simulation.IsMachine(sim.Content.Units["frigate"]), "space fleets keep their own repairers");
    }

    [Fact]
    public void A_repair_in_progress_survives_a_save_and_load()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var tank = Tank(sim);
        tank.Hp = 60;
        sim.Step([Command.Interact(0, [w.Id], tank.Id)]);
        for (int t = 0; t < 6 * 20; t++) sim.Step([]);
        var copy = TestUtil.NewMatch();
        copy.LoadState(sim.SaveState());
        for (int t = 0; t < 10 * 20; t++) { sim.Step([]); copy.Step([]); }
        Assert.Equal(sim.Get(tank.Id)!.Hp, copy.Get(tank.Id)!.Hp);
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
    }

    /// <summary>The skirmish bot sends a worker to a wounded tank standing near its base, then puts it back to work.</summary>
    [Fact]
    public void The_skirmish_bot_repairs_its_wounded_tank_back_home()
    {
        var sim = TestUtil.NewMatch();
        var bots = new IBot[] { new SkirmishBot(0, BotDifficulty.Normal, 7) { Peaceful = true } };
        var commands = new List<Command>();
        void Run(int seconds)
        {
            for (int t = 0; t < seconds * Simulation.TicksPerSecond; t++)
            {
                commands.Clear();
                foreach (var bot in bots) commands.AddRange(bot.Think(sim));
                sim.Step(commands);
            }
        }
        Run(30);
        var tank = Tank(sim);
        tank.Hp = sim.MaxHp(tank) * 4 / 10;
        int seenRepairing = 0;
        var repairers = new HashSet<int>();
        for (int s = 0; s < 60 && tank.Hp < sim.MaxHp(tank); s++)
        {
            Run(1);
            var now = sim.UnitsOf(0, "worker").Where(w => w.Order == OrderKind.Repair && w.TargetId == tank.Id).ToList();
            seenRepairing = System.Math.Max(seenRepairing, now.Count);
            foreach (var w in now) repairers.Add(w.Id);
        }
        output.WriteLine($"tank {tank.Hp}/{sim.MaxHp(tank)}, at most {seenRepairing} worker(s) on it");
        Assert.Equal(sim.MaxHp(tank), tank.Hp);
        Assert.Equal(1, seenRepairing);
        Run(5);
        Assert.All(repairers, id => Assert.True(sim.Get(id)!.Order is OrderKind.Gather or OrderKind.ReturnCargo, $"worker {id} back at work: {sim.Get(id)!.Order}"));
    }

    /// <summary>A drone hovering over ground no worker walks on: the worker gives up instead of chasing it forever.</summary>
    [Fact]
    public void A_worker_gives_up_on_a_drone_it_cannot_walk_up_to()
    {
        var sim = TestUtil.NewMatch();
        var w = sim.UnitsOf(0, "worker")[0];
        var map = sim.Theatres[Simulation.Ground].Map;
        var hq = sim.Hq(0);
        (int X, int Y)? blocked = null;
        for (int r = 3; r < 40 && blocked == null; r++)
            for (int dy = -r; dy <= r && blocked == null; dy++)
                for (int dx = -r; dx <= r && blocked == null; dx++)
                {
                    int x = hq.TileX + dx, y = hq.TileY + dy;
                    bool walledIn = true;
                    for (int ny = y - 2; ny <= y + 2; ny++)
                        for (int nx = x - 2; nx <= x + 2; nx++)
                            if (map.IsWalkable(nx, ny)) walledIn = false;
                    if (walledIn) blocked = (x, y);
                }
        Assert.NotNull(blocked);
        var drone = sim.SpawnUnit(sim.Content.Units.IndexOf("drone"), 0, FixVec2.TileCenter(blocked.Value.X, blocked.Value.Y), Simulation.Ground);
        Assert.True(Simulation.IsMachine(sim.UnitDef(drone)));
        drone.Hp = 10;
        sim.Step([Command.Interact(0, [w.Id], drone.Id)]);
        for (int t = 0; t < 30 * 20 && w.Order == OrderKind.Repair; t++) sim.Step([]);
        output.WriteLine($"worker {w.Order}, drone {drone.Hp} hp at tile {blocked}");
        Assert.NotEqual(OrderKind.Repair, w.Order);
        Assert.Equal(10, drone.Hp);
    }
}
