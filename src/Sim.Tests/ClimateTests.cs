using System.Linq;
using Kardashev.Sim.Content;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

public class ClimateTests
{
    [Fact]
    public void Climate_tier_hits_every_player_and_blames_the_polluter()
    {
        var sim = TestUtil.NewMatch();
        for (int i = 0; i < 10; i++) sim.Place(0, "thermal"); // 0.1 °C per minute
        var events = sim.RunCollect(Minutes(2) + Seconds(10));

        Assert.Equal(1, sim.ClimateTier);
        Assert.Single(events, e => e.Type == SimEventType.ClimateTierCrossed && e.C == 0);
        Assert.Equal(10, sim.ClimateFarmPenalty(0));
        Assert.Equal(10, sim.ClimateFarmPenalty(1));
        Assert.Equal(100, sim.ClimateResponsibilityPercent(0));
        Assert.Equal(0, sim.ClimateResponsibilityPercent(1));
    }

    [Fact]
    public void Agroecology_halves_the_climate_farm_penalty()
    {
        var sim = TestUtil.NewMatch();
        sim.ClimateNanoDeg = 2_600_000_000;
        sim.GrantTech(1, "agroecology");
        sim.Run(1);
        Assert.Equal(3, sim.ClimateTier);
        Assert.Equal(25, sim.ClimateFarmPenalty(0));
        Assert.Equal(12, sim.ClimateFarmPenalty(1));
    }

    [Fact]
    public void Floods_destroy_a_building_of_each_player_but_never_the_headquarters()
    {
        var sim = TestUtil.NewMatch();
        sim.ClimateNanoDeg = 2_000_000_000;
        sim.Place(0, "farm");
        sim.Place(1, "farm");
        var events = sim.RunCollect(Minutes(3) + 2);

        var floods = events.Where(e => e.Type == SimEventType.Flood).ToList();
        Assert.Equal(2, floods.Count);
        Assert.Contains(floods, e => e.B == 0);
        Assert.Contains(floods, e => e.B == 1);
        Assert.NotNull(sim.Get(sim.Hq(0).Id));
        Assert.Equal(-5, sim.Players[0].Modifier(Stat.CohesionTarget));
    }

    [Fact]
    public void Thermal_plants_burn_fuel_paid_in_credits()
    {
        var sim = TestUtil.NewMatch();
        sim.Place(0, "thermal");
        sim.Run(Seconds(60));
        // Both HQs earn 1 credit per second; the plant burns 0.6 credit per second.
        Assert.Equal(sim.Players[1].Credits.ToIntRound() - 36, sim.Players[0].Credits.ToIntRound());
    }

    [Fact]
    public void Fracking_raises_output_and_emissions()
    {
        var clean = TestUtil.NewMatch();
        var fracked = TestUtil.NewMatch();
        fracked.GrantTech(0, "fracking");
        foreach (var sim in new[] { clean, fracked })
        {
            sim.Place(0, "thermal");
            sim.Run(Minutes(1));
        }
        Assert.Equal(50, fracked.Players[0].EnergyFossil);
        Assert.True(fracked.Players[0].EmittedNanoDeg > clean.Players[0].EmittedNanoDeg * 115 / 100);
    }
}
