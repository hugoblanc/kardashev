using Kardashev.Bots.Balance;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Guard rails on the unit numbers of GameContent, measured with the combat bench at equal cost
/// (value = food + materials + credits). The triangle is meant to be about 2 to 1.
/// </summary>
public class BalanceTests(ITestOutputHelper output)
{
    private const int Budget = 1500;

    [Theory]
    [InlineData("tank", "infantry")]
    [InlineData("infantry", "drone")]
    [InlineData("drone", "tank")]
    public void Counter_beats_about_twice_its_value(string counter, string victim)
    {
        double ratio = CombatBench.BreakEvenRatio(counter, victim, Budget);
        double reverse = CombatBench.BreakEvenRatio(victim, counter, Budget);
        output.WriteLine($"{counter} > {victim}: {ratio:0.00}, reverse {reverse:0.00}");
        Assert.InRange(ratio, 1.6, 2.6);
        Assert.InRange(reverse, 0.3, 0.65);
    }

    [Fact]
    public void Equal_armies_trade_evenly_from_either_side()
    {
        // Same army on both sides, each side played from both corners: neither may crush the other.
        var r = CombatBench.Fight("infantry", 20, "infantry", 20);
        output.WriteLine($"left {r.ValueLeftA} / {r.ValueLeftB}");
        Assert.True(System.Math.Abs(r.ValueLeftA - r.ValueLeftB) < r.ValueA / 3);
        Assert.Equal(1, CombatBench.Fight("infantry", 23, "infantry", 20).Winner);
    }

    [Fact]
    public void Seat_order_wins_no_more_mirror_fights_than_chance()
    {
        // Units act in Id order and a shot lands at once, so within a tick seat 0 (spawned first) fires first. One mirror
        // fight may tip on that, but over many the seats must stay even: a rule that lets the first seat strike first
        // would win it nearly all of them (rapport-biais-siege.md).
        int seat0 = 0, seat1 = 0;
        foreach (var unit in new[] { "infantry", "tank", "sniper", "drone" })
            for (int n = 4; n <= 30; n += 2)
            {
                int w = CombatBench.Fight(unit, n, unit, n).Winner;
                if (w > 0) seat0++;
                else if (w < 0) seat1++;
            }
        output.WriteLine($"seat 0 {seat0}, seat 1 {seat1}");
        int decided = seat0 + seat1;
        Assert.True(decided >= 40, $"only {decided} of 56 fights decided: the test measures nothing");
        // Within 2.5 standard deviations of an even split (one in 80 by chance alone; the fights are deterministic).
        double gap = System.Math.Abs(seat0 - decided / 2.0) / (System.Math.Sqrt(decided) / 2);
        Assert.True(gap < 2.5, $"seat 0 wins {seat0} of {decided} mirror fights ({gap:0.0} standard deviations)");
    }

    [Fact]
    public void Artillery_is_the_siege_unit_and_weak_in_open_battle()
    {
        var content = Content.GameContent.CreateDefault();
        int art = CombatBench.SiegeSeconds("artillery", CombatBench.Count(content, "artillery", Budget));
        int tank = CombatBench.SiegeSeconds("tank", CombatBench.Count(content, "tank", Budget));
        int infantry = CombatBench.SiegeSeconds("infantry", CombatBench.Count(content, "infantry", Budget));
        output.WriteLine($"HQ siege at equal budget: artillery {art}s, tanks {tank}s, infantry {infantry}s (-1 = failed)");
        Assert.InRange(art, 1, 60);
        Assert.True(tank < 0 || tank > 2 * art, "tanks must be much slower than artillery against the HQ");
        Assert.True(infantry < 0 || infantry > 2 * art, "infantry must be much slower than artillery against the HQ");
        Assert.Equal(-1, CombatBench.EqualCost("artillery", "tank", Budget).Winner);
        Assert.Equal(-1, CombatBench.EqualCost("artillery", "drone", Budget).Winner);
    }
}
