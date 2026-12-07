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
