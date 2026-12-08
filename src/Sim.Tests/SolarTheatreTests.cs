using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The solar system in the simulation (plan-technique-age3.md, lot 3), reached through the sandbox (a match opens it
/// with the First Petal since lot 4, SolarOpeningTests): the Forge and its Flux, the Construction swarm that gathers and builds without Flux, the Segments
/// on their seat's slots only, and ships that go round the Sun.
/// </summary>
public class SolarTheatreTests
{
    private static (Simulation Sim, int Solar) Solar(int players = 2, int swarms = 2)
    {
        var sim = Simulation.CreateSandbox(players, 64);
        int solar = sim.SandboxAddSolar(swarms);
        for (int p = 0; p < players; p++) sim.SandboxCompletePetal(p);
        return (sim, solar);
    }

    private static Entity Forge(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);

    private static TheatreSite SlotOf(Simulation sim, int solar, int seat, int index = 0) =>
        sim.Theatres[solar].Sites.Where(s => s.Kind == SiteKind.SwarmSegment && s.Seat == seat).ElementAt(index);

    [Fact]
    public void Only_a_match_of_age_3_has_the_solar_system()
    {
        Assert.Equal(-1, Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 2 }).TheatreIndex(GameContent.SolarTheatre));
        Assert.Equal(2, Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 3 }).TheatreIndex(GameContent.SolarTheatre));
        Assert.Throws<System.InvalidOperationException>(() => Simulation.Create(new MatchSetup()).SandboxAddSolar());
    }

    [Fact]
    public void The_sandbox_opens_the_system_with_a_forge_and_two_swarms_in_each_start_zone()
    {
        var (sim, solar) = Solar(players: 3);
        Assert.Equal(TheatreGenerator.Solar, sim.Theatres[solar].Def.Generator);
        Assert.Equal(3, sim.TopAge);
        for (int p = 0; p < 3; p++)
        {
            Assert.True(sim.Players[p].InTheatre(solar));
            var zone = sim.Theatres[solar].StartZones[p];
            var forge = Forge(sim, p);
            Assert.Equal((solar, zone.AnchorX, zone.AnchorY), (forge.Theatre, forge.TileX, forge.TileY));
            var swarms = sim.UnitsOf(p, GameContent.ConstructionSwarmKey);
            Assert.Equal(2, swarms.Count);
            Assert.All(swarms, s => Assert.Equal(solar, s.Theatre));
        }
        Assert.Throws<System.InvalidOperationException>(() => sim.SandboxAddSolar());
    }

    [Fact]
    public void Age_3_buildings_wait_for_the_first_petal()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.SandboxAddSolar();
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        Assert.False(sim.MeetsRequirements(0, segment));
        sim.SandboxCompletePetal(0);
        Assert.True(sim.MeetsRequirements(0, segment));
        Assert.False(sim.MeetsRequirements(1, segment));
    }

    [Fact]
    public void A_swarm_gathers_an_asteroid_and_unloads_at_its_forge()
    {
        var (sim, solar) = Solar(swarms: 1);
        var forge = Forge(sim, 0);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var asteroid = sim.NearestNode(forge, SolarMapGenerator.BeltNode);
        Assert.Equal(solar, asteroid.Theatre);
        var before = sim.Players[0].AdvancedMaterials;
        int capacity = sim.UnitDef(swarm).CarryCapacity;

        sim.Step([Command.Interact(0, [swarm.Id], asteroid.Id)]);
        bool unloadedAtForge = false;
        for (int t = 0; t < Seconds(120) && sim.Players[0].AdvancedMaterials < before + Fix.FromInt(capacity); t++)
        {
            if (swarm.Order == OrderKind.ReturnCargo) unloadedAtForge = swarm.TargetId == forge.Id;
            sim.Step([]);
            Assert.Equal(solar, swarm.Theatre);
            Assert.Equal(Terrain.Grass, sim.MapOf(swarm).GetTerrain(swarm.Position.TileX, swarm.Position.TileY));
        }

        Assert.True(sim.Players[0].AdvancedMaterials >= before + Fix.FromInt(capacity), "a full load of Advanced materials reached the stock");
        Assert.True(unloadedAtForge, "the load went to the Forge, the only drop-off of the system");
    }

    [Fact]
    public void A_swarm_scoops_helium_3_by_a_moon_of_a_giant()
    {
        var (sim, _) = Solar(swarms: 1);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var helium = sim.NearestNode(Forge(sim, 0), SolarMapGenerator.HeliumNode);
        sim.Step([Command.Interact(0, [swarm.Id], helium.Id)]);
        sim.Run(Minutes(2));
        Assert.True(sim.Players[0].Helium3 > Fix.Zero);
    }

    [Fact]
    public void The_forge_makes_30_flux_a_minute_and_each_segment_60()
    {
        var (sim, solar) = Solar(swarms: 0);
        sim.Run(7); // any phase: the Flux comes once a second, a minute holds sixty of them
        var start = sim.Players[0].Flux;
        sim.Run(Minutes(1));
        Assert.Equal(start + Fix.FromInt(30), sim.Players[0].Flux);

        var slot = SlotOf(sim, solar, 0);
        Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, 0, slot.TileX, slot.TileY, solar));
        var second = SlotOf(sim, solar, 0, 5);
        Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, 0, second.TileX, second.TileY, solar));
        start = sim.Players[0].Flux;
        sim.Run(Minutes(1));
        Assert.Equal(start + Fix.FromInt(30 + 2 * 60), sim.Players[0].Flux);
    }

    [Fact]
    public void A_lone_forge_pays_150_flux_in_five_minutes_and_the_flux_yield_scales_it()
    {
        var (sim, _) = Solar(swarms: 0);
        sim.Run(Minutes(5));
        Assert.Equal(Fix.FromInt(150), sim.Players[0].Flux);

        var forge = sim.Content.Buildings[GameContent.StellarForgeKey];
        sim.Players[0].ModifierTotals[(int)Stat.FluxYield] = 20;
        Assert.Equal(Fix.Ratio(6, 10), Simulation.FluxPerSecond(sim.Players[0], forge));
    }

    [Fact]
    public void A_swarm_raises_a_segment_on_its_own_slot_paid_in_advanced_materials_only()
    {
        var (sim, solar) = Solar(swarms: 1);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: segment.Cost.AdvancedMaterials));
        var slot = SlotOf(sim, solar, 0);

        sim.Step([Command.Build(0, [swarm.Id], segment.Index, slot.TileX, slot.TileY)]);
        Assert.Equal(Fix.Zero, sim.Players[0].AdvancedMaterials);
        sim.Run(segment.BuildTicks + Seconds(40));

        var built = sim.Entities.Single(e => e.Alive && e.Kind == EntityKind.Building && e.DefIndex == segment.Index);
        Assert.True(built.IsComplete);
        Assert.Equal((0, solar, slot.TileX, slot.TileY), (built.Owner, built.Theatre, built.TileX, built.TileY));
    }

    [Fact]
    public void A_segment_off_its_own_slots_is_refused_and_no_other_building_covers_a_slot()
    {
        var (sim, solar) = Solar(swarms: 1);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        var forge = sim.Content.Buildings[GameContent.StellarForgeKey];
        var mine = SlotOf(sim, solar, 0);
        var theirs = SlotOf(sim, solar, 1);
        var beam = sim.Theatres[solar].Sites.Single(s => s.Kind == SiteKind.GreatBeam && s.Seat == 0);

        Assert.True(sim.CanBuildAt(0, solar, segment.Index, mine.TileX, mine.TileY));
        Assert.False(sim.CanBuildAt(0, solar, segment.Index, theirs.TileX, theirs.TileY), "another player's slot");
        Assert.False(sim.CanBuildAt(0, solar, segment.Index, mine.TileX + 1, mine.TileY), "off its slot by a tile");
        Assert.False(sim.CanBuildAt(0, solar, segment.Index, SolarMapGenerator.Centre, SolarMapGenerator.Centre - 40), "open space");
        Assert.False(sim.CanBuildAt(0, solar, segment.Index, beam.TileX, beam.TileY), "the Great Beam slot");
        Assert.False(sim.CanBuildAt(0, solar, forge.Index, mine.TileX - 1, mine.TileY - 1), "a Forge over a Segment slot");
        Assert.False(sim.CanBuildAt(0, solar, forge.Index, beam.TileX, beam.TileY), "a Forge over the Great Beam slot");
        Assert.False(sim.CanBuildAt(0, solar, sim.Content.Buildings["housing"].Index, mine.TileX, mine.TileY), "an Earth building");

        // The refused order is ignored before anything is paid.
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: 1000));
        sim.Run(Seconds(5), Command.Build(0, [swarm.Id], segment.Index, theirs.TileX, theirs.TileY));
        Assert.Equal(Fix.FromInt(1000), sim.Players[0].AdvancedMaterials);
        Assert.DoesNotContain(sim.Entities, e => e.Kind == EntityKind.Building && e.DefIndex == segment.Index);
    }

    [Fact]
    public void The_forge_trains_swarms_for_advanced_materials_alone_and_the_test_ships()
    {
        var (sim, solar) = Solar(swarms: 0);
        var forge = Forge(sim, 0);
        var swarm = sim.Content.Units[GameContent.ConstructionSwarmKey];
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: swarm.Cost.AdvancedMaterials), swarm.Cost);
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: 1000, Helium3: 1000, Flux: 1000));

        sim.Run(Seconds(40), Command.Train(0, forge.Id, swarm.Index), Command.Train(0, forge.Id, sim.Content.Units.IndexOf(GameContent.TestCorvetteKey)));
        sim.Run(Seconds(40), Command.Train(0, forge.Id, sim.Content.Units.IndexOf(GameContent.TestFrigateKey)));

        foreach (var key in new[] { GameContent.ConstructionSwarmKey, GameContent.TestCorvetteKey, GameContent.TestFrigateKey })
            Assert.All(sim.UnitsOf(0, key), u => Assert.Equal(solar, u.Theatre));
        Assert.Single(sim.UnitsOf(0, GameContent.ConstructionSwarmKey));
        Assert.Single(sim.UnitsOf(0, GameContent.TestCorvetteKey));
        Assert.Single(sim.UnitsOf(0, GameContent.TestFrigateKey));
    }

    [Fact]
    public void A_test_frigate_goes_round_the_sun_without_crossing_it()
    {
        var (sim, solar) = Solar(swarms: 0);
        var map = sim.Theatres[solar].Map;
        int c = SolarMapGenerator.Centre;
        var frigate = sim.SandboxSpawnUnit(GameContent.TestFrigateKey, 0, new FixVec2(Fix.FromInt(c) + Fix.Half, Fix.FromInt(c - 34)), solar);
        var goal = new FixVec2(Fix.FromInt(c) + Fix.Half, Fix.FromInt(c + 34));

        sim.Step([Command.Move(0, [frigate.Id], goal)]);
        int ticks = 0;
        for (; ticks < Seconds(90) && frigate.Position != goal; ticks++)
        {
            sim.Step([]);
            Assert.Equal(Terrain.Grass, map.GetTerrain(frigate.Position.TileX, frigate.Position.TileY));
        }

        Assert.Equal(goal, frigate.Position);
        // Straight across would be 68 tiles; round the Sun and the ring is longer.
        Assert.True(Fix.FromInt(ticks) * sim.UnitDef(frigate).Speed > Fix.FromInt(75), "the frigate went round, not through");
    }

    [Fact]
    public void Two_sandboxes_with_the_system_stay_in_step()
    {
        ulong Play()
        {
            var (sim, _) = Solar(players: 3);
            foreach (var p in sim.Players)
            {
                var swarms = sim.UnitsOf(p.Index, GameContent.ConstructionSwarmKey).Select(u => u.Id).ToArray();
                sim.Step([Command.Interact(p.Index, swarms, sim.NearestNode(Forge(sim, p.Index), SolarMapGenerator.BeltNode).Id)]);
            }
            sim.Run(Minutes(2));
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
