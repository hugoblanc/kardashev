using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The age starts (menu « Âge de départ », --start-age): a good match the moment an age opens, the maps before it already
/// developed, the same for every seat, each nation with its own units, and a state that saves and replays like any other.
/// </summary>
public class AgeStartTests
{
    private static Simulation Start(int age, string a = "usa", string b = "china", ulong seed = 7, int players = 2)
    {
        var nations = new[] { a, b, "japan", "india", "france", "brazil", "russia", "nigeria" };
        return Simulation.Create(new MatchSetup
        {
            Seed = seed, MaxAge = age, Scenario = ScenarioCatalog.ForAge(age).Key,
            MapSize = MapSizes.MinFor(players),
            Players = Enumerable.Range(0, players).Select(p => new PlayerSetup(nations[p], p)).ToList(),
        });
    }

    /// <summary>What a player owns on each map: building keys and unit families (common keys), sorted, so that nations compare.</summary>
    private static List<string> Holdings(Simulation sim, int player) => sim.Entities
        .Where(e => e.Alive && e.Owner == player && e.Kind != EntityKind.ResourceNode)
        .Select(e => $"{sim.Theatres[e.Theatre].Def.Key}/" + (e.Kind == EntityKind.Building ? sim.BuildingDef(e).Key : sim.UnitDef(e).BaseUnit ?? sim.UnitDef(e).Key))
        .OrderBy(k => k, System.StringComparer.Ordinal).ToList();

    [Theory]
    [InlineData(1, "debut")]
    [InlineData(2, "orbite")]
    [InlineData(3, "systeme")]
    [InlineData(4, "galaxie")]
    public void Each_age_starts_from_the_opening_of_its_map(int age, string key)
    {
        Assert.Equal(key, ScenarioCatalog.ForAge(age).Key);
        Assert.Equal(age, ScenarioCatalog.ForAge(age).StartAge);
        Assert.Equal(age, ScenarioCatalog.ForAge(age).MinAge);
    }

    /// <summary>Every nation, the ten across the 8-seat games and the pair that completes them, within its population and energy.</summary>
    [Theory]
    [InlineData(2, 2, "usa", "china")]
    [InlineData(3, 2, "usa", "china")]
    [InlineData(4, 2, "usa", "china")]
    [InlineData(2, 8, "usa", "china")]
    [InlineData(3, 8, "usa", "china")]
    [InlineData(4, 8, "usa", "china")]
    [InlineData(2, 2, "saudi_arabia", "south_korea")]
    [InlineData(3, 2, "saudi_arabia", "south_korea")]
    [InlineData(4, 2, "saudi_arabia", "south_korea")]
    public void Every_player_is_at_that_age_with_its_genius_and_the_maps_before_it_developed(int age, int players, string a, string b)
    {
        var sim = Start(age, a, b, players: players);
        foreach (var p in sim.Players)
        {
            Assert.Equal(age, p.Age);
            Assert.True(p.GeniusHosted, "the Planetary project needs the genius: every match past age 1 has it");
            for (int t = 0; t < sim.Theatres.Count; t++) Assert.Equal(sim.Theatres[t].Def.Age <= age, p.InTheatre(t));
            var mine = Holdings(sim, p.Index);
            Assert.InRange(mine.Count(k => k == "ground/worker"), 30, 40);
            Assert.Contains("ground/tower", mine);
            Assert.True(mine.Count(k => k.StartsWith("ground/") && k != "ground/worker" && !IsBuilding(sim, k)) >= 30, "a small army on the Earth");
            for (int t = 0; t < sim.Theatres.Count; t++)
                if (p.InTheatre(t))
                {
                    var map = p.EconomyIn(t);
                    Assert.True(map.PopUsed <= map.PopCap, $"{sim.Theatres[t].Def.Key}: pop {map.PopUsed}/{map.PopCap}");
                    Assert.True(map.EnergyProduced >= map.EnergyConsumed, $"{sim.Theatres[t].Def.Key}: {map.EnergyProduced}/{map.EnergyConsumed} MW");
                }
        }
        if (age >= 3)
            foreach (var p in sim.Players)
            {
                var mine = Holdings(sim, p.Index);
                Assert.Equal(2, mine.Count(k => k == $"orbit/{GameContent.OrbitalHabitatKey}"));
                Assert.Equal(10, mine.Count(k => k == $"orbit/{GameContent.CargoKey}"));
                Assert.Contains($"orbit/{GameContent.TorpedoKey}", mine);
                Assert.Contains($"ground/{GameContent.NanofactoryKey}", mine);
            }
        if (age >= 4)
            foreach (var p in sim.Players)
            {
                var mine = Holdings(sim, p.Index);
                Assert.Equal(12, mine.Count(k => k == $"solar/{GameContent.SwarmSegmentKey}"));
                Assert.Contains($"solar/{GameContent.StellarYardKey}", mine);
                Assert.Contains($"solar/{GameContent.CorvetteKey}", mine);
            }
    }

    private static bool IsBuilding(Simulation sim, string key) => sim.Content.Buildings.Contains(key[(key.IndexOf('/') + 1)..]);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void The_technologies_given_are_the_neutral_ones_of_the_ages_before_and_the_army_tiers(int age)
    {
        var sim = Start(age);
        var start = ScenarioCatalog.ForAge(age);
        foreach (var p in sim.Players)
        {
            var given = sim.Content.Techs.All.Where(t => p.HasTech(t.Index)).ToList();
            Assert.All(given, t => Assert.Equal(EthicsTag.Neutral, t.Tag));
            Assert.All(given, t => Assert.True(t.Age < age, $"{t.Key} is of age {t.Age}"));
            Assert.All(given, t => Assert.True(t.Tier <= start.ArmyTier, $"{t.Key} tier {t.Tier}"));
            Assert.Contains(given, t => t.Key == "fusion");
            Assert.Equal(start.ArmyTier, given.Count(t => t.Tier > 0) / 4); // four lines of tiers: infantry and vehicles, attack and armour
            // No choice of the player's is made for it: every virtuous or predatory upgrade is still open.
            Assert.DoesNotContain(given, t => t.Excludes != null);
            var excluded = sim.Content.Techs.All.Where(t => t.Excludes != null).Select(t => t.Excludes).ToHashSet();
            Assert.DoesNotContain(given, t => excluded.Contains(t.Key));
            // And nothing eligible is lost, whatever the order of the list: every neutral technology of an earlier age
            // whose prerequisite was given came too.
            var missed = sim.Content.Techs.All.Where(t => !p.HasTech(t.Index) && t.Tier == 0 && t.Age < age && t.Tag == EthicsTag.Neutral
                && t.Excludes == null && !excluded.Contains(t.Key) && !t.Repeatable && !t.IsLaunch && !t.ExcludesGenius && t.RequiresClimateTier == 0
                && GameContent.ForNation(t.Nation, p.Nation) && (t.Requires == null || p.HasTech(sim.Content.Techs.IndexOf(t.Requires))));
            Assert.Empty(missed);
        }
        Assert.Equal(sim.Content.Techs.All.Count(t => sim.Players[0].HasTech(t.Index)), sim.Content.Techs.All.Count(t => sim.Players[1].HasTech(t.Index)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    [InlineData(4, 4)]
    [InlineData(3, 8)]
    public void Every_seat_gets_the_same_base(int age, int players)
    {
        var sim = Start(age, players: players);
        var first = Holdings(sim, 0);
        for (int p = 1; p < players; p++) Assert.Equal(first, Holdings(sim, p));
    }

    /// <summary>Two seats turned by half a turn: each building stands as far from its anchor as its twin across the map.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void At_two_seats_the_buildings_beyond_the_earth_mirror_each_other(int age)
    {
        var sim = Start(age);
        for (int t = 1; t < sim.Theatres.Count; t++)
        {
            if (sim.Theatres[t].Def.Key == GameContent.GalaxyTheatre) continue; // exits drawn per arrival, not turned seats
            List<long> Distances(int player)
            {
                var anchor = sim.Entities.First(e => e.Alive && e.Owner == player && e.Theatre == t && e.Kind == EntityKind.Building && e.DefIndex == sim.Theatres[t].AnchorDef);
                return sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == t && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key != GameContent.SwarmSegmentKey)
                    .Select(e => (e.Position - anchor.Position).LengthSquared().Raw).OrderBy(d => d).ToList();
            }
            Assert.Equal(Distances(0), Distances(1));
        }
    }

    [Fact]
    public void Each_nation_gets_its_own_units_on_every_map()
    {
        var sim = Start(4, "japan", "china");
        bool Has(int player, string key) => sim.Entities.Any(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == key);
        // Japan replaces: its Androïdes de précision, Torpilleurs de précision and Essaims d'assemblage, never the common ones.
        Assert.True(Has(0, GameContent.PrecisionAndroidKey));
        Assert.False(Has(0, GameContent.SniperKey)); // the Androïde replaces the Tireur d'élite
        Assert.True(Has(0, GameContent.PrecisionTorpedoKey));
        Assert.False(Has(0, GameContent.TorpedoKey));
        // China adds its Exosoldier beside the Fantassin, at its bots' share.
        Assert.True(Has(1, GameContent.ExosoldierKey));
        Assert.True(Has(1, "infantry"));
        Assert.True(Has(1, GameContent.TorpedoKey));
        // Every unit is one its nation may field.
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.Unit && e.Owner >= 0))
            Assert.True(GameContent.ForNation(sim.UnitDef(e).Nation, sim.Players[e.Owner].Nation), $"{sim.UnitDef(e).Key} for {sim.Players[e.Owner].Nation}");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void An_age_start_is_deterministic_and_survives_a_snapshot(int age)
    {
        var sim = Start(age, "france", "nigeria", seed: 11);
        Assert.Equal(sim.ComputeHash(), Start(age, "france", "nigeria", seed: 11).ComputeHash());
        sim.Run(5 * Simulation.TicksPerSecond);
        var setup = sim.Setup;
        var loaded = Simulation.Create(setup);
        loaded.LoadState(sim.SaveState());
        Assert.Equal(sim.ComputeHash(), loaded.ComputeHash());
        sim.Run(10 * Simulation.TicksPerSecond);
        loaded.Run(10 * Simulation.TicksPerSecond);
        Assert.Equal(sim.ComputeHash(), loaded.ComputeHash());
    }

    [Fact]
    public void An_age_start_needs_its_age_in_the_match()
    {
        var setup = new MatchSetup { Scenario = ScenarioCatalog.ForAge(3).Key, MaxAge = 2 };
        Assert.Throws<System.ArgumentException>(setup.Validate);
    }
}
