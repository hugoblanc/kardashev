using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The war in orbit (plan-technique-age2.md, lot 6b): the triangle Chasseur > Torpilleur > Frégate > Chasseur, the
/// defence platform, and vision of the Earth from the Constellations. Debris fields are in DebrisTests.
/// </summary>
public class OrbitFleetTests
{
    private const int Second = Simulation.TicksPerSecond;
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    private static (Simulation Sim, int Orbit) Orbit()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) p.Refund(SystemsTestUtil.Each(5000));
        return (sim, sim.SandboxAddOrbit(cargos: 0));
    }

    /// <summary>
    /// A Frégate laser's 240 is 800 Credits through the Nanofabrique and the Pas de tir: a Credit counts for a third, as
    /// the bots count it (FleetMath.ShipValue), for the ships paid partly in Credits (Saudi Arabia's Frégate clé en main).
    /// </summary>
    private static int Price(UnitDef d) => d.Cost.OrbitalMass + d.Cost.AdvancedMaterials + d.Cost.Compute + d.Cost.Credits / 3;

    /// <summary>Two fleets of the same total price meet in open space; returns the price left on each side after the fight.</summary>
    private static (int LeftA, int LeftB) EqualCostFight(string a, string b, int budget = 1200)
    {
        var (sim, orbit) = Orbit();
        var (da, db) = (sim.Content.Units[a], sim.Content.Units[b]);
        var hub = sim.Theatres[orbit].Hub;
        var (cx, cy) = SpaceTestUtil.OpenSpot(sim, orbit, 18, hub.X + 70, hub.Y);
        int x = cx - 5, y = cy - 14;
        var fleetA = Enumerable.Range(0, budget / Price(da)).Select(i => sim.SandboxSpawnUnit(a, 0, At(x + i % 5 * 2, y + i / 5 * 2), orbit)).ToList();
        var fleetB = Enumerable.Range(0, budget / Price(db)).Select(i => sim.SandboxSpawnUnit(b, 1, At(x + i % 5 * 2, y + 22 + i / 5 * 2), orbit)).ToList();
        for (int t = 0; t < 120 * Second && fleetA.Any(u => u.Alive) && fleetB.Any(u => u.Alive); t++)
        {
            // Both fleets attack-move into each other, and survivors turn back until one side is gone.
            if (t % (2 * Second) == 0)
                sim.Step([Command.AttackMove(0, fleetA.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, y + 22)),
                          Command.AttackMove(1, fleetB.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, y))]);
            else sim.Step([]);
        }
        return (fleetA.Count(u => u.Alive) * Price(da), fleetB.Count(u => u.Alive) * Price(db));
    }

    [Theory]
    [InlineData(GameContent.FighterKey, GameContent.TorpedoKey)]
    [InlineData(GameContent.TorpedoKey, GameContent.FrigateKey)]
    [InlineData(GameContent.FrigateKey, GameContent.FighterKey)]
    // A nation's version keeps its place in the triangle (Nigeria's Intercepteur Harmattan).
    [InlineData(GameContent.HarmattanFighterKey, GameContent.TorpedoKey)]
    [InlineData(GameContent.FrigateKey, GameContent.HarmattanFighterKey)]
    // Russia's Frégate modulaire keeps the Frégate laser's place in the triangle (russia.md).
    [InlineData(GameContent.ModularFrigateKey, GameContent.FighterKey)]
    [InlineData(GameContent.TorpedoKey, GameContent.ModularFrigateKey)]
    // The nations' versions keep their family's place in the triangle (GameContent.Nation.*.cs).
    [InlineData(GameContent.TorpedoKey, GameContent.AvisoKey)]
    [InlineData(GameContent.AvisoKey, GameContent.FighterKey)]
    // India's Torpilleur à guidage logiciel keeps the Torpilleur's place in the triangle (india.md).
    [InlineData(GameContent.SoftwareTorpedoKey, GameContent.FrigateKey)]
    [InlineData(GameContent.FighterKey, GameContent.SoftwareTorpedoKey)]
    // Japan's Torpilleur de précision keeps the Torpilleur's place in the triangle (japan.md).
    [InlineData(GameContent.PrecisionTorpedoKey, GameContent.FrigateKey)]
    [InlineData(GameContent.FighterKey, GameContent.PrecisionTorpedoKey)]
    // Brazil's Chasseur équatorial keeps the Chasseur orbital's place (brazil.md).
    [InlineData(GameContent.EquatorialFighterKey, GameContent.TorpedoKey)]
    [InlineData(GameContent.FrigateKey, GameContent.EquatorialFighterKey)]
    // South Korea's Frégate de série (south_korea.md).
    [InlineData(GameContent.SeriesFrigateKey, GameContent.FighterKey)]
    [InlineData(GameContent.TorpedoKey, GameContent.SeriesFrigateKey)]
    [InlineData(GameContent.TorpedoKey, GameContent.TurnkeyFrigateKey)]
    [InlineData(GameContent.TurnkeyFrigateKey, GameContent.FighterKey)]
    public void Each_ship_beats_the_next_one_of_the_triangle_at_equal_cost(string winner, string loser)
    {
        var (left, leftLoser) = EqualCostFight(winner, loser);
        Assert.Equal(0, leftLoser);
        Assert.True(left >= 400, $"{winner} wins clearly: {left} of 1200 left");
        // Same fight with the sides swapped: the spawn side does not decide it.
        var (leftLoser2, left2) = EqualCostFight(loser, winner);
        Assert.Equal(0, leftLoser2);
        Assert.True(left2 >= 400, $"{winner} wins clearly from the other side: {left2} of 1200 left");
    }

    [Fact]
    public void Every_ship_has_its_own_armour_and_the_triangle_bonuses_hit_only_their_target()
    {
        var c = GameContent.CreateDefault();
        var (fighter, frigate, torpedo) = (c.Units[GameContent.FighterKey], c.Units[GameContent.FrigateKey], c.Units[GameContent.TorpedoKey]);
        Assert.Equal(3, new[] { fighter.Armor, frigate.Armor, torpedo.Armor }.Distinct().Count());
        Assert.Contains(fighter.Bonuses, b => b.Against == torpedo.Armor && b.Percent > 0);
        Assert.Contains(torpedo.Bonuses, b => b.Against == frigate.Armor && b.Percent > 0);
        Assert.Contains(frigate.Bonuses, b => b.Against == fighter.Armor && b.Percent > 0);
        Assert.Contains(torpedo.Bonuses, b => b.Against == ArmorClass.Building && b.Percent > 0);
        Assert.Equal(new Cost(0, 0, 0, Compute: 20, AdvancedMaterials: 60, OrbitalMass: 120), torpedo.Cost);
        Assert.Contains(GameContent.TorpedoKey, c.Buildings[GameContent.OrbitalDockKey].Trains);
    }

    [Fact]
    public void A_dock_trains_a_torpedo_boat_paid_in_compute()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        var p = sim.Players[0];
        p.Refund(SystemsTestUtil.Each(1000));
        var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);
        var compute = p.Compute;
        sim.Run(30 * Second, Command.Train(0, dock.Id, sim.Content.Units.IndexOf(GameContent.TorpedoKey)));
        Assert.Equal(compute - Fix.FromInt(20), p.Compute);
        var torpedo = Assert.Single(sim.UnitsOf(0, GameContent.TorpedoKey));
        Assert.Equal(dock.Theatre, torpedo.Theatre);
    }

    [Fact]
    public void A_cargo_builds_a_defence_platform_in_orbit()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        sim.Players[0].Refund(SystemsTestUtil.Each(1000));
        var cargo = sim.UnitsOf(0, GameContent.CargoKey).First();
        int platformDef = sim.Content.Buildings.IndexOf(GameContent.DefensePlatformKey);
        var spot = Enumerable.Range(3, 10).SelectMany(d => new[] { (X: cargo.Position.TileX + d, Y: cargo.Position.TileY), (X: cargo.Position.TileX, Y: cargo.Position.TileY + d) })
            .First(s => sim.CanBuildAt(0, cargo.Theatre, platformDef, s.X, s.Y));
        sim.Run(70 * Second, Command.Build(0, [cargo.Id], platformDef, spot.X, spot.Y));
        var platform = sim.Entities.Single(e => e.Kind == EntityKind.Building && e.DefIndex == platformDef);
        Assert.True(platform.IsComplete, "built by a Cargo in 40 s of work");
        Assert.Equal(cargo.Theatre, platform.Theatre);
    }

    [Fact]
    public void A_defence_platform_shoots_ten_tiles_away_and_beats_a_lone_fighter()
    {
        var (sim, orbit) = Orbit();
        var hub = sim.Theatres[orbit].Hub;
        var (cx, cy) = SpaceTestUtil.OpenSpot(sim, orbit, 15, hub.X + 70, hub.Y);
        int x = cx - 1, y = cy - 1;
        var platform = sim.SandboxSpawnBuilding(GameContent.DefensePlatformKey, 0, x, y, orbit)!;
        // A Cargo (unarmed) parked 9 tiles beyond the platform's edge: inside its reach of 10.
        var edge = platform.Position.X + Fix.Ratio(sim.BuildingDef(platform).Size, 2);
        var cargo = sim.SandboxSpawnUnit(GameContent.CargoKey, 1, new FixVec2(edge + Fix.FromInt(9), platform.Position.Y), orbit);
        var fighter = sim.SandboxSpawnUnit(GameContent.FighterKey, 1, new FixVec2(platform.Position.X, platform.Position.Y + Fix.FromInt(12)), orbit);
        sim.Run(40 * Second, Command.Interact(1, [fighter.Id], platform.Id));
        Assert.False(cargo.Alive);
        Assert.False(fighter.Alive);
        Assert.True(platform.Alive && platform.Hp > sim.BuildingDef(platform).Hp / 2);
    }

    [Fact]
    public void Each_constellation_shows_one_more_sixth_of_the_earth_nearest_its_owner_first()
    {
        var (sim, orbit) = Orbit();
        Assert.Empty(sim.ConstellationSectors(0));
        var hq = sim.Hq(0);
        var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == orbit);
        var constellations = Enumerable.Range(0, 7).Select(i => sim.SandboxSpawnUnit(GameContent.ConstellationKey, 0, new FixVec2(dock.Position.X + Fix.FromInt(4 + i), dock.Position.Y), orbit)).ToList();
        sim.Run(1);

        var all = sim.EarthSectors();
        Assert.Equal(6, all.Count);
        Assert.Equal(64 * 64, all.Sum(s => s.Width * s.Height));
        var seen = sim.ConstellationSectors(0);
        Assert.Equal(6, seen.Count);
        Assert.Equal(all.ToHashSet(), seen.ToHashSet());
        Assert.True(seen[0].Contains(hq.TileX, hq.TileY), "the first sector holds the owner's own start");
        Assert.True(seen[^1].Contains(sim.Hq(1).TileX, sim.Hq(1).TileY), "the enemy start comes last");
        Assert.Empty(sim.ConstellationSectors(1));

        // Shot down, a Constellation takes its sector with it.
        foreach (var c in constellations.Skip(2)) c.Hp = 0;
        sim.Run(1);
        Assert.Equal(seen.Take(2), sim.ConstellationSectors(0));
    }

    [Fact]
    public void The_next_launch_counts_for_the_project_then_reveals_a_sector_until_the_whole_earth_is_shown()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        Assert.Equal(new NextLaunch(LaunchOutcome.TowardProject, 0, 3), sim.NextLaunchOutcome(0));
        sim.Players[0].Launches = 3;
        Assert.Equal(new NextLaunch(LaunchOutcome.ProjectLaunchesDone, 3, 3), sim.NextLaunchOutcome(0));

        int orbit = sim.SandboxAddOrbit(cargos: 0);
        Assert.Equal(new NextLaunch(LaunchOutcome.RevealsSector, 0, 6), sim.NextLaunchOutcome(0));
        var dock = sim.Entities.Single(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == orbit);
        var constellations = Enumerable.Range(0, 6).Select(i => sim.SandboxSpawnUnit(GameContent.ConstellationKey, 0, new FixVec2(dock.Position.X + Fix.FromInt(4 + i), dock.Position.Y), orbit)).ToList();
        sim.Run(1);
        Assert.Equal(new NextLaunch(LaunchOutcome.EarthAllShown, 6, 6), sim.NextLaunchOutcome(0));
        Assert.Equal(new NextLaunch(LaunchOutcome.RevealsSector, 0, 6), sim.NextLaunchOutcome(1));

        // One shot down: the next launch shows its sector again.
        constellations[0].Hp = 0;
        sim.Run(1);
        Assert.Equal(new NextLaunch(LaunchOutcome.RevealsSector, 5, 6), sim.NextLaunchOutcome(0));

        // Without a Dock, the orbit opened by the project is lost: the satellite has nowhere to go.
        sim.Players[0].PlanetaryDone = true;
        dock.Hp = 0;
        sim.Run(1);
        Assert.Equal(LaunchOutcome.NoDock, sim.NextLaunchOutcome(0).Outcome);
    }
}
