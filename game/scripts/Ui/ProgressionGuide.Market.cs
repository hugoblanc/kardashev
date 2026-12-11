using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// A stock that piles up while another runs short: the step sends to the market (Hugo, 2026-12-11: a match ended with
/// 6 000 Food and 7 000 Credits unused, and he found no way to convert them).
/// </summary>
public static partial class ProgressionGuide
{
    /// <summary>A stock from which the surplus is worth a step.</summary>
    public const int SurplusStock = 3000;
    /// <summary>The scarcest stock must be under this share of the largest (in percent).</summary>
    public const int ShortagePercent = 20;

    private static readonly ResourceKind[] Age1Stocks = [ResourceKind.Food, ResourceKind.Materials, ResourceKind.Credits];

    private static string Partitive(ResourceKind k) => k == ResourceKind.Food ? "de la nourriture" : $"des {StockStyle.Lower(k)}";

    private static GuideStep? Surplus(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        if (sim.MarketBuilding(player) == null) return null;
        var p = sim.Players[player];
        // What the Planetary project will cost is kept: the step never offers to trade away the project's savings.
        var project = sim.PlanetaryCost(player, sim.PlanetaryPathFor(player));
        int Free(ResourceKind k) => p.Get(k).ToIntFloor() - project[k];
        ResourceKind most = Age1Stocks[0], least = Age1Stocks[0];
        foreach (var k in Age1Stocks)
        {
            if (Free(k) > Free(most)) most = k;
            if (p.Get(k) < p.Get(least)) least = k;
        }
        int high = Free(most), low = p.Get(least).ToIntFloor();
        if (high < SurplusStock || low * 100 >= high * ShortagePercent) return null;
        string detail = $"{Texts.Count(high)} en {StockStyle.Lower(most)} qui dorment, {Texts.Count(low)} en {StockStyle.Lower(least)} : ";
        if (most == ResourceKind.Credits)
            return step($"Achetez {Partitive(least)} au Marché", detail + "le Marché les change.", GuideAction.OpenMarket, null);
        string then = least == ResourceKind.Credits ? "" : $", puis achetez {Partitive(least)}";
        return step($"Vendez votre surplus de {StockStyle.Lower(most)} au Marché", detail + $"vendez-en contre des crédits{then}.", GuideAction.OpenMarket, null);
    }
}
