using Kardashev.Bots.Balance;
using Kardashev.Sim.Content;

namespace Kardashev.Headless;

/// <summary>--bench: combat matrix at equal cost, break-even ratios of the counters, siege times.</summary>
internal static class BenchMode
{
    private static readonly string[] Military = ["infantry", "tank", "drone", "artillery"];

    /// <summary>--fight "tank 3-10 infantry 21": one fight per count of A in the range.</summary>
    public static void Sweep(string spec)
    {
        var p = spec.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var range = p[1].Split('-');
        int from = int.Parse(range[0]), to = int.Parse(range[^1]);
        for (int n = from; n <= to; n++)
        {
            var r = p.Length > 4 ? CombatBench.FightOnce(p[0], n, p[2], int.Parse(p[3]), null, 180, p[4] == "swap") : CombatBench.Fight(p[0], n, p[2], int.Parse(p[3]));
            Console.WriteLine($"  {r.A} x{n} vs {r.B} x{r.CountB}: vainqueur={r.Winner} survivants (2 côtés)={r.SurvivorsA}/{r.SurvivorsB} valeur restante={r.ValueLeftA}/{r.ValueLeftB} {r.Seconds}s");
        }
    }

    public static void Run(int budget)
    {
        var content = GameContent.CreateDefault();
        Console.WriteLine($"== Combats à coût égal (budget {budget}, valeur = Nourriture + Matériaux + Crédits)");
        Console.WriteLine("A vs B : effectifs, vainqueur, valeur restante A/B, échange (valeur détruite par A / valeur perdue par A), durée");
        for (int i = 0; i < Military.Length; i++)
            for (int j = i + 1; j < Military.Length; j++)
            {
                var r = CombatBench.EqualCost(Military[i], Military[j], budget, content);
                string w = r.Winner > 0 ? r.A : r.Winner < 0 ? r.B : "nul";
                Console.WriteLine($"  {r.A,-9} x{r.CountA,-3} vs {r.B,-9} x{r.CountB,-3} -> {w,-9} reste {r.ValueLeftA,5}/{r.ValueLeftB,-5} échange {r.ExchangeA,5:0.00}  {r.Seconds,3}s");
            }

        Console.WriteLine();
        Console.WriteLine("== Contres : valeur de B que bat une unité de valeur de A (2.0 = bat le double de sa valeur)");
        foreach (var (a, b) in new[] { ("tank", "infantry"), ("infantry", "drone"), ("drone", "tank"), ("drone", "artillery"), ("tank", "artillery"), ("infantry", "artillery") })
            Console.WriteLine($"  {a,-9} > {b,-9} : {CombatBench.BreakEvenRatio(a, b, budget, content):0.00}");
        Console.WriteLine("  (contrôle, sens inverse)");
        foreach (var (a, b) in new[] { ("infantry", "tank"), ("drone", "infantry"), ("tank", "drone") })
            Console.WriteLine($"  {a,-9} > {b,-9} : {CombatBench.BreakEvenRatio(a, b, budget, content):0.00}");

        Console.WriteLine();
        Console.WriteLine($"== Siège : secondes pour détruire un bâtiment avec un budget de {budget}");
        foreach (var building in new[] { "hq", "barracks", "housing" })
            foreach (var unit in Military)
            {
                int n = CombatBench.Count(content, unit, budget);
                int s = CombatBench.SiegeSeconds(unit, n, building, content);
                Console.WriteLine($"  {building,-9} <- {unit,-9} x{n,-3}: {(s < 0 ? "échec" : s + " s")}");
            }
    }
}
