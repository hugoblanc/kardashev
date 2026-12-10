using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots.Governor;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Xunit;

namespace Kardashev.Sim.Tests;

/// <summary>The map governor (lot G of plan-technique-age4.md): its four actions, and the promises it keeps.</summary>
public class GovernorTests
{
    private const int Minute = 60 * Simulation.TicksPerSecond;

    /// <summary>
    /// Runs <paramref name="ticks"/> with seat 0 governed and the audit watching; <paramref name="player"/> plays seat 0's
    /// own clicks on top (seat 1 does nothing). Returns every command, by tick, for a replay.
    /// </summary>
    private static List<List<Command>> Play(Simulation sim, GovernorSeat seat, GovernorAudit audit, int ticks, System.Func<Simulation, IEnumerable<Command>>? player = null)
    {
        var log = new List<List<Command>>();
        for (int i = 0; i < ticks; i++)
        {
            var governed = seat.Think(sim);
            audit.Check(sim, governed, seat.Explored.IsExplored);
            var commands = new List<Command>(governed);
            if (player != null) commands.AddRange(player(sim));
            log.Add(commands);
            sim.Step(commands);
            audit.Observe(sim);
        }
        return log;
    }

    /// <summary>One worker always queued at the Centre, like a player who keeps training: the population fills up.</summary>
    private static IEnumerable<Command> KeepTraining(Simulation sim)
    {
        var hq = sim.Hq(0);
        if (sim.Tick % Simulation.TicksPerSecond == 0 && hq.ProductionQueue.Count == 0)
            yield return Command.Train(0, hq.Id, sim.Content.Units.IndexOf(GameContent.WorkerKey));
    }

    private static Simulation Rich(Simulation sim)
    {
        var p = sim.Players[0];
        p.AddResource(ResourceKind.Food, Math.Fix.FromInt(5000));
        p.AddResource(ResourceKind.Materials, Math.Fix.FromInt(5000));
        return sim;
    }

    [Fact]
    public void Ten_governed_minutes_keep_every_promise()
    {
        var sim = Rich(TestUtil.NewMatch());
        var seat = new GovernorSeat(0, Simulation.Ground);
        var audit = new GovernorAudit(0, Simulation.Ground, seat.Governor.Budget.PerMinute);
        Play(sim, seat, audit, 10 * Minute, KeepTraining);

        Assert.True(audit.LongestIdleTicks <= 20 * Simulation.TicksPerSecond, $"un ouvrier inactif {audit.LongestIdleTicks / Simulation.TicksPerSecond} s");
        Assert.True(audit.HousesBuilt >= 1, "aucun logement bâti à population pleine");
        Assert.Equal(0, audit.Trains);
        Assert.Equal(0, audit.WarUnitsTrained);
        Assert.Equal(0, audit.OrdersToBusyUnits);
        Assert.Equal(0, audit.OrdersElsewhere);
        Assert.Equal(0, audit.OrdersToUnseen);
        Assert.False(audit.OverBudget, $"pic de dépense {audit.PeakMinuteSpend}");
        Assert.True(audit.Orders > 0);
        Assert.DoesNotContain(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && MapGovernor.IsWarUnit(sim.UnitDef(e)));
    }

    [Fact]
    public void Replay_of_a_governed_match_is_identical()
    {
        var sim = Rich(TestUtil.NewMatch(seed: 11));
        var seat = new GovernorSeat(0, Simulation.Ground);
        var log = Play(sim, seat, new GovernorAudit(0, Simulation.Ground, GovernorBudget.Default), 4 * Minute, KeepTraining);

        var replay = Rich(TestUtil.NewMatch(seed: 11));
        foreach (var commands in log) replay.Step(commands);
        Assert.True(log.Sum(c => c.Count) > 0);
        Assert.Equal(sim.ComputeHash(), replay.ComputeHash());
    }

    [Fact]
    public void A_full_house_is_relieved_by_an_idle_worker_within_budget()
    {
        var sim = Rich(TestUtil.NewMatch());
        var seat = new GovernorSeat(0, Simulation.Ground);
        int housing = sim.Content.Buildings.IndexOf("housing");
        bool Building(Simulation s) => s.Entities.Any(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.DefIndex == housing);
        // Population 5 / 10 at the start: the Centre keeps training until a worker waits for a house.
        var audit = new GovernorAudit(0, Simulation.Ground, GovernorBudget.Default);
        Play(sim, seat, audit, 2 * Minute, KeepTraining);
        Assert.True(Building(sim));
        Assert.False(audit.OverBudget);

        // The same with a budget below a house's price: the queue stays blocked.
        var poor = Rich(TestUtil.NewMatch());
        var mean = new GovernorSeat(0, Simulation.Ground);
        mean.Governor.Budget.PerMinute = 50;
        Play(poor, mean, new GovernorAudit(0, Simulation.Ground, 50), 2 * Minute, KeepTraining);
        Assert.False(Building(poor));
        Assert.Equal(poor.Players[0].PopCap, poor.Players[0].PopUsed);
    }

    [Fact]
    public void A_damaged_building_is_repaired_and_a_destroyed_farm_rebuilt_but_never_a_deleted_one()
    {
        var sim = Rich(TestUtil.NewMatch());
        var hq = sim.Hq(0);
        int farmDef = sim.Content.Buildings.IndexOf("farm");
        var farm = sim.SpawnBuilding(farmDef, 0, hq.TileX + 7, hq.TileY, complete: true, Simulation.Ground);
        var other = sim.SpawnBuilding(farmDef, 0, hq.TileX - 6, hq.TileY, complete: true, Simulation.Ground);
        var seat = new GovernorSeat(0, Simulation.Ground);
        var audit = new GovernorAudit(0, Simulation.Ground, GovernorBudget.Default);
        Play(sim, seat, audit, 5 * Simulation.TicksPerSecond);

        hq.Hp = sim.BuildingDef(hq).Hp / 2;
        farm.Hp = 0;
        // A worker stopped by the player: the governor takes it once it has stayed idle two thinks in a row.
        var spare = sim.UnitsOf(0, GameContent.WorkerKey)[0];
        Play(sim, seat, audit, 1, s => [Command.Delete(0, [other.Id]), Command.Stop(0, [spare.Id])]);
        Play(sim, seat, audit, Minute, s => s.Tick % (20 * Simulation.TicksPerSecond) == 0 ? [Command.Stop(0, s.UnitsOf(0, GameContent.WorkerKey).Take(2).Select(w => w.Id).ToArray())] : []);

        Assert.True(seat.Governor.Totals[(int)GovernorAction.Repair] >= 1);
        Assert.True(hq.Hp > sim.BuildingDef(hq).Hp / 2);
        var farms = sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.DefIndex == farmDef && e.Kind == EntityKind.Building).ToList();
        Assert.Single(farms);
        Assert.Equal((farm.TileX, farm.TileY), (farms[0].TileX, farms[0].TileY));
        Assert.Equal(0, audit.OrdersToBusyUnits);
        Assert.False(audit.OverBudget);
    }

    [Fact]
    public void Units_the_player_just_ordered_and_resources_never_seen_are_left_alone()
    {
        var sim = TestUtil.NewMatch();
        var governor = new MapGovernor(0, Simulation.Ground);
        var workers = sim.UnitsOf(0, GameContent.WorkerKey).Select(w => w.Id).ToHashSet();
        // Two thinks, as a worker must be idle for both: everything busy, then nothing seen.
        Assert.Empty(governor.Think(sim, (_, _) => true, workers.Contains));
        Assert.Empty(governor.Think(sim, (_, _) => true, workers.Contains));
        Assert.Empty(governor.Think(sim, (_, _) => false));
        Assert.Empty(governor.Think(sim, (_, _) => false));
        var orders = governor.Think(sim, (_, _) => true);
        Assert.NotEmpty(orders);
        Assert.All(orders, c => Assert.Equal(CommandType.Interact, c.Type));
    }

    [Fact]
    public void A_worker_idle_for_two_thinks_is_still_left_alone_while_the_player_just_ordered_it()
    {
        var sim = TestUtil.NewMatch();
        var governor = new MapGovernor(0, Simulation.Ground);
        var workers = sim.UnitsOf(0, GameContent.WorkerKey).Select(w => w.Id).ToHashSet();
        Assert.Empty(governor.Think(sim, (_, _) => true));
        Assert.Empty(governor.Think(sim, (_, _) => true, workers.Contains));
        Assert.Empty(governor.Think(sim, (_, _) => true));
        Assert.NotEmpty(governor.Think(sim, (_, _) => true));
    }

    [Fact]
    public void A_governor_of_a_map_the_player_does_not_hold_does_nothing()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MapSize = 96, MaxAge = 2 });
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var governor = new MapGovernor(0, orbit);
        for (int i = 0; i < 3; i++) Assert.Empty(governor.Think(sim, (_, _) => true));
    }
}
