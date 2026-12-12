using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>M14: a construction site cancelled and refunded, a queued unit taken out, production in a loop.</summary>
public class ProductionLoopTests
{
    private static (Simulation Sim, Entity Worker, Entity Site, Cost Paid) MatchWithSite()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var w = sim.UnitsOf(0, "worker")[0];
        int housing = sim.Content.Buildings.IndexOf("housing");
        sim.Step([Command.Build(0, [w.Id], housing, hq.TileX + 7, hq.TileY)]);
        var site = sim.Entities.Last(e => e.Kind == EntityKind.Building);
        return (sim, w, site, sim.BuildingCost(0, sim.Content.Buildings[housing]));
    }

    private static (int Food, int Materials, int Credits) Stocks(Simulation sim, int player = 0) =>
        (sim.Players[player].Food.ToIntFloor(), sim.Players[player].Materials.ToIntFloor(), sim.Players[player].Credits.ToIntFloor());

    [Fact]
    public void A_site_cancelled_before_any_work_is_refunded_in_full_and_removed()
    {
        var (sim, w, site, paid) = MatchWithSite();
        Assert.Equal(paid, site.SitePaid);
        Assert.Equal(Fix.Zero, site.BuildProgress);
        var before = sim.Players[0];
        Fix food = before.Food, materials = before.Materials;

        sim.Step([Command.CancelBuild(0, [site.Id])]);

        Assert.Null(sim.Get(site.Id));
        Assert.True(sim.Theatres[Simulation.Ground].Map.IsWalkable(site.TileX, site.TileY), "the site's ground is freed");
        Assert.Contains(sim.Events, e => e.Type == SimEventType.SiteCancelled && e.A == site.Id && e.B == 0 && e.C == 100);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.EntityDied);
        Assert.True(sim.Players[0].Materials >= materials + Fix.FromInt(paid.Materials), "all the materials come back");
        Assert.True(sim.Players[0].Food >= food + Fix.FromInt(paid.Food));
        sim.Run(20);
        Assert.NotEqual(OrderKind.Build, w.Order); // its builder found the site gone
    }

    [Fact]
    public void A_site_cancelled_halfway_gives_back_the_share_of_work_left()
    {
        var (sim, _, site, paid) = MatchWithSite();
        var (twin, _, _, _) = MatchWithSite();
        var total = Fix.FromInt(sim.BuildingDef(site).BuildTicks);
        while (site.BuildProgress * 2 < total) { sim.Step([]); twin.Step([]); }
        Assert.False(site.IsComplete);
        long left = (total - site.BuildProgress).Raw;
        var expected = paid.Fraction(left, total.Raw);
        Assert.True(expected.Materials < paid.Materials && expected.Materials > 0, $"a partial refund: {expected.Materials} of {paid.Materials}");
        Assert.Equal(expected, sim.SiteRefund(site));

        sim.Step([Command.CancelBuild(0, [site.Id, site.Id])]); // named twice: refunded once
        twin.Step([]);

        var (f, m, c) = Stocks(sim);
        var (tf, tm, tc) = Stocks(twin);
        Assert.Equal((tf + expected.Food, tm + expected.Materials, tc + expected.Credits), (f, m, c));
        int percent = sim.Events.Single(e => e.Type == SimEventType.SiteCancelled).C;
        Assert.InRange(percent, 1, 50);
    }

    [Fact]
    public void Only_an_own_unfinished_site_can_be_cancelled()
    {
        var (sim, _, site, _) = MatchWithSite();
        var hq = sim.Hq(0);
        var foreignHq = sim.Hq(1);

        sim.Step([Command.CancelBuild(1, [site.Id]), Command.CancelBuild(0, [hq.Id, foreignHq.Id])]);

        Assert.NotNull(sim.Get(site.Id));
        Assert.NotNull(sim.Get(hq.Id));
        Assert.NotNull(sim.Get(foreignHq.Id));
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.SiteCancelled);
    }

    [Fact]
    public void A_second_headquarters_site_is_cancelled_but_not_the_last_anchor_of_the_map()
    {
        var sim = TestUtil.NewMatch();
        var p = sim.Players[0];
        p.Food = Fix.FromInt(5000); p.Materials = Fix.FromInt(5000); p.Credits = Fix.FromInt(5000);
        var hq = sim.Hq(0);
        var w = sim.UnitsOf(0, "worker")[0];
        sim.Step([Command.Build(0, [w.Id], hq.DefIndex, hq.TileX + 8, hq.TileY + 8)]);
        var site = sim.Entities.Last(e => e.Kind == EntityKind.Building);
        Assert.Equal(hq.DefIndex, site.DefIndex);
        Assert.False(site.IsComplete);
        Assert.True(sim.CanCancelSite(0, site), "another Centre stands: the site may go");

        sim.Step([Command.Delete(0, [hq.Id])]);
        Assert.False(sim.Players[0].Defeated);
        Assert.False(sim.CanCancelSite(0, site), "the last anchor of the map: only Delete");
        sim.Step([Command.CancelBuild(0, [site.Id])]);
        Assert.NotNull(sim.Get(site.Id));
    }

    [Fact]
    public void A_site_cancelled_before_any_work_gives_back_exactly_its_price()
    {
        var (sim, w, site, paid) = MatchWithSite();
        var (twin, tw, _, _) = MatchWithSite();
        sim.Step([Command.Stop(0, [w.Id])]);
        twin.Step([Command.Stop(0, [tw.Id])]);

        sim.Step([Command.CancelBuild(0, [site.Id])]);
        twin.Step([]);

        var (f, m, c) = Stocks(sim);
        var (tf, tm, tc) = Stocks(twin);
        Assert.Equal((tf + paid.Food, tm + paid.Materials, tc + paid.Credits), (f, m, c));
    }

    [Fact]
    public void A_finished_building_forgets_its_price()
    {
        var (sim, _, site, _) = MatchWithSite();
        for (int i = 0; i < 4000 && !site.IsComplete; i++) sim.Step([]);
        Assert.True(site.IsComplete);
        Assert.Equal(Cost.None, site.SitePaid);
    }

    /// <summary>The HQ with plenty of stocks, its population room raised so that it never stalls.</summary>
    private static (Simulation Sim, Entity Hq, int Worker) RichMatch()
    {
        var sim = TestUtil.NewMatch();
        var p = sim.Players[0];
        p.Food = Fix.FromInt(5000); p.Materials = Fix.FromInt(5000); p.Credits = Fix.FromInt(5000);
        return (sim, sim.Hq(0), sim.Content.Units.IndexOf("worker"));
    }

    private static void RunUntil(Simulation sim, System.Func<bool> done, int maxTicks = 20000)
    {
        for (int i = 0; i < maxTicks && !done(); i++) sim.Step([]);
        Assert.True(done(), "condition reached");
    }

    [Fact]
    public void A_looping_building_trains_its_unit_again_and_again()
    {
        var (sim, hq, worker) = RichMatch();
        int start = sim.UnitsOf(0, "worker").Count;
        sim.Step([Command.Train(0, hq.Id, worker), Command.SetProductionLoop(0, [hq.Id], true)]);
        Assert.True(hq.LoopsProduction);

        RunUntil(sim, () => sim.UnitsOf(0, "worker").Count >= start + 3);

        Assert.Equal([worker], hq.ProductionQueue.Concat(hq.LoopWaiting).ToArray());
    }

    [Fact]
    public void A_loop_keeps_the_order_of_its_queue_and_waits_for_stocks()
    {
        var (sim, hq, worker) = RichMatch();
        sim.Step([Command.Train(0, hq.Id, worker), Command.Train(0, hq.Id, worker), Command.SetProductionLoop(0, [hq.Id], true)]);
        var p = sim.Players[0];
        p.Food = Fix.Zero; p.Materials = Fix.Zero; p.Credits = Fix.Zero;
        int start = sim.UnitsOf(0, "worker").Count;

        RunUntil(sim, () => sim.UnitsOf(0, "worker").Count == start + 2);
        sim.Step([]);
        Assert.Empty(hq.ProductionQueue);
        Assert.Equal(2, hq.LoopWaiting.Count); // nothing left to pay with: both wait
        Assert.Equal(2, Simulation.QueueLength(hq));

        p.Food = Fix.FromInt(5000); p.Materials = Fix.FromInt(5000); p.Credits = Fix.FromInt(5000);
        sim.Step([]);
        Assert.Equal(2, hq.ProductionQueue.Count);
        Assert.Empty(hq.LoopWaiting);
        Assert.Equal(sim.UnitCost(0, sim.Content.Units[worker]), hq.ProductionPaid[1]);
    }

    [Fact]
    public void Stopping_the_loop_drops_the_waiting_units_and_the_queue_runs_out()
    {
        var (sim, hq, worker) = RichMatch();
        sim.Step([Command.Train(0, hq.Id, worker), Command.SetProductionLoop(0, [hq.Id], true)]);
        var p = sim.Players[0];
        p.Food = Fix.Zero;
        RunUntil(sim, () => hq.LoopWaiting.Count == 1);

        sim.Step([Command.SetProductionLoop(0, [hq.Id], false)]);

        Assert.False(hq.LoopsProduction);
        Assert.Empty(hq.LoopWaiting);
        p.Food = Fix.FromInt(5000);
        sim.Run(50);
        Assert.Empty(hq.ProductionQueue);
    }

    [Fact]
    public void A_waiting_unit_is_taken_out_of_the_loop_unpaid_and_the_queue_limit_counts_it()
    {
        var (sim, hq, worker) = RichMatch();
        sim.Step([Command.Train(0, hq.Id, worker), Command.Train(0, hq.Id, worker), Command.SetProductionLoop(0, [hq.Id], true)]);
        var p = sim.Players[0];
        p.Food = Fix.Zero;
        RunUntil(sim, () => hq.LoopWaiting.Count == 1);
        Assert.Single(hq.ProductionQueue);

        p.Food = Fix.FromInt(5000);
        for (int i = 0; i < Simulation.MaxQueue; i++) sim.Step([Command.Train(0, hq.Id, worker)]);
        Assert.Equal(Simulation.MaxQueue, Simulation.QueueLength(hq));
        p.Food = Fix.Zero; p.Materials = Fix.Zero; p.Credits = Fix.Zero;
        RunUntil(sim, () => hq.LoopWaiting.Count >= 2);

        int queued = hq.ProductionQueue.Count, waiting = hq.LoopWaiting.Count;
        sim.Step([Command.CancelTrainAt(0, hq.Id, queued)]); // the first waiting one
        Assert.Equal(waiting - 1, hq.LoopWaiting.Count);
        Assert.Equal(Fix.Zero, sim.Players[0].Food); // nothing paid, nothing given back
    }

    [Fact]
    public void A_click_on_a_slot_that_shifted_takes_nothing_out_and_the_last_one_may_be_a_waiting_unit()
    {
        var (sim, hq, worker) = RichMatch();
        sim.Step([Command.Train(0, hq.Id, worker), Command.SetProductionLoop(0, [hq.Id], true)]);
        sim.Step([Command.CancelTrainAt(0, hq.Id, 0, worker + 1)]); // another unit than the one in that slot
        Assert.Single(hq.ProductionQueue);

        sim.Players[0].Food = Fix.Zero;
        RunUntil(sim, () => hq.LoopWaiting.Count == 1);
        sim.Step([Command.CancelTrain(0, hq.Id)]);
        Assert.Empty(hq.LoopWaiting);
        Assert.Equal(Fix.Zero, sim.Players[0].Food);
    }

    [Fact]
    public void A_queued_unit_is_refunded_what_was_paid()
    {
        var (sim, hq, worker) = RichMatch();
        sim.Step([Command.Train(0, hq.Id, worker), Command.Train(0, hq.Id, worker)]);
        var food = sim.Players[0].Food;
        var paid = hq.ProductionPaid[1];

        sim.Step([Command.CancelTrainAt(0, hq.Id, 1)]);

        Assert.Single(hq.ProductionQueue);
        Assert.Equal(food + Fix.FromInt(paid.Food), sim.Players[0].Food);
    }

    [Fact]
    public void Another_player_cannot_set_a_loop_on_a_foreign_building()
    {
        var (sim, hq, _) = RichMatch();
        sim.Step([Command.SetProductionLoop(1, [hq.Id], true), new Command { Type = CommandType.SetProductionLoop, Player = 0, Units = [hq.Id], DefIndex = 7 }]);
        Assert.False(hq.LoopsProduction);
    }

    [Fact]
    public void A_loop_survives_a_save_and_a_load_bit_for_bit()
    {
        var (sim, hq, worker) = RichMatch();
        sim.Step([Command.Train(0, hq.Id, worker), Command.Train(0, hq.Id, worker), Command.SetProductionLoop(0, [hq.Id], true)]);
        sim.Players[0].Food = Fix.Zero;
        RunUntil(sim, () => hq.LoopWaiting.Count == 1);

        var loaded = Simulation.Create(sim.Setup);
        loaded.LoadState(sim.SaveState());
        var hq2 = loaded.Get(hq.Id)!;
        Assert.True(hq2.LoopsProduction);
        Assert.Equal(hq.LoopWaiting, hq2.LoopWaiting);
        Assert.Equal(sim.ComputeHash(), loaded.ComputeHash());

        sim.Players[0].Food = Fix.FromInt(5000);
        loaded.Players[0].Food = Fix.FromInt(5000);
        for (int i = 0; i < 600; i++) { sim.Step([]); loaded.Step([]); }
        Assert.Equal(sim.ComputeHash(), loaded.ComputeHash());
    }

    [Fact]
    public void A_site_price_survives_a_save_and_a_load()
    {
        var (sim, _, site, paid) = MatchWithSite();
        var loaded = Simulation.Create(sim.Setup);
        loaded.LoadState(sim.SaveState());
        Assert.Equal(paid, loaded.Get(site.Id)!.SitePaid);
    }

    [Fact]
    public void The_new_commands_survive_serialization()
    {
        var back = Command.Deserialize(Command.Serialize([Command.CancelBuild(1, [4, 8]), Command.SetProductionLoop(2, [15], true)]));
        Assert.Equal((CommandType.CancelBuild, 1), (back[0].Type, back[0].Player));
        Assert.Equal([4, 8], back[0].Units);
        Assert.Equal((CommandType.SetProductionLoop, 2, 1), (back[1].Type, back[1].Player, back[1].DefIndex));
        Assert.Equal([15], back[1].Units);
    }
}
