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
/// on their seat's slots only, and ships that go round the Sun. The fleet itself is in SolarFleetTests.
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
    public void The_forge_makes_30_flux_a_minute_and_each_segment_60_times_the_yield_of_its_place()
    {
        var (sim, solar) = Solar(swarms: 0);
        sim.Run(7); // any phase: the Flux comes once a second, a minute holds sixty of them
        var start = sim.Players[0].Flux;
        sim.Run(Minutes(1));
        Assert.Equal(start + Fix.FromInt(30), sim.Players[0].Flux);

        // One Segment on the disk's inner edge, one on its outer edge: 60 a minute each, times the yield of its place.
        var disk = sim.Theatres[solar].Solar!;
        var (hx, hy) = sim.Theatres[solar].Hub;
        var near = sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, 0, hx - 1, hy - disk.CaptureInner - 2, solar)!;
        var far = sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, 0, hx - 1, hy + disk.CaptureOuter - 1, solar)!;
        var def = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        int nearPercent = sim.SegmentYieldPercent(solar, def, near.TileX, near.TileY), farPercent = sim.SegmentYieldPercent(solar, def, far.TileX, far.TileY);
        Assert.InRange(nearPercent, sim.Content.SegmentNearYieldPercent - 5, sim.Content.SegmentNearYieldPercent);
        Assert.InRange(farPercent, sim.Content.SegmentFarYieldPercent, sim.Content.SegmentFarYieldPercent + 5);
        start = sim.Players[0].Flux;
        sim.Run(Minutes(1));
        Assert.Equal(start + Fix.FromInt(30) + (sim.FluxPerSecond(near) + sim.FluxPerSecond(far)) * 60, sim.Players[0].Flux);
        Assert.Equal(Fix.FromInt(30 + 60 * (nearPercent + farPercent) / 100).ToIntRound(), (sim.Players[0].Flux - start).ToIntRound());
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
    public void A_swarm_raises_a_segment_in_the_capture_disk_paid_in_advanced_materials_only()
    {
        var (sim, solar) = Solar(swarms: 1);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: segment.Cost.AdvancedMaterials));
        var slot = sim.CaptureSpot(0, GameContent.SwarmSegmentKey);

        sim.Step([Command.Build(0, [swarm.Id], segment.Index, slot.TileX, slot.TileY)]);
        Assert.Equal(Fix.Zero, sim.Players[0].AdvancedMaterials);
        sim.Run(segment.BuildTicks + Seconds(40));

        var built = sim.Entities.Single(e => e.Alive && e.Kind == EntityKind.Building && e.DefIndex == segment.Index);
        Assert.True(built.IsComplete);
        Assert.Equal((0, solar, slot.TileX, slot.TileY), (built.Owner, built.Theatre, built.TileX, built.TileY));
    }

    /// <summary>
    /// Lot E1: a Segment stands anywhere in the capture disk, whoever's side, but nowhere else, and never within
    /// <see cref="GameContent.SegmentSpacing"/> tiles of another Segment, the opponent's included. The Great Beam too
    /// stands only in the disk; nothing of the Earth stands in the system.
    /// </summary>
    [Fact]
    public void A_segment_stands_only_in_the_capture_disk_and_apart_from_every_other_segment()
    {
        var (sim, solar) = Solar(swarms: 1);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        var beam = sim.Content.Buildings[GameContent.GreatBeamKey];
        var disk = sim.Theatres[solar].Solar!;
        var (hx, hy) = sim.Theatres[solar].Hub;
        int x = hx - 1, y = hy - disk.CaptureInner - 6;

        Assert.True(sim.CanBuildAt(0, solar, segment.Index, x, y));
        Assert.True(sim.CanBuildAt(1, solar, segment.Index, x, y), "no seat owns a part of the disk");
        Assert.True(sim.CanBuildAt(0, solar, beam.Index, x, y));
        Assert.False(sim.CanBuildAt(0, solar, segment.Index, hx - 1, hy - disk.CaptureOuter - 4), "beyond the disk");
        Assert.False(sim.CanBuildAt(0, solar, beam.Index, hx - 2, hy - disk.CaptureOuter - 6), "the Great Beam beyond the disk");
        Assert.False(sim.CanBuildAt(0, solar, sim.Content.Buildings["housing"].Index, x, y), "an Earth building");

        Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, 1, x, y, solar));
        int gap = sim.Content.SegmentSpacing, size = segment.Size;
        Assert.False(sim.CanBuildAt(0, solar, segment.Index, x + size + gap - 1, y), "too close to the opponent's Segment");
        Assert.False(sim.CanBuildAt(1, solar, segment.Index, x, y + size + gap - 1), "too close to one's own Segment");
        Assert.True(sim.CanBuildAt(0, solar, segment.Index, x + size + gap, y), "far enough");

        // The refused order is ignored before anything is paid.
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: 1000));
        sim.Run(Seconds(5), Command.Build(0, [swarm.Id], segment.Index, x + size, y));
        Assert.Equal(Fix.FromInt(1000), sim.Players[0].AdvancedMaterials);
        Assert.DoesNotContain(sim.Entities, e => e.Kind == EntityKind.Building && e.DefIndex == segment.Index && e.Owner == 0);
    }

    [Fact]
    public void The_forge_trains_swarms_for_advanced_materials_alone_and_no_warship()
    {
        var (sim, solar) = Solar(swarms: 0);
        var forge = Forge(sim, 0);
        var swarm = sim.Content.Units[GameContent.ConstructionSwarmKey];
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: swarm.Cost.AdvancedMaterials), swarm.Cost);
        Assert.Equal([GameContent.ConstructionSwarmKey, GameContent.SolarProbeKey, GameContent.ReturnShuttleKey, GameContent.GalacticSeedKey, GameContent.GalacticSupplyKey],
            sim.BuildingDef(forge).Trains);
        sim.Give(0, new Cost(0, 0, 0, AdvancedMaterials: 1000, Helium3: 1000, Flux: 1000));

        sim.Run(Seconds(40), Command.Train(0, forge.Id, swarm.Index), Command.Train(0, forge.Id, sim.Content.Units.IndexOf(GameContent.CorvetteKey)));

        var built = Assert.Single(sim.UnitsOf(0, GameContent.ConstructionSwarmKey));
        Assert.Equal(solar, built.Theatre);
        Assert.Empty(sim.UnitsOf(0, GameContent.CorvetteKey));
    }

    [Fact]
    public void A_frigate_goes_round_the_sun_without_crossing_it()
    {
        var (sim, solar) = Solar(swarms: 0);
        var map = sim.Theatres[solar].Map;
        var (c, cy) = sim.Theatres[solar].Hub;
        var frigate = sim.SandboxSpawnUnit(GameContent.StellarFrigateKey, 0, new FixVec2(Fix.FromInt(c) + Fix.Half, Fix.FromInt(cy - 34)), solar);
        var goal = new FixVec2(Fix.FromInt(c) + Fix.Half, Fix.FromInt(cy + 34));

        sim.Step([Command.Move(0, [frigate.Id], goal)]);
        int ticks = 0;
        for (; ticks < Seconds(90) && frigate.Position != goal; ticks++)
        {
            sim.Step([]);
            Assert.Equal(Terrain.Grass, map.GetTerrain(frigate.Position.TileX, frigate.Position.TileY));
        }

        Assert.Equal(goal, frigate.Position);
        // Straight across would be 68 tiles; round the Sun is longer.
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
