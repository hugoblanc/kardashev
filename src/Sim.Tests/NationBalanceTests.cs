using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Balance;
using Kardashev.Sim.Content;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// No civilisation wins more than 60 % of a fixed series of bot matches (14 games per nation and level against rotating
/// opponents, same level on both sides, each nation at both seats) at the two levels where the bots lean most on the nation bonuses (the USA won 74 % of them before the
/// civilisations' framework): the guard of the nations' balance (docs/design/civilisations/GABARIT.md). The series is
/// deterministic, so the test fails exactly when a change of content or bots tips it. Wider measure: Headless --nation-table.
/// </summary>
public class NationBalanceTests(ITestOutputHelper output)
{
    [Fact]
    public void No_nation_wins_more_than_sixty_percent_of_the_fixed_series()
    {
        var nations = GameContent.CreateDefault().Nations.All.Select(n => n.Key).ToList();
        var duels = new[] { BotLevel.VeryEasy, BotLevel.Easy }
            .SelectMany(level => NationBalance.Rotation(nations, level, seed: 1, gamesPerNation: 14, minutes: 40))
            .ToList();
        var records = NationBalance.Records(nations, duels);
        foreach (var r in records) output.WriteLine($"{r.Nation}: {r.Wins} / {r.Decided}, {r.Draws} nulles ({r.Rate:P0})");
        Assert.True(records.Sum(r => r.Decided) >= duels.Count * 3 / 2, "trop de parties nulles : la série ne mesure rien");
        // Both: above 60 %, and far enough from chance that a short series does not fail on noise (28 games: 20 wins).
        foreach (var r in records)
            Assert.False(r.Rate > NationBalance.Threshold && r.Sigma > NationBalance.Sigmas,
                $"{r.Nation} gagne {r.Wins} parties sur {r.Decided} ({r.Rate:P0}, {r.Sigma:0.0} σ), au-delà de {NationBalance.Threshold:P0}");
    }
}
