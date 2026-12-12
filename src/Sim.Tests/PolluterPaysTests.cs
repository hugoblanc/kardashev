using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The polluter pays (decision of 12/12/2026): the shared climate still sets how often and how hard the disasters strike,
/// but the biggest emitter of the match takes all of their harm and a player who emitted nothing half of it.
/// </summary>
public class PolluterPaysTests
{
    private const long OneDegree = 1_000_000_000;

    private static Simulation Match(MapType map, params string[] nations) => Simulation.Create(new MatchSetup
    {
        Seed = 7, MapSize = 96, MapType = map,
        Players = nations.Length == 0 ? [new("usa", 0), new("china", 1)] : nations.Select((n, i) => new PlayerSetup(n, i)).ToArray(),
    });

    private static void Strike(Simulation sim, string key, params Entity[] on)
    {
        var def = sim.Content.Disasters[key];
        sim.Announce(def, on.Select(b => new DisasterZone(b.Owner, b.Position, def.RadiusTiles)));
    }

    private static int Lost(Simulation sim, Entity b) => sim.BuildingDef(b).Hp - (sim.Get(b.Id)?.Hp ?? 0);

    /// <summary>A thaw on a barracks of each player, the first one the polluter and the second one clean.</summary>
    private static (int Polluter, int Clean) Thaw(Simulation sim)
    {
        sim.Run(1);
        sim.Players[0].EmittedNanoDeg = OneDegree;
        sim.Players[1].EmittedNanoDeg = 0;
        var a = sim.Place(0, "barracks");
        var b = sim.Place(1, "barracks");
        Strike(sim, "thaw", a, b);
        sim.Run(sim.Content.DisasterRules.WarningTicks + sim.Disaster!.DurationTicks + 2);
        return (Lost(sim, a), Lost(sim, b));
    }

    [Fact]
    public void The_biggest_emitter_takes_all_the_harm_a_clean_player_half_and_the_others_in_between()
    {
        var sim = Match(MapType.Tundra, "usa", "china", "india", "japan");
        sim.Players[0].EmittedNanoDeg = 2 * OneDegree;
        sim.Players[1].EmittedNanoDeg = 0;
        sim.Players[2].EmittedNanoDeg = OneDegree;
        sim.Players[3].EmittedNanoDeg = OneDegree / 2;
        Assert.Equal([100, 50, 75, 62], sim.Players.Select(p => sim.DisasterLiabilityPercent(p.Index)).ToArray());

        // A defeated emitter still counts, it warmed the planet all the same.
        sim.Players[0].Defeated = true;
        Assert.Equal(75, sim.DisasterLiabilityPercent(2));
        // A tie at the top: both take everything.
        sim.Players[2].EmittedNanoDeg = 2 * OneDegree;
        Assert.Equal(100, sim.DisasterLiabilityPercent(0));
        Assert.Equal(100, sim.DisasterLiabilityPercent(2));
    }

    [Fact]
    public void While_nobody_has_emitted_every_player_is_a_clean_one_and_equal_emitters_take_the_whole_harm()
    {
        (int, int) Losses(long emitted)
        {
            var sim = Match(MapType.Tundra);
            sim.Run(1);
            Assert.All(sim.Players, p => Assert.Equal(0, p.EmittedNanoDeg));
            foreach (var p in sim.Players) p.EmittedNanoDeg = emitted;
            Assert.All(sim.Players, p => Assert.Equal(emitted == 0 ? 50 : 100, sim.DisasterLiabilityPercent(p.Index)));
            var a = sim.Place(0, "barracks");
            var b = sim.Place(1, "barracks");
            Strike(sim, "thaw", a, b);
            sim.Run(sim.Content.DisasterRules.WarningTicks + sim.Disaster!.DurationTicks + 2);
            return (Lost(sim, a), Lost(sim, b));
        }
        var (cleanA, cleanB) = Losses(0);
        var (dirtyA, dirtyB) = Losses(OneDegree);
        Assert.Equal(cleanA, cleanB);
        Assert.Equal(dirtyA, dirtyB);
        Assert.InRange(cleanA, dirtyA / 2 - 15, dirtyA / 2 + 15);
    }

    [Fact]
    public void A_clean_player_loses_half_of_what_the_polluter_loses_to_the_same_disaster()
    {
        var (polluter, clean) = Thaw(Match(MapType.Tundra));
        Assert.True(polluter > 100, $"the polluter's barracks lost {polluter}");
        Assert.InRange(clean, polluter / 2 - 15, polluter / 2 + 15);
    }

    [Fact]
    public void The_share_of_the_blame_multiplies_with_the_countermeasure_and_the_nation_s_resistance()
    {
        var plain = Thaw(Match(MapType.Tundra, "usa", "usa"));
        var sim = Match(MapType.Tundra, "usa", "japan");
        sim.GrantTech(1, GameContent.FoundationsTechKey);
        var (polluter, clean) = Thaw(sim);
        Assert.Equal(plain.Polluter, polluter);
        Assert.Equal(25 * 80 / 100 * 50 / 100, sim.DamageShare(sim.Content.Disasters["thaw"], 1)); // tech 25 %, Japan 80 %, clean 50 %
        Assert.InRange(clean, polluter * 10 / 100 - 15, polluter * 10 / 100 + 15);
    }

    [Fact]
    public void A_clean_player_s_forests_burn_less()
    {
        var sim = Match(MapType.Continent);
        sim.Run(1);
        sim.Players[0].EmittedNanoDeg = OneDegree;
        var forest0 = sim.NearestNode(sim.Hq(0), "forest");
        var forest1 = sim.NearestNode(sim.Hq(1), "forest");
        int before0 = forest0.Amount, before1 = forest1.Amount;
        var def = sim.Content.Disasters["wildfire"];
        sim.Announce(def, [new DisasterZone(0, forest0.Position, def.RadiusTiles), new DisasterZone(1, forest1.Position, def.RadiusTiles)]);
        sim.Run(sim.Content.DisasterRules.WarningTicks + def.DurationTicks + 2);
        int burnt0 = before0 - (sim.Get(forest0.Id)?.Amount ?? 0), burnt1 = before1 - (sim.Get(forest1.Id)?.Amount ?? 0);
        Assert.True(burnt0 > 0);
        Assert.True(burnt1 * 100 / burnt0 is >= 40 and <= 60, $"{burnt1} burnt for the clean player, {burnt0} for the polluter");
    }

    [Fact]
    public void A_heatwave_kills_fewer_of_a_clean_player_s_workers()
    {
        var sim = Match(MapType.Desert);
        sim.ClimateNanoDeg = 2_600_000_000;
        sim.Run(1);
        sim.Players[0].EmittedNanoDeg = OneDegree;
        var farm0 = sim.Place(0, "farm");
        var farm1 = sim.Place(1, "farm");
        int worker = sim.Content.Units.IndexOf(GameContent.WorkerKey);
        for (int i = 0; i < 60; i++)
        {
            sim.SpawnUnitNear(worker, 0, farm0);
            sim.SpawnUnitNear(worker, 1, farm1);
        }
        int before = sim.UnitsOf(0, GameContent.WorkerKey).Count;
        Assert.Equal(before, sim.UnitsOf(1, GameContent.WorkerKey).Count);
        Strike(sim, "heatwave", farm0, farm1);
        sim.Run(sim.Content.DisasterRules.WarningTicks + sim.Disaster!.DurationTicks + 2);
        int lost0 = before - sim.UnitsOf(0, GameContent.WorkerKey).Count, lost1 = before - sim.UnitsOf(1, GameContent.WorkerKey).Count;
        Assert.True(lost0 >= 10, $"{lost0} of the polluter's workers died");
        Assert.True(lost1 < lost0 * 3 / 4, $"{lost1} of the clean player's workers died, {lost0} of the polluter's");
    }

    [Fact]
    public void A_clean_player_s_units_are_slowed_half_as_much()
    {
        Fix Walked(long emitted)
        {
            var sim = Match(MapType.Tundra);
            sim.Run(1);
            sim.Players[0].EmittedNanoDeg = OneDegree;
            sim.Players[1].EmittedNanoDeg = emitted;
            var hq = sim.Hq(1);
            var walker = sim.SpawnUnitNear(sim.Content.Units.IndexOf(GameContent.WorkerKey), 1, hq);
            var from = walker.Position;
            Strike(sim, "thaw", hq);
            sim.Run(sim.Content.DisasterRules.WarningTicks);
            var target = new FixVec2(from.X + Fix.FromInt(hq.Position.X < Fix.FromInt(48) ? 12 : -12), from.Y);
            sim.Run(Seconds(3), Kardashev.Sim.Commands.Command.Move(1, [walker.Id], target));
            return FixVec2.Distance(walker.Position, from);
        }
        // The thaw keeps 60 % of the speed: 80 % for a clean player, who loses half as much.
        Fix polluter = Walked(OneDegree), clean = Walked(0);
        Assert.True(clean * 100 > polluter * 120 && clean * 100 < polluter * 145, $"clean {clean}, polluter {polluter}");
    }

    [Fact]
    public void The_share_of_the_blame_needs_no_state_of_its_own_and_survives_a_snapshot()
    {
        var sim = Match(MapType.Tundra);
        sim.Run(1);
        sim.Players[0].EmittedNanoDeg = OneDegree;
        sim.Players[1].EmittedNanoDeg = OneDegree / 4;
        var copy = Match(MapType.Tundra);
        copy.LoadState(sim.SaveState());
        Assert.Equal(sim.DisasterLiabilityPercent(1), copy.DisasterLiabilityPercent(1));
        Assert.Equal(62, copy.DisasterLiabilityPercent(1));
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
    }
}
