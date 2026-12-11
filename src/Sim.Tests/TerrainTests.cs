using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The relief and weather of the Earth (docs/design/rapport-biomes.md): high ground, slopes, ridges that hide, fords, seasons and
/// sandstorms, each played on a sandbox map shaped by hand or on a generated map of its type.
/// </summary>
public class TerrainTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    /// <summary>A sandbox whose tiles from column <paramref name="fromX"/> on stand <paramref name="height"/> high.</summary>
    private static Simulation Raised(int fromX, int height)
    {
        var sim = Simulation.CreateSandbox();
        var map = sim.Theatres[Simulation.Ground].Map;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++) map.SetElevation(x, y, x >= fromX ? height : 0);
        return sim;
    }

    private static int DamageTaken(Simulation sim, Entity attacker, Entity target)
    {
        int before = target.Hp;
        sim.DealDamage(attacker, 20, [], target);
        int taken = before - target.Hp;
        target.Hp = before;
        return taken;
    }

    [Fact]
    public void A_shot_from_above_hurts_more_and_a_shot_from_below_less()
    {
        var sim = Raised(32, 10);
        var high = sim.SandboxSpawnUnit("infantry", 0, At(33, 30));
        var low = sim.SandboxSpawnUnit("infantry", 1, At(30, 30));
        var flat = sim.SandboxSpawnUnit("infantry", 1, At(34, 30));
        Assert.Equal(20, DamageTaken(sim, high, flat));
        Assert.Equal(25, DamageTaken(sim, high, low));
        Assert.Equal(15, DamageTaken(sim, low, high));
    }

    [Fact]
    public void A_difference_smaller_than_one_step_changes_nothing_and_flyers_ignore_the_relief()
    {
        var sim = Raised(32, 7);
        var high = sim.SandboxSpawnUnit("infantry", 0, At(33, 30));
        var low = sim.SandboxSpawnUnit("infantry", 1, At(30, 30));
        Assert.Equal(20, DamageTaken(sim, high, low));

        var steep = Raised(32, 20);
        var drone = steep.SandboxSpawnUnit("drone", 0, At(30, 30));
        var hill = steep.SandboxSpawnUnit("infantry", 1, At(33, 30));
        Assert.Equal(20, DamageTaken(steep, drone, hill));
        Assert.Equal(20, DamageTaken(steep, hill, drone));
    }

    [Fact]
    public void A_ranged_shooter_two_steps_above_reaches_one_tile_further()
    {
        var sim = Raised(32, 16);
        var high = sim.SandboxSpawnUnit("infantry", 0, At(33, 30));
        var low = sim.SandboxSpawnUnit("infantry", 1, At(28, 30));
        var def = sim.UnitDef(high);
        Assert.Equal(def.Range + Fix.One, sim.ReachOf(high, def.Range, low));
        Assert.Equal(def.Range, sim.ReachOf(low, def.Range, high));
    }

    [Fact]
    public void A_ridge_hides_an_enemy_until_it_is_climbed_around()
    {
        var sim = Simulation.CreateSandbox();
        var map = sim.Theatres[Simulation.Ground].Map;
        for (int y = 0; y < map.Height; y++) map.SetElevation(32, y, 30);
        var watcher = sim.SandboxSpawnUnit("infantry", 0, At(29, 30));
        var hidden = sim.SandboxSpawnUnit("infantry", 1, At(35, 30));
        Assert.Null(sim.FindNearestEnemy(watcher, Fix.FromInt(7)));
        Assert.False(map.LineOfSight(29, 30, 35, 30));
        // Next to the ridge's foot on the same side, nothing hides it.
        hidden.Position = At(31, 33);
        Assert.Same(hidden, sim.FindNearestEnemy(watcher, Fix.FromInt(7)));
        // A cliff does not hide the plateau it holds up.
        var plateau = Raised(32, 30);
        var below = plateau.SandboxSpawnUnit("infantry", 0, At(29, 30));
        var above = plateau.SandboxSpawnUnit("infantry", 1, At(35, 30));
        Assert.Same(above, plateau.FindNearestEnemy(below, Fix.FromInt(7)));
    }

    [Fact]
    public void An_ordered_attack_does_not_shoot_through_a_ridge()
    {
        var sim = Simulation.CreateSandbox();
        var map = sim.Theatres[Simulation.Ground].Map;
        // A rock crest, as the generator paints it: no way over, so the shooter can only wait below.
        for (int y = 0; y < map.Height; y++) { map.SetElevation(32, y, 30); map.SetTerrain(32, y, Terrain.Rock); }
        var shooter = sim.SandboxSpawnUnit("infantry", 0, At(29, 30));
        var hidden = sim.SandboxSpawnUnit("infantry", 1, At(33, 30));
        Assert.True(sim.InRange(shooter, sim.UnitDef(shooter).Radius, hidden, sim.ReachOf(shooter, sim.UnitDef(shooter).Range, hidden)));
        int hp = hidden.Hp;
        sim.Run(5 * Simulation.TicksPerSecond, Command.Interact(0, [shooter.Id], hidden.Id));
        Assert.Equal(hp, hidden.Hp);
    }

    [Fact]
    public void Climbing_slows_a_unit_and_going_down_does_not()
    {
        int Ticks(int slope, bool up)
        {
            var sim = Simulation.CreateSandbox();
            var map = sim.Theatres[Simulation.Ground].Map;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++) map.SetElevation(x, y, System.Math.Max(0, x - 20) * slope);
            var u = sim.SandboxSpawnUnit("infantry", 0, At(up ? 20 : 26, 30));
            sim.Step([Command.Move(0, [u.Id], At(up ? 26 : 20, 30))]);
            int t = 1;
            while (u.Position.TileX != (up ? 26 : 20) && t < 2000) { sim.Step([]); t++; }
            return t;
        }
        int flat = Ticks(0, true);
        Assert.True(Ticks(5, true) > flat * 3 / 2, $"climbing 5 a tile: {Ticks(5, true)} ticks vs {flat} on the flat");
        Assert.InRange(Ticks(5, false), flat - 2, flat + 2);
    }

    [Fact]
    public void Of_two_ways_of_the_same_length_a_path_takes_the_one_that_does_not_climb()
    {
        var sim = Simulation.CreateSandbox();
        var map = sim.Theatres[Simulation.Ground].Map;
        // A mound in the middle of the ways from (24, 30) to (40, 38): going first along the diagonal avoids it at no cost.
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                int d = System.Math.Max(System.Math.Abs(x - 32), System.Math.Abs(y - 34));
                map.SetElevation(x, y, System.Math.Max(0, 12 - 6 * d));
            }
        var u = sim.SandboxSpawnUnit("infantry", 0, At(24, 30));
        sim.Step([Command.Move(0, [u.Id], At(40, 38))]);
        Assert.NotEmpty(u.Path);
        Assert.All(u.Path, t => Assert.Equal(0, map.Elevation(t.X, t.Y)));
    }

    [Fact]
    public void A_ford_halves_the_speed_and_its_waders_shoot_worse()
    {
        var sim = Simulation.CreateSandbox();
        var map = sim.Theatres[Simulation.Ground].Map;
        for (int y = 0; y < map.Height; y++) map.SetFeature(30, y, TileFeature.Ford);
        var wader = sim.SandboxSpawnUnit("infantry", 0, At(30, 30));
        var dry = sim.SandboxSpawnUnit("infantry", 0, At(28, 30));
        var def = sim.UnitDef(wader);
        Assert.Equal(def.Speed * 50 / 100, sim.SpeedOf(wader, def));
        Assert.Equal(def.Speed, sim.SpeedOf(dry, def));
        var target = sim.SandboxSpawnUnit("infantry", 1, At(33, 30));
        Assert.Equal(15, DamageTaken(sim, wader, target));
        Assert.Equal(20, DamageTaken(sim, dry, target));
        Assert.False(map.CanPlace(29, 28, 2), "nobody builds on a ford");
    }

    [Fact]
    public void Nobody_builds_on_a_slope_but_a_gentle_one()
    {
        var sim = Raised(32, 4);
        var map = sim.Theatres[Simulation.Ground].Map;
        Assert.False(map.CanPlace(30, 30, 3));
        Assert.True(map.CanPlace(33, 30, 3));
        Assert.True(Raised(32, 3).Theatres[Simulation.Ground].Map.CanPlace(30, 30, 3));
    }

    // Generated maps ------------------------------------------------------------------------------------------------

    private static Simulation Match(MapType type, int players = 2, ulong seed = 3) =>
        Simulation.Create(MultiplayerTests.Setup(Enumerable.Range(0, players).ToArray(), type, seed: seed));

    public static TheoryData<MapType> ReliefTypes() =>
        [MapType.Highlands, MapType.Desert, MapType.Tundra, MapType.Jungle, MapType.Savanna, MapType.Archipelago, MapType.Pangaea];

    [Theory]
    [MemberData(nameof(ReliefTypes))]
    public void Every_new_map_type_has_relief_no_walkable_cliff_and_flat_starts(MapType type)
    {
        foreach (int players in new[] { 2, 3, 4, 5, 8 })
            for (ulong seed = 1; seed <= 2; seed++)
            {
                var sim = Match(type, players, seed);
                var map = sim.Theatres[Simulation.Ground].Map;
                Assert.True(map.HasRelief);
                for (int y = 1; y < map.Height - 1; y++)
                    for (int x = 1; x < map.Width - 1; x++)
                    {
                        if (map.GetTerrain(x, y) != Terrain.Grass) continue;
                        foreach (var (nx, ny) in new[] { (x + 1, y), (x, y + 1) })
                            if (map.GetTerrain(nx, ny) == Terrain.Grass)
                                Assert.True(System.Math.Abs(map.Elevation(x, y) - map.Elevation(nx, ny)) <= Relief.MaxClimb,
                                    $"{type} {players}p graine {seed}: ({x},{y}) {map.Elevation(x, y)} vs ({nx},{ny}) {map.Elevation(nx, ny)}");
                    }
                foreach (var p in sim.Players)
                {
                    var hq = sim.Hq(p.Index);
                    Assert.Equal(MapGenerator.StartElevation, map.Elevation(hq.TileX, hq.TileY));
                }
            }
    }

    [Theory]
    [MemberData(nameof(ReliefTypes))]
    public void Two_seats_see_the_same_land_turned_half_around(MapType type)
    {
        var map = Match(type).Theatres[Simulation.Ground].Map;
        int differ = 0, n = map.Width;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (System.Math.Abs(map.Elevation(x, y) - map.Elevation(n - 1 - x, n - 1 - y)) > Relief.MaxClimb) differ++;
        Assert.True(differ < n * n / 50, $"{type}: {differ} tiles differ by more than a climb from their opposite");
    }

    [Fact]
    public void Flat_map_types_keep_no_relief_nor_features()
    {
        foreach (var type in new[] { MapType.Continent, MapType.Lakes })
        {
            var map = Match(type).Theatres[Simulation.Ground].Map;
            Assert.False(map.HasRelief, type.ToString());
            Assert.False(map.HasFeatures, type.ToString());
        }
    }

    [Fact]
    public void Jungle_rivers_and_archipelago_sandbars_are_crossed_at_fords()
    {
        foreach (var type in new[] { MapType.Jungle, MapType.Archipelago, MapType.Pangaea })
        {
            var map = Match(type, 4).Theatres[Simulation.Ground].Map;
            int fords = 0;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    if (map.Has(x, y, TileFeature.Ford)) { fords++; Assert.True(map.IsWalkable(x, y) || map.GetOccupant(x, y) != 0); }
            Assert.True(fords >= 4 * 9, $"{type}: {fords} ford tiles");
        }
    }

    // Seasons -------------------------------------------------------------------------------------------------------

    private static (int X, int Y) FreezingTile(Map map, int inset = 0)
    {
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (!map.Has(x, y, TileFeature.Freezes)) continue;
                bool deep = true;
                for (int dy = -inset; dy <= inset; dy++)
                    for (int dx = -inset; dx <= inset; dx++)
                        if (!map.Has(x + dx, y + dy, TileFeature.Freezes)) deep = false;
                if (deep) return (x, y);
            }
        throw new System.InvalidOperationException("no freezing water");
    }

    [Fact]
    public void Tundra_lakes_freeze_in_winter_and_the_thaw_pushes_waders_ashore()
    {
        var sim = Match(MapType.Tundra);
        var map = sim.Theatres[Simulation.Ground].Map;
        var (x, y) = FreezingTile(map, 2);
        Assert.False(map.IsWalkable(x, y));
        int winter = sim.Content.YearTicks - sim.Content.WinterTicks;
        var events = sim.RunCollect(winter + 1);
        Assert.True(sim.IsWinter);
        Assert.Contains(events, e => e.Type == SimEventType.SeasonChanged && e.B == 1);
        Assert.True(map.IsWalkable(x, y));
        Assert.False(map.CanPlace(x, y, 1), "nobody builds on ice");

        var wader = sim.SpawnUnit(sim.Content.Units.IndexOf("infantry"), 0, At(x, y), Simulation.Ground);
        events = sim.RunCollect(sim.Content.WinterTicks);
        Assert.Contains(events, e => e.Type == SimEventType.ThawComing);
        Assert.Contains(events, e => e.Type == SimEventType.SeasonChanged && e.B == 0);
        Assert.False(sim.IsWinter);
        Assert.Equal(Terrain.Water, map.GetTerrain(x, y));
        Assert.True(wader.Alive);
        Assert.True(map.IsWalkable(wader.Position.TileX, wader.Position.TileY), "the wader swam ashore");
    }

    [Fact]
    public void Past_two_degrees_of_warming_the_lakes_no_longer_freeze()
    {
        var sim = Match(MapType.Tundra);
        sim.ClimateNanoDeg = sim.Content.NoFreezeAboveNanoDeg;
        var map = sim.Theatres[Simulation.Ground].Map;
        var (x, y) = FreezingTile(map);
        var events = sim.RunCollect(sim.Content.YearTicks - sim.Content.WinterTicks + 1);
        Assert.Contains(events, e => e.Type == SimEventType.SeasonChanged && e.B == 2);
        Assert.False(map.IsWalkable(x, y));
    }

    [Fact]
    public void Continent_has_no_seasons_nor_storms()
    {
        var sim = Match(MapType.Continent);
        Assert.False(sim.HasSeasons);
        Assert.Empty(sim.Storms);
    }

    // Sandstorms ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Sandstorms_turn_around_the_middle_and_never_reach_a_start()
    {
        foreach (int players in new[] { 2, 4, 8 })
        {
            var sim = Match(MapType.Desert, players);
            Assert.True(sim.Storms.Count >= 2);
            var first = sim.Storms[0];
            sim.Run(Seconds(5));
            Assert.NotEqual(first, sim.Storms[0]);
            for (int t = 0; t < sim.Content.StormTurnTicks; t += Seconds(5))
            {
                sim.Run(Seconds(5));
                foreach (var p in sim.Players)
                {
                    var hq = sim.Hq(p.Index);
                    var reach = Fix.FromInt(sim.Content.StormRadius + MapGenerator.ClearRadius - 4);
                    foreach (var c in sim.Storms)
                        Assert.True(FixVec2.Distance(c, hq.Position) > reach, $"{players} players: storm at {c} near p{p.Index}");
                }
            }
        }
    }

    [Fact]
    public void Inside_a_storm_nobody_sees_nor_shoots_beyond_three_tiles()
    {
        var sim = Match(MapType.Desert);
        var storm = sim.Storms[0];
        var inside = sim.SpawnUnit(sim.Content.Units.IndexOf("infantry"), 0, storm, Simulation.Ground);
        var near = sim.SpawnUnit(sim.Content.Units.IndexOf("infantry"), 1, storm + FixVec2.FromInts(2, 0), Simulation.Ground);
        var far = sim.SpawnUnit(sim.Content.Units.IndexOf("infantry"), 1, storm + FixVec2.FromInts(0, 5), Simulation.Ground);
        Assert.Equal(sim.Content.StormSightTiles, sim.SightTilesOf(inside));
        Assert.True(sim.CanSpot(inside, near));
        Assert.False(sim.CanSpot(inside, far));
        Assert.False(sim.CanSpot(far, inside), "looking into the storm");
        Assert.Equal(Fix.FromInt(sim.Content.StormSightTiles), sim.ReachOf(far, sim.UnitDef(far).Range, inside));
        var def = sim.UnitDef(inside);
        Assert.Equal(def.Speed * sim.Content.StormSpeedPercent / 100, sim.SpeedOf(inside, def));
    }
}
