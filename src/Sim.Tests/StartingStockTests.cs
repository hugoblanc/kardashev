using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>The content's starting stock fills every stock, age 2 ones included (the client's --rich test hook relies on it).</summary>
public class StartingStockTests
{
    [Fact]
    public void Every_stock_of_the_content_is_given_at_the_start()
    {
        var content = GameContent.CreateDefault(new Cost(10, 20, 30, Compute: 40, AdvancedMaterials: 50, OrbitalMass: 60, Helium3: 70));
        var sim = Simulation.Create(new MatchSetup { Seed = 1 }, content);
        foreach (var p in sim.Players)
            foreach (var kind in Cost.Kinds)
                Assert.Equal(Fix.FromInt(content.StartingResources[kind]), p.Get(kind));
    }

    [Fact]
    public void The_default_start_has_no_age_2_stock()
    {
        var p = Simulation.Create(new MatchSetup { Seed = 1 }).Players[0];
        Assert.Equal(Fix.Zero, p.Compute + p.AdvancedMaterials + p.OrbitalMass + p.Helium3);
    }
}
