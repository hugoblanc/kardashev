using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Nigeria (docs/design/civilisations/nigeria.md): what its buildings train at each age, its cheap workers, and the
/// genius condition it brought, three complete Mines (<see cref="GeniusCondition.ThreeMines"/>).
/// </summary>
public class NationNigeriaTests
{
    private static Simulation Match() =>
        Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96, Players = [new("nigeria", 0), new("usa", 1)] });

    [Fact]
    public void Its_buildings_train_the_moto_beside_the_fantassin_and_its_ships_in_place_of_the_common_ones()
    {
        var c = GameContent.CreateDefault();
        int ng = c.Nations.IndexOf("nigeria");
        Assert.Equal(["infantry", "sniper", "medic", GameContent.MotoRiflemanKey], c.TrainsFor(ng, c.Buildings["barracks"], 1));
        Assert.Equal(GameContent.HarmattanFighterKey, c.UnitFor(ng, GameContent.FighterKey, 2));
        Assert.Equal(GameContent.MicroSwarmKey, c.UnitFor(ng, GameContent.DroneSwarmKey, 3));
        Assert.Equal(GameContent.StarCourierKey, c.UnitFor(ng, GameContent.SentinelKey, 4));
        Assert.DoesNotContain(GameContent.FighterKey, c.TrainsFor(ng, c.Buildings[GameContent.OrbitalDockKey], 2));
        Assert.DoesNotContain(GameContent.DroneSwarmKey, c.TrainsFor(ng, c.Buildings[GameContent.StellarYardKey], 3));
        Assert.DoesNotContain(GameContent.SentinelKey, c.TrainsFor(ng, c.Buildings[GameContent.GalacticYardKey], 4));
        // The Nuée de microdrones costs no Compute: the age 3 research keeps it all.
        Assert.Equal(0, c.Units[GameContent.MicroSwarmKey].Cost.Compute);
    }

    [Fact]
    public void Its_workers_cost_twenty_percent_less_and_the_others_pay_full_price()
    {
        var sim = Match();
        sim.Run(1);
        var worker = sim.Content.Units[GameContent.WorkerKey];
        Assert.Equal(new Cost(40, 0, 0), sim.UnitCost(0, worker));
        Assert.Equal(new Cost(50, 0, 0), sim.UnitCost(1, worker));
        Assert.Equal(sim.Content.Units["infantry"].Cost, sim.UnitCost(0, sim.Content.Units["infantry"]));
    }

    [Fact]
    public void Its_thermal_plants_give_ten_percent_more_power()
    {
        var sim = Match();
        sim.Run(1);
        int nigeria = sim.Players[0].EnergyFossil, usa = sim.Players[1].EnergyFossil;
        sim.Place(0, "thermal");
        sim.Place(1, "thermal");
        sim.Run(1);
        Assert.Equal(10, sim.Players[0].Modifier(Stat.FossilOutput));
        Assert.Equal(40, sim.Players[1].EnergyFossil - usa);
        Assert.Equal(44, sim.Players[0].EnergyFossil - nigeria);
    }

    [Fact]
    public void Three_complete_mines_double_the_genius_gauge_and_two_do_not()
    {
        // Two Nigerias: the other seat's mines never count for the first.
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96, Players = [new("nigeria", 0), new("nigeria", 1)] });
        sim.Place(1, "mine");
        sim.Place(1, "mine");
        sim.Run(1);
        Assert.False(sim.GeniusAccelerated(1));
        sim.Place(1, "mine");
        sim.Run(Seconds(100));
        Assert.True(sim.GeniusAccelerated(1));
        Assert.False(sim.GeniusAccelerated(0));
        Assert.Equal(2 * sim.Players[0].GeniusGauge.ToIntRound(), sim.Players[1].GeniusGauge.ToIntRound());
    }

    [Fact]
    public void Its_genius_makes_every_building_cheaper_and_burns_less_fuel_at_the_cost_of_cohesion()
    {
        var sim = Match();
        var mine = sim.Content.Buildings["mine"];
        for (int i = 0; i < 3; i++) sim.Place(0, "mine");
        sim.Run(1);
        Assert.Equal(new Cost(0, 100, 0), sim.BuildingCost(0, mine));
        sim.Run(Seconds(501));
        sim.Give(0, 0, 0, 250);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        sim.Run(1);
        Assert.Equal(new Cost(0, 90, 0), sim.BuildingCost(0, mine));
        Assert.Equal(new Cost(0, 135, 0), sim.BuildingCost(0, sim.Content.Buildings["thermal"]));
        Assert.Equal(-30, sim.Players[0].Modifier(Stat.FossilFuel));
        Assert.Equal(-4, sim.Players[0].Modifier(Stat.CohesionTarget));
    }
}
