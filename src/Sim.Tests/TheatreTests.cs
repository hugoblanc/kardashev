using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Several maps (theatres) in one simulation (docs/design/plan-technique-age2.md, sections 3.3 and 3.4):
/// nothing crosses from one map to another, whatever the coordinates.
/// </summary>
public class TheatreTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    /// <summary>Sandbox of 64 tiles with a second, empty theatre of the same size.</summary>
    private static (Simulation Sim, int Other) TwoTheatres()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) { p.Food = Fix.FromInt(1000); p.Materials = Fix.FromInt(1000); p.Credits = Fix.FromInt(1000); }
        return (sim, sim.SandboxAddTheatre(64, 64));
    }

    [Fact]
    public void An_age_1_match_has_exactly_one_theatre_the_earth()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 2 });
        Assert.Single(sim.Theatres);
        Assert.Equal("ground", sim.Theatres[Simulation.Ground].Def.Key);
        Assert.Equal(sim.Setup.MapSize, sim.Theatres[Simulation.Ground].Map.Width);
        Assert.All(sim.Entities, e => Assert.Equal(Simulation.Ground, e.Theatre));
    }

    [Fact]
    public void Enemy_bases_on_the_same_tiles_of_two_theatres_never_interact()
    {
        var (sim, other) = TwoTheatres();
        // Each player's base on the other theatre stands on the tiles of the enemy base of the Earth.
        Assert.NotNull(sim.SandboxSpawnBuilding("hq", 1, 2, 2, other));
        var farHq = sim.SandboxSpawnBuilding("hq", 0, 58, 58, other)!;
        var armies = new List<Entity>();
        for (int i = 0; i < 5; i++)
        {
            armies.Add(sim.SandboxSpawnUnit(i % 2 == 0 ? "infantry" : "tank", 0, At(9 + 2 * i, 9)));
            armies.Add(sim.SandboxSpawnUnit(i % 2 == 0 ? "infantry" : "tank", 1, At(9 + 2 * i, 9), other));
        }
        // Ore on the same tile of both maps, one worker of each player on it.
        var groundOre = sim.SandboxSpawnNode("ore", 12, 4)!;
        var otherOre = sim.SandboxSpawnNode("ore", 12, 4, other)!;
        var groundWorker = sim.SandboxSpawnUnit("worker", 0, At(12, 6));
        var otherWorker = sim.SandboxSpawnUnit("worker", 1, At(12, 6), other);
        // Player 0's worker on the other map: a headquarters of its own stands next to it on the Earth, the one on its map is far.
        var commuter = sim.SandboxSpawnUnit("worker", 0, At(30, 38), other);
        var commuterOre = sim.SandboxSpawnNode("ore", 30, 40, other)!;
        Assert.NotNull(sim.SandboxSpawnBuilding("hq", 0, 30, 43));
        var positions = armies.ToDictionary(u => u.Id, u => u.Position);
        var hp = sim.Entities.ToDictionary(e => e.Id, e => e.Hp);

        sim.Step([
            Command.Interact(0, [groundWorker.Id], groundOre.Id),
            Command.Interact(1, [otherWorker.Id], otherOre.Id),
            Command.Interact(0, [commuter.Id], commuterOre.Id),
        ]);
        var commuterFarthest = Fix.Zero;
        for (int t = 0; t < 60 * Simulation.TicksPerSecond; t++)
        {
            sim.Step([]);
            Assert.DoesNotContain(sim.Events, ev => ev.Type == SimEventType.Attack);
            if (commuter.Order == OrderKind.ReturnCargo) Assert.Equal(farHq.Id, commuter.TargetId);
            commuterFarthest = Fix.Max(commuterFarthest, commuter.Position.X);
        }

        Assert.All(armies, u => Assert.Equal(positions[u.Id], u.Position));
        Assert.All(armies, u => Assert.Equal(hp[u.Id], u.Hp));
        Assert.All(sim.Entities.Where(e => e.Kind == EntityKind.Building), b => Assert.Equal(hp[b.Id], b.Hp));
        Assert.Equal(Simulation.Ground, groundWorker.Theatre);
        Assert.Equal(other, otherWorker.Theatre);
        Assert.True(groundOre.Amount < 600 && otherOre.Amount < 600, "both workers gather on their own map");
        Assert.True(commuterFarthest > Fix.FromInt(50), "the commuter walks to its own drop-off on its map");
    }

    [Fact]
    public void A_path_on_one_theatre_ignores_the_obstacles_of_another()
    {
        var (sim, other) = TwoTheatres();
        var earth = sim.Theatres[Simulation.Ground].Map;
        for (int y = 1; y < 63; y++) earth.SetTerrain(30, y, World.Terrain.Rock);
        var walled = sim.SandboxSpawnUnit("infantry", 0, At(20, 30));
        var free = sim.SandboxSpawnUnit("infantry", 0, At(20, 30), other);

        sim.Run(20 * Simulation.TicksPerSecond, Command.Move(0, [walled.Id], At(40, 30)), Command.Move(0, [free.Id], At(40, 30)));

        Assert.Equal(At(40, 30), free.Position);
        Assert.True(walled.Position.X < Fix.FromInt(30), "the Earth wall still stops the Earth unit");
    }

    [Fact]
    public void Buildings_occupy_the_tiles_of_their_own_theatre_only()
    {
        var (sim, other) = TwoTheatres();
        int hq = sim.Content.Buildings.IndexOf("hq");
        Assert.False(sim.CanPlaceBuilding(Simulation.Ground, hq, 2, 2));
        Assert.True(sim.CanPlaceBuilding(other, hq, 2, 2));

        var worker = sim.SandboxSpawnUnit("worker", 0, At(10, 10), other);
        int housing = sim.Content.Buildings.IndexOf("housing");
        sim.Run(5, Command.Build(0, [worker.Id], housing, 3, 3));

        var site = sim.Entities.Single(e => e.Kind == EntityKind.Building && e.DefIndex == housing);
        Assert.Equal(other, site.Theatre);
        Assert.Equal(site.Id, sim.Theatres[other].Map.GetOccupant(3, 3));
        Assert.NotEqual(site.Id, sim.Theatres[Simulation.Ground].Map.GetOccupant(3, 3));
    }

    [Fact]
    public void A_unit_produced_appears_on_the_theatre_of_its_building()
    {
        var (sim, other) = TwoTheatres();
        var hq = sim.SandboxSpawnBuilding("hq", 0, 30, 30, other)!;
        sim.Run(20 * Simulation.TicksPerSecond, Command.Train(0, hq.Id, sim.Content.Units.IndexOf("worker")));

        var trained = sim.Entities.Single(e => e.Kind == EntityKind.Unit);
        Assert.Equal(other, trained.Theatre);
        Assert.True(FixVec2.Distance(trained.Position, hq.Position) < Fix.FromInt(5));
    }

    [Fact]
    public void An_order_acts_on_the_theatre_of_its_lowest_id_unit_only()
    {
        var (sim, other) = TwoTheatres();
        // The Earth unit has the lowest id: the order goes to the Earth, whatever the order of the ids in the command.
        var earthUnit = sim.SandboxSpawnUnit("infantry", 0, At(20, 20));
        var otherUnit = sim.SandboxSpawnUnit("infantry", 0, At(20, 20), other);
        var enemyThere = sim.SandboxSpawnUnit("infantry", 1, At(40, 40), other);

        sim.Run(3 * Simulation.TicksPerSecond, Command.Move(0, [otherUnit.Id, earthUnit.Id], At(30, 20)));
        Assert.Equal(OrderKind.Idle, otherUnit.Order);
        Assert.Equal(At(20, 20), otherUnit.Position);
        Assert.True(earthUnit.Position.X > Fix.FromInt(21));

        // A target on another map is ignored.
        sim.Step([Command.Interact(0, [earthUnit.Id], enemyThere.Id)]);
        Assert.NotEqual(OrderKind.Attack, earthUnit.Order);
    }

    [Fact]
    public void Workers_sent_to_a_full_node_spread_to_nodes_of_their_own_theatre_only()
    {
        var (sim, other) = TwoTheatres();
        var target = sim.SandboxSpawnNode("ore", 30, 30, other)!;
        // Free nodes right next to it, but on the Earth.
        var earthNodes = new[] { sim.SandboxSpawnNode("ore", 32, 30)!, sim.SandboxSpawnNode("ore", 30, 32)! };
        var workers = Enumerable.Range(0, 6).Select(i => sim.SandboxSpawnUnit("worker", 0, At(26 + i, 36), other)).ToList();

        sim.Run(30 * Simulation.TicksPerSecond, Command.Interact(0, workers.Select(w => w.Id).ToArray(), target.Id));

        Assert.All(workers, w => Assert.True(w.TargetId == 0 || sim.Get(w.TargetId)?.Theatre == other, $"worker #{w.Id} targets #{w.TargetId} on another map"));
        Assert.All(earthNodes, n => Assert.Equal(600, n.Amount));
    }

    [Fact]
    public void A_call_for_help_never_reaches_soldiers_of_another_theatre()
    {
        var (sim, other) = TwoTheatres();
        var victim = sim.SandboxSpawnUnit("infantry", 0, At(30, 30), other);
        var earthFriend = sim.SandboxSpawnUnit("infantry", 0, At(31, 31));
        var attacker = sim.SandboxSpawnUnit("tank", 1, At(30, 34), other);

        for (int t = 0; t < 3 * Simulation.TicksPerSecond; t++)
        {
            sim.Step(t == 0 ? [Command.Interact(1, [attacker.Id], victim.Id)] : []);
            Assert.Equal(OrderKind.Idle, earthFriend.Order);
        }

        Assert.True(victim.Hp < sim.UnitDef(victim).Hp, "the fight takes place on the other map");
        Assert.Equal(At(31, 31), earthFriend.Position);
    }

    [Fact]
    public void A_rally_point_never_sends_a_new_unit_to_an_entity_of_another_theatre()
    {
        var (sim, other) = TwoTheatres();
        var hq = sim.SandboxSpawnBuilding("hq", 0, 30, 30, other)!;
        var earthOre = sim.SandboxSpawnNode("ore", 40, 31)!;

        sim.Run(20 * Simulation.TicksPerSecond,
            Command.SetRally(0, hq.Id, earthOre.Position), Command.Train(0, hq.Id, sim.Content.Units.IndexOf("worker")));

        var trained = sim.Entities.Single(e => e.Kind == EntityKind.Unit);
        Assert.Equal(other, trained.Theatre);
        Assert.NotEqual(OrderKind.Gather, trained.Order);
        Assert.Equal(600, earthOre.Amount);
    }

    [Fact]
    public void Climate_disasters_hit_the_earth_only()
    {
        var (sim, other) = TwoTheatres();
        var earthFarm = sim.SandboxSpawnBuilding("farm", 1, 30, 30)!;
        var otherFarm = sim.SandboxSpawnBuilding("farm", 0, 30, 30, other)!;
        var def = sim.Content.Disasters["thaw"];
        // One zone over both farms: same tiles, different maps.
        sim.Announce(def, [new DisasterZone(1, earthFarm.Position, def.RadiusTiles), new DisasterZone(0, otherFarm.Position, def.RadiusTiles)]);

        var events = sim.RunCollect(sim.Content.DisasterRules.WarningTicks + def.DurationTicks + 2);

        Assert.Contains(events, e => e.Type == SimEventType.DisasterDamaged);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.DisasterDamaged && e.Theatre != Simulation.Ground);
        Assert.True(earthFarm.Hp < sim.BuildingDef(earthFarm).Hp);
        Assert.Equal(sim.BuildingDef(otherFarm).Hp, otherFarm.Hp);
    }

    [Fact]
    public void A_match_on_two_theatres_is_deterministic_and_each_battle_stays_on_its_map()
    {
        ulong Play()
        {
            var (sim, other) = TwoTheatres();
            var cmds = new List<Command>();
            foreach (int theatre in new[] { Simulation.Ground, other })
                for (int p = 0; p < 2; p++)
                {
                    var ids = new List<int>();
                    int corner = p == 0 ? 14 : 50;
                    for (int i = 0; i < 12; i++)
                        ids.Add(sim.SandboxSpawnUnit(i % 3 == 0 ? "tank" : "infantry", p, At(corner + i % 4 + theatre, corner + i / 4), theatre).Id);
                    cmds.Add(Command.AttackMove(p, ids.ToArray(), At(32, 32)));
                }
            sim.Step(cmds);
            var theatreOf = sim.Entities.ToDictionary(e => e.Id, e => e.Theatre);
            int attacks = 0;
            for (int t = 0; t < 40 * Simulation.TicksPerSecond; t++)
            {
                sim.Step([]);
                foreach (var ev in sim.Events.Where(ev => ev.Type == SimEventType.Attack))
                {
                    attacks++;
                    Assert.Equal(theatreOf[ev.A], theatreOf[ev.B]);
                }
            }
            Assert.True(attacks > 50, $"both battles take place ({attacks} shots)");
            Assert.Contains(sim.Entities, e => e.Kind == EntityKind.Unit && e.Theatre == other);
            return sim.ComputeHash();
        }

        Assert.Equal(Play(), Play());
    }
}
