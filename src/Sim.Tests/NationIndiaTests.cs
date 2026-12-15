using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// India (docs/design/civilisations/india.md): what its yards train at each age, its cheap workers and its Centres de données, the
/// Recrue territoriale that a tank shell kills in one shot, the Vaisseau-atelier that repairs the line of the system, and
/// its genius, quickened by 20 workers and signed at 30.
/// </summary>
public class NationIndiaTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    [Fact]
    public void India_replaces_the_fantassin_and_two_ships_and_adds_a_repairer_to_the_stellar_yard()
    {
        var c = GameContent.CreateDefault();
        int india = c.Nations.IndexOf("india");
        Assert.Equal([GameContent.TerritorialKey, "sniper", "medic"], c.TrainsFor(india, c.Buildings["barracks"], 1));
        Assert.Equal(GameContent.SoftwareTorpedoKey, c.UnitFor(india, GameContent.TorpedoKey, 2));
        Assert.Equal([.. c.Buildings[GameContent.StellarYardKey].Trains, GameContent.RepairTenderKey],
            c.TrainsFor(india, c.Buildings[GameContent.StellarYardKey], 3));
        Assert.Equal(GameContent.SeriesSentinelKey, c.UnitFor(india, GameContent.SentinelKey, 4));
        Assert.Equal(GameContent.SentinelKey, c.UnitFor(c.Nations.IndexOf("usa"), GameContent.SentinelKey, 4));
    }

    [Fact]
    public void Indian_workers_cost_less_and_its_datacities_compute_more()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("india", 0), new("usa", 1)] });
        sim.Run(1);
        var worker = sim.Content.Units[GameContent.WorkerKey];
        Assert.Equal(worker.Cost.Percent(80), sim.UnitCost(0, worker));
        Assert.Equal(worker.Cost, sim.UnitCost(1, worker));
        int dataCenter = sim.Content.Buildings.IndexOf(GameContent.DataCenterKey);
        Assert.Equal(15, sim.Players[0].BuildingModifier(dataCenter, Stat.BuildingOutput));
        Assert.Equal(0, sim.Players[1].BuildingModifier(dataCenter, Stat.BuildingOutput));
    }

    [Fact]
    public void A_tank_shell_kills_a_territorial_recruit_in_one_shot()
    {
        var sim = Simulation.CreateSandbox();
        var tank = sim.SandboxSpawnUnit("tank", 0, At(20, 30));
        var recruit = sim.SandboxSpawnUnit(GameContent.TerritorialKey, 1, At(24, 30));
        recruit.Stance = UnitStance.Passive;
        sim.Run(1, Command.Interact(0, [tank.Id], recruit.Id));
        for (int t = 0; t < Seconds(3) && recruit.Alive && recruit.Hp == sim.UnitDef(recruit).Hp; t++) sim.Step([]);
        Assert.False(recruit.Alive);
    }

    [Fact]
    public void The_repair_tender_mends_the_most_wounded_warship_but_never_another_tender()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int solar = sim.SandboxAddSolar(swarms: 0);
        var (x, y) = SpaceTestUtil.OpenSpot(sim, solar, 8, 30, 29);
        var tender = sim.SandboxSpawnUnit(GameContent.RepairTenderKey, 0, At(x, y), solar);
        var other = sim.SandboxSpawnUnit(GameContent.RepairTenderKey, 0, At(x + 1, y), solar);
        var frigate = sim.SandboxSpawnUnit(GameContent.StellarFrigateKey, 0, At(x + 2, y), solar);
        var tug = sim.SandboxSpawnUnit(GameContent.TugKey, 0, At(x + 1, y + 1), solar);
        var corvette = sim.SandboxSpawnUnit(GameContent.CorvetteKey, 0, At(x, y + 2), solar);
        tender.Hp = 50;
        other.Hp = 50;
        frigate.Hp = 100;
        tug.Hp = 200;
        corvette.Hp = 20;
        sim.Run(1);
        // Both tenders on the frigate, the most wounded of the hulls they mend; neither on the tug, the light Corvette
        // nor the other tender.
        Assert.Equal(100 + 2 * 8, frigate.Hp);
        Assert.Equal(200, tug.Hp);
        Assert.Equal(20, corvette.Hp);
        Assert.Equal(50, tender.Hp);
        Assert.Equal(50, other.Hp);
    }

    /// <summary>
    /// A fight in open space of the system: <paramref name="frigatesA"/> Frégates (and as many tenders) against
    /// <paramref name="frigatesB"/>; returns the Frégates left on each side and their hit points.
    /// </summary>
    private static (int A, int HpA, int B, int HpB) Fight(int frigatesA, int tenders, int frigatesB, bool swap = false)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int pa = swap ? 1 : 0, pb = 1 - pa;
        int solar = sim.SandboxAddSolar(swarms: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompletePetal(p);
        var (cx, cy) = SpaceTestUtil.OpenSpot(sim, solar, 22, 30, 29);
        var (x, y) = (cx - 5, cy - 17);
        var a = Enumerable.Range(0, frigatesA).Select(i => sim.SandboxSpawnUnit(GameContent.StellarFrigateKey, pa, At(x + i % 5 * 2, y + (swap ? 22 : 0) + i / 5 * 2), solar)).ToList();
        var shop = Enumerable.Range(0, tenders).Select(i => sim.SandboxSpawnUnit(GameContent.RepairTenderKey, pa, At(x + 2 + i * 2, y + (swap ? 26 : -2)), solar)).ToList();
        var b = Enumerable.Range(0, frigatesB).Select(i => sim.SandboxSpawnUnit(GameContent.StellarFrigateKey, pb, At(x + i % 5 * 2, y + (swap ? 0 : 22) + i / 5 * 2), solar)).ToList();
        var (ta, tb) = swap ? (At(x + 4, y), At(x + 4, y + 22)) : (At(x + 4, y + 22), At(x + 4, y));
        for (int t = 0; t < Seconds(120) && a.Any(u => u.Alive) && b.Any(u => u.Alive); t++)
        {
            if (t % Seconds(2) == 0)
            {
                var alive = a.Where(u => u.Alive).ToList();
                var follow = shop.Where(u => u.Alive && alive.Count > 0).Select(u => Command.Move(pa, [u.Id], alive[alive.Count / 2].Position));
                sim.Step([Command.AttackMove(pa, alive.Select(u => u.Id).ToArray(), ta),
                          Command.AttackMove(pb, b.Where(u => u.Alive).Select(u => u.Id).ToArray(), tb), .. follow]);
            }
            else sim.Step([]);
        }
        return (a.Count(u => u.Alive), a.Where(u => u.Alive).Sum(u => u.Hp), b.Count(u => u.Alive), b.Where(u => u.Alive).Sum(u => u.Hp));
    }

    /// <summary>
    /// india.md, section 3: a weaponless unit has no bench at equal cost, so the line with tenders meets the line without.
    /// Twelve Frégates and two tenders (2,860) beat twelve Frégates from either side, and hold against thirteen (2,730),
    /// about their price (measured 12/12/2026: a win and an unfinished fight at two minutes), but lose to fifteen.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_tenders_are_worth_about_their_price_in_a_line_of_frigates(bool swap)
    {
        var even = Fight(12, 2, 12, swap);
        Assert.True(even.A > 0 && even.B == 0, $"12 Frégates et 2 ateliers contre 12 : {even}");
        var dearer = Fight(12, 2, 13, swap);
        Assert.True(dearer.A > 0, $"12 Frégates et 2 ateliers contre 13 : {dearer}");
        // Not an immortal line: two Frégates more than their price win.
        var bigger = Fight(12, 2, 15, swap);
        Assert.True(bigger.A == 0 && bigger.B > 0, $"12 Frégates et 2 ateliers contre 15 : {bigger}");
    }

    [Fact]
    public void Indian_genius_is_quickened_by_workers_and_makes_housing_dearer()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new("india", 0), new("usa", 1)] });
        var genius = sim.GeniusOf(0)!;
        Assert.Equal("india_genius", genius.Key);
        Assert.Equal(GeniusCondition.Workers, genius.Accelerator);
        Assert.Equal(20, genius.AcceleratorCount);
        Assert.Equal(30, genius.SignatureWorkers);
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        var housing = sim.Content.Buildings["housing"];
        Assert.Equal(housing.Cost.Percent(110), sim.BuildingCost(0, housing));
        Assert.Equal(5, sim.Players[0].Modifier(Stat.CohesionTarget));
        Assert.Equal(100, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal([new Modifier(Stat.CreditsCentiPerSecond, 150), new Modifier(Stat.CohesionTarget, -5)], genius.SignatureModifiers);
        Assert.Equal([new Modifier(Stat.BuildingCost, -25, Building: GameContent.SolarHabitatKey)], genius.Age3Modifiers);
    }
}
