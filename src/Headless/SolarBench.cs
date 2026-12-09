using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>
/// --bench-solar: the fleet of the solar system at equal price (decision 64). Price = every stock the ship costs, as in
/// SolarFleetTests. For each pair: the fight at equal price (2 100 a side, the value left on each side), and the
/// break-even ratio of the counter: how much of the loser's price one unit of the winner's price beats (1.5 to 2 is
/// the design's aim, design-age3-stellaire.md, section 5).
/// </summary>
internal static class SolarBench
{
    public const int Budget = 2100;

    private static readonly (string A, string B)[] Pairs =
    [
        (GameContent.CorvetteKey, GameContent.DroneSwarmKey), (GameContent.DroneSwarmKey, GameContent.StellarFrigateKey),
        (GameContent.StellarFrigateKey, GameContent.CorvetteKey), (GameContent.CorvetteKey, GameContent.SolarSailKey),
        (GameContent.DroneSwarmKey, GameContent.SolarSailKey), (GameContent.StellarFrigateKey, GameContent.SolarSailKey),
        (GameContent.CorvetteKey, GameContent.TugKey), (GameContent.StellarFrigateKey, GameContent.TugKey), (GameContent.DroneSwarmKey, GameContent.TugKey),
    ];

    public static int Price(UnitDef d) => d.Cost.AdvancedMaterials + d.Cost.Flux + d.Cost.Helium3 + d.Cost.Compute;

    public static void Run()
    {
        var content = GameContent.CreateDefault();
        Console.WriteLine($"== Flotte du système à prix égal ({Budget} de chaque côté ; prix = Mat. av. + Flux + Hélium-3 + Calcul)");
        Console.WriteLine("A > B : effectifs, prix restant A / B (deux combats, côtés échangés), puis prix de B que bat une unité de prix de A, et de A que bat une unité de prix de B");
        foreach (var (a, b) in Pairs)
        {
            var (da, db) = (content.Units[a], content.Units[b]);
            int na = Budget / Price(da), nb = Budget / Price(db);
            var (leftA, leftB) = Fight(content, a, na, b, nb);
            Console.WriteLine($"   {a,-16} x{na,-2} > {b,-16} x{nb,-2} : reste {leftA,4} / {leftB,-4}  rapport {BreakEven(content, a, b):0.00}  (sens inverse {BreakEven(content, b, a):0.00})");
        }
    }

    /// <summary>
    /// The loser's group stays at the budget; the winner's shrinks while it still wins both fights (more value left than
    /// the other side, from each side of the field): the ratio is the loser's price over the smallest winning price.
    /// </summary>
    public static double BreakEven(GameContent content, string a, string b)
    {
        var (da, db) = (content.Units[a], content.Units[b]);
        int nb = Budget / Price(db), na = Budget / Price(da);
        bool Wins(int n) { var (l, r) = Fight(content, a, n, b, nb); return l > r; }
        if (!Wins(na))
        {
            while (na < 4 * Budget / Price(da) && !Wins(na)) na++;
        }
        else
        {
            while (na > 1 && Wins(na - 1)) na--;
        }
        return nb * Price(db) / (double)(na * Price(da));
    }

    /// <summary>Two fights, A starting north then south, as SolarFleetTests.EqualCostFight; the price left on each side, added up.</summary>
    public static (int LeftA, int LeftB) Fight(GameContent content, string a, int na, string b, int nb)
    {
        var (a1, b1) = FightOnce(content, a, na, b, nb, swap: false);
        var (a2, b2) = FightOnce(content, a, na, b, nb, swap: true);
        return (a1 + a2, b1 + b2);
    }

    private static (int LeftA, int LeftB) FightOnce(GameContent content, string a, int na, string b, int nb, bool swap)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        int solar = sim.SandboxAddSolar(swarms: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompletePetal(p);
        int x = 30, y = 12;
        static FixVec2 At(int tx, int ty) => FixVec2.TileCenter(tx, ty);
        int ya = swap ? y + 22 : y, yb = swap ? y : y + 22;
        var fleetA = Enumerable.Range(0, na).Select(i => sim.SandboxSpawnUnit(a, 0, At(x + i % 5 * 2, ya + i / 5 * 2), solar)).ToList();
        var fleetB = Enumerable.Range(0, nb).Select(i => sim.SandboxSpawnUnit(b, 1, At(x + i % 5 * 2, yb + i / 5 * 2), solar)).ToList();
        int two = 2 * Simulation.TicksPerSecond;
        for (int t = 0; t < 120 * Simulation.TicksPerSecond && fleetA.Any(u => u.Alive) && fleetB.Any(u => u.Alive); t++)
        {
            if (t % two == 0)
                sim.Step([Command.AttackMove(0, fleetA.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, yb)),
                          Command.AttackMove(1, fleetB.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, ya))]);
            else sim.Step([]);
        }
        int Left(List<Kardashev.Sim.Entities.Entity> fleet, string key) =>
            (int)fleet.Where(u => u.Alive).Sum(u => (long)Price(content.Units[key]) * u.Hp / sim.UnitDef(u).Hp);
        return (Left(fleetA, a), Left(fleetB, b));
    }
}
