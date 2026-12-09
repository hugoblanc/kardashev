using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The arrival on the maps beyond the Earth (lot E1, decision 79): each player arrives on its own zone, far from the
/// others, and its anchor (the Dock, the Forge) shoots the enemies in reach like an Age of Empires town centre, so that
/// the first to arrive cannot camp the others' zones with a light fleet. Each map has a cheap, fast, unarmed scout.
/// </summary>
public class ArrivalTests
{
    private const int Second = Simulation.TicksPerSecond;

    private static Entity Anchor(Simulation sim, int player, int theatre) =>
        sim.Entities.First(e => e.Alive && e.Owner == player && e.Theatre == theatre && e.Kind == EntityKind.Building
            && sim.BuildingDef(e).Key == sim.Theatres[theatre].Def.AnchorBuilding);

    [Theory]
    [InlineData(GameContent.OrbitTheatre, GameContent.FighterKey)]
    [InlineData(GameContent.SolarTheatre, GameContent.CorvetteKey)]
    public void The_anchor_shoots_an_enemy_ship_in_reach_and_not_one_beyond(string map, string ship)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int theatre = map == GameContent.OrbitTheatre ? sim.SandboxAddOrbit(cargos: 0) : sim.SandboxAddSolar(swarms: 0);
        var anchor = Anchor(sim, 0, theatre);
        int edge = anchor.TileX + sim.BuildingDef(anchor).Size;
        var near = sim.SandboxSpawnUnit(ship, 1, FixVec2.TileCenter(edge + GameContent.AnchorRange - 2, anchor.TileY + 2), theatre);
        var far = sim.SandboxSpawnUnit(ship, 1, FixVec2.TileCenter(anchor.TileX - GameContent.AnchorRange - 8, anchor.TileY + 2), theatre);
        // Both hold position: neither closes in nor flees.
        sim.Run(5 * Second, Command.Stop(1, [near.Id, far.Id]));
        Assert.True(near.Hp < sim.UnitDef(near).Hp || !near.Alive, "the ship in reach is shot");
        Assert.Equal(sim.UnitDef(far).Hp, far.Hp);
    }

    [Fact]
    public void A_light_raid_does_not_survive_the_dock_but_torpedoes_break_it()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int orbit = sim.SandboxAddOrbit(cargos: 0);
        var dock = Anchor(sim, 0, orbit);
        var raid = Enumerable.Range(0, 3).Select(i => sim.SandboxSpawnUnit(GameContent.FighterKey, 1, FixVec2.TileCenter(dock.TileX - 6, dock.TileY + i), orbit)).ToList();
        sim.Run(30 * Second, Command.Interact(1, raid.Select(u => u.Id).ToArray(), dock.Id));
        Assert.All(raid, u => Assert.False(u.Alive));
        Assert.True(dock.Alive);

        var torpedoes = Enumerable.Range(0, 8).Select(i => sim.SandboxSpawnUnit(GameContent.TorpedoKey, 1, FixVec2.TileCenter(dock.TileX - 7, dock.TileY + i - 2), orbit)).ToList();
        sim.Run(180 * Second, Command.Interact(1, torpedoes.Select(u => u.Id).ToArray(), dock.Id));
        Assert.False(dock.Alive, "a fleet made to break buildings still takes a Dock");
    }

    [Theory]
    [InlineData(GameContent.OrbitTheatre, GameContent.OrbitalProbeKey)]
    [InlineData(GameContent.SolarTheatre, GameContent.SolarProbeKey)]
    public void The_anchor_trains_a_cheap_fast_unarmed_scout_that_sees_far(string map, string probe)
    {
        var content = GameContent.CreateDefault();
        var def = content.Units[probe];
        var anchor = content.Buildings[content.Theatres[map].AnchorBuilding];
        Assert.Contains(probe, anchor.Trains);
        Assert.Equal(map, def.Theatre);
        Assert.Equal(0, def.Damage);
        Assert.True(BotContext.Value(def.Cost) <= 40);
        Assert.True(def.Speed > content.Units.All.Where(u => u.Theatre == map && u.Key != probe).Max(u => u.Speed), "faster than every other ship of its map");
        Assert.True(def.SightTiles > content.Units.All.Where(u => u.Theatre == map && u.Key != probe).Max(u => u.SightTiles), "sees farther than every other ship");
    }

    /// <summary>
    /// The bots send a scout on each map they hold: it leaves the anchor and comes near enough to the enemy's to see
    /// it (its sight plus half the anchor's side).
    /// </summary>
    [Theory]
    [InlineData(2, GameContent.OrbitTheatre, GameContent.OrbitalProbeKey)]
    [InlineData(3, GameContent.SolarTheatre, GameContent.SolarProbeKey)]
    public void Bots_scout_the_maps_beyond_the_earth(int maxAge, string map, string probe)
    {
        var scenario = maxAge == 2 ? ScenarioCatalog.Orbit.Key : ScenarioCatalog.SolarSystem.Key;
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = maxAge, Scenario = scenario });
        var bots = new[] { new SkirmishBot(0, BotDifficulty.Normal, 3), new SkirmishBot(1, BotDifficulty.Normal, 3) };
        int theatre = sim.TheatreIndex(map);
        var farthest = new long[2];
        var nearestFoe = new[] { long.MaxValue, long.MaxValue };
        var commands = new List<Command>();
        for (int t = 0; t < 8 * 60 * Second && !sim.IsOver; t++)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            if (t % Second != 0) continue;
            foreach (var e in sim.UnitsOf(0, probe).Concat(sim.UnitsOf(1, probe)))
            {
                var zone = sim.Theatres[theatre].StartZones[e.Owner];
                long d = FixVec2.DistanceSquared(e.Position, FixVec2.TileCenter(zone.AnchorX, zone.AnchorY)).ToIntFloor();
                farthest[e.Owner] = System.Math.Max(farthest[e.Owner], d);
                var foe = sim.Theatres[theatre].StartZones[1 - e.Owner];
                long f = FixVec2.DistanceSquared(e.Position, FixVec2.TileCenter(foe.AnchorX, foe.AnchorY)).ToIntFloor();
                nearestFoe[e.Owner] = System.Math.Min(nearestFoe[e.Owner], f);
            }
        }
        int far = sim.Theatres[theatre].Map.Width / 4;
        Assert.All(farthest, d => Assert.True(d > (long)far * far, $"the scout went {System.Math.Sqrt(d):0} tiles from its anchor"));
        var anchor = sim.Content.Buildings[sim.Theatres[theatre].Def.AnchorBuilding];
        long sees = sim.Content.Units[probe].SightTiles + anchor.Size / 2 + 1;
        Assert.All(nearestFoe, d => Assert.True(d <= sees * sees, $"the scout came no nearer than {System.Math.Sqrt(d):0.0} tiles to the enemy anchor"));
    }
}
