using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots in the solar system (plan-technique-age3.md, lot 7b), as short invariants from the "systeme" start: they raise
/// Segments early, every order stays on the map of the unit it moves, a bot left with only the system flies home by the
/// Return shuttle, a bot that lost the system comes back by the Swarm seed, and none lays the Great Beam before 20 Segments
/// stand. Who wins and how fast is measured in headless (lot 10), not here.
/// </summary>
public class BotSolarTests(ITestOutputHelper output)
{
    private static Simulation SystemStart(GameContent? content = null, ulong seed = 7) =>
        Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 3, Scenario = ScenarioCatalog.SolarSystem.Key }, content);

    private static void WithoutDataCenter(Simulation sim)
    {
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.DataCenterKey)) e.Hp = 0;
        sim.Step([]);
    }

    private static int Solar(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre);

    private static int Segments(Simulation sim, int player, bool completeOnly) => sim.Entities.Count(e =>
        e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.SwarmSegmentKey && (!completeOnly || e.IsComplete));

    /// <summary>
    /// Plays the bots for that long, checking every order: the units it moves exist and stand on one map, what it targets or
    /// raises is on that same map, and a production is asked of a building of the bot. Returns the orders given per map.
    /// </summary>
    private static int[] Play(Simulation sim, IBot?[] bots, int seconds, System.Func<Simulation, bool>? until = null,
        System.Action<Simulation, Command>? watch = null)
    {
        var perTheatre = new int[sim.Theatres.Count];
        var commands = new List<Command>();
        int end = sim.Tick + seconds * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < end && !(until?.Invoke(sim) ?? false))
        {
            commands.Clear();
            foreach (var bot in bots) if (bot != null) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                CheckOnOneMap(sim, c);
                watch?.Invoke(sim, c);
                if (c.Units.Length > 0 && sim.Get(c.Units[0]) is { } first) perTheatre[first.Theatre]++;
            }
            sim.Step(commands);
        }
        return perTheatre;
    }

    private static void CheckOnOneMap(Simulation sim, Command c)
    {
        int map = -1;
        foreach (int id in c.Units)
        {
            var e = sim.Get(id);
            Assert.True(e is { Alive: true } && e.Owner == c.Player, $"{c} at tick {sim.Tick} names entity {id}, not a live one of player {c.Player}");
            Assert.True(map < 0 || e!.Theatre == map, $"{c} at tick {sim.Tick} mixes units of two maps");
            map = e!.Theatre;
        }
        if (c.Type == CommandType.Interact)
            Assert.True(sim.Get(c.TargetId) is { } t && t.Theatre == map, $"{c} at tick {sim.Tick} targets entity {c.TargetId} on another map than its units");
        if (c.Type == CommandType.Build)
            Assert.Equal(sim.Theatres[map].Def.Key, sim.Content.Buildings[c.DefIndex].Theatre);
        if (c.Type == CommandType.Train)
        {
            Assert.Equal(EntityKind.Building, sim.Get(c.Units[0])!.Kind);
            Assert.Contains(sim.Content.Units[c.DefIndex].Key, sim.Trains(sim.Get(c.Units[0])!));
        }
    }

    [Theory]
    [InlineData(BotLevel.VeryEasy)]
    [InlineData(BotLevel.Normal)]
    [InlineData(BotLevel.Hard)]
    public void A_bot_raises_a_segment_within_three_minutes_and_orders_each_unit_on_its_own_map(BotLevel level)
    {
        var sim = SystemStart();
        var perTheatre = Play(sim, [BotFactory.CreateBot(level, 0), BotFactory.CreateBot(level, 1)], 3 * 60);
        output.WriteLine($"{level}: Segments {Segments(sim, 0, true)} and {Segments(sim, 1, true)}, orders per map {string.Join(" ", perTheatre)}");
        Assert.All(sim.Players, p => Assert.True(Segments(sim, p.Index, completeOnly: true) >= 1, $"{level}: player {p.Index} has no Segment at 3 minutes"));
        Assert.True(perTheatre[Solar(sim)] > 0, "the bots order their units of the system");
    }

    /// <summary>Earth and orbit lost (every building there felled): the bot flies home from its Forge by the Return shuttle.</summary>
    [Theory]
    [InlineData(BotLevel.VeryEasy)]
    [InlineData(BotLevel.Hard)]
    public void A_bot_reduced_to_the_system_flies_back_to_the_orbit_by_the_return_shuttle(BotLevel level)
    {
        var sim = SystemStart();
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre != Solar(sim))) e.Hp = 0;
        sim.Step([]);
        Assert.True(sim.Players[0].InTheatre(Solar(sim)) && !sim.Players[0].InTheatre(orbit) && !sim.Players[0].InTheatre(Simulation.Ground));

        var shuttle = sim.Content.Units.IndexOf(GameContent.ReturnShuttleKey);
        bool trained = false;
        Play(sim, [BotFactory.CreateBot(level, 0), null], 3 * 60, s => s.Players[0].InTheatre(orbit),
            (_, c) => trained |= c.Type == CommandType.Train && c.Player == 0 && c.DefIndex == shuttle);
        Assert.True(trained, "the bot trains a Return shuttle");
        Assert.True(sim.Players[0].InTheatre(orbit), $"{level}: back on the orbit within 3 minutes");
    }

    /// <summary>
    /// Every Forge felled, with just the Swarm seed's price in stock: the bot keeps it away from the Earth and the orbit
    /// (which spend the same stocks and think first), trains the seed at its Dock and lands again.
    /// </summary>
    [Fact]
    public void A_bot_that_lost_the_system_comes_back_by_a_swarm_seed()
    {
        var sim = SystemStart();
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Theatre == Solar(sim) && e.Kind == EntityKind.Building)) e.Hp = 0;
        sim.Step([]);
        Assert.False(sim.Players[0].InTheatre(Solar(sim)));
        var me = sim.Players[0];
        var price = sim.UnitCost(0, sim.Content.Units[GameContent.SwarmSeedKey]);
        me.AdvancedMaterials = Fix.FromInt(price.AdvancedMaterials + 10); me.OrbitalMass = Fix.FromInt(price.OrbitalMass + 10);
        me.Compute = Fix.FromInt(price.Compute + 10);

        var seed = sim.Content.Units.IndexOf(GameContent.SwarmSeedKey);
        bool trained = false;
        Play(sim, [BotFactory.CreateBot(BotLevel.Normal, 0), null], 4 * 60, s => s.Players[0].InTheatre(Solar(s)),
            (_, c) => trained |= c.Type == CommandType.Train && c.Player == 0 && c.DefIndex == seed);
        Assert.True(trained, "the bot trains a Swarm seed");
        Assert.True(sim.Players[0].InTheatre(Solar(sim)), "back in the system within 4 minutes");
    }

    /// <summary>
    /// The Great Beam of lot 6c: the bot lays its site only once 20 of its Segments stand finished, and does lay it then
    /// (stocks given, so the test does not wait on mining).
    /// </summary>
    [Fact]
    public void A_bot_lays_the_great_beam_only_once_twenty_segments_stand()
    {
        var content = GameContent.CreateDefault();
        var sim = SystemStart(content);
        var me = sim.Players[0];
        me.AdvancedMaterials = Fix.FromInt(20000); me.Flux = Fix.FromInt(20000); me.Compute = Fix.FromInt(5000);
        me.OrbitalMass = Fix.FromInt(5000); me.Helium3 = Fix.FromInt(5000);
        int beam = content.Buildings.IndexOf(GameContent.GreatBeamKey), laidAt = -1;

        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, 0), null], 12 * 60, _ => laidAt >= 0, (s, c) =>
        {
            if (c.Type != CommandType.Build || c.DefIndex != beam) return;
            Assert.True(Segments(s, 0, completeOnly: true) >= 20, $"Great Beam laid with {Segments(s, 0, completeOnly: true)} Segments finished");
            laidAt = s.Tick;
        });
        output.WriteLine($"Great Beam laid at {laidAt / Simulation.TicksPerSecond} s, Segments {Segments(sim, 0, true)}");
        Assert.True(laidAt >= 0, "the bot lays the Great Beam once 20 Segments stand");
        // The order is not enough: the site must stand on the bot's slot (a refused Build changes nothing).
        Assert.NotNull(sim.FindGreatBeam(0));
    }

    private static Simulation RichSystemStart()
    {
        var sim = SystemStart();
        var me = sim.Players[0];
        me.AdvancedMaterials = Fix.FromInt(20000); me.Flux = Fix.FromInt(20000); me.Compute = Fix.FromInt(5000);
        me.OrbitalMass = Fix.FromInt(5000); me.Helium3 = Fix.FromInt(5000);
        return sim;
    }

    private static TechDef? SystemUpgrade(Simulation s, Command c) =>
        c.Type == CommandType.Research && s.Content.Techs[c.DefIndex] is { Age: 3, IsUpgrade: true } tech ? tech : null;

    /// <summary>Once the economy stands, a Balanced bot buys the neutral upgrades of the system's buildings, and only those.</summary>
    [Fact]
    public void A_balanced_bot_buys_the_neutral_system_upgrades()
    {
        var sim = RichSystemStart();
        var bought = new List<string>();
        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, 0), null], 12 * 60, _ => bought.Count >= 2, (s, c) =>
        {
            if (SystemUpgrade(s, c) is not { } tech) return;
            Assert.Equal(EthicsTag.Neutral, tech.Tag);
            bought.Add(tech.Key);
        });
        output.WriteLine($"upgrades: {string.Join(", ", bought)}");
        Assert.True(bought.Count >= 2, "two neutral upgrades of the system bought");
    }

    /// <summary>
    /// A Predator bot takes its side of the upgrades only when the Cohesion lost, added to the research under way, keeps
    /// its target at or above the strike threshold.
    /// </summary>
    [Fact]
    public void A_predator_bot_buys_no_upgrade_that_brings_strikes()
    {
        var sim = RichSystemStart();
        int predatory = 0;
        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, 0, BotProfile.Predator), null], 15 * 60, watch: (s, c) =>
        {
            if (SystemUpgrade(s, c) is not { Tag: EthicsTag.Predatory } tech) return;
            double target = s.Players[0].CohesionTarget.ToIntFloor() + Bots.Skirmish.SystemValuation.CohesionPoints(tech.Modifiers);
            foreach (var b in s.Entities.Where(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building))
                foreach (int t in b.ResearchQueue) target += Bots.Skirmish.SystemValuation.CohesionPoints(s.Content.Techs[t].Modifiers);
            Assert.True(target >= s.Content.Rules.StrikesBelow, $"{tech.Key} started with a planned Cohesion target of {target}");
            predatory++;
        });
        output.WriteLine($"predatory upgrades started: {predatory}");
    }

    /// <summary>System lost and no Compute in stock: the bot asks its Earth for a Centre de données, which makes the Compute of the Swarm seed.</summary>
    [Fact]
    public void A_bot_that_lost_the_system_without_compute_wants_a_data_center()
    {
        var sim = SystemStart();
        WithoutDataCenter(sim); // the age 3 start gives one: this bot never raised it
        Assert.Null(Bots.Skirmish.SolarModule.EarthWish(sim, 0));
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Theatre == Solar(sim) && e.Kind == EntityKind.Building)) e.Hp = 0;
        sim.Step([]);
        sim.Players[0].Compute = Fix.Zero;
        Assert.Equal(GameContent.DataCenterKey, Bots.Skirmish.SolarModule.EarthWish(sim, 0));
        sim.Players[0].Compute = Fix.FromInt(1000);
        Assert.Null(Bots.Skirmish.SolarModule.EarthWish(sim, 0));
    }

    /// <summary>
    /// The fleet of lot 6b through the extension point: with stocks given, the bot raises a Chantier stellaire, trains
    /// ships of the line and Voiles for raids, and a Lance-faisceau by the ring.
    /// </summary>
    [Fact]
    public void A_bot_raises_a_yard_and_fields_a_fleet_with_raiders()
    {
        var sim = SystemStart();
        var me = sim.Players[0];
        me.AdvancedMaterials = Fix.FromInt(20000); me.Flux = Fix.FromInt(20000); me.Compute = Fix.FromInt(5000); me.Helium3 = Fix.FromInt(5000);
        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, 0), null], 8 * 60);
        int Count(string key) => sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.Theatre == Solar(sim)
            && (e.Kind == EntityKind.Building ? sim.BuildingDef(e).Key : sim.UnitDef(e).Key) == key);
        string[] line = [GameContent.CorvetteKey, GameContent.DroneSwarmKey, GameContent.StellarFrigateKey];
        output.WriteLine($"yards {Count(GameContent.StellarYardKey)}, line {line.Sum(Count)}, sails {Count(GameContent.SolarSailKey)}, lances {Count(GameContent.BeamLanceKey)}");
        Assert.True(Count(GameContent.StellarYardKey) >= 1, "a Chantier stellaire");
        Assert.True(line.Sum(Count) >= 3, "ships of the line");
        Assert.True(Count(GameContent.SolarSailKey) >= 1, "Voiles for raids");
        Assert.True(Count(GameContent.BeamLanceKey) >= 1, "a Lance-faisceau");
    }

    /// <summary>Enemy ships at the door before the bot has a yard: nothing to train against them yet, and nothing breaks.</summary>
    [Theory]
    [InlineData(BotLevel.Normal)]
    [InlineData(BotLevel.Hard)]
    public void Enemy_ships_before_any_yard_break_nothing(BotLevel level)
    {
        var sim = SystemStart();
        var forge = sim.Entities.First(e => e.Owner == 0 && e.Theatre == Solar(sim) && e.Kind == EntityKind.Building);
        for (int i = 0; i < 3; i++)
            sim.SpawnUnit(sim.Content.Units.IndexOf(GameContent.CorvetteKey), 1, FixVec2.TileCenter(forge.TileX + 8 + i, forge.TileY + 8), Solar(sim));
        Play(sim, [BotFactory.CreateBot(level, 0), null], 60);
        Assert.DoesNotContain(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarYardKey);
    }

    /// <summary>Complete Segments on the player's free slots until <paramref name="count"/> stand.</summary>
    private static void RaiseSegments(Simulation sim, int player, int count) => sim.RaiseSegments(player, count);

    /// <summary>
    /// An enemy Great Beam counting down wins the match in 5 minutes: the bot's fleet leaves everything for it, even two
    /// enemy Corvettes at its home Forge, and an age 3 match between bots ends. One still waiting for the bot's grace in
    /// the system (lot 0) wins nothing yet: the fleet first deals with the Corvettes at home.
    /// </summary>
    [Theory]
    [InlineData(BotLevel.Normal, false)]
    [InlineData(BotLevel.Hard, false)]
    [InlineData(BotLevel.Hard, true)]
    public void A_bot_fleet_strikes_an_enemy_great_beam_in_countdown(BotLevel level, bool waiting)
    {
        var sim = SystemStart();
        if (!waiting) sim.Run(sim.Content.GreatBeamGraceTicks);
        int solar = Solar(sim);
        RaiseSegments(sim, 1, 20);
        var site = sim.CaptureSpot(1, GameContent.GreatBeamKey);
        var beam = sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), 1, site.TileX, site.TileY, complete: true, solar);
        sim.Step([]);
        Assert.True(sim.Players[1].GreatBeamActive);
        Assert.Equal(waiting, sim.GreatBeamWaiting(1));
        var forge = sim.Entities.First(e => e.Owner == 0 && e.Theatre == solar && e.Kind == EntityKind.Building);
        int corvette = sim.Content.Units.IndexOf(GameContent.CorvetteKey);
        for (int i = 0; i < 4; i++) sim.SpawnUnit(corvette, 0, FixVec2.TileCenter(forge.TileX + 4 + i, forge.TileY + 4), solar);
        for (int i = 0; i < 2; i++) sim.SpawnUnit(corvette, 1, FixVec2.TileCenter(forge.TileX - 3 - i, forge.TileY - 3), solar);
        bool? struck = null;
        Play(sim, [BotFactory.CreateBot(level, 0), null], 30, _ => struck != null, (s, c) =>
        {
            if (struck == null && c.Type is CommandType.AttackMove or CommandType.Interact
                && c.Units.Any(id => s.Get(id) is { Owner: 0 } u && u.DefIndex == corvette))
                struck = c.TargetId == beam.Id || FixVec2.DistanceSquared(c.TargetPos, beam.Position) < Fix.FromInt(64);
        });
        Assert.True(struck == !waiting, waiting ? "a waiting Great Beam does not pull the fleet from the Corvettes at home"
            : "the fleet's first order is onto the enemy Great Beam, not the Corvettes at home");
    }

    /// <summary>Player 1's complete Grand Faisceau, with its 20 Segments, after six minutes of a match where both arrived at once: it waits two minutes more.</summary>
    private static Entity WaitingBeam(Simulation sim)
    {
        sim.Run(Simulation.TicksPerSecond * 360);
        RaiseSegments(sim, 1, 20);
        var site = sim.CaptureSpot(1, GameContent.GreatBeamKey);
        var beam = sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), 1, site.TileX, site.TileY, complete: true, Solar(sim));
        sim.Step([]);
        Assert.True(sim.GreatBeamWaiting(1));
        return beam;
    }

    /// <summary>
    /// Decision 83: a late arrival's catch-up fleet strikes the enemy Grand Faisceau during its grace once it outweighs what
    /// guards it, even when the enemy's whole fleet, away at its Forge, is stronger than it.
    /// </summary>
    [Fact]
    public void A_late_bot_strikes_a_waiting_great_beam_with_its_catch_up_fleet()
    {
        var sim = SystemStart();
        int solar = Solar(sim);
        var beam = WaitingBeam(sim);
        var forge = sim.Entities.First(e => e.Owner == 0 && e.Theatre == solar && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);
        foreach (var (unit, count) in sim.CatchUpGift(sim.Content.Theatres[GameContent.SolarTheatre], 4).Units)
            for (int i = 0; i < count; i++) sim.SpawnUnit(unit.Index, 0, FixVec2.TileCenter(forge.TileX + 4 + i, forge.TileY + 4 + unit.Index % 4), solar);
        var theirForge = sim.Entities.First(e => e.Owner == 1 && e.Theatre == solar && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);
        Assert.True(FixVec2.DistanceSquared(theirForge.Position, beam.Position) > Fix.FromInt(30 * 30), "the enemy fleet waits far from its Grand Faisceau");
        int frigate = sim.Content.Units.IndexOf(GameContent.StellarFrigateKey);
        for (int i = 0; i < 12; i++) sim.SpawnUnit(frigate, 1, FixVec2.TileCenter(theirForge.TileX + 4 + i % 4, theirForge.TileY + 4 + i / 4), solar);
        bool struck = false;
        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, 0), null], 30, _ => struck, (s, c) =>
            // Only while the countdown is still far: under 90 s the bots strike it whatever the guard (lot 0).
            struck |= s.GreatBeamWaitLeft(1) > 95 * Simulation.TicksPerSecond
                && c.Type == CommandType.AttackMove && c.Units.Any(id => s.Get(id) is { Owner: 0 } u && !s.UnitDef(u).CanGather)
                && FixVec2.DistanceSquared(c.TargetPos, beam.Position) < Fix.FromInt(64));
        Assert.True(struck, "the catch-up fleet goes for the waiting Grand Faisceau");
    }

    /// <summary>Decision 83: a bot whose Grand Faisceau stands keeps its fleet by it rather than strike an open enemy Forge.</summary>
    [Fact]
    public void A_bot_guards_its_standing_great_beam_rather_than_strike()
    {
        var sim = SystemStart();
        int solar = Solar(sim);
        var beam = WaitingBeam(sim);
        var forge = sim.Entities.First(e => e.Owner == 1 && e.Theatre == solar && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);
        int frigate = sim.Content.Units.IndexOf(GameContent.StellarFrigateKey);
        var fleet = Enumerable.Range(0, 12).Select(i => sim.SpawnUnit(frigate, 1, FixVec2.TileCenter(forge.TileX + 4 + i % 4, forge.TileY + 4 + i / 4), solar)).ToList();
        var enemyForge = sim.Entities.First(e => e.Owner == 0 && e.Theatre == solar && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.StellarForgeKey);
        bool struck = false;
        Play(sim, [null, BotFactory.CreateBot(BotLevel.Hard, 1)], 60, watch: (s, c) =>
            struck |= c.Type == CommandType.AttackMove && FixVec2.DistanceSquared(c.TargetPos, enemyForge.Position) < Fix.FromInt(100));
        Assert.False(struck, "no strike on the enemy Forge while our Grand Faisceau stands");
        Assert.All(fleet.Where(u => u.Alive), u => Assert.True(FixVec2.DistanceSquared(u.Position, beam.Position) < Fix.FromInt(15 * 15), "the fleet waits by the Grand Faisceau"));
    }

    /// <summary>15 Segments stand and no Compute for the Great Beam: the bot asks its Earth for a Centre de données.</summary>
    [Fact]
    public void A_bot_near_twenty_segments_wants_a_data_center_for_the_great_beam()
    {
        var sim = SystemStart();
        WithoutDataCenter(sim);
        sim.Players[0].Compute = Fix.Zero;
        RaiseSegments(sim, 0, 14);
        Assert.Null(Bots.Skirmish.SolarModule.EarthWish(sim, 0));
        RaiseSegments(sim, 0, 15);
        Assert.Equal(GameContent.DataCenterKey, Bots.Skirmish.SolarModule.EarthWish(sim, 0));
    }

    /// <summary>
    /// 20 Segments, no Centre de données and no Compute: saving for the Grand Faisceau must not freeze the Advanced materials, or
    /// the Substrat that makes its Compute never rises and the Beam is never laid.
    /// </summary>
    [Fact]
    public void A_bot_short_of_compute_raises_a_substrate_then_the_great_beam()
    {
        var sim = SystemStart();
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.DataCenterKey))
            e.Hp = 0;
        RaiseSegments(sim, 0, 20);
        var me = sim.Players[0];
        me.Compute = Fix.Zero; me.AdvancedMaterials = Fix.FromInt(3000); me.Flux = Fix.FromInt(5000);
        int substrate = sim.Content.Buildings.IndexOf(GameContent.ComputeSubstrateKey), beam = sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey);
        int substrateAt = -1, beamAt = -1;
        Play(sim, [BotFactory.CreateBot(BotLevel.Hard, 0), null], 15 * 60, _ => beamAt >= 0, (s, c) =>
        {
            if (c.Type != CommandType.Build) return;
            if (c.DefIndex == substrate && substrateAt < 0) substrateAt = s.Tick;
            if (c.DefIndex == beam && beamAt < 0) beamAt = s.Tick;
        });
        output.WriteLine($"Substrat at {substrateAt / Simulation.TicksPerSecond} s, Great Beam at {beamAt / Simulation.TicksPerSecond} s");
        Assert.True(substrateAt >= 0 && substrateAt < 60 * Simulation.TicksPerSecond, "a Substrat within the first minute");
        Assert.True(beamAt > substrateAt, "then the Great Beam");
        // Its first order is the one that lays it: a Build sent before the Compute is there would be refused.
        Assert.NotNull(sim.FindGreatBeam(0));
    }
}
