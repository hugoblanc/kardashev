using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Decision 123 (Hugo's match of 14 December 2026: 3 400 Food idle while Materials capped his tanks): the crewed vehicles
/// pay their crew in Food, about a third of their former Materials, at the same total; the AI's machines have no crew.
/// </summary>
public class VehicleCrewTests
{
    /// <summary>Food + Materials + Credits of each crewed vehicle before decision 123: the total does not move.</summary>
    private static readonly Dictionary<string, int> TotalBefore = new()
    {
        ["tank"] = 180, ["drone"] = 110, ["artillery"] = 230, [GameContent.ReconKey] = 100, [GameContent.AntiAirKey] = 150,
        [GameContent.SpHowitzerKey] = 240,
    };

    [Fact]
    public void Every_crewed_vehicle_of_the_factory_pays_some_food_at_its_former_total_and_the_ai_machines_none()
    {
        var c = GameContent.CreateDefault();
        var crewed = c.Units.All.Where(u => u.Theatre == GameContent.GroundTheatre && u.Cost.Compute == 0
            && System.Array.IndexOf(c.Buildings["factory"].Trains, u.BaseUnit ?? u.Key) >= 0).ToList();
        Assert.Equal(TotalBefore.Keys.OrderBy(k => k), crewed.Select(u => u.Key).OrderBy(k => k));
        foreach (var u in crewed)
        {
            Assert.True(u.Cost.Food > 0 && u.Cost.Food < u.Cost.Materials, $"{u.Key} : {u.Cost}");
            Assert.Equal(TotalBefore[u.Key], u.Cost.Food + u.Cost.Materials + u.Cost.Credits);
        }
        foreach (var key in new[] { GameContent.AutonomousSwarmKey, GameContent.CombatRobotKey })
            Assert.Equal(0, c.Units[key].Cost.Food);
    }

    [Fact]
    public void A_tank_waits_for_its_crew_food_and_takes_it_with_its_materials()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var factory = sim.Place(0, "factory");
        sim.Place(0, "thermal");
        var p = sim.Players[0];
        p.Food = Fix.Zero;
        p.Materials = Fix.FromInt(500);
        p.Credits = Fix.FromInt(500);
        var tank = sim.Content.Units["tank"];

        sim.Run(2, Command.Train(0, factory.Id, tank.Index));
        Assert.Empty(factory.ProductionQueue);
        Assert.Equal(500, p.Materials.ToIntFloor());

        p.Food = Fix.FromInt(tank.Cost.Food);
        var materials = p.Materials;
        sim.Run(tank.TrainTicks + Seconds(2), Command.Train(0, factory.Id, tank.Index));
        Assert.Equal(Fix.Zero, p.Food);
        Assert.Equal(tank.Cost.Materials, (materials - p.Materials).ToIntRound());
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && e.DefIndex == tank.Index);
    }
}
