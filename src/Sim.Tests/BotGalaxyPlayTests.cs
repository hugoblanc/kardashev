using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots in the galaxy (plan-technique-age4.md, lot 7b), from the "galaxie" start: they take stars and raise a Portal,
/// every order stays on the map of the units it names, a match of bots ends by a victory of the galaxy, and the ethics of
/// the bot show in the galaxy (ruins studied or plundered, the Siphon, the side of its upgrades). Who wins and how fast
/// is measured in headless (--nation-table --start-age 4, --series --scenario galaxie), not here.
/// </summary>
public class BotGalaxyPlayTests(ITestOutputHelper output)
{
    private static Simulation GalaxyStart(ulong seed = 7) => Simulation.Create(new MatchSetup
    {
        Seed = seed, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key,
        Players = [new PlayerSetup("usa", 0), new PlayerSetup("china", 1)],
    });

    private static int Count(Simulation sim, int player, string key, bool completeOnly = true) => sim.Entities.Count(e =>
        e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == key && (!completeOnly || e.IsComplete));

    /// <summary>
    /// Plays the bots, checking every order as BotSolarTests does: the units it names are the bot's own and stand on one map,
    /// what it targets or raises is on that map. Calls <paramref name="minute"/> once a minute; returns the orders per map.
    /// </summary>
    private static int[] Play(Simulation sim, IBot[] bots, int seconds, System.Action<int>? minute = null, System.Action<Command>? watch = null)
    {
        var perTheatre = new int[sim.Theatres.Count];
        var commands = new List<Command>();
        int end = sim.Tick + seconds * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < end)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                int map = -1;
                foreach (int id in c.Units)
                {
                    var e = sim.Get(id);
                    Assert.True(e is { Alive: true } && e.Owner == c.Player, $"{c} at tick {sim.Tick} names entity {id}, not a live one of player {c.Player}");
                    Assert.True(map < 0 || e!.Theatre == map, $"{c} at tick {sim.Tick} mixes units of two maps");
                    map = e!.Theatre;
                }
                // A target already gone is an order the simulation ignores (as in BotOrbitTests).
                if (c.Type == CommandType.Interact && sim.Get(c.TargetId) is { } t)
                    Assert.True(t.Theatre == map,
                        $"{c} at tick {sim.Tick} targets entity {c.TargetId} on another map ({Describe(sim, c.Units[0])} to {Describe(sim, c.TargetId)})");
                if (c.Type == CommandType.Build)
                    Assert.Equal(sim.Theatres[map].Def.Key, sim.Content.Buildings[c.DefIndex].Theatre);
                if (map >= 0) perTheatre[map]++;
                watch?.Invoke(c);
            }
            sim.Step(commands);
            if (minute != null && sim.Tick % (60 * Simulation.TicksPerSecond) == 0) minute(sim.Tick / (60 * Simulation.TicksPerSecond));
        }
        return perTheatre;
    }

    private static string Describe(Simulation sim, int id) => sim.Get(id) is not { } e ? $"#{id} gone"
        : $"#{id} {(e.Kind == EntityKind.Building ? sim.BuildingDef(e).Key : e.Kind == EntityKind.Unit ? sim.UnitDef(e).Key : e.Kind.ToString())} of p{e.Owner} on {sim.Theatres[e.Theatre].Def.Key}";

    /// <summary>
    /// Two Normal bots: within three minutes each holds the three stars of its start zone, within ten more than that, and
    /// one of them has a Portal standing; meanwhile they play the four maps, each order on one map.
    /// </summary>
    [Fact]
    public void Normal_bots_hold_stars_and_raise_a_portal_within_ten_minutes()
    {
        var sim = GalaxyStart();
        var held = new int[2][];
        held[0] = new int[11]; held[1] = new int[11];
        var orders = Play(sim, [BotFactory.CreateBot(BotLevel.Normal, 0), BotFactory.CreateBot(BotLevel.Normal, 1)], 10 * 60, m =>
        {
            for (int p = 0; p < 2; p++) held[p][m] = sim.StarsHeld(p);
            output.WriteLine($"{m} min: stars {sim.StarsHeld(0)} / {sim.StarsHeld(1)}, Portals {Count(sim, 0, GameContent.PortalKey)} / {Count(sim, 1, GameContent.PortalKey)}");
        });
        output.WriteLine($"orders per map {string.Join(" ", orders)}");
        Assert.All(orders, n => Assert.True(n > 0, "the bots give orders on each of the four maps"));
        for (int p = 0; p < 2; p++)
        {
            Assert.True(held[p][3] >= 3, $"player {p} holds its three home stars at 3 min ({held[p][3]})");
            Assert.True(held[p].Max() > 3, $"player {p} takes stars beyond its start zone");
        }
        Assert.True(Count(sim, 0, GameContent.PortalKey) + Count(sim, 1, GameContent.PortalKey) > 0, "a Portal stands");
    }

    /// <summary>A Normal bot against a Hard one, from the galaxy's start: the match ends within 30 minutes by a victory of the galaxy or a conquest.</summary>
    [Fact]
    public void A_match_of_bots_at_age_4_ends_with_a_real_victory()
    {
        var sim = GalaxyStart(seed: 3);
        Play(sim, [BotFactory.CreateBot(BotLevel.Normal, 0), BotFactory.CreateBot(BotLevel.Hard, 1)], 30 * 60);
        output.WriteLine($"over {sim.IsOver} at {sim.Tick / 1200} min, {sim.Victory}, team {sim.WinningTeam}");
        Assert.True(sim.IsOver, "the match is over");
        Assert.Contains(sim.Victory, new[] { VictoryKind.TypeIII, VictoryKind.Transcendence, VictoryKind.Conquest });
    }

    /// <summary>
    /// A virtuous Hard bot against a predatory one: the virtuous studies ruins and never plunders, buys the virtuous upgrades of
    /// the galaxy; the predator plunders, siphons its weakest star, buys the predatory ones.
    /// </summary>
    [Fact]
    public void The_ethics_of_a_bot_shows_in_the_galaxy()
    {
        var sim = GalaxyStart();
        int virtuous = 0, predator = 1;
        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, virtuous, BotProfile.Virtuous), BotFactory.CreateBot(BotLevel.Hard, predator, BotProfile.Predator)], 12 * 60);
        bool Studied(int p) => sim.Ruins.Any(r => r.StudyEndsTick(p) >= 0);
        bool Plundered(int p) => sim.Ruins.Any(r => r.PillagedBy == p);
        bool Bought(int p, EthicsTag tag) => sim.Content.Techs.All.Any(t => t.Age == 4 && t.IsUpgrade && t.Tag == tag && sim.Players[p].HasTech(t.Index));
        output.WriteLine($"virtuous: studied {Studied(virtuous)} plundered {Plundered(virtuous)} siphoned {sim.StarsSiphonedBy(virtuous)} virtuous upgrade {Bought(virtuous, EthicsTag.Virtuous)}");
        output.WriteLine($"predator: studied {Studied(predator)} plundered {Plundered(predator)} siphoned {sim.StarsSiphonedBy(predator)} predatory upgrade {Bought(predator, EthicsTag.Predatory)}");
        Assert.True(Studied(virtuous) && !Plundered(virtuous), "the virtuous bot studies and never plunders");
        Assert.Equal(0, sim.StarsSiphonedBy(virtuous));
        Assert.True(Bought(virtuous, EthicsTag.Virtuous) && !Bought(virtuous, EthicsTag.Predatory));
        Assert.True(Plundered(predator), "the predator plunders a ruin");
        Assert.True(sim.StarsSiphonedBy(predator) > 0, "the predator siphons a star");
        Assert.True(Bought(predator, EthicsTag.Predatory) && !Bought(predator, EthicsTag.Virtuous));
    }
}
