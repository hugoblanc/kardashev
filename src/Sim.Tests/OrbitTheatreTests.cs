using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The orbit map of age 2 in the simulation (plan-technique-age2.md, lot 3), opened through the sandbox
/// until the Planetary project opens it in a match (lot 4).
/// </summary>
public class OrbitTheatreTests
{
    private const int Second = Simulation.TicksPerSecond;
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    private static (Simulation Sim, int Orbit) Orbit(int cargos = 2)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) p.Refund(SystemsTestUtil.Each(2000));
        return (sim, sim.SandboxAddOrbit(cargos));
    }

    private static Entity Dock(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);

    [Fact]
    public void The_orbit_map_is_the_mirror_image_of_itself_across_the_earth_moon_axis()
    {
        var layout = OrbitMapGenerator.Generate();
        var map = layout.Map;
        Assert.Equal((OrbitMapGenerator.Width, OrbitMapGenerator.Height), (map.Width, map.Height));
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                Assert.Equal(map.GetTerrain(x, y), map.GetTerrain(x, map.Height - 1 - y));

        var nodes = layout.Nodes.Select(n => (n.NodeKey, n.X, n.Y)).ToHashSet();
        Assert.Equal(layout.Nodes.Count, nodes.Count);
        Assert.All(layout.Nodes, n => Assert.Contains((n.NodeKey, n.X, map.Height - 1 - n.Y), nodes));
        Assert.All(layout.Nodes, n => Assert.Equal(Terrain.Grass, map.GetTerrain(n.X, n.Y)));

        var sites = layout.Sites.Select(s => (s.Kind, s.TileX, s.TileY, s.Size)).ToHashSet();
        Assert.All(layout.Sites, s => Assert.Contains((s.Kind, s.TileX, OrbitMapGenerator.MirrorY(s.TileY, s.Size), s.Size), sites));
        Assert.Equal(8, layout.Sites.Count(s => s.Kind == SiteKind.Geostationary));
        Assert.Single(layout.Sites, s => s.Kind == SiteKind.LagrangeCentre);
        Assert.Equal(new[] { 0, 1 }, layout.Sites.Where(s => s.Kind == SiteKind.LagrangePetal).Select(s => s.Seat).Order().ToArray());

        Assert.Equal(2, layout.StartZones.Count);
        var (north, south) = (layout.StartZones[0], layout.StartZones[1]);
        Assert.Equal(north.Area with { Y = OrbitMapGenerator.MirrorY(north.Area.Y, north.Area.Height) }, south.Area);
        Assert.Equal((north.AnchorX, OrbitMapGenerator.MirrorY(north.AnchorY, OrbitMapGenerator.DockSize)), (south.AnchorX, south.AnchorY));
    }

    [Fact]
    public void Globe_and_moon_block_the_axis_and_every_slot_and_start_is_open_space()
    {
        var layout = OrbitMapGenerator.Generate();
        var map = layout.Map;
        int axis = OrbitMapGenerator.AxisY;
        Assert.Equal(Terrain.Rock, map.GetTerrain(OrbitMapGenerator.EarthX, axis));
        Assert.Equal(Terrain.Rock, map.GetTerrain(OrbitMapGenerator.MoonX, axis));
        Assert.Equal(Terrain.Grass, map.GetTerrain(OrbitMapGenerator.L1X - 6, axis));

        // Sites and starts are free, inside the right ring, and never in a start zone.
        Assert.All(layout.Sites, s => Assert.True(map.CanPlace(s.TileX, s.TileY, s.Size), $"{s.Kind} at {s.TileX},{s.TileY} is blocked"));
        Assert.All(layout.Sites, s => Assert.DoesNotContain(layout.StartZones, z => z.Area.Overlaps(s.TileX, s.TileY, s.Size)));
        Assert.All(layout.Sites.Where(s => s.Kind == SiteKind.Geostationary), s =>
        {
            int d = DistanceToEarth(s.TileX, s.TileY, s.Size);
            Assert.InRange(d, OrbitMapGenerator.GeostationaryRadius - 2, OrbitMapGenerator.GeostationaryRadius + 2);
        });
        Assert.All(layout.StartZones, z =>
        {
            Assert.True(map.CanPlace(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize));
            Assert.True(z.Area.Overlaps(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize));
            int d = DistanceToEarth(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize);
            Assert.InRange(d, OrbitMapGenerator.EarthRadius + 4, OrbitMapGenerator.MediumOrbitRadius - 4);
        });
        Assert.False(layout.StartZones[0].Area.Overlaps(layout.StartZones[1].Area.X, layout.StartZones[1].Area.Y, layout.StartZones[1].Area.Width));

        // All open space is one piece: every node and slot can be reached from either dock.
        var reached = Flood(map, layout.StartZones[0].AnchorX - 1, layout.StartZones[0].AnchorY);
        Assert.All(layout.Nodes, n => Assert.True(reached.Contains((n.X + 1, n.Y)) || reached.Contains((n.X - 1, n.Y)), $"{n.NodeKey} at {n.X},{n.Y}"));
        Assert.Contains((layout.StartZones[1].AnchorX - 1, layout.StartZones[1].AnchorY), reached);
    }

    /// <summary>Distance in whole tiles from the globe's centre to the centre of a footprint.</summary>
    private static int DistanceToEarth(int x, int y, int size)
    {
        var centre = new FixVec2(Fix.FromInt(x) + Fix.Ratio(size, 2), Fix.FromInt(y) + Fix.Ratio(size, 2));
        return FixVec2.Distance(centre, new FixVec2(Fix.FromInt(OrbitMapGenerator.EarthX), Fix.FromInt(OrbitMapGenerator.AxisY))).ToIntRound();
    }

    private static HashSet<(int, int)> Flood(Map map, int x, int y)
    {
        var seen = new HashSet<(int, int)> { (x, y) };
        var todo = new Queue<(int X, int Y)>([(x, y)]);
        while (todo.Count > 0)
        {
            var (cx, cy) = todo.Dequeue();
            foreach (var (nx, ny) in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) })
                if (map.IsWalkable(nx, ny) && seen.Add((nx, ny))) todo.Enqueue((nx, ny));
        }
        return seen;
    }

    [Fact]
    public void The_sandbox_opens_the_orbit_with_a_dock_and_two_cargos_per_player_and_the_dock_is_home()
    {
        var (sim, orbit) = Orbit();
        var theatre = sim.Theatres[orbit];
        Assert.Equal(GameContent.OrbitTheatre, theatre.Def.Key);
        Assert.Equal(orbit, sim.TheatreIndex(GameContent.OrbitTheatre));
        Assert.Equal(Simulation.Ground, sim.TheatreIndex(GameContent.GroundTheatre));
        Assert.Equal(theatre.Def.PathSearchBudget, theatre.Pathfinder.MaxExpandedNodes);

        for (int p = 0; p < 2; p++)
        {
            var dock = Dock(sim, p);
            var zone = theatre.StartZones[p];
            Assert.Equal(orbit, dock.Theatre);
            Assert.Equal((zone.AnchorX, zone.AnchorY), (dock.TileX, dock.TileY));
            Assert.True(dock.IsComplete);
            var cargos = sim.UnitsOf(p, "cargo");
            Assert.Equal(2, cargos.Count);
            Assert.All(cargos, c => Assert.Equal(orbit, c.Theatre));
            Assert.All(cargos, c => Assert.True(FixVec2.Distance(c.Position, dock.Position) < Fix.FromInt(6)));
            // Home is the Dock in orbit, the Centre de gouvernement on the Earth (what the HUD reads).
            Assert.Equal(dock.Position, theatre.Homes[p]);
            Assert.Equal(sim.Hq(p).Position, sim.Players[p].Home);
        }
        Assert.Equal((Dock(sim, 0).TileX, OrbitMapGenerator.MirrorY(Dock(sim, 0).TileY, OrbitMapGenerator.DockSize)), (Dock(sim, 1).TileX, Dock(sim, 1).TileY));
        Assert.Throws<System.InvalidOperationException>(() => sim.SandboxAddOrbit());
    }

    [Fact]
    public void An_age_1_match_never_has_the_orbit_and_the_sandbox_opens_one_start_per_player()
    {
        Assert.Equal(-1, Simulation.Create(new MatchSetup { Seed = 4 }).TheatreIndex(GameContent.OrbitTheatre));
        Assert.Throws<System.InvalidOperationException>(() => Simulation.Create(new MatchSetup()).SandboxAddOrbit());
        var three = Simulation.CreateSandbox(3, 64);
        int orbit = three.SandboxAddOrbit();
        Assert.Equal(3, three.Theatres[orbit].StartZones.Count);
        Assert.All(three.Players, p => Assert.True(p.InTheatre(orbit)));
    }

    [Fact]
    public void A_cargo_gathers_an_asteroid_and_unloads_at_its_dock()
    {
        var (sim, orbit) = Orbit(cargos: 1);
        var dock = Dock(sim, 0);
        var cargo = sim.UnitsOf(0, "cargo").Single();
        var asteroid = sim.NearestNode(dock, "asteroid");
        Assert.Equal(orbit, asteroid.Theatre);
        var before = sim.Players[0].AdvancedMaterials;
        int capacity = sim.UnitDef(cargo).CarryCapacity;

        sim.Step([Command.Interact(0, [cargo.Id], asteroid.Id)]);
        bool unloadedAtDock = false;
        for (int t = 0; t < 120 * Second && sim.Players[0].AdvancedMaterials < before + Fix.FromInt(capacity); t++)
        {
            if (cargo.Order == OrderKind.ReturnCargo) unloadedAtDock = cargo.TargetId == dock.Id;
            sim.Step([]);
            Assert.Equal(orbit, cargo.Theatre);
            Assert.Equal(Terrain.Grass, sim.MapOf(cargo).GetTerrain(cargo.Position.TileX, cargo.Position.TileY));
        }

        Assert.True(sim.Players[0].AdvancedMaterials >= before + Fix.FromInt(capacity), "a full load of Advanced materials reached the stock");
        Assert.True(unloadedAtDock, "the load went to the Dock, the only drop-off of the orbit");
        Assert.True(asteroid.Amount < sim.NodeDef(asteroid).Amount);
    }

    [Fact]
    public void A_frigate_goes_around_the_globe_without_crossing_it()
    {
        var (sim, orbit) = Orbit(cargos: 0);
        var map = sim.Theatres[orbit].Map;
        int x = OrbitMapGenerator.EarthX, axis = OrbitMapGenerator.AxisY;
        var frigate = sim.SandboxSpawnUnit("frigate", 0, At(x, axis - 26), orbit);
        var goal = At(x, axis + 25);

        sim.Step([Command.Move(0, [frigate.Id], goal)]);
        int ticks = 0;
        for (; ticks < 90 * Second && frigate.Position != goal; ticks++)
        {
            sim.Step([]);
            Assert.Equal(Terrain.Grass, map.GetTerrain(frigate.Position.TileX, frigate.Position.TileY));
        }

        Assert.Equal(goal, frigate.Position);
        // Straight across would be 51 tiles; around the globe is about 1.5 times that.
        var speed = sim.UnitDef(frigate).Speed;
        Assert.True(Fix.FromInt(ticks) * speed > Fix.FromInt(70), "the frigate went around, not through");
    }

    [Theory]
    [InlineData(70, 73, 70, 126)]    // dock side to dock side, behind the globe
    [InlineData(15, 100, 130, 100)]  // west of the globe to the east, along the axis
    [InlineData(130, 100, 15, 100)]
    [InlineData(70, 69, 200, 100)]   // dock to the far side of the Moon
    [InlineData(3, 3, 210, 95)]      // the worst pair of a sweep over the whole map
    public void Ship_paths_around_the_globe_and_the_moon_reach_their_goal_within_the_budget(int sx, int sy, int gx, int gy)
    {
        var (map, pathfinder) = OrbitPathfinder();

        var path = pathfinder.FindPath(sx, sy, gx, gy);

        Assert.Equal((gx, gy), path[^1]);
        Assert.All(path, t => Assert.Equal(Terrain.Grass, map.GetTerrain(t.X, t.Y)));
        Assert.True(pathfinder.Expanded * 3 / 2 < pathfinder.MaxExpandedNodes, $"{pathfinder.Expanded} nodes expanded: keep a margin under the budget of {pathfinder.MaxExpandedNodes}");
    }

    private static (Map Map, Pathfinder Pathfinder) OrbitPathfinder()
    {
        var map = OrbitMapGenerator.Generate().Map;
        var def = new GameContent().Theatres[GameContent.OrbitTheatre];
        return (map, new Pathfinder(map, def.PathSearchBudget, def.BlockedGoalRings));
    }

    /// <summary>
    /// A click in the middle of the globe or the Moon aims at their edge: with the Earth's 8 rings, no free tile
    /// was found, and every ship of the order searched the whole budget (constat de la revue adverse).
    /// </summary>
    [Theory]
    [InlineData(OrbitMapGenerator.EarthX, OrbitMapGenerator.AxisY)]
    [InlineData(OrbitMapGenerator.MoonX, OrbitMapGenerator.AxisY)]
    public void A_goal_inside_the_globe_or_the_moon_leads_to_its_edge_at_little_cost(int gx, int gy)
    {
        var (map, pathfinder) = OrbitPathfinder();

        var path = pathfinder.FindPath(70, 60, gx, gy);

        var (ex, ey) = path[^1];
        Assert.Equal(Terrain.Grass, map.GetTerrain(ex, ey));
        bool besideRock = false;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                besideRock |= map.GetTerrain(ex + dx, ey + dy) == Terrain.Rock;
        Assert.True(besideRock, $"the path ends at {ex},{ey}, not on the edge");
        Assert.True(pathfinder.Expanded < 8000, $"{pathfinder.Expanded} nodes expanded");
    }

    /// <summary>
    /// The sweep behind the orbit's budget, kept to run again when the map changes (remove Skip): every pair of a
    /// grid over the map, free goals and goals inside the globe or the Moon alike.
    /// </summary>
    [Fact(Skip = "Measurement, about a minute: run by hand when the orbit map changes")]
    public void Sweep_measures_the_worst_path_search_of_the_orbit()
    {
        var (map, _) = OrbitPathfinder();
        long worst = 0;
        string at = "";
        for (int sx = 3; sx < map.Width; sx += 9)
            for (int sy = 3; sy < map.Height; sy += 9)
                for (int gx = 3; gx < map.Width; gx += 23)
                    for (int gy = 3; gy < map.Height; gy += 23)
                    {
                        if (!map.IsWalkable(sx, sy)) continue;
                        var (_, pathfinder) = OrbitPathfinder();
                        pathfinder.FindPath(sx, sy, gx, gy);
                        if (pathfinder.Expanded > worst) { worst = pathfinder.Expanded; at = $"{sx},{sy} to {gx},{gy}"; }
                    }
        Assert.True(worst * 3 / 2 < OrbitPathfinder().Pathfinder.MaxExpandedNodes, $"worst {worst} nodes, {at}");
    }

    /// <summary>
    /// The worst pair of a sweep over 44 000 start and goal pairs (10 742 nodes, measured on 8 December 2026):
    /// with the Earth's budget of 8 000, the ship would stop short behind the Moon.
    /// </summary>
    [Fact]
    public void The_earth_budget_would_strand_a_ship_behind_the_moon()
    {
        var layout = OrbitMapGenerator.Generate();
        var path = new Pathfinder(layout.Map, new GameContent().Theatres[GameContent.GroundTheatre].PathSearchBudget).FindPath(3, 3, 210, 95);
        Assert.NotEqual((210, 95), path[^1]);
    }

    [Fact]
    public void A_fleet_on_attack_move_fights_the_enemy_fleet_it_meets()
    {
        var (sim, orbit) = Orbit(cargos: 0);
        int x = OrbitMapGenerator.L1X, axis = OrbitMapGenerator.AxisY;
        var ours = new List<Entity>();
        var theirs = new List<Entity>();
        for (int i = 0; i < 3; i++)
        {
            ours.Add(sim.SandboxSpawnUnit("frigate", 0, At(x - 4 + 2 * i, axis - 30), orbit));
            ours.Add(sim.SandboxSpawnUnit("fighter", 0, At(x - 4 + 2 * i, axis - 28), orbit));
            theirs.Add(sim.SandboxSpawnUnit(i == 0 ? "fighter" : "frigate", 1, At(x - 2 + 2 * i, axis + 5), orbit));
        }
        int theirHp = theirs.Sum(u => u.Hp);

        sim.Step([Command.AttackMove(0, ours.Select(u => u.Id).ToArray(), At(x, axis + 20))]);
        var attacks = new List<SimEvent>();
        for (int t = 0; t < 60 * Second; t++)
        {
            sim.Step([]);
            attacks.AddRange(sim.Events.Where(e => e.Type == SimEventType.Attack));
        }

        Assert.NotEmpty(attacks);
        Assert.True(theirs.Count(u => !u.Alive) >= 2, "the bigger fleet wins the fight");
        Assert.True(theirs.Where(u => u.Alive).Sum(u => u.Hp) < theirHp);
        Assert.True(ours.Any(u => u.Hp < sim.UnitDef(u).Hp || !u.Alive), "the enemy fleet fought back");
    }

    [Fact]
    public void Nobody_builds_in_the_start_zone_of_another_player()
    {
        var (sim, orbit) = Orbit(cargos: 0);
        var zones = sim.Theatres[orbit].StartZones;
        int dock = sim.Content.Buildings.IndexOf(GameContent.OrbitalDockKey);
        var north = zones[0].Area;
        // Player 1's cargo stands in player 0's zone and tries to build there.
        var intruder = sim.SandboxSpawnUnit("cargo", 1, At(north.X + 1, north.Y + 1), orbit);
        int inZoneX = north.X + 1, inZoneY = north.Y + 1;
        Assert.True(sim.CanPlaceBuilding(orbit, dock, inZoneX, inZoneY), "the tiles are free: only the zone forbids it");
        Assert.False(sim.CanBuildAt(1, orbit, dock, inZoneX, inZoneY));
        Assert.True(sim.CanBuildAt(0, orbit, dock, inZoneX, inZoneY));
        // A footprint that only touches the zone's last row is still refused.
        Assert.False(sim.CanBuildAt(1, orbit, dock, north.X + 4, north.Y + north.Height - 1));
        var mass = sim.Players[1].OrbitalMass;

        sim.Run(5, Command.Build(1, [intruder.Id], dock, inZoneX, inZoneY));
        Assert.Equal(2, sim.Entities.Count(e => e.Kind == EntityKind.Building && e.DefIndex == dock));
        Assert.Equal(mass, sim.Players[1].OrbitalMass);

        // Outside both zones, the same cargo builds.
        int freeX = OrbitMapGenerator.L1X - 20, freeY = north.Y;
        sim.Run(5, Command.Build(1, [intruder.Id], dock, freeX, freeY));
        var site = sim.Entities.Single(e => e.Kind == EntityKind.Building && e.DefIndex == dock && !e.IsComplete);
        Assert.Equal((orbit, 1, freeX, freeY), (site.Theatre, site.Owner, site.TileX, site.TileY));
        Assert.True(sim.Players[1].OrbitalMass < mass);
    }

    [Fact]
    public void Each_building_and_unit_belongs_to_its_own_map()
    {
        var (sim, orbit) = Orbit(cargos: 1);
        int dock = sim.Content.Buildings.IndexOf(GameContent.OrbitalDockKey);
        int barracks = sim.Content.Buildings.IndexOf("barracks");
        var cargo = sim.UnitsOf(0, "cargo").Single();
        var worker = sim.SandboxSpawnUnit("worker", 0, At(20, 20));
        Assert.True(sim.CanPlaceBuilding(Simulation.Ground, dock, 30, 30));
        Assert.False(sim.CanBuildAt(0, Simulation.Ground, dock, 30, 30));
        Assert.False(sim.CanBuildAt(0, orbit, barracks, 110, 40));
        int buildings = sim.Entities.Count(e => e.Kind == EntityKind.Building);

        sim.Run(5, Command.Build(0, [worker.Id], dock, 30, 30), Command.Build(0, [cargo.Id], barracks, 110, 40));
        Assert.Equal(buildings, sim.Entities.Count(e => e.Kind == EntityKind.Building));

        // The Dock trains the ships of the orbit; they appear beside it.
        sim.Run(31 * Second, Command.Train(0, Dock(sim, 0).Id, sim.Content.Units.IndexOf("frigate")));
        var frigate = sim.UnitsOf(0, "frigate").Single();
        Assert.Equal(orbit, frigate.Theatre);
        Assert.True(FixVec2.Distance(frigate.Position, Dock(sim, 0).Position) < Fix.FromInt(7));
    }

    [Fact]
    public void A_building_never_trains_a_unit_of_another_map()
    {
        // Content made wrong on purpose: an Earth building that lists an orbit ship.
        var content = GameContent.CreateDefault();
        content.Add(new BuildingDef { Key = "bad_yard", Name = "Chantier fautif", Cost = Cost.None, Hp = 100, Size = 2, BuildTicks = 1, Trains = ["cargo", "worker"] });
        var sim = Simulation.CreateSandbox(2, 64, content);
        sim.Players[0].Food = Fix.FromInt(500); sim.Players[0].Materials = Fix.FromInt(500);
        var yard = sim.SandboxSpawnBuilding("bad_yard", 0, 30, 30)!;

        sim.Run(Second, Command.Train(0, yard.Id, content.Units.IndexOf("cargo")), Command.Train(0, yard.Id, content.Units.IndexOf("worker")));

        Assert.Equal([content.Units.IndexOf("worker")], yard.ProductionQueue);
    }

    [Fact]
    public void Content_keeps_every_production_on_the_map_of_its_building()
    {
        var c = GameContent.CreateDefault();
        foreach (var b in c.Buildings.All)
        {
            Assert.True(c.Theatres.Contains(b.Theatre), b.Key);
            Assert.All(b.Trains, u => Assert.Equal(b.Theatre, c.Units[u].Theatre));
        }
        Assert.Equal(GameContent.OrbitTheatre, c.Theatres[GameContent.OrbitTheatre].Key);
        Assert.Equal(GameContent.OrbitalDockKey, c.Theatres[GameContent.OrbitTheatre].AnchorBuilding);
        // The Dock is not a Centre de gouvernement: losing it will not defeat a player who holds the Earth.
        Assert.False(c.Buildings[GameContent.OrbitalDockKey].IsHeadquarters);
    }

    [Fact]
    public void A_match_with_the_orbit_replays_to_the_same_hash()
    {
        static ulong Play()
        {
            var (sim, orbit) = Orbit();
            var cargos = sim.UnitsOf(0, "cargo").Concat(sim.UnitsOf(1, "cargo")).ToList();
            var fleet0 = Enumerable.Range(0, 4).Select(i => sim.SandboxSpawnUnit(i % 2 == 0 ? "frigate" : "fighter", 0, At(140 + i, 80), orbit).Id).ToArray();
            var fleet1 = Enumerable.Range(0, 4).Select(i => sim.SandboxSpawnUnit(i % 2 == 0 ? "frigate" : "fighter", 1, At(140 + i, 119), orbit).Id).ToArray();
            var orders = new List<Command> { Command.AttackMove(0, fleet0, At(141, 119)), Command.AttackMove(1, fleet1, At(141, 80)) };
            foreach (var c in cargos) orders.Add(Command.Interact(c.Owner, [c.Id], sim.NearestNode(c, "asteroid").Id));
            orders.Add(Command.Train(0, Dock(sim, 0).Id, sim.Content.Units.IndexOf("cargo")));
            sim.Run(90 * Second, orders.ToArray());
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
