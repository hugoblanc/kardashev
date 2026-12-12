using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Decision 85 (lot 6a of plan-technique-age4.md): the Vaisseau de retour brings 150 Advanced materials with its Forge and
/// its Essaim. Measured on a player who lost the system with nothing in stock: how long until its first Segment stands
/// again, with the stock and without it, a second Essaim trained as soon as it can pay.
/// </summary>
public class GalaxyReturnStockTests(ITestOutputHelper output)
{
    [Fact]
    public void The_return_ships_stock_brings_the_first_segment_back_minutes_sooner()
    {
        int with = FirstSegmentAfterReturn(keepStock: true), without = FirstSegmentAfterReturn(keepStock: false);
        output.WriteLine($"first Segment after the landing: {with / Simulation.TicksPerSecond} s with the stock, {without / Simulation.TicksPerSecond} s without");
        Assert.True(with <= Minutes(2), $"with the stock, {with / Simulation.TicksPerSecond} s");
        Assert.True(without - with >= Minutes(1), $"the stock saves {(without - with) / Simulation.TicksPerSecond} s");
    }

    /// <summary>Ticks from the landing of the Vaisseau de retour to the first complete Segment, the Essaims mining the belt.</summary>
    private static int FirstSegmentAfterReturn(bool keepStock)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, Players = [new("usa", 0), new("china", 1)] });
        sim.RemoveIndustry(0);
        var p = sim.Players[0];
        int solar = sim.TheatreIndex(GameContent.SolarTheatre), galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        Entity? Anchor(int theatre) => sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == 0 && e.Theatre == theatre && e.Kind == EntityKind.Building
            && e.DefIndex == sim.Theatres[theatre].AnchorDef);
        sim.Run(Seconds(1), Command.Delete(0, [Anchor(solar)!.Id]));
        p.Pay(new Cost(0, 0, 0, AdvancedMaterials: p.AdvancedMaterials.ToIntFloor()));
        var ship = sim.Content.Units[GameContent.GalacticReturnKey];
        sim.Give(0, ship.Cost);
        sim.Run(1, Command.Train(0, Anchor(galaxy)!.Id, ship.Index));
        while (!p.InTheatre(solar)) sim.Step([]);
        if (!keepStock) p.Pay(new Cost(0, 0, 0, AdvancedMaterials: p.AdvancedMaterials.ToIntFloor()));
        int landed = sim.Tick;

        var swarm = sim.Content.Units[GameContent.ConstructionSwarmKey];
        var segment = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        while (sim.Tick - landed < Minutes(15))
        {
            var forge = Anchor(solar)!;
            var swarms = sim.UnitsOf(0, GameContent.ConstructionSwarmKey).Where(u => u.Theatre == solar).ToList();
            bool siteLaid = sim.Entities.Any(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.DefIndex == segment.Index);
            var cmds = new System.Collections.Generic.List<Command>();
            int builder = 0;
            // The Segment first, when it can be paid; then a second Essaim.
            if (!siteLaid && swarms.Count > 0 && p.CanAfford(sim.BuildingCost(0, segment)))
            {
                var (x, y) = sim.CaptureSpot(0, GameContent.SwarmSegmentKey);
                builder = swarms[0].Id;
                cmds.Add(Command.Build(0, [builder], segment.Index, x, y));
            }
            else if (swarms.Count + forge.ProductionQueue.Count < 2 && p.CanAfford(sim.UnitCost(0, swarm))
                     && (siteLaid || p.AdvancedMaterials.ToIntFloor() >= sim.UnitCost(0, swarm).AdvancedMaterials + sim.BuildingCost(0, segment).AdvancedMaterials))
                cmds.Add(Command.Train(0, forge.Id, swarm.Index));
            foreach (var s in swarms.Where(s => s.Id != builder && s.Order == OrderKind.Idle && s.OrderQueue.Count == 0))
                cmds.Add(Command.Interact(0, [s.Id], sim.NearestNode(s, World.SolarMapGenerator.BeltNode).Id));
            sim.Step(cmds);
            sim.Run(Seconds(1) - 1);
            if (sim.Entities.Any(e => e.Alive && e.Owner == 0 && e.DefIndex == segment.Index && e.Kind == EntityKind.Building && e.IsComplete)) return sim.Tick - landed;
        }
        return Minutes(15);
    }
}
