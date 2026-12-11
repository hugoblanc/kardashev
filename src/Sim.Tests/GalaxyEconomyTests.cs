using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lot 6a of plan-technique-age4.md, the galaxy's economy (design-age4-galactique.md, sections 3 and 4): the Condenseur
/// turns 300 Flux into 30 Exotic matter a minute, stops without Flux, two at most; a ruin studied pays 20 a minute for 15
/// minutes and Cohesion, to several players at once; a ruin plundered pays 400 at once, is gone for everyone and cuts the
/// others' studies; neither in another seat's start zone; the Habitat houses 20 in the galaxy only; the Raffinerie takes
/// the Exotic matter.
/// </summary>
public class GalaxyEconomyTests
{
    private static (Simulation Sim, int Galaxy) Galaxy(int players = 2, int replicators = 2)
    {
        var sim = Simulation.CreateSandbox(players, 64);
        int galaxy = sim.SandboxAddGalaxy(replicators);
        for (int p = 0; p < players; p++) sim.SandboxCompleteGreatBeam(p);
        return (sim, galaxy);
    }

    private static Entity Citadel(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.CitadelKey);

    private static Entity Replicator(Simulation sim, int player, int nth = 0) =>
        sim.UnitsOf(player, GameContent.ReplicatorKey).OrderBy(u => u.Id).ElementAt(nth);

    /// <summary>A complete building of this player on the first open spot east of its Citadel.</summary>
    private static Entity PlaceIn(Simulation sim, int player, string key, int galaxy)
    {
        var citadel = Citadel(sim, player);
        var (x, y) = SpaceTestUtil.OpenSpot(sim, galaxy, 3, citadel.TileX + 9, citadel.TileY);
        return sim.SandboxSpawnBuilding(key, player, x, y, galaxy)!;
    }

    /// <summary>A ruin open to every seat (between two seats or by the black hole).</summary>
    private static Ruin OpenRuin(Simulation sim) => sim.Ruins.First(r =>
        !sim.Theatres[r.Theatre].InOtherStartZone(0, r.Site.TileX, r.Site.TileY, r.Site.Size)
        && !sim.Theatres[r.Theatre].InOtherStartZone(1, r.Site.TileX, r.Site.TileY, r.Site.Size));

    /// <summary>The ruin in this player's arrival zone (two-player galaxy): the one the other seat may not touch.</summary>
    private static Ruin HomeRuin(Simulation sim, int player) =>
        sim.Ruins.Single(r => sim.Theatres[r.Theatre].InOtherStartZone(1 - player, r.Site.TileX, r.Site.TileY, r.Site.Size));

    /// <summary>Sends the player's Replicator to the ruin, then runs until its work is done (walk included).</summary>
    private static System.Collections.Generic.List<SimEvent> Work(Simulation sim, int player, Ruin ruin, bool pillage, Entity? worker = null)
    {
        worker ??= Replicator(sim, player);
        var events = sim.RunCollect(1, Command.RuinWork(player, [worker.Id], ruin.Index, pillage));
        Assert.Equal(worker.Id, ruin.WorkerOf(player));
        var type = pillage ? SimEventType.RuinPillaged : SimEventType.RuinStudied;
        for (int t = 0; t < Minutes(3) && !events.Any(e => e.Type == type && e.B == player); t++)
        {
            sim.Step([]);
            events.AddRange(sim.Events);
        }
        Assert.Contains(events, e => e.Type == type && e.B == player && e.A == worker.Id && e.C == ruin.Index);
        return events;
    }

    // Condenseur -----------------------------------------------------------------------------------

    [Fact]
    public void A_condenser_turns_300_flux_into_30_exotic_matter_a_minute_and_stops_without_flux()
    {
        Simulation Match(bool condenser, int flux, out int galaxy)
        {
            var (sim, g) = Galaxy(replicators: 0);
            galaxy = g;
            if (condenser) PlaceIn(sim, 0, GameContent.CondenserKey, g);
            sim.Give(0, new Cost(0, 0, 0, Flux: flux));
            return sim;
        }
        var with = Match(true, 1000, out _);
        var without = Match(false, 1000, out _);
        with.Run(Minutes(1));
        without.Run(Minutes(1));
        Assert.InRange((with.Players[0].ExoticMatter - without.Players[0].ExoticMatter).ToIntRound(), 29, 31);
        Assert.InRange((without.Players[0].Flux - with.Players[0].Flux).ToIntRound(), 295, 305);

        // Without Flux in stock (the Citadel's trickle spent at once), it stands still.
        var dry = Match(true, 0, out _);
        var p = dry.Players[0];
        for (int t = 0; t < Minutes(1); t++) { p.Pay(new Cost(0, 0, 0, Flux: p.Flux.ToIntFloor())); dry.Step([]); }
        // Only what the Citadel's trickle brings in the tick itself: a tenth of its pace at most.
        Assert.True(p.ExoticMatter <= Fix.FromInt(3), $"{p.ExoticMatter}");
        Assert.False(dry.ConverterFed(0, dry.Content.Buildings[GameContent.CondenserKey]));
    }

    [Fact]
    public void A_third_condenser_is_refused_sites_included()
    {
        var (sim, galaxy) = Galaxy();
        var def = sim.Content.Buildings[GameContent.CondenserKey];
        Assert.Equal(new Cost(0, 0, 0, Flux: 400), def.Cost);
        sim.Give(0, new Cost(0, 0, 0, Flux: 5000));
        PlaceIn(sim, 0, GameContent.CondenserKey, galaxy);
        Assert.Null(sim.BuildLimitBlocker(0, def));
        var citadel = Citadel(sim, 0);
        var (x, y) = SpaceTestUtil.OpenSpot(sim, galaxy, 3, citadel.TileX - 9, citadel.TileY);
        sim.Run(1, Command.Build(0, [Replicator(sim, 0).Id], def.Index, x, y));
        int sites = sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.DefIndex == def.Index && e.Kind == EntityKind.Building);
        Assert.Equal(2, sites);
        Assert.NotNull(sim.BuildLimitBlocker(0, def));

        var flux = sim.Players[0].Flux;
        var (x3, y3) = SpaceTestUtil.OpenSpot(sim, galaxy, 3, citadel.TileX, citadel.TileY + 9);
        sim.Run(1, Command.Build(0, [Replicator(sim, 0, 1).Id], def.Index, x3, y3));
        Assert.Equal(2, sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.DefIndex == def.Index && e.Kind == EntityKind.Building));
        Assert.True(sim.Players[0].Flux > flux - Fix.FromInt(def.Cost.Flux), "nothing paid for the refused third (the first Condenseur draws its Flux meanwhile)");
        // The other player keeps its own two.
        Assert.Null(sim.BuildLimitBlocker(1, def));
    }

    // Ruins ----------------------------------------------------------------------------------------

    [Fact]
    public void Studying_a_ruin_pays_300_exotic_matter_over_15_minutes_and_cohesion_to_each_player_who_studies_it()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        var cohesion = sim.Players.Select(p => p.CohesionTarget).ToArray();
        Work(sim, 0, ruin, pillage: false);
        Work(sim, 1, ruin, pillage: false);
        Assert.True(ruin.StudyEndsTick(0) > sim.Tick && ruin.StudyEndsTick(1) > sim.Tick);
        Assert.Equal("Ruine déjà étudiée", sim.RuinBlocker(0, ruin.Index, pillage: false));
        sim.Run(1);
        for (int p = 0; p < 2; p++) Assert.Equal(cohesion[p] + Fix.FromInt(2), sim.Players[p].CohesionTarget);

        var start = sim.Players.Select(p => p.ExoticMatter).ToArray();
        sim.Run(Minutes(1));
        for (int p = 0; p < 2; p++) Assert.InRange((sim.Players[p].ExoticMatter - start[p]).ToIntRound(), 19, 21);
        sim.Run(Minutes(15));
        for (int p = 0; p < 2; p++)
        {
            // Both studies ended within the minute that separates them: 300 each, then nothing more.
            int earned = (sim.Players[p].ExoticMatter - start[p]).ToIntRound();
            Assert.InRange(earned, 250, 301);
            Assert.Equal(cohesion[p], sim.Players[p].CohesionTarget);
        }
        var after = sim.Players[0].ExoticMatter;
        sim.Run(Minutes(1));
        Assert.Equal(after, sim.Players[0].ExoticMatter);
    }

    [Fact]
    public void A_study_takes_60_seconds_at_the_ruin_and_another_order_ends_it()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        var worker = Replicator(sim, 0);
        sim.Run(1, Command.RuinWork(0, [worker.Id], ruin.Index, pillage: false));
        for (int t = 0; t < Minutes(2) && !sim.InRuinReach(worker, ruin); t++) sim.Step([]);
        Assert.True(sim.InRuinReach(worker, ruin));
        sim.Run(Seconds(30));
        Assert.InRange(ruin.WorkTicksDone(0), Seconds(29), Seconds(31));
        sim.Run(1, Command.Move(0, [worker.Id], Citadel(sim, 0).Position));
        Assert.Equal(0, ruin.WorkerOf(0));
        Assert.Equal(-1, ruin.StudyEndsTick(0));

        // Sent again, it starts over: 60 s of work, not 30.
        sim.Run(1, Command.RuinWork(0, [worker.Id], ruin.Index, pillage: false));
        for (int t = 0; t < Minutes(2) && !sim.InRuinReach(worker, ruin); t++) sim.Step([]);
        sim.Run(Seconds(45));
        Assert.Equal(-1, ruin.StudyEndsTick(0));
        sim.Run(Seconds(16));
        Assert.True(ruin.StudyEndsTick(0) > sim.Tick);
        // Done, it is free again: idle where it stands, for the player or the governor.
        Assert.Equal(OrderKind.Idle, worker.Order);
        Assert.True(sim.InRuinReach(worker, ruin));
    }

    [Fact]
    public void Plundering_a_ruin_pays_400_at_once_removes_it_and_cuts_the_others_study()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        Work(sim, 1, ruin, pillage: false);
        var studier = sim.Players[1].ExoticMatter;
        var cohesion = sim.Players[0].CohesionTarget;
        var before = sim.Players[0].ExoticMatter;
        var events = Work(sim, 0, ruin, pillage: true);

        Assert.Equal(before + Fix.FromInt(400), sim.Players[0].ExoticMatter);
        Assert.True(ruin.Pillaged);
        Assert.Contains(events, e => e.Type == SimEventType.RuinPillaged && e.A == 0 && e.B == 1 && e.C == ruin.Index);
        sim.Run(1);
        Assert.Equal(cohesion - Fix.FromInt(3), sim.Players[0].CohesionTarget);
        var cut = sim.Players[1].ExoticMatter;
        Assert.True(cut > studier, "the study paid until the plunder");
        sim.Run(Minutes(1));
        Assert.Equal(cut, sim.Players[1].ExoticMatter);
        Assert.Equal("Ruine déjà pillée", sim.RuinBlocker(1, ruin.Index, pillage: false));
        Assert.Equal("Ruine déjà pillée", sim.RuinBlocker(1, ruin.Index, pillage: true));
        Assert.Null(sim.RuinAt(Replicator(sim, 0)));
        // The plunder's Cohesion lasts as long as a study would have paid.
        sim.Run(Minutes(15));
        Assert.Equal(cohesion, sim.Players[0].CohesionTarget);
    }

    [Fact]
    public void A_plunder_takes_10_seconds_and_ends_the_other_players_work_on_the_ruin()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        var studier = Replicator(sim, 1);
        sim.Run(1, Command.RuinWork(1, [studier.Id], ruin.Index, pillage: false));
        var events = Work(sim, 0, ruin, pillage: true);
        // Told even though its study did not pay yet.
        Assert.Contains(events, e => e.Type == SimEventType.RuinPillaged && e.A == 0 && e.B == 1);
        Assert.Equal(0, ruin.WorkerOf(1));
        Assert.Equal(-1, ruin.StudyEndsTick(1));
        sim.Run(1, Command.RuinWork(1, [studier.Id], ruin.Index, pillage: false));
        Assert.Equal(0, ruin.WorkerOf(1));
    }

    [Fact]
    public void A_ruin_studied_is_no_longer_plundered_by_its_studier_but_still_by_another()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        Work(sim, 0, ruin, pillage: false);
        Assert.Equal("Vous avez étudié cette ruine : vous ne pouvez plus la piller", sim.RuinBlocker(0, ruin.Index, pillage: true));
        sim.Run(Seconds(1), Command.RuinWork(0, [Replicator(sim, 0).Id], ruin.Index, pillage: true));
        Assert.Equal(0, ruin.WorkerOf(0));
        Assert.Null(sim.RuinBlocker(1, ruin.Index, pillage: true));
    }

    [Fact]
    public void A_second_replicator_sent_to_the_same_ruin_frees_the_first()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        Entity first = Replicator(sim, 0), second = Replicator(sim, 0, 1);
        sim.Run(Seconds(1), Command.RuinWork(0, [first.Id], ruin.Index, pillage: false));
        sim.Run(Seconds(1), Command.RuinWork(0, [second.Id], ruin.Index, pillage: true));
        Assert.Equal(second.Id, ruin.WorkerOf(0));
        Assert.True(ruin.IsPlundering(0));
        Assert.Equal(OrderKind.Idle, first.Order);
    }

    [Fact]
    public void A_malformed_ruin_order_changes_nothing()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        var mine = Replicator(sim, 0);
        var bad = new Command { Type = CommandType.RuinWork, Player = 0, Units = [mine.Id], TargetId = ruin.Index, DefIndex = 2 };
        sim.Run(1, bad,
            Command.RuinWork(0, [mine.Id], sim.Ruins.Count, pillage: false),
            Command.RuinWork(0, [mine.Id], -1, pillage: true),
            Command.RuinWork(0, [Replicator(sim, 1).Id], ruin.Index, pillage: false),
            Command.RuinWork(0, [Citadel(sim, 0).Id], ruin.Index, pillage: false));
        Assert.All(sim.Ruins, r => Assert.Equal(0, r.WorkerOf(0)));
        Assert.Equal(OrderKind.Idle, mine.Order);
        Assert.Equal(OrderKind.Idle, Replicator(sim, 1).Order);
    }

    [Fact]
    public void Neither_study_nor_plunder_in_the_start_zone_of_another_seat()
    {
        var (sim, _) = Galaxy();
        var theirs = HomeRuin(sim, 1);
        const string refusal = "Ruine réservée au joueur de cette zone de départ";
        Assert.Equal(refusal, sim.RuinBlocker(0, theirs.Index, pillage: false));
        Assert.Equal(refusal, sim.RuinBlocker(0, theirs.Index, pillage: true));
        var worker = Replicator(sim, 0);
        sim.Run(Seconds(1), Command.RuinWork(0, [worker.Id], theirs.Index, pillage: true));
        Assert.Equal(0, theirs.WorkerOf(0));
        Assert.Equal(OrderKind.Idle, worker.Order);

        // Its own seat's ruin is open to it, and to it alone.
        var mine = HomeRuin(sim, 0);
        Assert.Null(sim.RuinBlocker(0, mine.Index, pillage: false));
        Work(sim, 0, mine, pillage: false);
        Assert.Equal(refusal, sim.RuinBlocker(1, mine.Index, pillage: true));
    }

    [Fact]
    public void The_ruin_order_takes_the_first_builder_of_the_galaxy_and_refuses_a_player_outside_it()
    {
        var (sim, _) = Galaxy();
        var ruin = OpenRuin(sim);
        var first = Replicator(sim, 0);
        var second = Replicator(sim, 0, 1);
        sim.Run(1, Command.RuinWork(0, [second.Id, first.Id], ruin.Index, pillage: false));
        Assert.Equal(first.Id, ruin.WorkerOf(0));
        Assert.Equal(OrderKind.Ruin, first.Order);
        Assert.NotEqual(OrderKind.Ruin, second.Order);
        // A second ruin takes the same Replicator off the first.
        var other = sim.Ruins.First(r => r.Index != ruin.Index && sim.RuinBlocker(0, r.Index, false) == null);
        sim.Run(1, Command.RuinWork(0, [first.Id], other.Index, pillage: false));
        Assert.Equal(0, ruin.WorkerOf(0));
        Assert.Equal(first.Id, other.WorkerOf(0));

        var age3 = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 4 });
        Assert.NotEmpty(age3.Ruins);
        Assert.Equal("Vous n'êtes pas dans le bras galactique", age3.RuinBlocker(0, 0, pillage: false));
        Assert.Empty(Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 3 }).Ruins);
    }

    // Habitat, Raffinerie ----------------------------------------------------------------------------

    [Fact]
    public void A_galactic_habitat_houses_twenty_in_the_galaxy_only()
    {
        var (sim, galaxy) = Galaxy();
        var p = sim.Players[0];
        sim.Run(1);
        var caps = Enumerable.Range(0, sim.Theatres.Count).Select(t => p.EconomyIn(t).PopCap).ToArray();
        PlaceIn(sim, 0, GameContent.GalacticHabitatKey, galaxy);
        sim.Run(1);
        for (int t = 0; t < sim.Theatres.Count; t++)
            Assert.Equal(caps[t] + (t == galaxy ? 20 : 0), p.EconomyIn(t).PopCap);
        Assert.Equal(new Cost(0, 0, 0, Flux: 300), sim.Content.Buildings[GameContent.GalacticHabitatKey].Cost);
    }

    [Fact]
    public void A_refinery_takes_the_exotic_matter_of_the_replicators_and_one_replicator_beside_it_outgathers_a_condenser()
    {
        // A refinery far from the Citadel, a deposit beside it: the Replicator carries to the refinery. A twin match
        // where it stays idle takes out the other income of the sandbox.
        (Simulation Sim, Entity Refinery, Entity Worker, Entity Citadel) Match(bool gather)
        {
            var (sim, galaxy) = Galaxy(replicators: 1);
            var citadel = Citadel(sim, 0);
            var (x, y) = SpaceTestUtil.OpenSpot(sim, galaxy, 3, citadel.TileX + 20, citadel.TileY + 4);
            var refinery = sim.SandboxSpawnBuilding(GameContent.ExoticRefineryKey, 0, x, y, galaxy)!;
            var node = sim.SandboxSpawnNode(GameContent.DeadStarMatterKey, x + 5, y + 1, galaxy)!;
            var worker = Replicator(sim, 0);
            worker.Position = FixVec2.TileCenter(x + 4, y + 4);
            sim.Run(1, gather ? new[] { Command.Interact(0, [worker.Id], node.Id) } : []);
            sim.Run(Minutes(1));
            return (sim, refinery, worker, citadel);
        }
        var (with, refinery, worker, citadel) = Match(true);
        var (idle, _, _, _) = Match(false);
        var p = with.Players[0];
        var start = p.ExoticMatter;
        var idleStart = idle.Players[0].ExoticMatter;
        with.Run(Minutes(2));
        idle.Run(Minutes(2));
        int perMinute = ((p.ExoticMatter - start) - (idle.Players[0].ExoticMatter - idleStart)).ToIntRound() / 2;
        // Gather rate of lot 1 (2 a second, 20 a load): about 120 a minute with the deposit at the door, four Condenseurs' worth.
        Assert.InRange(perMinute, 60, 130);
        Assert.True(FixVec2.Distance(worker.DropSpot, refinery.Position) < FixVec2.Distance(worker.DropSpot, citadel.Position),
            "it drops at the refinery, not at the far Citadel");

        // A load brought by hand goes in too.
        worker.CarryKind = ResourceKind.ExoticMatter;
        worker.CarryAmount = Fix.FromInt(20);
        var before = p.ExoticMatter;
        with.Run(Seconds(20), Command.Interact(0, [worker.Id], refinery.Id));
        Assert.True(p.ExoticMatter >= before + Fix.FromInt(20));
    }

    [Fact]
    public void The_new_buildings_need_the_galaxy_and_cost_flux_alone()
    {
        var (sim, _) = Galaxy();
        foreach (var key in new[] { GameContent.ExoticRefineryKey, GameContent.CondenserKey, GameContent.GalacticHabitatKey })
        {
            var def = sim.Content.Buildings[key];
            Assert.Equal(4, def.Age);
            Assert.Equal(GameContent.GalaxyTheatre, def.Theatre);
            Assert.Equal(new Cost(0, 0, 0, Flux: def.Cost.Flux), def.Cost);
            Assert.True(sim.MeetsRequirements(0, def));
        }
        var age3 = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 4 });
        Assert.False(age3.MeetsRequirements(0, age3.Content.Buildings[GameContent.CondenserKey]));
    }
}
