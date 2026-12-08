using System.Collections.Generic;
using System.IO;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

public class PlanetaryTests
{
    /// <summary>Player 0 meets every prerequisite with a clean grid of 4 fusion plants.</summary>
    private static (Simulation Sim, Entity Spaceport) ReadyForTransition()
    {
        var sim = TestUtil.NewMatch();
        var spaceport = sim.Place(0, "spaceport");
        for (int i = 0; i < 4; i++) sim.Place(0, "fusion");
        sim.GrantTech(0, "reusable_launchers");
        sim.Players[0].GeniusHosted = true;
        sim.Players[0].Launches = 3;
        sim.Give(0, 0, 3000, 3000);
        sim.Run(1);
        return (sim, spaceport);
    }

    [Fact]
    public void Prerequisites_are_listed_one_at_a_time()
    {
        var sim = TestUtil.NewMatch();
        Assert.Equal("Centre spatial requis", sim.PlanetaryBlocker(0));
        sim.Place(0, "spaceport");
        Assert.Equal("Lanceurs réutilisables requis", sim.PlanetaryBlocker(0));
        var (ready, _) = ReadyForTransition();
        Assert.Null(ready.PlanetaryBlocker(0));
    }

    [Fact]
    public void Completing_the_planetary_project_wins_the_match()
    {
        var (sim, spaceport) = ReadyForTransition();
        // The first age is the last one by default: the project ends the match (it will open the orbit above).
        Assert.Equal(MatchSetup.FirstAge, sim.Setup.MaxAge);
        Assert.Equal(PlanetaryPath.Transition, sim.PlanetaryPathFor(0));
        var materials = sim.Players[0].Materials;

        var events = sim.RunCollect(Seconds(90), Command.StartPlanetaryProject(0, spaceport.Id));
        Assert.Contains(events, e => e.Type == SimEventType.PlanetaryProjectStarted && e.B == 0 && e.C == (int)PlanetaryPath.Transition);
        Assert.Equal(1200, (materials - sim.Players[0].Materials).ToIntRound()); // 1500 - 20% (constellation)
        Assert.Equal(50, sim.PlanetaryProgressPercent(0));
        Assert.False(sim.IsOver);

        events = sim.RunCollect(Seconds(91));
        Assert.True(sim.IsOver);
        Assert.Equal(0, sim.WinningTeam);
        Assert.Equal(VictoryKind.Planetary, sim.Victory);
        Assert.Contains(events, e => e.Type == SimEventType.PlanetaryProjectCompleted && e.B == 0);
    }

    [Fact]
    public void Destroying_the_spaceport_cancels_the_project()
    {
        var (sim, spaceport) = ReadyForTransition();
        sim.Run(Seconds(60), Command.StartPlanetaryProject(0, spaceport.Id));
        Assert.True(sim.Players[0].PlanetaryActive);

        spaceport.Hp = 0;
        var events = sim.RunCollect(Minutes(3));
        Assert.Contains(events, e => e.Type == SimEventType.PlanetaryProjectCancelled && e.B == 0);
        Assert.False(sim.Players[0].PlanetaryActive);
        Assert.False(sim.IsOver);
    }

    [Fact]
    public void A_fossil_grid_takes_the_more_expensive_power_path()
    {
        var sim = TestUtil.NewMatch();
        for (int i = 0; i < 10; i++) sim.Place(0, "thermal");
        sim.Run(1);
        Assert.Equal(420, sim.Players[0].EnergyProduced);
        Assert.Equal(PlanetaryPath.Power, sim.PlanetaryPathFor(0));
        Assert.Equal(new Cost(0, 2500, 2500), sim.PlanetaryCost(0, PlanetaryPath.Power));
    }
}

public class KardashevTests
{
    [Theory]
    [InlineData(20, 670)]
    [InlineData(400, 800)]
    [InlineData(40_000, 1000)]
    public void Index_follows_the_sagan_formula(int megawatts, int expectedThousandths)
    {
        int thousandths = (KardashevScale.Index(megawatts) * 1000).ToIntRound();
        Assert.InRange(thousandths, expectedThousandths - 1, expectedThousandths + 1);
    }

    [Fact]
    public void Log2_is_exact_on_powers_of_two()
    {
        Assert.Equal(Fix.FromInt(3), KardashevScale.Log2(Fix.FromInt(8)));
        Assert.Equal(Fix.FromInt(-1), KardashevScale.Log2(Fix.Half));
    }

    [Fact]
    public void Simulation_exposes_the_index_of_each_player()
    {
        var sim = TestUtil.NewMatch();
        sim.Run(1);
        Assert.Equal(670, (sim.KardashevIndex(0) * 1000).ToIntRound());
    }
}

public class SystemsCommandTests
{
    [Fact]
    public void New_commands_survive_serialization()
    {
        var commands = new List<Command>
        {
            Command.Research(1, 42, 3), Command.CancelResearch(0, 42), Command.SetDecree(1, 1, 2),
            Command.HostGenius(0), Command.StartPlanetaryProject(1, 77),
        };
        var back = Command.Deserialize(Command.Serialize(commands));
        Assert.Equal(commands.ConvertAll(c => c.ToString()), back.ConvertAll(c => c.ToString()));
    }
}
