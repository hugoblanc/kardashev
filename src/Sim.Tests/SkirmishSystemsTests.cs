using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>The skirmish bot and the age 1 systems: research, decrees, genius, Planetary project.</summary>
public class SkirmishSystemsTests(ITestOutputHelper output)
{
    private static (Simulation Sim, List<SimEvent> Projects) Play(ulong seed, IBot first, IBot second, int maxMinutes, GameContent? content = null)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed }, content);
        var bots = new[] { first, second };
        var commands = new List<Command>();
        var projects = new List<SimEvent>();
        while (!sim.IsOver && sim.Tick < maxMinutes * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            foreach (var ev in sim.Events)
                if (ev.Type == SimEventType.PlanetaryProjectStarted) projects.Add(ev);
        }
        return (sim, projects);
    }

    [Fact]
    public void Easy_against_easy_ends_before_45_minutes_with_a_planetary_project()
    {
        var (sim, projects) = Play(1, new SkirmishBot(0, BotDifficulty.VeryEasy, 1), new SkirmishBot(1, BotDifficulty.VeryEasy, 1), 45);
        output.WriteLine($"{sim.Victory} by team {sim.WinningTeam} at {sim.Tick / Simulation.TicksPerSecond / 60} min, projects at {string.Join(", ", projects.ConvertAll(p => p.Tick / Simulation.TicksPerSecond))} s");
        Assert.True(sim.IsOver, "two Easy bots must finish their match");
        Assert.NotEmpty(projects);
        var easy = DifficultyProfile.For(BotDifficulty.VeryEasy);
        // The developing strategy (StrategyPlan.Eager) commits a few minutes sooner.
        int commit = easy.PlanetaryCommitMinute + easy.PlanetaryVictoryDelayMinutes - PlanetaryPlan.EagerMinutes;
        Assert.True(projects[0].Tick >= commit * 60 * Simulation.TicksPerSecond, $"in an age 1 match, Easy commits to the project at minute {commit} at the earliest");
    }

    [Fact]
    public void Balanced_bot_researches_sets_decrees_and_hosts_its_genius()
    {
        // Peaceful: the systems are under test, not the war. With attacks, any change to the bots (the repairs of M13 for
        // seed 1, the ceiling of 500 of lot E3 for seeds 2 and 3) may end the match by conquest before 18 min, one genius unhosted.
        var (sim, _) = Play(1, new SkirmishBot(0, BotDifficulty.Normal, 1) { Peaceful = true }, new SkirmishBot(1, BotDifficulty.Normal, 1) { Peaceful = true }, 18);
        for (int p = 0; p < 2; p++)
        {
            var player = sim.Players[p];
            int techs = 0, decrees = 0;
            for (int t = 0; t < sim.Content.Techs.Count; t++) if (player.HasTech(t)) techs++;
            for (int d = 0; d < sim.Content.Decrees.Count; d++) if (player.DecreeChangedTick(d) != PlayerState.NeverChanged) decrees++;
            output.WriteLine($"p{p}: {techs} techs, {decrees} decrees changed, genius {player.GeniusHosted}");
            Assert.True(techs >= 2, $"p{p} researched {techs} technologies");
            Assert.True(decrees >= 1, $"p{p} never changed a decree");
            Assert.True(player.GeniusHosted, $"p{p} did not host its genius");
        }
    }

    [Fact]
    public void Virtuous_and_predator_bots_keep_to_their_tags()
    {
        var (sim, _) = Play(3, new SkirmishBot(0, BotDifficulty.Hard, 3, BotProfile.Virtuous),
                               new SkirmishBot(1, BotDifficulty.Hard, 3, BotProfile.Predator), 14);
        var forbidden = new[] { EthicsTag.Predatory, EthicsTag.Virtuous };
        for (int p = 0; p < 2; p++)
        {
            int own = 0;
            for (int t = 0; t < sim.Content.Techs.Count; t++)
            {
                if (!sim.Players[p].HasTech(t)) continue;
                Assert.NotEqual(forbidden[p], sim.Content.Techs[t].Tag);
                if (sim.Content.Techs[t].Tag != EthicsTag.Neutral) own++;
            }
            foreach (var decree in sim.Content.Decrees.All)
                Assert.NotEqual(forbidden[p], decree.Options[sim.Players[p].DecreeOption(decree.Index)].Tag);
            Assert.True(own > 0, $"p{p} researched no technology of its own stance");
        }
    }

    /// <summary>Upgrades, strikes and a new technology: nested so that xUnit runs them beside the matches above.</summary>
    public class UpgradesAndStrikes(ITestOutputHelper output)
    {
        [Fact]
        public void Bots_buy_building_upgrades_within_their_prerequisites_and_rivals()
        {
            var (sim, _) = Play(5, new SkirmishBot(0, BotDifficulty.Hard, 5), new SkirmishBot(1, BotDifficulty.Normal, 5, BotProfile.Predator), 20);
            for (int p = 0; p < 2; p++)
            {
                var player = sim.Players[p];
                int upgrades = 0;
                foreach (var tech in sim.Content.Techs.All)
                {
                    if (!player.HasTech(tech.Index)) continue;
                    if (tech.IsUpgrade) upgrades++;
                    if (tech.Requires != null) Assert.True(sim.HasTech(p, tech.Requires), $"p{p}: {tech.Key} without {tech.Requires}");
                    if (tech.Excludes != null) Assert.False(sim.HasTech(p, tech.Excludes), $"p{p}: {tech.Key} with its rival {tech.Excludes}");
                }
                output.WriteLine($"p{p}: {upgrades} upgrades");
                Assert.True(upgrades >= 2, $"p{p} bought {upgrades} building upgrades");
            }
        }

        /// <summary>
        /// The predator used to start several predatory upgrades at once, each judged on the same
        /// cohesion target, and sank into strikes with its genius blocked for good (brain drain).
        /// </summary>
        [Fact]
        public void Predator_bot_keeps_its_cohesion_above_strikes_and_hosts_its_genius()
        {
            var sim = Simulation.Create(new MatchSetup { Seed = 2 });
            // Peaceful: what is checked is the predator's own choices; buildings lost in a war move its cohesion too, and
            // since the bots attack on drawn dates (2026-12-11) that loss falls differently from one change to the next.
            var bots = new IBot[]
            {
                new SkirmishBot(0, BotDifficulty.Normal, 2, BotProfile.Predator) { Peaceful = true },
                new SkirmishBot(1, BotDifficulty.Normal, 2, BotProfile.Virtuous) { Peaceful = true },
            };
            var commands = new List<Command>();
            var lowest = Math.Fix.FromInt(100);
            int predatory = 0;
            while (!sim.IsOver && sim.Tick < 20 * 60 * Simulation.TicksPerSecond)
            {
                commands.Clear();
                foreach (var bot in bots) commands.AddRange(bot.Think(sim));
                sim.Step(commands);
                lowest = Math.Fix.Min(lowest, sim.Players[0].Cohesion);
            }
            foreach (var tech in sim.Content.Techs.All)
                if (sim.Players[0].HasTech(tech.Index) && tech.Tag == EthicsTag.Predatory) predatory++;
            output.WriteLine($"lowest cohesion {lowest}, {predatory} predatory technologies, genius {sim.Players[0].GeniusHosted}");
            Assert.True(lowest >= Math.Fix.FromInt(sim.Content.Rules.StrikesBelow), $"cohesion fell to {lowest}");
            Assert.True(predatory >= 3, $"the predator only took {predatory} predatory technologies");
            Assert.True(sim.Players[0].GeniusHosted, "the predator never hosted its genius");
        }

        [Fact]
        public void A_technology_added_to_the_content_is_researched_without_bot_changes()
        {
            var content = GameContent.CreateDefault();
            content.Add(new TechDef
            {
                Key = "test_irrigation", Name = "Irrigation", Description = "Fermes +40%.", Building = "farm",
                Cost = new(0, 60, 0), ResearchTicks = 20 * Simulation.TicksPerSecond,
                Modifiers = [new(Stat.FarmYield, 40)],
            });
            var (sim, _) = Play(4, new SkirmishBot(0, BotDifficulty.Normal, 4), new SkirmishBot(1, BotDifficulty.VeryEasy, 4), 12, content);
            Assert.True(sim.HasTech(0, "test_irrigation"), "Normal should research a cheap farm technology");
            Assert.True(sim.HasTech(1, "test_irrigation"), "Easy too");
        }
    }
}
