using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

public class GeniusTests
{
    [Fact]
    public void Gauge_fills_by_one_point_per_ten_seconds_and_twice_as_fast_with_the_nation_condition()
    {
        var sim = TestUtil.NewMatch(); // player 0 = USA, player 1 = China
        sim.Place(0, "spaceport");
        sim.Run(Seconds(100));
        Assert.Equal(20, sim.Players[0].GeniusGauge.ToIntRound());
        Assert.Equal(10, sim.Players[1].GeniusGauge.ToIntRound());
    }

    [Fact]
    public void Brain_drain_freezes_the_gauge()
    {
        var sim = TestUtil.NewMatch();
        sim.Players[0].Cohesion = Fix.FromInt(20);
        sim.Run(1, Command.SetDecree(0, 0, 2), Command.SetDecree(0, 1, 2));
        sim.Run(Seconds(60));
        Assert.True(sim.GeniusBrainDrain(0));
        Assert.Equal(Fix.Zero, sim.Players[0].GeniusGauge);
    }

    [Fact]
    public void Usa_genius_emerges_then_its_constellation_helps_the_planetary_project()
    {
        var sim = TestUtil.NewMatch();
        var spaceport = sim.Place(0, "spaceport");
        var events = sim.RunCollect(Seconds(501));
        Assert.Contains(events, e => e.Type == SimEventType.GeniusReady && e.B == 0);
        sim.Give(0, 0, 1000, 1500);
        Assert.True(sim.GeniusCanBeHosted(0));

        events = sim.RunCollect(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        Assert.Contains(events, e => e.Type == SimEventType.GeniusArrived && e.B == 0 && e.C == sim.GeniusOf(0)!.Index);
        Assert.Equal(-5, sim.Players[0].Modifier(Stat.CohesionTarget)); // ego
        var launch = sim.Content.Techs["launch"];
        Assert.Equal(new Cost(0, 187, 187), sim.TechCost(0, launch));

        sim.Run(Seconds(95), Command.Research(0, spaceport.Id, launch.Index), Command.Research(0, spaceport.Id, launch.Index), Command.Research(0, spaceport.Id, launch.Index));
        Assert.Equal(3, sim.Players[0].Launches);
        Assert.Equal(300, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal(new Cost(0, 1200, 1200), sim.PlanetaryCost(0, Entities.PlanetaryPath.Transition));
    }

    [Fact]
    public void China_genius_makes_renewables_stronger()
    {
        var sim = TestUtil.NewMatch();
        for (int i = 0; i < 4; i++) sim.Place(1, "solar");
        sim.Run(1);
        Assert.True(sim.GeniusAccelerated(1));
        Assert.Equal(60, sim.Players[1].EnergyRenewable);

        sim.Run(Seconds(501));
        sim.Give(1, 0, 0, 300);
        sim.Run(1, Command.HostGenius(1));
        Assert.True(sim.Players[1].GeniusHosted);
        sim.Run(1);
        Assert.Equal(75, sim.Players[1].EnergyRenewable);
        Assert.Equal(new Cost(0, 102, 51), sim.BuildingCost(1, sim.Content.Buildings["solar"]));
    }

    [Fact]
    public void China_genius_exports_batteries_for_credits_once_the_orbit_is_open()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 1, Scenario = "fin-age1", MaxAge = 2 });
        sim.Run(1);
        var china = sim.Players[1];
        Assert.True(china.GeniusHosted);
        Assert.Equal(1, china.Age);
        Assert.Equal(0, china.Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal(300, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond)); // the American Constellation, already in service

        sim.Run(Seconds(200));
        Assert.Equal(2, china.Age);
        Assert.Equal(sim.Content.Geniuses["china_genius"].SignatureModifiers[0].Value, china.Modifier(Stat.CreditsCentiPerSecond));
        Assert.True(china.Modifier(Stat.CreditsCentiPerSecond) > 0);
    }

    [Fact]
    public void Genius_cannot_be_hosted_before_the_gauge_is_full()
    {
        var sim = TestUtil.NewMatch();
        sim.Run(Seconds(100), Command.HostGenius(0));
        Assert.False(sim.Players[0].GeniusHosted);
    }
}
