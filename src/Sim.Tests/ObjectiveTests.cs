using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>The neutral objectives of the Earth (M18): where the generator lays them, how they are taken, what they bring.</summary>
public class ObjectiveTests
{
    private const int Second = Simulation.TicksPerSecond;

    private static (Simulation Sim, Objective Objective) Sandbox(ObjectiveKind kind, int players = 2)
    {
        var sim = Simulation.CreateSandbox(players);
        return (sim, sim.SandboxAddObjective(kind, 32, 32));
    }

    private static void Kill(Entity e) => e.Hp = 0;

    private static Entity Soldier(Simulation sim, int owner, int dx = 0, string key = "infantry") =>
        sim.SandboxSpawnUnit(key, owner, FixVec2.TileCenter(32 + dx, 32));

    [Fact]
    public void Armed_units_alone_in_the_zone_take_a_deposit_which_then_pays_materials()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Deposit);
        var def = sim.ObjectiveDef(o);
        Soldier(sim, 0);
        // Counted once a second from tick 0: the last count is due at tick (CaptureSeconds - 1) seconds.
        sim.Run((def.CaptureSeconds - 1) * Second);
        Assert.Equal(-1, o.Holder);
        Assert.Equal(sim.Players[0].Team, o.CapturingTeam);
        sim.Run(Second);
        Assert.Equal(0, o.Holder);
        var before = sim.Players[0].Materials;
        sim.Run(60 * Second);
        Assert.Equal(Fix.FromInt(def.MaterialsPerMinute), sim.Players[0].Materials - before);
    }

    [Fact]
    public void Workers_and_medics_do_not_take_an_objective()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Deposit);
        Soldier(sim, 0, key: GameContent.WorkerKey);
        Soldier(sim, 0, 1, key: GameContent.MedicKey);
        sim.Run(60 * Second);
        Assert.Equal(-1, o.Holder);
        Assert.Equal(0, o.Progress);
    }

    [Fact]
    public void Two_teams_in_the_zone_freeze_the_capture_and_an_empty_zone_lets_it_fall_back()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Relay);
        var mine = Soldier(sim, 0, -3);
        sim.Run(10 * Second + 1);
        int done = o.Progress;
        Assert.True(done >= 9, $"progress {done}");
        var theirs = Soldier(sim, 1, 3, key: "sniper");
        // Passive units on both sides: the test is about presence, not about who wins the fight.
        sim.Run(1, Command.SetStance(0, [mine.Id], UnitStance.Passive), Command.SetStance(1, [theirs.Id], UnitStance.Passive));
        sim.Run(10 * Second);
        Assert.True(o.Contested);
        Assert.InRange(o.Progress, done, done + 1);
        Kill(mine); Kill(theirs);
        sim.Run(5 * Second);
        Assert.False(o.Contested);
        Assert.True(o.Progress < done - 3, $"progress {o.Progress} did not fall back from {done}");
    }

    [Fact]
    public void Another_team_takes_a_held_objective_and_its_holder_is_told_at_the_start_and_at_the_loss()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Deposit);
        var def = sim.ObjectiveDef(o);
        var mine = Soldier(sim, 0);
        sim.Run(def.CaptureSeconds * Second + 1);
        Assert.Equal(0, o.Holder);
        Kill(mine);
        Soldier(sim, 1);
        bool threatened = false, lost = false, taken = false;
        for (int t = 0; t < (def.CaptureSeconds + 2) * Second; t++)
        {
            sim.Step([]);
            threatened |= sim.Events.Any(e => e.Type == SimEventType.ObjectiveThreatened && e.B == 0 && e.C == o.Index);
            lost |= sim.Events.Any(e => e.Type == SimEventType.ObjectiveLost && e.B == 0 && e.C == o.Index);
            taken |= sim.Events.Any(e => e.Type == SimEventType.ObjectiveCaptured && e.B == 1 && e.C == o.Index);
        }
        Assert.True(threatened && lost && taken, $"threatened {threatened}, lost {lost}, taken {taken}");
        Assert.Equal(1, o.Holder);
    }

    [Fact]
    public void A_depot_is_searched_once_and_then_stays_empty_for_everyone()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Depot);
        var def = sim.ObjectiveDef(o);
        // Materials: the headquarters pays Credits every second, nothing else pays Materials in a sandbox.
        var before = sim.Players[0].Materials;
        var mine = Soldier(sim, 0);
        sim.Run(def.CaptureSeconds * Second + 1);
        Assert.True(o.Emptied);
        Assert.Equal(Fix.FromInt(def.Loot.Materials), sim.Players[0].Materials - before);
        Kill(mine);
        Soldier(sim, 1);
        var theirs = sim.Players[1].Materials;
        sim.Run((def.CaptureSeconds + 5) * Second);
        Assert.Equal(0, o.Holder);
        Assert.Equal(theirs, sim.Players[1].Materials);
        Assert.Empty(sim.ObjectiveSight(0));
    }

    [Fact]
    public void A_relay_shows_its_holder_and_allies_a_wide_disk_and_nothing_to_its_enemies()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Relay);
        Soldier(sim, 0);
        sim.Run(sim.ObjectiveDef(o).CaptureSeconds * Second + 1);
        var sight = Assert.Single(sim.ObjectiveSight(0));
        Assert.Equal(sim.ObjectiveDef(o).SightTiles, sight.Radius);
        Assert.Empty(sim.ObjectiveSight(1));
    }

    [Fact]
    public void No_building_stands_in_a_zone()
    {
        var (sim, o) = Sandbox(ObjectiveKind.Deposit);
        int barracks = sim.Content.Buildings.IndexOf("barracks");
        Assert.False(sim.CanBuildAt(0, Simulation.Ground, barracks, o.TileX + 2, o.TileY + 2));
        Assert.True(sim.CanBuildAt(0, Simulation.Ground, barracks, o.TileX + 6, o.TileY + 6));
    }

    [Fact]
    public void A_defeated_holder_lets_its_objectives_go_back_to_no_one()
    {
        // Three players: the defeat of one does not end the match, which would stop the steps.
        var (sim, o) = Sandbox(ObjectiveKind.Deposit, players: 3);
        var mine = Soldier(sim, 0);
        sim.Run(sim.ObjectiveDef(o).CaptureSeconds * Second + 1);
        Assert.Equal(0, o.Holder);
        Kill(mine);
        foreach (var b in sim.Entities.Where(e => e.Owner == 0).ToList()) Kill(b);
        sim.Run(2 * Second);
        Assert.True(sim.Players[0].Defeated);
        Assert.Equal(-1, o.Holder);
    }

    [Fact]
    public void Allies_take_an_objective_together_for_the_player_with_the_most_units_there()
    {
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = 4, Players = [new PlayerSetup("usa", 0), new PlayerSetup("china", 0), new PlayerSetup("usa", 1), new PlayerSetup("china", 1)],
        });
        var o = sim.Objectives[0];
        int infantry = sim.Content.Units.IndexOf("infantry");
        sim.SpawnUnit(infantry, 0, o.Centre, Simulation.Ground);
        sim.SpawnUnit(infantry, 1, o.Centre + new FixVec2(Fix.One, Fix.Zero), Simulation.Ground);
        sim.SpawnUnit(infantry, 1, o.Centre - new FixVec2(Fix.One, Fix.Zero), Simulation.Ground);
        sim.Run(sim.ObjectiveDef(o).CaptureSeconds * Second + Second);
        Assert.Equal(1, o.Holder);
        Assert.NotEmpty(sim.ObjectiveSight(0));
        Assert.Empty(sim.ObjectiveSight(2));
    }

    [Fact]
    public void The_generator_keeps_the_zone_of_the_rules()
    {
        Assert.Equal(MapGenerator.ObjectiveZoneTiles, GameContent.CreateDefault().ObjectiveZoneTiles);
    }

    /// <summary>
    /// Every map type of a duel gets a Gisement and at least one other kind; every seat walks as far to each kind; every zone
    /// is open, reached from every base, and free of resources.
    /// </summary>
    [Theory]
    [InlineData(2, 1)] [InlineData(2, 2)] [InlineData(2, 3)] [InlineData(3, 1)] [InlineData(4, 1)] [InlineData(4, 2)] [InlineData(6, 1)] [InlineData(8, 1)]
    public void Objectives_are_laid_fairly_on_open_ground_on_every_map_type(int players, int seed)
    {
        foreach (var type in System.Enum.GetValues<MapType>())
        {
            var sim = Simulation.Create(new MatchSetup
            {
                Seed = (ulong)seed, MapType = type, MapSize = MapSizes.MinFor(players), Players = Enumerable.Range(0, players).Select(p => new PlayerSetup("usa", p)).ToList(),
            });
            var map = sim.Theatres[Simulation.Ground].Map;
            if (players == 2 || type == MapType.Continent)
            {
                Assert.Contains(sim.Objectives, o => o.Kind == ObjectiveKind.Deposit);
                Assert.True(sim.Objectives.Select(o => o.Kind).Distinct().Count() >= 2, $"{type}: one kind only");
            }
            foreach (var o in sim.Objectives)
            {
                Assert.True(map.GetTerrain(o.TileX, o.TileY) == Terrain.Grass, $"{type}: objective {o.Index} on {map.GetTerrain(o.TileX, o.TileY)}");
                Assert.DoesNotContain(sim.Entities, e => e.Kind == EntityKind.ResourceNode && sim.InObjectiveZone(o, e.Position));
            }
            // This walk on grass alone is a rough measure: with an odd ring or six seats and more, its detours around ponds outweigh the layout, and
            // the reference is the Headless --fairness table (its own walk costs climbs and fords), within 3 tiles at 3 and 6 seats.
            if (players is not (2 or 4)) continue;
            foreach (var kind in sim.Objectives.Select(o => o.Kind).Distinct())
            {
                var walks = sim.Players.Select(p => sim.Objectives.Where(o => o.Kind == kind)
                    .Min(o => WalkTiles(map, sim.Hq(p.Index), o))).ToList();
                Assert.True(walks.All(w => w < int.MaxValue), $"{type} {kind}: an objective out of reach ({string.Join(", ", walks)})");
                Assert.True(walks.Max() - walks.Min() <= 4 + walks.Min() / 20, $"{type} {kind}: walks {string.Join(", ", walks)}");
            }
        }
    }

    private static bool Open(Map map, int x, int y) => map.InBounds(x, y) && map.GetTerrain(x, y) == Terrain.Grass;

    /// <summary>Steps on grass from around the headquarters to the objective's centre, four neighbours; trees are cut, they do not count.</summary>
    private static int WalkTiles(Map map, Entity hq, Objective o)
    {
        int w = map.Width;
        var dist = Enumerable.Repeat(int.MaxValue, w * map.Height).ToArray();
        var queue = new System.Collections.Generic.Queue<(int X, int Y)>();
        int size = 3;
        for (int y = hq.TileY - 1; y <= hq.TileY + size; y++)
            for (int x = hq.TileX - 1; x <= hq.TileX + size; x++)
                if (Open(map, x, y)) { dist[y * w + x] = 0; queue.Enqueue((x, y)); }
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            if (x == o.TileX && y == o.TileY) return dist[y * w + x];
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (!Open(map, nx, ny) || dist[ny * w + nx] != int.MaxValue) continue;
                dist[ny * w + nx] = dist[y * w + x] + 1;
                queue.Enqueue((nx, ny));
            }
        }
        return int.MaxValue;
    }
}
