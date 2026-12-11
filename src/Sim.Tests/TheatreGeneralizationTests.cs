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
    [InlineData(4, new[] { GameContent.GroundTheatre, GameContent.OrbitTheatre, GameContent.SolarTheatre, GameContent.GalaxyTheatre })]
    public void A_match_holds_the_maps_up_to_its_max_age(int maxAge, string[] keys)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = maxAge });
        Assert.Equal(keys, sim.Theatres.Select(t => t.Def.Key));
        Assert.Equal(Enumerable.Range(0, keys.Length), sim.Theatres.Select(t => t.Index));
        Assert.Equal(maxAge, sim.TopAge);
    }

    /// <summary>Lot 1 of plan-technique-age4.md: a match may be set to age 4, not 5; since lot 3 it then holds the galaxy, fourth.</summary>
    [Fact]
    public void The_fourth_age_is_accepted_and_the_fifth_refused()
    {
        Assert.Equal(4, MatchSetup.MaxSupportedAge);
        new MatchSetup { MaxAge = 4 }.Validate();
        Assert.Throws<ArgumentException>(new MatchSetup { MaxAge = 5 }.Validate);
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 4 });
        Assert.Equal(3, sim.TheatreIndex(GameContent.GalaxyTheatre));
        Assert.Equal(4, sim.TopAge);
    }

    /// <summary>
    /// Until someone opens it, the galaxy changes nothing to the three other maps: an age 4 match left to run for three
    /// minutes from the system's start ends with the same stocks and the same buildings and units as an age 3 one. The
    /// galaxy's deposits take their ids first, so the state is compared without the ids; for the same reason the bots, whose
    /// choices follow the ids, do not play move for move the same (lot 3 of plan-technique-age4.md).
    /// </summary>
    [Fact]
    public void A_match_set_to_age_4_plays_as_an_age_3_one_until_the_galaxy_opens()
    {
        string Play(int maxAge)
        {
            var sim = Simulation.Create(new MatchSetup { Seed = 5, MaxAge = maxAge, Scenario = ScenarioCatalog.SolarSystem.Key });
            for (int t = 0; t < 3 * 60 * Simulation.TicksPerSecond; t++) sim.Step([]);
            int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
            var stocks = sim.Players.Select(p => string.Join(",", Cost.Kinds.Select(k => p.Get(k).Raw)));
            var things = sim.Entities.Where(e => e.Alive && e.Theatre != galaxy)
                .Select(e => $"{e.Kind}:{e.DefIndex}:{e.Owner}:{e.Theatre}:{e.Position}:{e.Hp}").Order(System.StringComparer.Ordinal);
            return string.Join("|", stocks) + "\n" + string.Join("\n", things);
        }
        Assert.Equal(Play(3), Play(4));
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
        p.GreatBeamDone = true;
        Assert.Equal(4, p.Age);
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
    public void The_exotic_matter_is_a_stock_of_its_own()
    {
        var cost = new Cost(1, 2, 3, 4, 5, 6, 7, 8, ExoticMatter: 9);
        Assert.Equal(9, cost[ResourceKind.ExoticMatter]);
        Assert.Equal(8, cost[ResourceKind.Flux]);
        Assert.Equal(ResourceKind.ExoticMatter, Cost.Kinds[^1]);
        Assert.Equal(Cost.Kinds.Count, Cost.Kinds.Distinct().Count());
        Assert.Equal(40, Cost.Of(ResourceKind.ExoticMatter, 40).ExoticMatter);
        Assert.Equal(0, Cost.Of(ResourceKind.ExoticMatter, 40).Flux);
        Assert.Equal(0, Cost.Of(ResourceKind.Flux, 40).ExoticMatter);
        Assert.Equal(4, cost.Percent(50).ExoticMatter);

        var p = new Entities.PlayerState(0, "usa", 0);
        p.Refund(new Cost(0, 0, 0, ExoticMatter: 30));
        Assert.Equal(30, p.Get(ResourceKind.ExoticMatter).ToIntFloor());
        Assert.Equal(0, p.Flux.ToIntFloor());
        Assert.False(p.CanAfford(new Cost(0, 0, 0, ExoticMatter: 31)));
        p.Pay(new Cost(0, 0, 0, ExoticMatter: 30));
        Assert.Equal(0, p.ExoticMatter.ToIntFloor());
    }

    [Fact]
    public void An_unknown_stock_throws_instead_of_reading_another()
    {
        var unknown = (ResourceKind)99;
        Assert.Throws<ArgumentOutOfRangeException>(() => new Cost(1, 1, 1, 1, 1, 1, 1, 1, 1)[unknown]);
        Assert.Throws<ArgumentOutOfRangeException>(() => Cost.Of(unknown, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Entities.PlayerState(0, "usa", 0).Get(unknown));
    }

    /// <summary>The Exotic matter and the Grand Faisceau done stay out of the hash of a match without a map of age 4.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void The_state_of_age_4_stays_out_of_the_hash_below_it(int maxAge)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = maxAge });
        var worker = sim.Entities.First(e => e.Kind == Entities.EntityKind.Unit);
        worker.ResearchPaidItems.Add(new Cost(0, 0, 0));
        ulong before = sim.ComputeHash();
        sim.Players[0].ExoticMatter = Math.Fix.FromInt(500);
        sim.Players[1].GreatBeamDone = true;
        worker.ResearchPaidItems[^1] = new Cost(0, 0, 0, ExoticMatter: 2);
        Assert.Equal(before, sim.ComputeHash());
    }

    [Fact]
    public void The_state_of_age_4_is_in_the_hash_once_a_map_of_age_4_is_there()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 4 });
        Assert.Equal(4, sim.TopAge);

        ulong h0 = sim.ComputeHash();
        sim.Players[0].ExoticMatter = Math.Fix.FromInt(500);
        ulong h1 = sim.ComputeHash();
        sim.Players[1].GreatBeamDone = true;
        ulong h2 = sim.ComputeHash();
        var worker = sim.Entities.First(e => e.Kind == Entities.EntityKind.Unit);
        worker.ResearchPaidItems.Add(new Cost(0, 0, 0, ExoticMatter: 1));
        ulong h3 = sim.ComputeHash();
        worker.ResearchPaidItems[^1] = new Cost(0, 0, 0, ExoticMatter: 2);
        Assert.NotEqual(h0, h1);
        Assert.NotEqual(h1, h2);
        Assert.NotEqual(h2, h3);
        Assert.NotEqual(h3, sim.ComputeHash());
    }

    /// <summary>The supplies are read from the table of deliveries: a new one is a row there (lot 4 adds the galaxy's).</summary>
    [Fact]
    public void Supplies_and_their_arrival_are_read_from_the_table_of_deliveries()
    {
        var content = GameContent.CreateDefault();
        var supplies = content.Units.All.Where(Simulation.IsSupply).Select(u => u.Delivers).ToHashSet();
        Assert.Equal([Delivery.OrbitSupply, Delivery.SolarSupply, Delivery.GalacticSupply], supplies.Order());
        foreach (var unit in content.Units.All.Where(u => u.Delivers != Delivery.None))
            Assert.StartsWith(unit.Delivers == Delivery.ReturnCapsule ? "Atterrit" : "Arrive", Simulation.ArrivalText(unit));
        Assert.Equal("", Simulation.ArrivalText(content.Units[GameContent.WorkerKey]));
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
