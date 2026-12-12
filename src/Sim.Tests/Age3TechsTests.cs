using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The age 3 upgrades and geniuses (plan-technique-age3.md, lot 6c; design-age3-stellaire.md, sections 4 and 8):
/// exclusive choices, the Light curtain's shade, the Essaim's upgrades, the Station's Helium-3, the Substrat's Compute,
/// the Chantier's production speed, and each genius's age 3 effect.
/// </summary>
public class Age3TechsTests
{
    private static (Simulation Sim, int Solar) Solar(GameContent? content = null)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        int solar = sim.SandboxAddSolar(swarms: 1);
        sim.SandboxCompletePetal(0);
        sim.SandboxCompletePetal(1);
        return (sim, solar);
    }

    private static Entity Forge(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);

    private static void RaiseSegments(Simulation sim, int solar, int player, int count) => sim.RaiseSegments(player, sim.StandingSegments(player) + count);

    /// <summary>The Flux a minute of the player's Segments before any modifier: 60 each, times the yield of its place in the capture disk.</summary>
    private static double SegmentsMinute(Simulation sim, int player)
    {
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        return sim.Entities.Where(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.SwarmSegmentKey)
            .Sum(e => 60.0 * sim.SegmentYieldPercent(solar, sim.BuildingDef(e), e.TileX, e.TileY) / 100);
    }

    // Segments ---------------------------------------------------------------------------------------------

    [Fact]
    public void The_light_curtain_shades_the_others_not_itself_and_two_do_not_add_up()
    {
        var (sim, solar) = Solar();
        RaiseSegments(sim, solar, 0, 1);
        RaiseSegments(sim, solar, 1, 1);
        sim.Players[0].Flux = Fix.Zero;
        sim.Players[1].Flux = Fix.Zero;
        sim.SandboxStrike(Forge(sim, 0), Minutes(10));
        sim.SandboxStrike(Forge(sim, 1), Minutes(10));

        sim.GrantTech(0, GameContent.LightCurtainKey);
        sim.Run(Minutes(1));
        // One Segment: 60 a minute times the yield of its place; the curtain's owner +40 %, the other -10 %.
        Assert.InRange(sim.Players[0].Flux.ToDoubleForDisplay(), SegmentsMinute(sim, 0) * 1.4 - 0.1, SegmentsMinute(sim, 0) * 1.4 + 0.1);
        Assert.InRange(sim.Players[1].Flux.ToDoubleForDisplay(), SegmentsMinute(sim, 1) * 0.9 - 0.1, SegmentsMinute(sim, 1) * 0.9 + 0.1);
        Assert.Equal(-10, sim.LightShade(1));
        Assert.Equal(0, sim.LightShade(0));

        // Both curtains: each in the other's shade, once.
        sim.GrantTech(1, GameContent.LightCurtainKey);
        sim.Run(1);
        Assert.Equal(30, sim.Players[0].Modifier(Stat.FluxYield));
        Assert.Equal(30, sim.Players[1].Modifier(Stat.FluxYield));
    }

    /// <summary>With two players a sum and a minimum agree: three are needed to see that two curtains do not add up.</summary>
    [Fact]
    public void Two_curtains_shade_a_third_player_once_and_a_defeated_one_no_more()
    {
        var sim = Simulation.CreateSandbox(3, 64);
        sim.SandboxAddSolar(swarms: 0);
        for (int p = 0; p < 3; p++) sim.SandboxCompletePetal(p);
        sim.GrantTech(0, GameContent.LightCurtainKey);
        sim.GrantTech(1, GameContent.LightCurtainKey);
        sim.Run(1);
        Assert.Equal(-10, sim.LightShade(2));
        Assert.Equal(-10, sim.Players[2].Modifier(Stat.FluxYield));

        sim.Players[0].Defeated = true;
        sim.Players[1].Defeated = true;
        sim.Run(1);
        Assert.Equal(0, sim.LightShade(2));
        Assert.Equal(0, sim.Players[2].Modifier(Stat.FluxYield));
    }

    [Fact]
    public void A_player_out_of_the_system_casts_no_shade()
    {
        var (sim, _) = Solar();
        sim.GrantTech(0, GameContent.LightCurtainKey);
        sim.Run(1);
        Assert.Equal(-10, sim.LightShade(1));
        sim.Run(2, Command.Delete(0, [Forge(sim, 0).Id]));
        Assert.Equal(0, sim.LightShade(1));
        Assert.Equal(0, sim.Players[1].Modifier(Stat.FluxYield));
    }

    [Fact]
    public void Inclined_orbits_and_the_light_curtain_exclude_each_other()
    {
        var (sim, solar) = Solar();
        RaiseSegments(sim, solar, 0, 10);
        var segment = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.SwarmSegmentKey);
        sim.GrantTech(0, "segment_inclined");
        Assert.Equal("Incompatible avec Orbites inclinées", sim.ResearchBlocker(0, segment, sim.Content.Techs[GameContent.LightCurtainKey]));
        sim.Run(1);
        // +10 % of Flux, and +1 Cohesion target per 5 Segments standing.
        Assert.Equal(10, sim.Players[0].Modifier(Stat.FluxYield));
        Assert.Equal(2, sim.Players[0].Modifier(Stat.CohesionTarget));
    }

    [Fact]
    public void Self_cleaning_mirrors_raise_the_flux_of_a_segment_by_a_fifth()
    {
        var (sim, solar) = Solar();
        RaiseSegments(sim, solar, 0, 1);
        sim.SandboxStrike(Forge(sim, 0), Minutes(10));
        sim.Players[0].Flux = Fix.Zero;
        sim.GrantTech(0, "segment_mirrors");
        sim.Run(Minutes(1));
        Assert.InRange(sim.Players[0].Flux.ToDoubleForDisplay(), SegmentsMinute(sim, 0) * 1.2 - 0.1, SegmentsMinute(sim, 0) * 1.2 + 0.1);
    }

    // Forge, Station, Substrat ------------------------------------------------------------------------------

    [Fact]
    public void The_forge_upgrades_change_the_price_and_health_of_the_construction_swarms()
    {
        var (sim, _) = Solar();
        var swarm = sim.Content.Units[GameContent.ConstructionSwarmKey];
        var out0 = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();

        sim.GrantTech(0, "forge_disposable");
        sim.Run(2);
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: 36), sim.UnitCost(0, swarm));
        Assert.Equal(56, sim.UnitMaxHp(0, swarm));
        Assert.Equal(56, out0.Hp); // the Essaims already out follow, as with every hit point upgrade
        Assert.Equal("Incompatible avec Main-d'oeuvre jetable", sim.ResearchBlocker(0, Forge(sim, 0), sim.Content.Techs["forge_recycling"]));

        sim.GrantTech(1, "forge_recycling");
        sim.Run(1);
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: 48), sim.UnitCost(1, swarm));
        Assert.Equal(swarm.Hp, sim.UnitMaxHp(1, swarm));
    }

    /// <summary>
    /// The gathering upgrades, played end to end: ticks one Essaim spends filling its first load, from its first unit
    /// carried to its way back, with and without the upgrade, on the same map (the trip is the same, the stock moves by
    /// whole loads). Without its line in the gathering, each of these tests fails.
    /// </summary>
    private static int TicksToFill(string? tech, string node)
    {
        var (sim, _) = Solar();
        if (tech != null) sim.GrantTech(0, tech);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        sim.Step([Command.Interact(0, [swarm.Id], sim.NearestNode(Forge(sim, 0), node).Id)]);
        int deadline = sim.Tick + Minutes(3);
        while (swarm.CarryAmount == Fix.Zero && sim.Tick < deadline) sim.Step([]);
        int start = sim.Tick;
        while (swarm.Order != OrderKind.ReturnCargo && sim.Tick < deadline) sim.Step([]);
        Assert.True(sim.Tick < deadline, "a full load");
        return sim.Tick - start;
    }

    [Fact]
    public void The_foundry_fills_an_essaim_faster()
    {
        int plain = TicksToFill(null, SolarMapGenerator.BeltNode);
        int foundry = TicksToFill("forge_foundry", SolarMapGenerator.BeltNode);
        Assert.True(foundry * 112 <= plain * 100, $"Fonderie +20 % : {foundry} ticks contre {plain}");
    }

    [Fact]
    public void The_scoop_upgrades_fill_an_essaim_with_helium_faster_and_not_with_the_belt()
    {
        int plain = TicksToFill(null, SolarMapGenerator.HeliumNode);
        int reinforced = TicksToFill("scoop_reinforced", SolarMapGenerator.HeliumNode);
        int deep = TicksToFill("scoop_deep", SolarMapGenerator.HeliumNode);
        Assert.True(reinforced * 115 <= plain * 100, $"Écopes renforcées +25 % : {reinforced} ticks contre {plain}");
        Assert.True(deep < reinforced, $"Écopage profond +50 % : {deep} ticks contre {reinforced}");
        Assert.Equal(TicksToFill(null, SolarMapGenerator.BeltNode), TicksToFill("scoop_deep", SolarMapGenerator.BeltNode));
    }

    [Fact]
    public void Servant_copies_double_the_compute_of_a_substrate()
    {
        var (sim, solar) = Solar();
        var forge = Forge(sim, 0);
        Entity? substrate = null;
        for (int dx = 6; dx < 20 && substrate == null; dx++) substrate = sim.SandboxSpawnBuilding(GameContent.ComputeSubstrateKey, 0, forge.TileX + dx, forge.TileY, solar);
        Assert.NotNull(substrate);
        sim.Players[0].Flux = Fix.FromInt(1000);
        sim.Players[0].Compute = Fix.Zero;
        sim.GrantTech(0, "substrate_copies");
        sim.Run(Minutes(1));
        Assert.InRange(sim.Players[0].Compute.ToDoubleForDisplay(), 119.0, 120.1);
        Assert.True(sim.Players[0].Modifier(Stat.CohesionTarget) <= -6);
    }

    /// <summary>The Coques modulaires' mechanism: a production speed scoped to one building type, here put on the Forge.</summary>
    [Fact]
    public void A_production_speed_scoped_to_a_building_speeds_only_that_building()
    {
        var content = GameContent.CreateDefault();
        content.Add(new TechDef
        {
            Key = "test_fast_forge", Name = "Test", Description = "", Cost = Cost.None, ResearchTicks = 1, Building = GameContent.StellarForgeKey, Age = 3,
            Modifiers = [new(Stat.UnitProductionSpeed, 100, Building: GameContent.StellarForgeKey)],
        });
        var (sim, _) = Solar(content);
        var swarm = content.Units[GameContent.ConstructionSwarmKey];
        sim.GrantTech(0, "test_fast_forge");
        sim.Run(1);
        Assert.Equal(200, Simulation.ProductionPercent(sim.Players[0], content.Buildings[GameContent.StellarForgeKey], swarm));
        Assert.Equal(100, Simulation.ProductionPercent(sim.Players[0], content.Buildings["hq"], content.Units[GameContent.WorkerKey]));
        Assert.Equal(100, Simulation.ProductionPercent(sim.Players[1], content.Buildings[GameContent.StellarForgeKey], swarm));

        sim.Give(0, swarm.Cost);
        sim.Give(1, swarm.Cost);
        sim.Run(1, Command.Train(0, Forge(sim, 0).Id, swarm.Index), Command.Train(1, Forge(sim, 1).Id, swarm.Index));
        sim.Run(swarm.TrainTicks / 2 + Seconds(1));
        Assert.Equal(2, sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Count);
        Assert.Single(sim.UnitsOf(1, GameContent.ConstructionSwarmKey));
    }

    [Fact]
    public void The_fleet_upgrades_target_the_ships_of_the_yard_and_the_lance()
    {
        var c = GameContent.CreateDefault();
        var ships = c.Buildings[GameContent.StellarYardKey].Trains;
        Assert.Contains(GameContent.SolarSailKey, ships);
        Assert.Equal(ships.Order(), c.Techs["yard_volunteers"].Modifiers.Where(m => m.Unit != null).Select(m => m.Unit!).Order());
        Assert.Equal(ships.Order(), c.Techs["yard_contract"].Modifiers.Where(m => m.Unit != null).Select(m => m.Unit!).Order());
        Assert.Equal([GameContent.StellarYardKey], c.Techs["yard_modular"].Modifiers.Select(m => m.Building));
        // Every armour class of the fleet's ships is a target of the Pointage fin.
        var armours = ships.Select(k => c.Units[k].Armor).Distinct();
        Assert.All(armours, a => Assert.Contains(c.Techs["lance_aim"].Modifiers, m => m.Against == a));
        Assert.Contains(c.Techs["lance_aim"].Modifiers, m => m.Against == ArmorClass.Drone);
        Assert.Contains(c.Geniuses["usa_genius"].Age3Modifiers, m => m.Unit == GameContent.SolarSailKey);
    }

    // Geniuses ----------------------------------------------------------------------------------------------

    [Fact]
    public void Each_genius_gains_its_age_3_effect_at_age_3_only()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.SandboxAddSolar(swarms: 0);
        var china = sim.Content.Geniuses["china_genius"];
        var usa = sim.Content.Geniuses["usa_genius"];
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        var shuttle = sim.Content.Units[GameContent.ReturnShuttleKey];
        Host(sim, 0, china);
        Host(sim, 1, usa);
        sim.SandboxCompletePlanetary(0);
        sim.SandboxCompletePlanetary(1);
        sim.Run(1);
        Assert.Equal(segment.Cost, sim.BuildingCost(0, segment));
        Assert.Equal(shuttle.Cost, sim.UnitCost(1, shuttle));

        sim.SandboxCompletePetal(0);
        sim.SandboxCompletePetal(1);
        sim.Run(1);
        Assert.Equal(new Cost(0, 0, 0, AdvancedMaterials: 138), sim.BuildingCost(0, segment));
        Assert.Equal(new Cost(0, 0, 0, Flux: 112), sim.UnitCost(1, shuttle));
        Assert.Equal(segment.Cost, sim.BuildingCost(1, segment));
        Assert.StartsWith("Âge 3", china.Age3Description);
        Assert.Contains("Voiles photoniques", usa.Age3Description);
    }

    private static void Host(Simulation sim, int player, GeniusDef genius)
    {
        var p = sim.Players[player];
        p.NationIndex = sim.Content.Nations.All.First(n => n.Genius == genius.Key).Index;
        p.GeniusHosted = true;
        p.GeniusHostedTick = sim.Tick;
    }
}
