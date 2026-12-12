using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Balance;
using Kardashev.Sim.Content;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The guard of the nations' balance (docs/design/civilisations/GABARIT.md, section 8): every pair of nations at the four
/// levels, two seeds a pair and a level, each seed played once with each nation at each seat (NationBalance.RoundRobin):
/// exactly the games of Headless --nation-table --games 4. Each pair and level has its own seeds, so that one map does not
/// weigh in every pair, and a pair's games never depend on the other nations: adding a balanced nation only adds its own
/// games to the others' records. It fails on a nation out of 35 to 65 % that is also more than 3 standard deviations from
/// chance (NationBalance.IsImbalanced with GuardThreshold): at 144 games a nation, 94 wins or more (or 50 or fewer).
/// A coarse net: it catches a nation beyond about 68 % over all levels, not a gap of a few points, nor one level alone;
/// the measure to balance the nations is Headless --nation-table --games 20 at --seed 1 and 2. With the rates of 12/12
/// (44 to 56 %), chance alone makes it fail about one change of simulation in twenty: then measure before touching a nation.
/// 720 games, ~3 min alone.
/// </summary>
public class NationBalanceTests(ITestOutputHelper output)
{
    /// <summary>Games per pair and level: two seeds, each nation once at each seat.</summary>
    private const int GamesPerPair = 4;

    [Fact]
    public void No_nation_is_far_from_even_over_every_pair()
    {
        var nations = GameContent.CreateDefault().Nations.All.Select(n => n.Key).ToList();
        var duels = new[] { BotLevel.VeryEasy, BotLevel.Easy, BotLevel.Normal, BotLevel.Hard }
            .SelectMany(level => NationBalance.RoundRobin(nations, level, seed: 1, GamesPerPair, minutes: 45))
            .ToList();
        var records = NationBalance.Records(nations, duels);
        foreach (var r in records) output.WriteLine($"{r.Nation}: {r.Wins} / {r.Decided}, {r.Draws} nulles ({r.Rate:P0}, {r.Sigma:0.0} σ)");
        Assert.True(records.Sum(r => r.Decided) >= duels.Count * 3 / 2, "trop de parties nulles : la série ne mesure rien");
        foreach (var r in records)
            Assert.False(NationBalance.IsImbalanced(r, NationBalance.GuardThreshold),
                $"{r.Nation} gagne {r.Wins} parties sur {r.Decided} ({r.Rate:P0}, {r.Sigma:0.0} σ) : hors de {1 - NationBalance.GuardThreshold:P0} à {NationBalance.GuardThreshold:P0} au-delà de {NationBalance.Sigmas} écarts types");
    }
}
