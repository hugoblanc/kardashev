using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

public class SkirmishBotTests(ITestOutputHelper output)
{
    private static Simulation Play(ulong seed, BotDifficulty a, BotDifficulty b, int maxMinutes) =>
        Play(seed, new SkirmishBot(0, a, seed), new SkirmishBot(1, b, seed), maxMinutes);

    private static Simulation Play(ulong seed, IBot first, IBot second, int maxMinutes) =>
        Run(Simulation.Create(new MatchSetup { Seed = seed }), maxMinutes, null, first, second);

    /// <summary>The age 2 start: both players with their Earth base and their Dock in orbit.</summary>
    private static Simulation Orbit(ulong seed) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });

    private static Simulation Run(Simulation sim, int maxMinutes, List<SimEvent>? events, params IBot[] bots)
    {
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < maxMinutes * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            events?.AddRange(sim.Events);
        }
        return sim;
    }

    [Fact]
    public void Normal_against_normal_ends_within_45_minutes()
    {
        var sim = Play(1, BotDifficulty.Normal, BotDifficulty.Normal, 45);
        output.WriteLine($"winner team {sim.WinningTeam} after {sim.Tick / Simulation.TicksPerSecond / 60} min");
        Assert.True(sim.IsOver, "the match must end before 45 minutes");
        Assert.True(sim.WinningTeam >= 0);
    }

    [Fact]
    public void Hard_beats_easy()
    {
        var sim = Play(2, BotDifficulty.Easy, BotDifficulty.Hard, 45);
        Assert.Equal(1, sim.WinningTeam);
    }

    [Fact]
    public void Same_seed_gives_the_same_match()
    {
        var a = Play(5, BotDifficulty.Hard, BotDifficulty.Normal, 6);
        var b = Play(5, BotDifficulty.Hard, BotDifficulty.Normal, 6);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
    }

    [Fact]
    public void Easy_waits_for_its_first_attack_minute_and_sends_small_spaced_waves()
    {
        var easy = new SkirmishBot(0, BotDifficulty.Easy, 3);
        Play(3, easy, new SkirmishBot(1, BotDifficulty.Easy, 3), 30);
        output.WriteLine(string.Join(", ", easy.Waves));
        Assert.NotEmpty(easy.Waves);
        Assert.True(easy.Waves[0].Second >= easy.Profile.FirstAttackMinute * 60);
        Assert.True(easy.Profile.FirstAttackMinute > DifficultyProfile.For(BotDifficulty.Normal).FirstAttackMinute, "Easy attacks later than Normal");
        foreach (var w in easy.Waves)
            Assert.True(w.Pop <= easy.Profile.MaxWavePop + (w.Second / 60 - easy.Profile.FirstAttackMinute) + 2, $"wave of {w.Pop} pop at {w.Second}s");
        for (int i = 1; i < easy.Waves.Count; i++) Assert.True(easy.Waves[i].Second - easy.Waves[i - 1].Second >= easy.Profile.WaveIntervalSeconds);
    }

    /// <summary>
    /// Hugo's 2026-12-09 match: an Easy bot that mined far forests without a Mine and never reached space felt like
    /// playing alone. Easy is easy through its army only: it mines by Mines, fills its workers and opens the orbit.
    /// </summary>
    [Fact]
    public void Easy_builds_mines_and_opens_the_orbit()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 1, MaxAge = 2 });
        var bots = new[] { new SkirmishBot(0, BotDifficulty.Easy, 1), new SkirmishBot(1, BotDifficulty.Easy, 1) };
        var events = new List<SimEvent>();
        Run(sim, 27, events, bots);
        int mine = sim.Content.Buildings.IndexOf("mine");
        foreach (var p in sim.Players)
        {
            var opened = events.FirstOrDefault(e => e.Type == SimEventType.PlanetaryProjectCompleted && e.B == p.Index);
            output.WriteLine($"p{p.Index}: orbit at {(opened.Type == SimEventType.PlanetaryProjectCompleted ? opened.Tick / Simulation.TicksPerSecond : -1)} s");
            Assert.Contains(sim.Entities, e => e.Owner == p.Index && e.Kind == EntityKind.Building && e.DefIndex == mine);
            Assert.True(p.PlanetaryDone, $"p{p.Index} opened the orbit within 27 minutes");
        }
    }

    [Fact]
    public void Factory_gives_each_level_with_its_stance()
    {
        var bot = BotFactory.CreateBot(BotLevel.Hard, 1, BotProfile.Virtuous);
        var hard = Assert.IsType<SkirmishBot>(bot);
        Assert.Equal(1, hard.Player);
        Assert.Equal(BotDifficulty.Hard, hard.Profile.Level);
        Assert.Equal(BotProfile.Virtuous, hard.Stance);
        Assert.IsType<BasicBot>(BotFactory.CreateBot(BotLevel.Basic, 0));
    }

    [Fact]
    public void Stance_bots_run_the_age_1_systems()
    {
        var sim = Play(4, new SkirmishBot(0, BotDifficulty.Normal, 4, BotProfile.Virtuous),
                          new SkirmishBot(1, BotDifficulty.Normal, 4, BotProfile.Predator), 12);
        int tax = sim.Content.Decrees.IndexOf("tax");
        Assert.NotEqual(sim.Players[0].DecreeOption(tax), sim.Players[1].DecreeOption(tax));
    }

    // Orbit (lot 7b) --------------------------------------------------------------------------------

    /// <summary>The orbit start (lot 7b): matches and the triangle, nested so that xUnit runs them beside the others.</summary>
    public class OrbitMatches(ITestOutputHelper output)
    {
        /// <summary>
        /// The case of lot 4: on the orbit start, two Hard bots used to draw, the loser's Dock keeping it alive. The
        /// headless default seed (1), not one picked to pass: over seeds 1 to 10, the draw rate is in rapport-age2-lot7c.md.
        /// </summary>
        [Fact]
        public void Hard_against_hard_ends_on_the_orbit_start()
        {
            var events = new List<SimEvent>();
            var sim = Run(Orbit(1), 35, events, new SkirmishBot(0, BotDifficulty.Hard, 1), new SkirmishBot(1, BotDifficulty.Hard, 1));
            var lost = events.Where(e => e.Type == SimEventType.TheatreLost).Select(e => $"p{e.B} map {e.C} at {e.Tick / Simulation.TicksPerSecond} s").ToList();
            output.WriteLine($"winner team {sim.WinningTeam} after {sim.Tick / Simulation.TicksPerSecond / 60} min; lost: {string.Join(", ", lost)}");
            Assert.True(sim.IsOver, "the match must end before 35 minutes");
            Assert.True(sim.WinningTeam >= 0);
            // Not decided on the Earth alone: a map fell before the last one.
            Assert.NotEmpty(lost);
        }

        [Fact]
        public void Hard_beats_easy_on_the_orbit_start()
        {
            var sim = Run(Orbit(2), 30, null, new SkirmishBot(0, BotDifficulty.Easy, 2), new SkirmishBot(1, BotDifficulty.Hard, 2));
            Assert.Equal(1, sim.WinningTeam);
        }

        /// <summary>
        /// The triangle (lot 6b): facing Frégates, a Hard bot trains Torpilleurs; facing Torpilleurs, Chasseurs. The enemy
        /// ships stay by their own Dock, so the fleet only reads them.
        /// </summary>
        [Theory]
        [InlineData(GameContent.FrigateKey, GameContent.TorpedoKey)]
        [InlineData(GameContent.TorpedoKey, GameContent.FighterKey)]
        public void The_fleet_counters_what_the_enemy_fields(string enemyShip, string counter)
        {
            var sim = Orbit(5);
            int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
            var enemyDock = sim.Entities.Single(e => e.Alive && e.Owner == 1 && e.Theatre == orbit && e.Kind == EntityKind.Building);
            sim.Give(1, SystemsTestUtil.Each(20000));
            int ship = sim.Content.Units.IndexOf(enemyShip);
            sim.RunCollect(Minutes(2), [.. Enumerable.Range(0, 3).Select(_ => Command.Train(1, enemyDock.Id, ship))]);
            Assert.Equal(3, sim.Entities.Count(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == enemyShip));
            sim.Give(0, SystemsTestUtil.Each(20000));
            var bot = new SkirmishBot(0, BotDifficulty.Hard, 5);
            var trained = new Dictionary<string, int>();
            var seen = new HashSet<int>();
            while (sim.Tick < Minutes(7))
            {
                sim.Step(bot.Think(sim));
                foreach (var e in sim.Entities)
                    if (e.Alive && e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Unit && seen.Add(e.Id))
                        trained[sim.UnitDef(e).Key] = trained.GetValueOrDefault(sim.UnitDef(e).Key) + 1;
            }
            output.WriteLine(string.Join(", ", trained.Select(kv => $"{kv.Key}={kv.Value}")));
            int ships = trained.Where(kv => kv.Key is GameContent.FighterKey or GameContent.FrigateKey or GameContent.TorpedoKey).Sum(kv => kv.Value);
            Assert.True(trained.GetValueOrDefault(counter) * 2 > ships, $"mostly {counter}");
        }

        /// <summary>Facing Frégates with no Compute for a Torpilleur, the bot still trains other ships rather than none.</summary>
        [Fact]
        public void Without_compute_the_fleet_trains_the_next_best_ship()
        {
            var sim = Orbit(5);
            int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
            var enemyDock = sim.Entities.Single(e => e.Alive && e.Owner == 1 && e.Theatre == orbit && e.Kind == EntityKind.Building);
            sim.Give(1, SystemsTestUtil.Each(20000));
            int frigate = sim.Content.Units.IndexOf(GameContent.FrigateKey);
            sim.RunCollect(Minutes(2), [.. Enumerable.Range(0, 3).Select(_ => Command.Train(1, enemyDock.Id, frigate))]);
            sim.Give(0, new Content.Cost(20000, 20000, 20000, AdvancedMaterials: 20000, OrbitalMass: 20000));
            sim.Players[0].Compute = Math.Fix.Zero;
            var bot = new SkirmishBot(0, BotDifficulty.Hard, 5);
            bool Warship(Entities.Entity e) => e.Alive && e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Unit && !sim.UnitDef(e).CanGather;
            int before = sim.Entities.Count(Warship);
            int end = sim.Tick + Minutes(1);
            while (sim.Tick < end)
            {
                sim.Players[0].Compute = Math.Fix.Zero;
                sim.Step(bot.Think(sim));
            }
            Assert.True(sim.Entities.Count(Warship) > before, "a ship trained without Compute");
        }
    }

    /// <summary>The orbit start: strikes, guards and the ways back, nested like <see cref="OrbitMatches"/>.</summary>
    public class OrbitReturns(ITestOutputHelper output)
    {
        /// <summary>A shielded enemy Dock is no target: the fleet would only park on the enemy's doorstep. Unshielded, it is struck.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_fleet_does_not_strike_a_shielded_dock(bool shielded)
        {
            var sim = Orbit(5);
            int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
            var enemyDock = sim.Entities.Single(e => e.Alive && e.Owner == 1 && e.Theatre == orbit && e.Kind == EntityKind.Building);
            sim.Give(0, SystemsTestUtil.Each(20000));
            var bot = new SkirmishBot(0, BotDifficulty.Hard, 5);
            while (sim.Tick < Minutes(12) && !sim.IsOver)
            {
                if (shielded) enemyDock.ShieldUntilTick = sim.Tick + Simulation.ArrivalShieldTicks;
                sim.Step(bot.Think(sim));
            }
            output.WriteLine($"shielded={shielded}: {bot.OrbitAttacks} strikes");
            if (shielded) Assert.Equal(0, bot.OrbitAttacks);
            else Assert.True(bot.OrbitAttacks > 0);
        }

        /// <summary>
        /// No enemy left on the Earth: the land army stays a guard (30 population, plus one round of queues) and the credits
        /// go to the fleet. With the enemy still there, the same bot and stock rebuild a much bigger army.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Without_an_enemy_on_the_earth_the_land_army_stops_at_a_guard(bool enemyOnEarth)
        {
            var sim = Orbit(6);
            if (!enemyOnEarth) sim.RunCollect(2, Command.Delete(1, [sim.Hq(1).Id]));
            bool Land(Entities.Entity e) => e.Alive && e.Owner == 0 && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Unit && !sim.UnitDef(e).CanGather;
            foreach (var e in sim.Entities.Where(Land).Skip(5).ToList()) e.Hp = 0;
            sim.Give(0, SystemsTestUtil.Each(20000));
            Run(sim, 6, null, new SkirmishBot(0, BotDifficulty.Hard, 6));
            int pop = sim.Entities.Where(Land).Sum(e => sim.UnitDef(e).Pop);
            output.WriteLine($"enemy on the Earth={enemyOnEarth}: land army {pop} pop, over={sim.IsOver}");
            if (enemyOnEarth) Assert.True(pop > 60, $"{pop}");
            else Assert.InRange(pop, 20, 50);
        }

        /// <summary>The Dock falls: the bot raises a Pas de tir on the Earth and comes back with a Station module.</summary>
        [Fact]
        public void A_bot_that_loses_its_dock_comes_back_to_the_orbit()
        {
            var sim = Orbit(4);
            int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
            var dock = sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Building);
            sim.RunCollect(2, Command.Delete(0, [dock.Id]));
            Assert.False(sim.Players[0].InTheatre(orbit));
            // The whole way back is paid from the Earth: Advanced materials from the Nanofabrique, a Pas de tir, 400 Orbital
            // mass at 60 a minute, then the module's two minutes.
            Run(sim, 15, null, new SkirmishBot(0, BotDifficulty.Hard, 4));
            Assert.True(sim.Players[0].InTheatre(orbit), "a Station module brought a Dock back");
        }

        /// <summary>The Earth falls: the bot sends a Return capsule from its Dock and raises its Centre de gouvernement again.</summary>
        [Fact]
        public void A_bot_that_loses_the_earth_comes_back_to_it()
        {
            var sim = Orbit(4);
            sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id]));
            Assert.False(sim.Players[0].InTheatre(Simulation.Ground));
            var bot = new SkirmishBot(0, BotDifficulty.Normal, 4);
            var commands = new List<Command>();
            int back = -1;
            while (sim.Tick < 10 * 60 * Simulation.TicksPerSecond && back < 0)
            {
                commands.Clear();
                commands.AddRange(bot.Think(sim));
                sim.Step(commands);
                if (sim.Players[0].InTheatre(Simulation.Ground)) back = sim.Tick;
                if (sim.Tick % (60 * Simulation.TicksPerSecond) == 0)
                    output.WriteLine($"{sim.Tick / (60 * Simulation.TicksPerSecond)}m matav={sim.Players[0].AdvancedMaterials} he3={sim.Players[0].Helium3} masse={sim.Players[0].OrbitalMass}");
            }
            output.WriteLine($"back on the Earth at {back / Simulation.TicksPerSecond} s");
            Run(sim, back / (60 * Simulation.TicksPerSecond) + 3, null, bot);
            Assert.True(sim.Players[0].InTheatre(Simulation.Ground), "a Return capsule brought a site back");
            Assert.Contains(sim.Entities, e => e.Alive && e.Owner == 0 && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Building && e.IsComplete);
        }
    }
}
