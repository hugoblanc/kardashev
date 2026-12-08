using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

public class DecreeTests
{
    private const int TaxHaven = 2, Progressive = 1, FourDayWeek = 1, Deregulation = 2;

    [Fact]
    public void Tax_haven_raises_income()
    {
        var neutral = TestUtil.NewMatch();
        var haven = TestUtil.NewMatch();
        neutral.Run(Seconds(60));
        haven.Run(Seconds(60), Command.SetDecree(0, haven.DecreeIndex("tax"), TaxHaven));

        var gained = haven.Players[0].Credits - neutral.Players[0].Credits;
        Assert.Equal(150, gained.ToIntRound()); // +2.5 credits per second
    }

    [Fact]
    public void Decree_change_waits_for_the_cooldown()
    {
        var sim = TestUtil.NewMatch();
        int tax = sim.DecreeIndex("tax");
        sim.Run(Seconds(10), Command.SetDecree(0, tax, Progressive));
        sim.Run(1, Command.SetDecree(0, tax, TaxHaven));
        Assert.Equal(Progressive, sim.Players[0].DecreeOption(tax));
        Assert.True(sim.DecreeCooldownRemaining(0, tax) > 0);

        sim.Run(Seconds(50));
        var events = sim.RunCollect(1, Command.SetDecree(0, tax, TaxHaven));
        Assert.Equal(TaxHaven, sim.Players[0].DecreeOption(tax));
        Assert.Contains(events, e => e.Type == SimEventType.DecreeChanged && e.B == 0 && e.C == tax);
    }

    [Fact]
    public void Deregulation_speeds_up_gathering()
    {
        var sim = TestUtil.NewMatch();
        sim.Run(1, Command.SetDecree(0, sim.DecreeIndex("labor"), Deregulation), Command.SetDecree(1, sim.DecreeIndex("labor"), FourDayWeek));
        Assert.Equal(15, sim.Players[0].Modifier(Stat.GatherRate));
        Assert.Equal(-5, sim.Players[1].Modifier(Stat.GatherRate));
    }
}

public class CohesionTests
{
    private static Simulation PredatorMatch()
    {
        var sim = TestUtil.NewMatch();
        sim.Run(1, Command.SetDecree(0, sim.DecreeIndex("tax"), 2), Command.SetDecree(0, sim.DecreeIndex("labor"), 2));
        return sim;
    }

    [Fact]
    public void Virtuous_decrees_raise_cohesion_and_give_the_production_bonus()
    {
        var sim = TestUtil.NewMatch();
        sim.Run(Minutes(4), Command.SetDecree(0, sim.DecreeIndex("tax"), 1), Command.SetDecree(0, sim.DecreeIndex("labor"), 1));
        Assert.Equal(Fix.FromInt(85), sim.Players[0].CohesionTarget);
        Assert.True(sim.Players[0].Cohesion > Fix.FromInt(70));
        Assert.Equal(10, sim.Players[0].Modifier(Stat.UnitProductionSpeed));
        Assert.Equal(sim.Content.Rules.CohesionDefensePercent, sim.Players[0].Modifier(Stat.HomeDefense));
        Assert.Equal(Fix.FromInt(60), sim.Players[1].Cohesion);
        Assert.Equal(0, sim.Players[1].Modifier(Stat.UnitProductionSpeed));
    }

    [Fact]
    public void Divided_country_drags_its_feet()
    {
        var sim = PredatorMatch();
        sim.Run(Minutes(6));
        Assert.True(sim.Players[0].Cohesion < Fix.FromInt(40));
        Assert.Equal(-10, sim.Players[0].Modifier(Stat.UnitProductionSpeed));
        Assert.Equal(15 - 10, sim.Players[0].Modifier(Stat.GatherRate)); // deregulation minus the malus
    }

    [Fact]
    public void Low_cohesion_triggers_strikes()
    {
        var sim = PredatorMatch();
        var events = sim.RunCollect(Minutes(15));
        Assert.True(sim.Players[0].Cohesion < Fix.FromInt(30), $"cohesion {sim.Players[0].Cohesion}");
        var strikes = events.Where(e => e.Type == SimEventType.Strike).ToList();
        Assert.NotEmpty(strikes);
        Assert.All(strikes, e => Assert.Equal(0, e.B));
    }

    [Fact]
    public void Struck_building_stops_producing()
    {
        var sim = TestUtil.NewMatch();
        var plant = sim.Place(0, "thermal");
        sim.Run(1);
        Assert.Equal(60, sim.Players[0].EnergyProduced);
        plant.StrikeUntilTick = sim.Tick + Seconds(20);
        sim.Run(1);
        Assert.Equal(20, sim.Players[0].EnergyProduced);
        sim.Run(Seconds(21));
        Assert.Equal(60, sim.Players[0].EnergyProduced);
    }

    [Fact]
    public void Riots_block_unit_production()
    {
        var sim = PredatorMatch();
        sim.Players[0].Cohesion = Fix.FromInt(10);
        var events = sim.RunCollect(Seconds(12), Command.Train(0, sim.Hq(0).Id, sim.Content.Units.IndexOf("worker")));
        Assert.True(sim.Players[0].Rioting);
        Assert.Contains(events, e => e.Type == SimEventType.RiotsStarted && e.B == 0);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.UnitTrained && e.B == 0);
    }
}
