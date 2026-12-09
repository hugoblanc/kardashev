using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The economy of the solar system (plan-technique-age3.md, lot 6a): the Substrat de calcul turns Flux into Compute
/// and stops without Flux; the Station d'écopage takes the Helium-3 of the giants; the bots keep the Flux in a budget
/// of its own.
/// </summary>
public class SolarEconomyTests
{
    private static (Simulation Sim, int Solar) Solar(int swarms = 0)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int solar = sim.SandboxAddSolar(swarms);
        sim.SandboxCompletePetal(0);
        sim.SandboxCompletePetal(1);
        return (sim, solar);
    }

    private static Entity Forge(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);

    /// <summary>A building of player 0 spawned complete on the first free tiles around <paramref name="near"/>, nearest ring first.</summary>
    private static Entity SpawnNear(Simulation sim, int solar, string key, Entity near)
    {
        for (int ring = 1; ring < 20; ring++)
            for (int dx = -ring; dx <= ring; dx++)
                for (int dy = -ring; dy <= ring; dy++)
                {
                    if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != ring) continue;
                    if (sim.SandboxSpawnBuilding(key, 0, near.TileX + dx, near.TileY + dy, solar) is { } b) return b;
                }
        throw new Xunit.Sdk.XunitException($"no room for {key}");
    }

    [Fact]
    public void A_substrate_turns_30_flux_a_minute_into_60_compute_and_stops_without_flux()
    {
        var (sim, solar) = Solar();
        var me = sim.Players[0];
        var forge = Forge(sim, 0);
        sim.SandboxStrike(forge, Minutes(10)); // a Forge on strike makes no Flux: only the stock given here feeds the Substrat
        SpawnNear(sim, solar, GameContent.ComputeSubstrateKey, forge);
        me.Flux = Fix.FromInt(30);

        sim.Run(Minutes(1));
        Assert.True(me.Flux < Fix.Ratio(1, 10), $"a minute burns the 30 Flux, {me.Flux} left");
        Assert.InRange(me.Compute.ToDoubleForDisplay(), 59.9, 60.0);

        var compute = me.Compute;
        sim.Run(Minutes(1));
        Assert.Equal(compute, me.Compute);
        Assert.True(me.Flux >= Fix.Zero);

        me.Flux += Fix.FromInt(15);
        sim.Run(Seconds(40));
        Assert.InRange((me.Compute - compute).ToDoubleForDisplay(), 29.9, 30.1);
        Assert.True(me.Flux < Fix.Ratio(1, 10));
    }

    [Fact]
    public void A_substrate_fed_by_the_forge_alone_keeps_computing()
    {
        var (sim, solar) = Solar();
        SpawnNear(sim, solar, GameContent.ComputeSubstrateKey, Forge(sim, 0));
        sim.Run(Minutes(2));
        // 30 Flux a minute from the Forge, paid once a second, 30 a minute burned a little at every tick: the Substrat never runs dry.
        Assert.InRange(sim.Players[0].Compute.ToDoubleForDisplay(), 119.0, 120.0);
        Assert.InRange(sim.Players[0].Flux.ToDoubleForDisplay(), 0.0, 1.0);
    }

    [Fact]
    public void A_scoop_station_by_a_giant_takes_the_helium_3_and_nothing_else()
    {
        var (sim, solar) = Solar(swarms: 1);
        var forge = Forge(sim, 0);
        var swarm = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Single();
        var helium = sim.NearestNode(forge, SolarMapGenerator.HeliumNode);
        var station = SpawnNear(sim, solar, GameContent.ScoopStationKey, helium);
        Assert.Equal(new[] { ResourceKind.Helium3 }, sim.BuildingDef(station).DropOff);
        long Dist(Entity a, Entity b) => FixVec2.DistanceSquared(a.Position, b.Position).Raw;
        Assert.True(Dist(station, helium) < Dist(forge, helium), "the Station stands nearer the giant than the Forge");
        int capacity = sim.UnitDef(swarm).CarryCapacity;

        sim.Step([Command.Interact(0, [swarm.Id], helium.Id)]);
        var returns = new HashSet<int>();
        for (int t = 0; t < Minutes(3) && sim.Players[0].Helium3 < Fix.FromInt(2 * capacity); t++)
        {
            if (swarm.Order == OrderKind.ReturnCargo) returns.Add(swarm.TargetId);
            sim.Step([]);
        }

        Assert.True(sim.Players[0].Helium3 >= Fix.FromInt(2 * capacity), "two loads of Helium-3 reached the stock");
        Assert.Equal(new[] { station.Id }, returns.ToArray());

        // Advanced materials still go to a Forge: the Station is no drop-off for them.
        var asteroid = sim.NearestNode(station, SolarMapGenerator.BeltNode);
        sim.Step([Command.Interact(0, [swarm.Id], asteroid.Id)]);
        int deadline = sim.Tick + Minutes(3);
        while (swarm.Order != OrderKind.ReturnCargo && sim.Tick < deadline) sim.Step([]);
        while (swarm.Order == OrderKind.ReturnCargo && swarm.CarryKind == ResourceKind.Helium3 && sim.Tick < deadline) sim.Step([]);
        while (swarm.Order != OrderKind.ReturnCargo && sim.Tick < deadline) sim.Step([]);
        Assert.Equal(ResourceKind.AdvancedMaterials, swarm.CarryKind);
        Assert.Equal(forge.Id, swarm.TargetId);
    }

    [Fact]
    public void The_bots_keep_the_flux_in_a_budget_of_its_own()
    {
        var (sim, _) = Solar();
        var me = sim.Players[0];
        me.Materials = Fix.FromInt(500);
        me.AdvancedMaterials = Fix.FromInt(500);
        me.OrbitalMass = Fix.FromInt(500);
        me.Flux = Fix.FromInt(300);
        var c = new BotContext();
        c.Refresh(sim, 0, new List<Command>());
        var substrate = sim.Content.Buildings[GameContent.ComputeSubstrateKey].Cost;
        var dock = sim.Content.Buildings[GameContent.OrbitalDockKey].Cost;
        Assert.True(c.CanAfford(substrate));

        c.Reserve(new Cost(0, 0, 0, Flux: 400)); // more than the stock: only its own budget may ignore it
        Assert.False(c.CanAfford(substrate), "Flux set aside holds back a price paid in Flux");
        Assert.False(c.CanAfford(dock), "500 Advanced materials and 500 Orbital mass do not buy a 400 + 600 Dock");
        me.OrbitalMass = Fix.FromInt(600);
        Assert.True(c.CanAfford(dock), "Flux set aside never holds back a price without Flux");
        Assert.True(c.CanAfford(new Cost(0, 400, 0)), "nor an age 1 price");

        c.Reserve(new Cost(0, 0, 0, AdvancedMaterials: 200));
        Assert.False(c.CanAfford(dock), "Advanced materials set aside still hold back the age 2 budget");
        Assert.True(c.CanAfford(new Cost(0, 400, 0)));
        foreach (var kind in Cost.Kinds) BotContext.BudgetOf(kind); // every stock has its budget
    }

    /// <summary>
    /// Lot 10: the war and the system's buildings pay Flux, and at least as much Flux and Helium-3 as Advanced materials, so that the Flux of the
    /// Segments, which lay unused, has a use; the Segment and the Essaim stay without Flux, so that a player whose Segments
    /// fell can always start again.
    /// </summary>
    [Fact]
    public void The_system_is_paid_mostly_in_flux_but_a_segment_needs_none()
    {
        var c = GameContent.CreateDefault();
        string[] buildings = [GameContent.StellarForgeKey, GameContent.StellarYardKey, GameContent.BeamLanceKey, GameContent.ComputeSubstrateKey, GameContent.ScoopStationKey];
        string[] units = [GameContent.CorvetteKey, GameContent.DroneSwarmKey, GameContent.StellarFrigateKey, GameContent.SolarSailKey, GameContent.TugKey];
        foreach (var cost in buildings.Select(k => c.Buildings[k].Cost).Concat(units.Select(k => c.Units[k].Cost)))
            Assert.True(cost.Flux + cost.Helium3 >= cost.AdvancedMaterials && cost.Flux > 0, $"{cost}");
        Assert.Equal(0, c.Buildings[GameContent.SwarmSegmentKey].Cost.Flux);
        Assert.Equal(0, c.Units[GameContent.ConstructionSwarmKey].Cost.Flux);
    }
}
