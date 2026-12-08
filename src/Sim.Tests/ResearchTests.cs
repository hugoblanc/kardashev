using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

public class ResearchTests
{
    [Fact]
    public void Research_completes_and_applies_its_effect()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 0, 500, 500);
        var solar = sim.Content.Buildings["solar"];
        Assert.Equal(new Cost(0, 120, 60), sim.BuildingCost(0, solar));

        var events = sim.RunCollect(Seconds(46), Command.Research(0, sim.Hq(0).Id, sim.TechIndex("solar_learning")));

        Assert.True(sim.HasTech(0, "solar_learning"));
        Assert.Contains(events, e => e.Type == SimEventType.ResearchCompleted && e.B == 0 && e.C == sim.TechIndex("solar_learning"));
        Assert.Equal(new Cost(0, 84, 42), sim.BuildingCost(0, solar));
        Assert.Equal(new Cost(0, 120, 60), sim.BuildingCost(1, solar));
        var park = sim.Place(0, "solar");
        sim.Run(1);
        Assert.Equal(18, sim.Players[0].EnergyRenewable); // 15 MW + 20%
    }

    [Fact]
    public void Research_is_paid_once_and_cannot_be_queued_twice()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 0, 0, 500);
        int fracking = sim.TechIndex("fracking");
        var hq = sim.Hq(0).Id;
        sim.Run(1, Command.Research(0, hq, fracking), Command.Research(0, hq, fracking));
        Assert.Equal(700 - 150, sim.Players[0].Credits.ToIntFloor());
        Assert.Single(sim.Hq(0).ResearchQueue);

        sim.Run(1, Command.CancelResearch(0, hq));
        Assert.Equal(700, sim.Players[0].Credits.ToIntFloor());
    }

    [Fact]
    public void Cancelling_a_queued_research_keeps_the_others_and_the_progress()
    {
        var sim = TestUtil.NewMatch();
        sim.Give(0, 2000, 0, 2000);
        var hq = sim.Hq(0).Id;
        int fracking = sim.TechIndex("fracking"), solar = sim.TechIndex("solar_learning");
        sim.Run(1, Command.Research(0, hq, fracking), Command.Research(0, hq, solar));
        sim.Run(10);
        var progress = sim.Hq(0).ResearchProgress;
        int credits = sim.Players[0].Credits.ToIntFloor();

        sim.Run(1, Command.CancelResearchAt(0, hq, 1));
        Assert.Equal(new[] { fracking }, sim.Hq(0).ResearchQueue);
        Assert.True(sim.Hq(0).ResearchProgress > progress);
        Assert.True(sim.Players[0].Credits.ToIntFloor() > credits);
    }

    [Fact]
    public void Energy_deficit_slows_research()
    {
        var powered = TestUtil.NewMatch();
        var starved = TestUtil.NewMatch();
        for (int i = 0; i < 8; i++) starved.Place(0, "business"); // 40 MW demanded for 20 produced
        foreach (var sim in new[] { powered, starved })
        {
            sim.Give(0, 0, 0, 500);
            sim.Run(Seconds(32), Command.Research(0, sim.Hq(0).Id, sim.TechIndex("fracking")));
        }
        Assert.True(powered.HasTech(0, "fracking"));
        Assert.False(starved.HasTech(0, "fracking"));
        starved.Run(Seconds(30));
        Assert.True(starved.HasTech(0, "fracking"));
    }

    [Fact]
    public void Fusion_plant_needs_its_technology()
    {
        var sim = TestUtil.NewMatch();
        var fusion = sim.Content.Buildings["fusion"];
        Assert.False(sim.MeetsRequirements(0, fusion));
        sim.GrantTech(0, "fusion");
        Assert.True(sim.MeetsRequirements(0, fusion));
    }

    [Fact]
    public void A_cancelled_research_refunds_the_price_paid_not_the_price_of_the_moment()
    {
        var sim = TestUtil.NewMatch();
        var spaceport = sim.Place(0, "spaceport");
        sim.Give(0, 0, 1000, 1000);
        int launch = sim.TechIndex("launch");
        int before = sim.Players[0].Materials.ToIntFloor();
        sim.Run(1, Command.Research(0, spaceport.Id, launch), Command.Research(0, spaceport.Id, launch));
        Assert.Equal(before - 2 * 250, sim.Players[0].Materials.ToIntFloor());

        // Launches get 40% cheaper while the second one waits in the queue.
        sim.GrantTech(0, "reusable_launchers");
        sim.Run(1);
        Assert.Equal(150, sim.TechCost(0, sim.Content.Techs[launch]).Materials);
        sim.Run(1, Command.CancelResearch(0, spaceport.Id));
        Assert.Equal(before - 250, sim.Players[0].Materials.ToIntFloor());
    }

    [Fact]
    public void Launches_are_repeatable_and_counted()
    {
        var sim = TestUtil.NewMatch();
        var spaceport = sim.Place(0, "spaceport");
        sim.Give(0, 0, 2000, 2000);
        int launch = sim.TechIndex("launch");
        var events = sim.RunCollect(Seconds(95),
            Command.Research(0, spaceport.Id, launch), Command.Research(0, spaceport.Id, launch), Command.Research(0, spaceport.Id, launch));
        Assert.Equal(3, sim.Players[0].Launches);
        Assert.Equal(3, events.Count(e => e.Type == SimEventType.SatelliteLaunched));
        Assert.False(sim.Players[0].HasTech(launch));
    }

    [Fact]
    public void Fertilizers_boost_farms_then_deplete_the_soil()
    {
        var sim = TestUtil.NewMatch();
        sim.GrantTech(0, "fertilizers");
        sim.Run(1);
        Assert.Equal(30, sim.Players[0].Modifier(Stat.FarmYield));
        sim.Run(Minutes(10));
        Assert.Equal(0, sim.Players[0].Modifier(Stat.FarmYield));
        sim.Run(Minutes(25));
        Assert.Equal(-30, sim.Players[0].Modifier(Stat.FarmYield));
    }
}
