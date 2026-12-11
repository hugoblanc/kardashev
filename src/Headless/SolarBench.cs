using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>
/// --bench-solar and --bench-galaxy: a map's fleet at equal price (decision 64, lot 6b of plan-technique-age4.md). Price =
/// every stock the ship costs, as in SolarFleetTests and GalaxyFleetTests. For each pair: the fight at equal price (the
/// value left on each side), and the break-even ratio of the counter: how much of the loser's price one unit of the
/// winner's price beats (1.5 to 2 is the design's aim, design-age3-stellaire.md and design-age4-galactique.md, section 5).
/// The galaxy is measured over the eight phases of target acquisition, as its tests are (GalaxyFleetTests.Wins).
/// </summary>
internal static class SolarBench
{
    public const int Budget = 2100;

    private sealed record Fleet(string Title, int Budget, (string A, string B)[] Pairs, int Phases, Func<GameContent, (Simulation Sim, int Theatre, int X, int Y)> Arena);

    private static readonly Fleet Solar = new("Flotte du système", Budget,
    [
        (GameContent.CorvetteKey, GameContent.DroneSwarmKey), (GameContent.DroneSwarmKey, GameContent.StellarFrigateKey),
        (GameContent.StellarFrigateKey, GameContent.CorvetteKey), (GameContent.CorvetteKey, GameContent.SolarSailKey),
        (GameContent.DroneSwarmKey, GameContent.SolarSailKey), (GameContent.StellarFrigateKey, GameContent.SolarSailKey),
        (GameContent.CorvetteKey, GameContent.TugKey), (GameContent.StellarFrigateKey, GameContent.TugKey), (GameContent.DroneSwarmKey, GameContent.TugKey),
    ], 1, content =>
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        int solar = sim.SandboxAddSolar(swarms: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompletePetal(p);
        return (sim, solar, 30, 12);
    });

    /// <summary>2 520 buys a whole number of each ship of the triangle (28 Sentinelles, 25 Brise-coques, 9 Vaisseaux-mondes).</summary>
    private static readonly Fleet Galaxy = new("Flotte de la galaxie", 2520,
    [
        (GameContent.SentinelKey, GameContent.HullBreakerKey), (GameContent.HullBreakerKey, GameContent.WorldShipKey),
        (GameContent.WorldShipKey, GameContent.SentinelKey), (GameContent.SentinelKey, GameContent.RelativisticLauncherKey),
        (GameContent.HullBreakerKey, GameContent.RelativisticLauncherKey), (GameContent.WorldShipKey, GameContent.RelativisticLauncherKey),
    ], 8, content =>
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        int galaxy = sim.SandboxAddGalaxy(replicators: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompleteGreatBeam(p);
        var (x, y) = GalaxyArena(sim, galaxy);
        return (sim, galaxy, x, y);
    });

    public static int Price(UnitDef d) => d.Cost.AdvancedMaterials + d.Cost.Flux + d.Cost.Helium3 + d.Cost.Compute + d.Cost.ExoticMatter;

    public static void Run() => Run(Solar, "Mat. av. + Flux + Hélium-3 + Calcul");

    public static void RunGalaxy() => Run(Galaxy, "Flux + Matière exotique ; 8 phases d'acquisition, côtés échangés");

    private static void Run(Fleet fleet, string price)
    {
        var content = GameContent.CreateDefault();
        Console.WriteLine($"== {fleet.Title} à prix égal ({fleet.Budget} de chaque côté ; prix = {price})");
        Console.WriteLine("A > B : effectifs, prix restant A / B (côtés échangés), puis prix de B que bat une unité de prix de A, et de A que bat une unité de prix de B");
        foreach (var (a, b) in fleet.Pairs)
        {
            var (da, db) = (content.Units[a], content.Units[b]);
            int na = fleet.Budget / Price(da), nb = fleet.Budget / Price(db);
            var (leftA, leftB) = Fight(fleet, content, a, na, b, nb);
            Console.WriteLine($"   {a,-21} x{na,-2} > {b,-21} x{nb,-2} : reste {leftA,5} / {leftB,-5}  rapport {BreakEven(fleet, content, a, b):0.00}  (sens inverse {BreakEven(fleet, content, b, a):0.00})");
        }
    }

    /// <summary>
    /// The loser's group stays at the budget; the winner's shrinks while it still wins (more value left than the other side,
    /// over both sides of the field and every phase): the ratio is the loser's price over the smallest winning price.
    /// </summary>
    private static double BreakEven(Fleet fleet, GameContent content, string a, string b)
    {
        var (da, db) = (content.Units[a], content.Units[b]);
        int nb = fleet.Budget / Price(db), na = fleet.Budget / Price(da);
        bool Wins(int n) { var (l, r) = Fight(fleet, content, a, n, b, nb); return l > r; }
        if (!Wins(na))
        {
            while (na < 4 * fleet.Budget / Price(da) && !Wins(na)) na++;
        }
        else
        {
            while (na > 1 && Wins(na - 1)) na--;
        }
        return nb * Price(db) / (double)(na * Price(da));
    }

    /// <summary>Fights with A starting north then south, at each phase; the price left on each side, added up.</summary>
    private static (int LeftA, int LeftB) Fight(Fleet fleet, GameContent content, string a, int na, string b, int nb)
    {
        int leftA = 0, leftB = 0;
        for (int phase = 0; phase < fleet.Phases; phase++)
            foreach (bool swap in new[] { false, true })
            {
                var (la, lb) = FightOnce(fleet, content, a, na, b, nb, swap, phase);
                leftA += la;
                leftB += lb;
            }
        return (leftA, leftB);
    }

    private static (int LeftA, int LeftB) FightOnce(Fleet fleet, GameContent content, string a, int na, string b, int nb, bool swap, int phase)
    {
        var (sim, theatre, x, y) = fleet.Arena(content);
        for (int t = 0; t < phase; t++) sim.Step([]);
        static FixVec2 At(int tx, int ty) => FixVec2.TileCenter(tx, ty);
        int ya = swap ? y + 22 : y, yb = swap ? y : y + 22;
        var fleetA = Enumerable.Range(0, na).Select(i => sim.SandboxSpawnUnit(a, 0, At(x + i % 5 * 2, ya + i / 5 * 2), theatre)).ToList();
        var fleetB = Enumerable.Range(0, nb).Select(i => sim.SandboxSpawnUnit(b, 1, At(x + i % 5 * 2, yb + i / 5 * 2), theatre)).ToList();
        int two = 2 * Simulation.TicksPerSecond;
        // Loose orders on the galaxy, as its tests: the group march re-forms the fleets at each order of this loop.
        bool loose = fleet.Phases > 1;
        for (int t = 0; t < 120 * Simulation.TicksPerSecond && fleetA.Any(u => u.Alive) && fleetB.Any(u => u.Alive); t++)
        {
            if (t % two == 0)
                sim.Step([Command.AttackMove(0, fleetA.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, yb), loose),
                          Command.AttackMove(1, fleetB.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, ya), loose)]);
            else sim.Step([]);
        }
        int Left(List<Kardashev.Sim.Entities.Entity> group, string key) =>
            (int)group.Where(u => u.Alive).Sum(u => (long)Price(content.Units[key]) * u.Hp / sim.UnitDef(u).Hp);
        return (Left(fleetA, a), Left(fleetB, b));
    }

    /// <summary>
    /// The top-left corner of a 20 by 40 tile field of the galaxy, free, out of every nebula and far from every start zone
    /// (the Citadels shoot), the nearest the north-west corner: the same field for every fight of a seed.
    /// </summary>
    public static (int X, int Y) GalaxyArena(Simulation sim, int galaxy)
    {
        var t = sim.Theatres[galaxy];
        var map = t.Map;
        int reach = GameContent.CitadelRange + 10;
        bool Clear(int x0, int y0)
        {
            foreach (var z in t.StartZones)
                if (x0 < z.AnchorX + reach && z.AnchorX - reach < x0 + 20 && y0 < z.AnchorY + reach && z.AnchorY - reach < y0 + 40) return false;
            for (int y = y0; y < y0 + 40; y++)
                for (int x = x0; x < x0 + 20; x++)
                    if (!map.InBounds(x, y) || map.IsSlow(x, y) || !map.CanPlace(x, y, 1)) return false;
            return true;
        }
        for (int d = 8; d < map.Width; d += 4)
            for (int y0 = 8; y0 <= d; y0 += 4)
            {
                if (Clear(d, y0)) return (d, y0);
                if (Clear(y0, d)) return (y0, d);
            }
        throw new InvalidOperationException("No open field in the galaxy.");
    }
}
