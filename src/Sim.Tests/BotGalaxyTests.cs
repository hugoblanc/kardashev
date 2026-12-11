using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;
using Xunit.Abstractions;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 7a of plan-technique-age4.md: the bots stay out of the galaxy until lot 7b gives them a module for it. No order of a
/// bot names an entity of the galaxy, a bot never raises a second Grand Faisceau once the first opened the galaxy, and an
/// enemy's Grand Faisceau that opened it is no target any more. Until lot 3 the galaxy is a stand-in map added to the
/// "systeme" start; the test on the real map plays itself once the content has it.
/// </summary>
public class BotGalaxyTests(ITestOutputHelper output)
{
    private static int Solar(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre);

    private static Entity RaiseBeam(Simulation sim, int player)
    {
        var site = sim.CaptureSpot(player, GameContent.GreatBeamKey);
        return sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), player, site.TileX, site.TileY, complete: true, Solar(sim));
    }

    /// <summary>
    /// The "systeme" start with a stand-in galaxy (index 3, as the real one): each player holds a Forge there as its
    /// anchor, two idle Essaims, a Frégate and a deposit beside them, all a bot would take for its own if it looked.
    /// </summary>
    private static Simulation StandInGalaxy(ulong seed = 7)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key });
        var galaxy = sim.AddTheatre(new TheatreDef { Key = GameContent.GalaxyTheatre, Age = 4, AnchorBuilding = GameContent.StellarForgeKey }, new Map(96, 96));
        int forge = sim.Content.Buildings.IndexOf(GameContent.StellarForgeKey), swarm = sim.Content.Units.IndexOf(GameContent.ConstructionSwarmKey);
        int frigate = sim.Content.Units.IndexOf(GameContent.StellarFrigateKey), ore = sim.Content.Nodes.All.First(n => n.Gives == ResourceKind.AdvancedMaterials).Index;
        foreach (var p in sim.Players)
        {
            int x = 10 + 60 * p.Index;
            sim.SpawnBuilding(forge, p.Index, x, 10, complete: true, galaxy.Index);
            sim.SpawnUnit(swarm, p.Index, FixVec2.TileCenter(x + 2, 20), galaxy.Index);
            sim.SpawnUnit(swarm, p.Index, FixVec2.TileCenter(x + 4, 20), galaxy.Index);
            sim.SpawnUnit(frigate, p.Index, FixVec2.TileCenter(x + 6, 20), galaxy.Index);
            sim.SpawnNode(ore, x + 2, 30, galaxy.Index);
            p.EnteredTheatres |= 1 << galaxy.Index;
        }
        return sim;
    }

    /// <summary>
    /// Plays the bots for that long and fails on any order that moves, trains at or targets an entity of the galaxy.
    /// Returns the orders given per map, to show the bots did play the other maps.
    /// </summary>
    private static int[] PlayOutsideGalaxy(Simulation sim, IBot[] bots, int seconds, System.Action<Simulation, Command>? watch = null)
    {
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        Assert.True(galaxy >= 0);
        var perTheatre = new int[sim.Theatres.Count];
        var commands = new List<Command>();
        int end = sim.Tick + seconds * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < end)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                foreach (int id in c.Units)
                    Assert.False(sim.Get(id) is { Theatre: var t } && t == galaxy, $"{c} at tick {sim.Tick} orders entity {id} of the galaxy");
                if (c.Type == CommandType.Interact)
                    Assert.False(sim.Get(c.TargetId) is { Theatre: var t } && t == galaxy, $"{c} at tick {sim.Tick} targets entity {c.TargetId} of the galaxy");
                if (c.Units.Length > 0 && sim.Get(c.Units[0]) is { } first) perTheatre[first.Theatre]++;
                watch?.Invoke(sim, c);
            }
            sim.Step(commands);
        }
        return perTheatre;
    }

    /// <summary>
    /// Both players opened the stand-in galaxy with their Grand Faisceau, which stands done in the system; the bots then play
    /// four minutes with units of their own idle in the galaxy, and never give them an order.
    /// </summary>
    [Theory]
    [InlineData(BotLevel.VeryEasy)]
    [InlineData(BotLevel.Hard)]
    public void No_bot_orders_an_entity_of_the_galaxy(BotLevel level)
    {
        var sim = StandInGalaxy();
        sim.Run(sim.Content.GreatBeamGraceTicks);
        RaiseBeam(sim, 0);
        RaiseBeam(sim, 1);
        sim.Run(Minutes(5) + Seconds(3));
        Assert.All(sim.Players, p => Assert.True(p.GreatBeamDone, $"player {p.Index} opened the galaxy"));

        var perTheatre = PlayOutsideGalaxy(sim, [BotFactory.CreateBot(level, 0), BotFactory.CreateBot(level, 1)], 4 * 60);
        output.WriteLine($"{level}: orders per map {string.Join(" ", perTheatre)}");
        Assert.True(perTheatre[Simulation.Ground] > 0 && perTheatre[Solar(sim)] > 0, "the bots play the Earth and the system meanwhile");
    }

    /// <summary>
    /// Twenty Segments and every stock in hand, no Grand Faisceau standing: a bot lays one, unless its first already opened
    /// the galaxy (the simulation would let it, but a second one never counts down).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_bot_raises_no_second_great_beam_once_the_galaxy_is_open(bool opened)
    {
        var sim = StandInGalaxy();
        var me = sim.Players[0];
        sim.RaiseSegments(0, 20);
        me.AdvancedMaterials = Fix.FromInt(20000); me.Flux = Fix.FromInt(20000); me.Compute = Fix.FromInt(5000);
        me.OrbitalMass = Fix.FromInt(5000); me.Helium3 = Fix.FromInt(5000);
        me.GreatBeamDone = opened;
        int beam = sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey);
        bool laid = false;

        PlayOutsideGalaxy(sim, [BotFactory.CreateBot(BotLevel.Hard, 0)], 3 * 60, (_, c) => laid |= c.Type == CommandType.Build && c.Player == 0 && c.DefIndex == beam);
        Assert.Equal(!opened, laid);
        Assert.Equal(!opened, sim.FindGreatBeam(0) != null);
    }

    /// <summary>An enemy's complete Grand Faisceau is the fleet's first target, unless it already opened the galaxy and so threatens nothing.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_enemy_great_beam_that_opened_the_galaxy_is_no_target(bool opened)
    {
        var sim = StandInGalaxy();
        var beam = RaiseBeam(sim, 1);
        sim.Players[1].GreatBeamDone = opened;
        var c = new BotContext { Profile = DifficultyProfile.For(BotDifficulty.Hard), Rng = new DetRandom(1) };
        c.Refresh(sim, 0, new List<Command>());
        Assert.Equal(opened ? null : beam, GreatBeamModule.EnemyBeam(c, [beam]));
    }

    /// <summary>
    /// An enemy Grand Faisceau whose countdown runs is the fleet's first target, as a victory is near; in a match with the
    /// galaxy its countdown only opens that map, so it is struck like a Forge, when the fleet is ready.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void With_the_galaxy_an_enemy_countdown_is_no_alarm(bool galaxy)
    {
        var sim = galaxy ? StandInGalaxy() : Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key });
        sim.Run(sim.Content.GreatBeamGraceTicks);
        RaiseBeam(sim, 1);
        sim.Run(Seconds(2));
        Assert.True(sim.Players[1].GreatBeamActive && !sim.GreatBeamWaiting(1), "the countdown runs");
        var c = new BotContext { Profile = DifficultyProfile.For(BotDifficulty.Hard), Rng = new DetRandom(1) };
        c.Refresh(sim, 0, new List<Command>());
        Assert.Equal(galaxy, GreatBeamModule.FarFromCountdown(c, 1));
    }

    /// <summary>
    /// A strong fleet beside its own complete Grand Faisceau guards it while it may still win (decision 83), and strikes the
    /// enemy's Forge again once it opened the galaxy.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_fleet_stops_guarding_a_great_beam_that_opened_the_galaxy(bool opened)
    {
        var sim = StandInGalaxy();
        // Past the first strike minute of the Hard bot (6).
        sim.Run(Minutes(6));
        RaiseBeam(sim, 0);
        sim.Players[0].GreatBeamDone = opened;
        var forge = sim.Entities.First(e => e.Alive && e.Owner == 0 && e.Theatre == Solar(sim) && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);
        int frigate = sim.Content.Units.IndexOf(GameContent.StellarFrigateKey);
        for (int i = 0; i < 12; i++) sim.SpawnUnitNear(frigate, 0, forge);
        var bot = (SkirmishBot)BotFactory.CreateBot(BotLevel.Hard, 0);
        PlayOutsideGalaxy(sim, [bot], 90);
        output.WriteLine($"opened {opened}: strikes on a Forge {bot.SolarAttacks}");
        Assert.Equal(opened, bot.SolarAttacks > 0);
    }

    /// <summary>
    /// The same on the real galaxy of lot 3, opened by both Grand Faisceaux in a match set to age 4. Before lot 3 the
    /// content has no galaxy and the match none (lot 1): nothing to play yet, and the test says so; it plays itself once
    /// the content has the map, and fails if the content has it but the match does not.
    /// </summary>
    [Fact]
    public void No_bot_orders_an_entity_of_the_real_galaxy()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 4, Scenario = ScenarioCatalog.SolarSystem.Key });
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        if (galaxy < 0)
        {
            Assert.False(sim.Content.Theatres.Contains(GameContent.GalaxyTheatre), "the content has a galaxy, the match at age 4 should too");
            output.WriteLine("no galaxy in the content yet (lot 3 of plan-technique-age4.md): nothing to play");
            return;
        }
        sim.Run(sim.Content.GreatBeamGraceTicks);
        RaiseBeam(sim, 0);
        RaiseBeam(sim, 1);
        sim.Run(Minutes(5) + Seconds(3));
        Assert.All(sim.Players, p => Assert.True(p.GreatBeamDone && p.InTheatre(galaxy), $"player {p.Index} entered the galaxy"));
        Assert.Contains(sim.Entities, e => e.Alive && e.Theatre == galaxy && e.Owner == 0);

        var perTheatre = PlayOutsideGalaxy(sim, [BotFactory.CreateBot(BotLevel.Hard, 0), BotFactory.CreateBot(BotLevel.Hard, 1)], 4 * 60);
        output.WriteLine($"orders per map {string.Join(" ", perTheatre)}");
        Assert.True(perTheatre[Simulation.Ground] > 0 && perTheatre[Solar(sim)] > 0, "the bots play the Earth and the system meanwhile");
    }
}
