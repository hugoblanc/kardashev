using System.Linq;
using Kardashev.Bots;
using Kardashev.Bots.Balance;
using Kardashev.Sim.Content;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// No civilisation wins more than 60 % of a fixed series of bot matches (each pair, same level on both sides, seats
/// alternated) at the two levels where the bots lean most on the nation bonuses (the USA won 74 % of them before the
/// civilisations' framework): the guard of the nations' balance (docs/design/civilisations/GABARIT.md). The series is
/// deterministic, so the test fails exactly when a change of content or bots tips it. Wider measure: Headless --nation-table.
/// </summary>
public class NationBalanceTests(ITestOutputHelper output)
{
    private const double Threshold = 0.60;

    [Fact]
    public void No_nation_wins_more_than_sixty_percent_of_the_fixed_series()
    {
        var nations = GameContent.CreateDefault().Nations.All.Select(n => n.Key).ToList();
        var duels = new[] { BotLevel.VeryEasy, BotLevel.Easy }
            .SelectMany(level => NationBalance.RoundRobin(nations, level, seed: 1, games: 14, minutes: 40))
            .ToList();
        var records = NationBalance.Records(nations, duels);
        foreach (var r in records) output.WriteLine($"{r.Nation}: {r.Wins} / {r.Decided}, {r.Draws} nulles ({r.Rate:P0})");
        Assert.True(records.Sum(r => r.Decided) >= duels.Count * 3 / 2, "trop de parties nulles : la série ne mesure rien");
        foreach (var r in records)
            Assert.True(r.Rate <= Threshold, $"{r.Nation} gagne {r.Wins} parties sur {r.Decided} ({r.Rate:P0}), au-delà de {Threshold:P0}");
    }
}
