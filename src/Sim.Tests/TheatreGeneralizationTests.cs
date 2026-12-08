using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 1 of plan-technique-age3.md: the socle written for two maps becomes N maps without changing the game. The
/// reference replays of ages 1 and 2 prove the rules unchanged; these tests pin what the generalisation adds.
/// </summary>
public class TheatreGeneralizationTests
{
    [Theory]
    [InlineData(1, new[] { GameContent.GroundTheatre })]
    [InlineData(2, new[] { GameContent.GroundTheatre, GameContent.OrbitTheatre })]
    [InlineData(3, new[] { GameContent.GroundTheatre, GameContent.OrbitTheatre, GameContent.SolarTheatre })]
    public void A_match_holds_the_maps_up_to_its_max_age(int maxAge, string[] keys)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = maxAge });
        Assert.Equal(keys, sim.Theatres.Select(t => t.Def.Key));
        Assert.Equal(Enumerable.Range(0, keys.Length), sim.Theatres.Select(t => t.Index));
        Assert.Equal(maxAge, sim.TopAge);
    }

    [Fact]
    public void The_third_age_is_the_last_one_played()
    {
        Assert.Equal(3, MatchSetup.MaxSupportedAge);
        new MatchSetup { MaxAge = 3 }.Validate();
        Assert.Throws<ArgumentException>(new MatchSetup { MaxAge = 4 }.Validate);
    }

    [Fact]
    public void Opening_the_orbit_reads_its_arrival_from_the_theatre()
    {
        var orbitDef = GameContent.CreateDefault().Theatres[GameContent.OrbitTheatre];
        Assert.Equal(TheatreGenerator.Orbit, orbitDef.Generator);
        Assert.Equal(GameContent.CargoKey, orbitDef.ArrivalUnit);
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        foreach (var p in sim.Players)
        {
            Assert.Equal(orbitDef.ArrivalUnitCount, sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Theatre == orbit && sim.Content.Units[e.DefIndex].Key == GameContent.CargoKey && e.Kind == Entities.EntityKind.Unit));
            Assert.Equal(orbitDef.ArrivalStock.OrbitalMass, p.OrbitalMass.ToIntFloor());
            Assert.Equal(2, p.Age);
        }
    }

    [Fact]
    public void The_age_climbs_with_each_gate()
    {
        var p = new Entities.PlayerState(0, "usa", 0);
        Assert.Equal(1, p.Age);
        p.PlanetaryDone = true;
        Assert.Equal(2, p.Age);
        p.PetalDone = true;
        Assert.Equal(3, p.Age);
    }

    [Fact]
    public void The_flux_is_a_stock_of_its_own()
    {
        var cost = new Cost(1, 2, 3, 4, 5, 6, 7, Flux: 8);
        Assert.Equal(8, cost[ResourceKind.Flux]);
        Assert.Equal(7, cost[ResourceKind.Helium3]);
        Assert.Equal(Cost.Kinds.Count, Cost.Kinds.Distinct().Count());
        Assert.Contains(ResourceKind.Flux, Cost.Kinds);
        Assert.Equal(40, Cost.Of(ResourceKind.Flux, 40).Flux);
        Assert.Equal(0, Cost.Of(ResourceKind.Flux, 40).Helium3);
        Assert.Equal(4, cost.Percent(50).Flux);

        var p = new Entities.PlayerState(0, "usa", 0);
        p.Refund(new Cost(0, 0, 0, Flux: 30));
        Assert.Equal(30, p.Get(ResourceKind.Flux).ToIntFloor());
        Assert.Equal(0, p.Helium3.ToIntFloor());
    }

    [Fact]
    public void An_unknown_stock_throws_instead_of_reading_another()
    {
        var unknown = (ResourceKind)99;
        Assert.Throws<ArgumentOutOfRangeException>(() => new Cost(1, 1, 1, 1, 1, 1, 1, 1)[unknown]);
        Assert.Throws<ArgumentOutOfRangeException>(() => Cost.Of(unknown, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Entities.PlayerState(0, "usa", 0).Get(unknown));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void The_state_of_age_3_stays_out_of_the_hash_below_it(int maxAge)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = maxAge });
        ulong before = sim.ComputeHash();
        sim.Players[0].Flux = Math.Fix.FromInt(500);
        sim.Players[1].PetalDone = true;
        Assert.Equal(before, sim.ComputeHash());
    }

    /// <summary>Until the solar system exists (lot 3), a test map of age 3 stands in for it.</summary>
    [Fact]
    public void The_state_of_age_3_is_in_the_hash_once_a_map_of_age_3_is_there()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 2 });
        sim.AddTheatre(new TheatreDef { Key = "age3-test", Age = 3 }, new World.Map(16, 16));
        Assert.Equal(3, sim.TopAge);

        ulong h0 = sim.ComputeHash();
        sim.Players[0].Flux = Math.Fix.FromInt(500);
        ulong h1 = sim.ComputeHash();
        sim.Players[1].PetalDone = true;
        ulong h2 = sim.ComputeHash();
        var worker = sim.Entities.First(e => e.Kind == Entities.EntityKind.Unit);
        worker.ResearchPaidItems.Add(new Cost(0, 0, 0, Flux: 1));
        ulong h3 = sim.ComputeHash();
        worker.ResearchPaidItems[^1] = new Cost(0, 0, 0, Flux: 2);
        Assert.NotEqual(h0, h1);
        Assert.NotEqual(h1, h2);
        Assert.NotEqual(h2, h3);
        Assert.NotEqual(h3, sim.ComputeHash());
    }
}
