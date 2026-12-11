using Kardashev.Bots.Balance;
using Kardashev.Sim.Content;

namespace Kardashev.Headless;

/// <summary>
/// --bench-tiers: what the army tiers (M8) are worth in a fight. Mirror fights (the same army on both sides, one side with
/// tiers), then fights at equal price, where the side with tiers paid them out of its army: from which army size a tier pays.
/// </summary>
internal static class TierBench
{
    private sealed record Case(string Name, (string Unit, int Count)[] Army, string[] Families);

    private static readonly Case[] Cases =
    [
        new("fantassins", [("infantry", 30)], ["infantry"]),
        new("blindés", [("tank", 12)], ["vehicles"]),
        new("armée mixte", [("infantry", 20), ("sniper", 6), ("medic", 3), ("tank", 8), ("drone", 6), ("artillery", 2)], ["infantry", "vehicles"]),
    ];

    public static void Run()
    {
        var content = GameContent.CreateDefault();
        Console.WriteLine("== Miroirs : la même armée des deux côtés, A avec des paliers (valeur restante A/B sur les deux côtés de la carte, échange = valeur détruite par A / valeur perdue par A)");
        foreach (var c in Cases)
        {
            Console.WriteLine($"  {c.Name} ({Describe(c.Army)})");
            foreach (var (label, techs) in Sets(c.Families))
            {
                var r = CombatBench.FightWithTechs(c.Army, techs, c.Army, [], content);
                Console.WriteLine($"    {label,-28} reste {r.ValueLeftA,6}/{r.ValueLeftB,-6} échange {r.ExchangeA,5:0.00}  {r.Seconds,3}s");
            }
        }

        Console.WriteLine();
        Console.WriteLine("== Prix égal : A paie ses paliers sur son budget d'armée, B met tout en unités (vainqueur, valeur restante A/B, échange)");
        foreach (var c in Cases)
        {
            Console.WriteLine($"  {c.Name}");
            foreach (int budget in new[] { 1500, 3000, 6000, 10000 })
                foreach (var (label, techs) in Sets(c.Families))
                {
                    int tierValue = techs.Sum(t => Value(content.Techs[t].Cost));
                    if (tierValue >= budget) continue;
                    var a = Scale(content, c.Army, budget - tierValue);
                    var b = Scale(content, c.Army, budget);
                    var r = CombatBench.FightWithTechs(a, techs, b, [], content);
                    string w = r.Winner > 0 ? "A (paliers)" : r.Winner < 0 ? "B (nombre)" : "nul";
                    Console.WriteLine($"    budget {budget,5}  {label,-28} paliers {tierValue,5}  A {Count(a),3} u. contre B {Count(b),3} u. -> {w,-11} reste {r.ValueLeftA,6}/{r.ValueLeftB,-6} échange {r.ExchangeA,5:0.00}");
                }
        }

        Console.WriteLine();
        Console.WriteLine("== Contres à valeur égale (budget 3000, paliers offerts) : un palier renverse-t-il un contre ?");
        foreach (var (a, fa, b, fb) in new[] { ("infantry", "infantry", "tank", ""), ("tank", "vehicles", "infantry", "infantry"), ("drone", "vehicles", "tank", "vehicles"), ("infantry", "infantry", "sniper", "") })
        {
            var ta = fa == "" ? [] : AllTiers(fa);
            var tb = fb == "" ? [] : AllTiers(fb);
            var army = new[] { (a, CombatBench.Count(content, a, 3000)) };
            var other = new[] { (b, CombatBench.Count(content, b, 3000)) };
            var bare = CombatBench.Fight(army, other, content);
            var tiered = CombatBench.FightWithTechs(army, ta, other, tb, content);
            Console.WriteLine($"  {a} x{army[0].Item2} ({(fa == "" ? "sans" : "3 + 3 paliers")}) contre {b} x{other[0].Item2} ({(fb == "" ? "sans" : "3 + 3 paliers")}) : échange {bare.ExchangeA:0.00} sans paliers, {tiered.ExchangeA:0.00} avec");
        }
    }

    /// <summary>The tier sets compared: attack only, armour only, then both, one to three tiers each.</summary>
    private static IEnumerable<(string Label, string[] Techs)> Sets(string[] families)
    {
        foreach (int n in new[] { 1, 2, 3 }) yield return ($"attaque {Roman(n)}", Line(families, attack: true, n));
        foreach (int n in new[] { 1, 2, 3 }) yield return ($"armure {Roman(n)}", Line(families, attack: false, n));
        yield return ("attaque I + armure I", [.. Line(families, true, 1), .. Line(families, false, 1)]);
        yield return ("attaque III + armure III", [.. Line(families, true, 3), .. Line(families, false, 3)]);
    }

    private static string[] AllTiers(string family) => [.. Line([family], true, 3), .. Line([family], false, 3)];

    private static string[] Line(string[] families, bool attack, int upTo) =>
        families.SelectMany(f => Enumerable.Range(1, upTo).Select(t => GameContent.ArmyTierKey(f, attack, t))).ToArray();

    private static string Roman(int n) => n switch { 1 => "I", 2 => "I-II", _ => "I-III" };

    /// <summary>The army's proportions, scaled to a budget (at least one unit of each kind).</summary>
    private static (string Unit, int Count)[] Scale(GameContent content, (string Unit, int Count)[] army, int budget)
    {
        int value = army.Sum(g => CombatBench.Value(content, g.Unit) * g.Count);
        return army.Select(g => (g.Unit, System.Math.Max(1, (int)System.Math.Round(g.Count * (double)budget / value)))).ToArray();
    }

    private static int Count((string Unit, int Count)[] army) => army.Sum(g => g.Count);
    private static int Value(Cost c) => c.Food + c.Materials + c.Credits;
    private static string Describe((string Unit, int Count)[] army) => string.Join(" + ", army.Select(g => $"{g.Unit} {g.Count}"));
}
