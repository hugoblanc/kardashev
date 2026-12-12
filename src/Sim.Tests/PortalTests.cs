using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The Portals of the galaxy (lot 6d of plan-technique-age4.md; design-age4-galactique.md, section 5.3; decision 111): a far
/// order (move, attack-move, attack, patrol, rally point) goes through the player's Portals by itself when that is shorter,
/// not otherwise; the pair is chosen once per order, ties to the lowest Ids; a unit in transit is out of the world, unseen
/// and unhit; a Portal that falls during a transit sends it out of the other end standing, or where it went in; one Portal
/// alone is no network, an enemy's Portals never serve, six at most. Played in a long clear lane of the real galaxy.
/// </summary>
public class PortalTests
{
    private const int LaneLength = 100, LaneHeight = 12;

    private sealed record Lane(Simulation Sim, int Galaxy, int X, int Y)
    {
        /// <summary>A point of the lane, from its top-left corner.</summary>
        public FixVec2 At(int dx, int dy) => FixVec2.TileCenter(X + dx, Y + dy);

        public Entity Portal(int dx, int owner = 0) =>
            Sim.SandboxSpawnBuilding(GameContent.PortalKey, owner, X + dx, Y, Galaxy) ?? throw new System.InvalidOperationException("portal site taken");

        public Entity Ship(string key, int dx, int dy, int owner = 0) => Sim.SandboxSpawnUnit(key, owner, At(dx, dy), Galaxy);
    }

    /// <summary>
    /// A sandbox on the real galaxy, and the top-left corner of a free lane out of every nebula and far from every
    /// Citadel's guns, where the west end and the east end are a long walk apart.
    /// </summary>
    private static Lane NewLane()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int galaxy = sim.SandboxAddGalaxy(replicators: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompleteGreatBeam(p);
        var t = sim.Theatres[galaxy];
        var map = t.Map;
        int reach = GameContent.CitadelRange + 12;
        bool Clear(int x0, int y0)
        {
            foreach (var z in t.StartZones)
                if (x0 < z.AnchorX + reach && z.AnchorX - reach < x0 + LaneLength && y0 < z.AnchorY + reach && z.AnchorY - reach < y0 + LaneHeight) return false;
            for (int y = y0; y < y0 + LaneHeight; y++)
                for (int x = x0; x < x0 + LaneLength; x++)
                    if (!map.InBounds(x, y) || map.IsSlow(x, y) || !map.CanPlace(x, y, 1)) return false;
            return true;
        }
        for (int y0 = 4; y0 < map.Height - LaneHeight; y0 += 2)
            for (int x0 = 4; x0 < map.Width - LaneLength; x0 += 2)
                if (Clear(x0, y0)) return new Lane(sim, galaxy, x0, y0);
        throw new System.InvalidOperationException("No free lane in the galaxy.");
    }

    private static bool InWorld(Simulation sim, Entity u) => sim.Entities.Contains(u);

    /// <summary>Steps until the unit is idle (or the time is up); returns the ticks it took.</summary>
    private static int RunUntilIdle(Simulation sim, Entity u, int max)
    {
        int start = sim.Tick;
        while (sim.Tick - start < max && !(InWorld(sim, u) && u.Order == OrderKind.Idle && u.OrderQueue.Count == 0)) sim.Step([]);
        return sim.Tick - start;
    }

    [Fact]
    public void A_far_move_goes_through_the_portals_and_arrives_sooner()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var ship = lane.Ship(GameContent.WorldShipKey, 3, 7);
        var goal = lane.At(LaneLength - 4, 8);

        sim.Step([Command.Move(0, [ship.Id], goal)]);
        Assert.Equal((west.Id, east.Id), (ship.PortalEntry, ship.PortalExit));
        var route = sim.RouteOf(ship);
        Assert.NotNull(route);

        bool seenInTransit = false;
        int start = sim.Tick, ticks = 0;
        while (ticks < Seconds(60) && !(InWorld(sim, ship) && ship.Order == OrderKind.Idle))
        {
            sim.Step([]);
            ticks++;
            if (!InWorld(sim, ship))
            {
                seenInTransit = true;
                Assert.Contains(ship, sim.InTransit);
                Assert.Null(sim.Get(ship.Id));
            }
        }
        Assert.True(seenInTransit, "the ship went into the network");
        Assert.True(FixVec2.Distance(ship.Position, goal) < Fix.FromInt(2), $"arrived at {ship.Position}, goal {goal}");
        // Straight, a Vaisseau-monde (2 tiles a second) would need about 30 s for these 60 tiles.
        var straight = FixVec2.Distance(lane.At(3, 7), goal) / sim.UnitDef(ship).Speed;
        Assert.True(Fix.FromInt(ticks) < straight * Fix.Ratio(1, 2), $"{ticks} ticks through the portals, {straight} straight");
        Assert.True(ticks >= sim.TransitTicks, "the transit takes its time");
        Assert.Equal(0, ship.PortalEntry);
    }

    [Fact]
    public void A_short_move_goes_straight()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        lane.Portal(2);
        lane.Portal(LaneLength - 6);
        var ship = lane.Ship(GameContent.SentinelKey, 10, 7);
        sim.Step([Command.Move(0, [ship.Id], lane.At(20, 8))]);
        Assert.Equal(0, ship.PortalEntry);
        RunUntilIdle(sim, ship, Seconds(20));
        Assert.Empty(sim.InTransit);
    }

    [Fact]
    public void One_portal_alone_is_no_network_and_an_enemy_one_never_serves()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        lane.Portal(2);
        var mine = lane.Ship(GameContent.WorldShipKey, 3, 7);
        lane.Portal(LaneLength - 6, owner: 1);
        sim.Step([Command.Move(0, [mine.Id], lane.At(LaneLength - 4, 8))]);
        Assert.Equal(0, mine.PortalEntry);

        // Player 1 has one Portal at each end, player 0 none: player 0 never goes through them.
        lane.Portal(LaneLength / 2 - 1, owner: 1);
        var theirs = lane.Portal(8, owner: 1);
        Assert.NotNull(theirs);
        sim.Step([Command.Move(0, [mine.Id], lane.At(LaneLength - 4, 9))]);
        Assert.Equal(0, mine.PortalEntry);
    }

    [Fact]
    public void A_tie_goes_to_the_lowest_ids()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        // Two entries at the same distance on either side of the start, one exit near the goal.
        var left = lane.Portal(10);
        var right = lane.Portal(20);
        var exit = lane.Portal(LaneLength - 6);
        var from = (left.Position + right.Position) / 2;
        var goal = exit.Position + new FixVec2(Fix.Zero, Fix.FromInt(4));
        var route = sim.ChooseRoute(0, lane.Galaxy, from, goal, Fix.Cents(10));
        Assert.Equal((left.Id, exit.Id), (route!.Value.Entry.Id, route.Value.Exit.Id));
    }

    [Fact]
    public void The_pair_is_chosen_once_for_the_whole_group()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        lane.Portal(LaneLength / 2);
        var east = lane.Portal(LaneLength - 6);
        var fleet = Enumerable.Range(0, 12).Select(i => lane.Ship(GameContent.SentinelKey, 2 + i % 4 * 2, 6 + i / 4 * 2)).ToList();
        sim.Step([Command.AttackMove(0, fleet.Select(u => u.Id).ToArray(), lane.At(LaneLength - 4, 8))]);
        Assert.All(fleet, u => Assert.Equal((west.Id, east.Id), (u.PortalEntry, u.PortalExit)));
        for (int t = 0; t < Seconds(40) && fleet.Any(u => !InWorld(sim, u) || u.Order != OrderKind.Idle); t++) sim.Step([]);
        Assert.All(fleet, u => Assert.True(InWorld(sim, u) && u.Position.X > east.Position.X - Fix.FromInt(8), $"{u.Id} at {u.Position}"));
    }

    [Fact]
    public void An_attack_on_a_far_target_goes_through_the_portals()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var target = sim.SandboxSpawnBuilding(GameContent.GalacticHabitatKey, 1, lane.X + LaneLength - 5, lane.Y + 7, lane.Galaxy)!;
        var raider = lane.Ship(GameContent.SentinelKey, 3, 7);
        sim.Step([Command.Interact(0, [raider.Id], target.Id)]);
        Assert.Equal((west.Id, east.Id), (raider.PortalEntry, raider.PortalExit));
        Assert.Equal(OrderKind.Attack, raider.Order);

        int hp = target.Hp;
        for (int t = 0; t < Seconds(25) && target.Hp == hp; t++) sim.Step([]);
        Assert.True(target.Hp < hp, "the raider came through and hit its target");
    }

    [Fact]
    public void Each_leg_of_a_far_patrol_goes_through_the_portals()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var patrol = lane.Ship(GameContent.SentinelKey, 5, 7);
        sim.Step([Command.Patrol(0, [patrol.Id], lane.At(LaneLength - 10, 8))]);
        Assert.Equal((west.Id, east.Id), (patrol.PortalEntry, patrol.PortalExit));
        // At the far end it turns, and its way back goes through the Portals the other way.
        bool back = false;
        for (int t = 0; t < Seconds(30) && !back; t++)
        {
            sim.Step([]);
            back = InWorld(sim, patrol) && patrol.PortalEntry == east.Id && patrol.PortalExit == west.Id;
        }
        Assert.True(back, "the patrol's way back goes through the Portals");
    }

    [Fact]
    public void A_far_rally_point_goes_through_the_portals()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var yard = sim.SandboxSpawnBuilding(GameContent.GalacticYardKey, 0, lane.X + 8, lane.Y + 6, lane.Galaxy)!;
        sim.SandboxGive(0, new Cost(0, 0, 0, Flux: 1000, ExoticMatter: 1000));
        var sentinel = sim.Content.Units[GameContent.SentinelKey];
        sim.Step([Command.SetRally(0, yard.Id, lane.At(LaneLength - 4, 9)), Command.Train(0, yard.Id, sentinel.Index)]);
        Entity? trained = null;
        for (int t = 0; t < sentinel.TrainTicks + Seconds(5) && trained == null; t++)
        {
            sim.Step([]);
            trained = sim.Entities.FirstOrDefault(e => e.Owner == 0 && e.Kind == EntityKind.Unit && e.DefIndex == sentinel.Index);
        }
        Assert.NotNull(trained);
        Assert.Equal((west.Id, east.Id), (trained!.PortalEntry, trained.PortalExit));
        RunUntilIdle(sim, trained, Seconds(40));
        Assert.True(FixVec2.Distance(trained.Position, lane.At(LaneLength - 4, 9)) < Fix.FromInt(2), $"at {trained.Position}");
    }

    [Fact]
    public void A_unit_in_transit_is_unseen_and_unhit()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        lane.Portal(LaneLength - 6);
        var ship = lane.Ship(GameContent.SentinelKey, 3, 5);
        sim.Step([Command.Move(0, [ship.Id], lane.At(LaneLength - 4, 8))]);
        for (int t = 0; t < Seconds(10) && InWorld(sim, ship); t++) sim.Step([]);
        Assert.False(InWorld(sim, ship));
        // Enemies right at the entry: nothing to shoot at, and the population still counts the ship.
        var hunters = Enumerable.Range(0, 4).Select(i => lane.Ship(GameContent.SentinelKey, 2 + i, 4, owner: 1)).ToList();
        int hp = ship.Hp;
        for (int t = 0; t < sim.TransitTicks / 2; t++)
        {
            sim.Step([]);
            Assert.All(hunters, h => Assert.NotEqual(ship.Id, h.TargetId));
        }
        Assert.Equal(hp, ship.Hp);
        Assert.Equal(sim.UnitDef(ship).Pop, sim.Players[0].Economies[lane.Galaxy].PopUsed);
        Assert.False(InWorld(sim, ship));
        Assert.NotNull(west);
    }

    /// <summary>Sends a ship into the network and steps until it is in transit.</summary>
    private static Entity IntoTransit(Lane lane)
    {
        var ship = lane.Ship(GameContent.SentinelKey, 3, 5);
        lane.Sim.Step([Command.Move(0, [ship.Id], lane.At(LaneLength - 4, 8))]);
        for (int t = 0; t < Seconds(10) && InWorld(lane.Sim, ship); t++) lane.Sim.Step([]);
        Assert.False(InWorld(lane.Sim, ship));
        return ship;
    }

    [Fact]
    public void An_order_given_in_transit_is_obeyed_once_out_of_the_planned_exit()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var ship = IntoTransit(lane);
        // Called back west while inside: it still comes out east, then walks back.
        var back = lane.At(LaneLength - 20, 6);
        var then = lane.At(LaneLength - 26, 6);
        sim.Step([Command.Move(0, [ship.Id], back), Command.Move(0, [ship.Id], then).AsQueued()]);
        Assert.Equal(2, ship.OrderQueue.Count);
        Assert.Equal(OrderKind.Idle, ship.Order);
        for (int t = 0; t < sim.TransitTicks && !InWorld(sim, ship); t++) sim.Step([]);
        Assert.True(FixVec2.Distance(ship.Position, east.Position) < Fix.FromInt(5), $"out at {ship.Position}, exit {east.Position}");
        Assert.Equal(OrderKind.Move, ship.Order);
        Assert.Equal(back, ship.TargetPos);
        RunUntilIdle(sim, ship, Seconds(40));
        Assert.True(FixVec2.Distance(ship.Position, then) < Fix.FromInt(2), $"at {ship.Position}, last order {then}");
    }

    [Fact]
    public void A_stop_given_in_transit_leaves_the_unit_idle_at_the_exit()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var ship = IntoTransit(lane);
        sim.Step([Command.Stop(0, [ship.Id])]);
        for (int t = 0; t < sim.TransitTicks && !InWorld(sim, ship); t++) sim.Step([]);
        Assert.True(InWorld(sim, ship));
        Assert.Equal(OrderKind.Idle, ship.Order);
        Assert.Empty(ship.OrderQueue);
        var at = ship.Position;
        for (int t = 0; t < Seconds(3); t++) sim.Step([]);
        Assert.Equal(at, ship.Position);
        Assert.True(FixVec2.Distance(at, east.Position) < Fix.FromInt(5));
    }

    [Fact]
    public void An_exit_destroyed_during_the_transit_sends_the_unit_out_of_the_entry()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var ship = IntoTransit(lane);
        sim.Step([Command.Delete(0, [east.Id])]);
        for (int t = 0; t < sim.TransitTicks && !InWorld(sim, ship); t++) sim.Step([]);
        Assert.True(InWorld(sim, ship));
        Assert.True(FixVec2.Distance(ship.Position, west.Position) < Fix.FromInt(5), $"out at {ship.Position}, entry at {west.Position}");
        // It goes on its way, straight now: no network is left.
        Assert.Equal(OrderKind.Move, ship.Order);
        Assert.Equal(0, ship.PortalEntry);
    }

    [Fact]
    public void Both_portals_destroyed_during_the_transit_send_the_unit_out_where_it_went_in()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var east = lane.Portal(LaneLength - 6);
        var ship = IntoTransit(lane);
        var wentIn = ship.Position;
        sim.Step([Command.Delete(0, [east.Id, west.Id])]);
        for (int t = 0; t < sim.TransitTicks && !InWorld(sim, ship); t++) sim.Step([]);
        Assert.True(InWorld(sim, ship) && ship.Alive);
        Assert.True(FixVec2.Distance(ship.Position, wentIn) < Fix.FromInt(2), $"out at {ship.Position}, went in at {wentIn}");
    }

    [Fact]
    public void An_entry_destroyed_on_the_way_sends_the_group_another_way()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var west = lane.Portal(2);
        var middle = lane.Portal(14);
        var east = lane.Portal(LaneLength - 6);
        var ship = lane.Ship(GameContent.WorldShipKey, 6, 9);
        sim.Step([Command.Move(0, [ship.Id], lane.At(LaneLength - 4, 8))]);
        int entry = ship.PortalEntry;
        Assert.Contains(entry, new[] { west.Id, middle.Id });
        sim.Step([Command.Delete(0, [entry])]);
        sim.Step([]);
        Assert.NotEqual(entry, ship.PortalEntry);
        Assert.Equal(east.Id, ship.PortalExit);
    }

    [Fact]
    public void Six_portals_at_most()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        var def = sim.Content.Buildings[GameContent.PortalKey];
        for (int i = 0; i < 6; i++) lane.Portal(2 + i * 6);
        Assert.NotNull(sim.BuildLimitBlocker(0, def));
        Assert.Null(sim.BuildLimitBlocker(1, def));
        Assert.Equal(6, def.MaxPerPlayer);
        Assert.Equal(GameContent.GalaxyTheatre, def.Theatre);
        Assert.True(def.Cost.ExoticMatter > 0, "a Portal costs Exotic matter, like all the war");
    }

    /// <summary>A real galaxy match, with a ship in transit at the snapshot: it comes back the same, bit for bit.</summary>
    [Fact]
    public void A_unit_in_transit_survives_a_snapshot()
    {
        var setup = new MatchSetup { Seed = 5, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key };
        var content = GameContent.CreateDefault();
        var sim = Simulation.Create(setup, content);
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        var citadel = sim.Entities.First(e => e.Owner == 0 && e.Theatre == galaxy && e.Kind == EntityKind.Building);
        var portal = content.Buildings[GameContent.PortalKey].Index;
        // One Portal on each side of the Citadel, at least 20 tiles out: some 40 tiles apart.
        var sites = new List<Entity>();
        foreach (int side in new[] { 1, -1 })
            for (int d = 20; d < 70; d += 2)
                if (sim.CanPlaceBuilding(galaxy, portal, citadel.TileX + side * d, citadel.TileY))
                {
                    sites.Add(sim.SpawnBuilding(portal, 0, citadel.TileX + side * d, citadel.TileY, complete: true, galaxy));
                    break;
                }
        var ship = sim.SpawnUnit(content.Units.IndexOf(GameContent.WorldShipKey), 0, sites[0].Position + new FixVec2(Fix.Zero, Fix.FromInt(3)), galaxy);
        var goal = sites[1].Position + (sites[1].Position - sites[0].Position).Normalized() * Fix.FromInt(4);
        sim.Step([Command.Move(0, [ship.Id], goal)]);
        Assert.NotEqual(0, ship.PortalEntry);
        for (int t = 0; t < Seconds(10) && sim.InTransit.Count == 0; t++) sim.Step([]);
        Assert.Single(sim.InTransit);

        var loaded = Simulation.Create(setup, content);
        loaded.LoadState(sim.SaveState());
        Assert.Empty(StateComparer.Differences(sim, loaded));
        Assert.Equal(sim.ComputeHash(), loaded.ComputeHash());
        for (int t = 0; t < sim.TransitTicks + Seconds(2); t++)
        {
            sim.Step([]);
            loaded.Step([]);
            Assert.Equal(sim.ComputeHash(), loaded.ComputeHash());
        }
        Assert.Empty(sim.InTransit);
        Assert.Contains(sim.Entities, e => e.Id == ship.Id);
    }

    /// <summary>
    /// A crafted save: a unit in transit with no owner is refused at loading; a building marked in transit stays where it
    /// stands, only units go into a Portal.
    /// </summary>
    [Fact]
    public void A_save_with_a_broken_transit_is_refused_or_harmless()
    {
        var setup = new MatchSetup { Seed = 5, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key };
        var content = GameContent.CreateDefault();
        var sim = Simulation.Create(setup, content);
        var building = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Building);
        building.TransitTicks = 10;
        var loaded = Simulation.Create(setup, content);
        loaded.LoadState(sim.SaveState());
        loaded.Step([]);
        Assert.Contains(loaded.Entities, e => e.Id == building.Id);
        Assert.Empty(loaded.InTransit);
        building.TransitTicks = 0;

        var ship = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Unit);
        ship.TransitTicks = 10;

        var inTransit = (List<Entity>)typeof(Simulation).GetField("_inTransit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(sim)!;
        var entities = (List<Entity>)typeof(Simulation).GetField("_entities", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(sim)!;
        entities.Remove(ship);
        inTransit.Add(ship);
        Simulation.Create(setup, content).LoadState(sim.SaveState());
        ship.Owner = -1;
        Assert.Throws<System.IO.InvalidDataException>(() => Simulation.Create(setup, content).LoadState(sim.SaveState()));
    }

    [Fact]
    public void A_transit_changes_the_hash_and_the_same_orders_give_the_same_state()
    {
        Simulation Play()
        {
            var lane = NewLane();
            lane.Portal(2);
            lane.Portal(LaneLength - 6);
            var ship = lane.Ship(GameContent.SentinelKey, 3, 5);
            lane.Sim.Step([Command.Move(0, [ship.Id], lane.At(LaneLength - 4, 8))]);
            for (int t = 0; t < Seconds(10) && lane.Sim.InTransit.Count == 0; t++) lane.Sim.Step([]);
            return lane.Sim;
        }
        var a = Play();
        var b = Play();
        Assert.Single(a.InTransit);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        b.InTransit[0].TransitTicks--;
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
    }

    [Fact]
    public void A_defeated_player_loses_what_is_in_transit()
    {
        var lane = NewLane();
        var sim = lane.Sim;
        lane.Portal(2);
        lane.Portal(LaneLength - 6);
        IntoTransit(lane);
        sim.Step([Command.Resign(0)]);
        Assert.Empty(sim.InTransit);
    }
}
