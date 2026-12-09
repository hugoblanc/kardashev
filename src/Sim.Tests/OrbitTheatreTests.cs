using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The orbit map of age 2 in the simulation (plan-technique-age2.md, lot 3), opened through the sandbox. Its layout
/// is drawn from the seed since lot E1: every place is read from it (OrbitRingTests.Generate, SpaceTestUtil).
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
    public void The_duel_orbit_is_its_own_half_turn_and_every_slot_and_start_is_open_space()
    {
        var layout = OrbitRingTests.Generate([0, 1], seed: 3);
        var map = layout.Map;
        int s = map.Width;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
                Assert.Equal(map.GetTerrain(x, y), map.GetTerrain(s - 1 - x, s - 1 - y));
        var sites = layout.Sites.Select(t => (t.Kind, t.TileX, t.TileY, t.Size)).ToHashSet();
        Assert.All(layout.Sites, t => Assert.Contains((t.Kind, s - t.TileX - t.Size, s - t.TileY - t.Size, t.Size), sites));
        Assert.Equal(8, layout.Sites.Count(t => t.Kind == SiteKind.Geostationary));
        Assert.Equal(2, layout.Sites.Count(t => t.Kind == SiteKind.LagrangeCentre));
        var (a, b) = (layout.StartZones[0], layout.StartZones[1]);
        Assert.Equal((s - a.AnchorX - OrbitMapGenerator.DockSize, s - a.AnchorY - OrbitMapGenerator.DockSize), (b.AnchorX, b.AnchorY));

        Assert.All(layout.Sites.Where(t => t.Kind == SiteKind.Geostationary), t =>
            Assert.InRange(DistanceToHub(layout, t.TileX, t.TileY, t.Size), OrbitMapGenerator.GeostationaryRadius - 2, OrbitMapGenerator.GeostationaryRadius + 2));
        // The Docks stand far out, beyond the geostationary ring, each in a zone that covers it.
        Assert.All(layout.StartZones, z =>
        {
            Assert.True(z.Area.Overlaps(z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize));
            Assert.True(DistanceToHub(layout, z.AnchorX, z.AnchorY, OrbitMapGenerator.DockSize) > OrbitMapGenerator.GeostationaryRadius + 20);
        });
    }

    /// <summary>Distance in whole tiles from the globe's centre to the centre of a footprint.</summary>
    private static int DistanceToHub(TheatreLayout layout, int x, int y, int size)
    {
        var centre = new FixVec2(Fix.FromInt(x) + Fix.Ratio(size, 2), Fix.FromInt(y) + Fix.Ratio(size, 2));
        return FixVec2.Distance(centre, FixVec2.FromInts(layout.Hub.X, layout.Hub.Y)).ToIntRound();
    }

    [Fact]
    public void The_sandbox_opens_the_orbit_with_a_dock_and_two_cargos_per_player_and_the_dock_is_home()
    {
        var (sim, orbit) = Orbit();
        var theatre = sim.Theatres[orbit];
        Assert.Equal(GameContent.OrbitTheatre, theatre.Def.Key);
        Assert.Equal(orbit, sim.TheatreIndex(GameContent.OrbitTheatre));
        Assert.Equal(Simulation.Ground, sim.TheatreIndex(GameContent.GroundTheatre));
        Assert.Equal(Theatre.SearchBudget(theatre.Def, theatre.Map), theatre.Pathfinder.MaxExpandedNodes);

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
        int side = theatre.Map.Width, size = OrbitMapGenerator.DockSize;
        Assert.Equal((side - Dock(sim, 0).TileX - size, side - Dock(sim, 0).TileY - size), (Dock(sim, 1).TileX, Dock(sim, 1).TileY));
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
        var (x, axis) = sim.Theatres[orbit].Hub;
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

    /// <summary>From each Dock to the other Dock and to every Petal slot, around the globe and the Moons, within two thirds of the budget.</summary>
    [Theory]
    [InlineData(1, MapSizes.Small)]
    [InlineData(2, MapSizes.Medium)]
    [InlineData(3, MapSizes.Huge)]
    public void Ship_paths_around_the_globe_and_the_moons_reach_their_goal_within_the_budget(ulong seed, int size)
    {
        var layout = OrbitRingTests.Generate([0, 1], seed, size);
        var (map, pathfinder) = OrbitPathfinder(layout);
        var goals = layout.StartZones.Select(z => (z.AnchorX - 1, z.AnchorY - 1))
            .Concat(layout.Sites.Where(t => t.Kind == SiteKind.LagrangePetal).Select(t => (t.TileX - 1, t.TileY - 1))).ToList();
        foreach (var z in layout.StartZones)
            foreach (var (gx, gy) in goals.Where(g => g != (z.AnchorX - 1, z.AnchorY - 1)))
            {
                var (_, pf) = OrbitPathfinder(layout);
                var path = pf.FindPath(z.AnchorX - 1, z.AnchorY - 1, gx, gy);
                Assert.Equal((gx, gy), path[^1]);
                Assert.All(path, t => Assert.Equal(Terrain.Grass, map.GetTerrain(t.X, t.Y)));
                Assert.True(pf.Expanded * 3 / 2 < pf.MaxExpandedNodes, $"{pf.Expanded} nodes expanded: keep a margin under the budget of {pf.MaxExpandedNodes}");
            }
    }

    private static (Map Map, Pathfinder Pathfinder) OrbitPathfinder(TheatreLayout layout)
    {
        var def = new GameContent().Theatres[GameContent.OrbitTheatre];
        return (layout.Map, new Pathfinder(layout.Map, Theatre.SearchBudget(def, layout.Map), def.BlockedGoalRings));
    }

    /// <summary>A rock tile of a Moon: off the globe and the map's edge.</summary>
    private static (int X, int Y) MoonTile(TheatreLayout layout)
    {
        var map = layout.Map;
        for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
                if (map.GetTerrain(x, y) == Terrain.Rock && DistanceToHub(layout, x, y, 1) > OrbitMapGenerator.EarthRadius + 4) return (x, y);
        throw new System.InvalidOperationException("No Moon on the orbit.");
    }

    /// <summary>
    /// A click in the middle of the globe or the Moon aims at their edge: with the Earth's 8 rings, no free tile
    /// was found, and every ship of the order searched the whole budget (constat de la revue adverse).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_goal_inside_the_globe_or_a_moon_leads_to_its_edge_at_little_cost(bool globe)
    {
        var layout = OrbitRingTests.Generate([0, 1], seed: 4);
        var (map, pathfinder) = OrbitPathfinder(layout);
        var (gx, gy) = globe ? layout.Hub : MoonTile(layout);
        var z = layout.StartZones[0];

        var path = pathfinder.FindPath(z.AnchorX - 1, z.AnchorY - 1, gx, gy);

        var (ex, ey) = path[^1];
        Assert.Equal(Terrain.Grass, map.GetTerrain(ex, ey));
        bool besideRock = false;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                besideRock |= map.GetTerrain(ex + dx, ey + dy) == Terrain.Rock;
        Assert.True(besideRock, $"the path ends at {ex},{ey}, not on the edge");
        Assert.True(pathfinder.Expanded < pathfinder.MaxExpandedNodes / 2, $"{pathfinder.Expanded} nodes expanded");
    }

    /// <summary>
    /// The sweep behind the orbit's budget, kept to run again when the map changes (remove Skip): every pair of a
    /// grid over the map, free goals and goals inside the globe or the Moons alike.
    /// </summary>
    [Fact(Skip = "Measurement, about a minute: run by hand when the orbit map changes")]
    public void Sweep_measures_the_worst_path_search_of_the_orbit()
    {
        var layout = OrbitRingTests.Generate([0, 1], seed: 1, MapSizes.Huge);
        var (map, budgeted) = OrbitPathfinder(layout);
        long worst = 0;
        string at = "";
        for (int sx = 3; sx < map.Width; sx += 9)
            for (int sy = 3; sy < map.Height; sy += 9)
                for (int gx = 3; gx < map.Width; gx += 23)
                    for (int gy = 3; gy < map.Height; gy += 23)
                    {
                        if (!map.IsWalkable(sx, sy)) continue;
                        var (_, pathfinder) = OrbitPathfinder(layout);
                        pathfinder.FindPath(sx, sy, gx, gy);
                        if (pathfinder.Expanded > worst) { worst = pathfinder.Expanded; at = $"{sx},{sy} to {gx},{gy}"; }
                    }
        Assert.True(worst * 3 / 2 < budgeted.MaxExpandedNodes, $"worst {worst} nodes, {at}");
    }

    /// <summary>The orbit follows the Earth's size since lot E1: the path search budget grows with its area, never below the content's.</summary>
    [Fact]
    public void The_path_search_budget_grows_with_the_orbit()
    {
        var def = new GameContent().Theatres[GameContent.OrbitTheatre];
        var small = OrbitRingTests.Generate([0, 1], 1, MapSizes.Small).Map;
        var huge = OrbitRingTests.Generate([0, 1], 1, MapSizes.Huge).Map;
        Assert.True(Theatre.SearchBudget(def, small) >= def.PathSearchBudget);
        Assert.True(Theatre.SearchBudget(def, huge) > 3 * def.PathSearchBudget);
    }

    [Fact]
    public void A_fleet_on_attack_move_fights_the_enemy_fleet_it_meets()
    {
        var (sim, orbit) = Orbit(cargos: 0);
        var hub = sim.Theatres[orbit].Hub;
        var (x, axis) = SpaceTestUtil.OpenSpot(sim, orbit, 31, hub.X + 70, hub.Y);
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
        var (freeX, freeY) = SpaceTestUtil.OpenSpot(sim, orbit, 4, north.X - 10, north.Y);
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
            var hub = sim.Theatres[orbit].Hub;
            var (x, y) = SpaceTestUtil.OpenSpot(sim, orbit, 22, hub.X + 70, hub.Y);
            var fleet0 = Enumerable.Range(0, 4).Select(i => sim.SandboxSpawnUnit(i % 2 == 0 ? "frigate" : "fighter", 0, At(x + i, y - 20), orbit).Id).ToArray();
            var fleet1 = Enumerable.Range(0, 4).Select(i => sim.SandboxSpawnUnit(i % 2 == 0 ? "frigate" : "fighter", 1, At(x + i, y + 19), orbit).Id).ToArray();
            var orders = new List<Command> { Command.AttackMove(0, fleet0, At(x + 1, y + 19)), Command.AttackMove(1, fleet1, At(x + 1, y - 20)) };
            foreach (var c in cargos) orders.Add(Command.Interact(c.Owner, [c.Id], sim.NearestNode(c, "asteroid").Id));
            orders.Add(Command.Train(0, Dock(sim, 0).Id, sim.Content.Units.IndexOf("cargo")));
            sim.Run(90 * Second, orders.ToArray());
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
