using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The war in the galaxy (lot 6b of plan-technique-age4.md; design-age4-galactique.md, sections 4.1 and 5): the Chantier
/// galactique and its four ships, the triangle Sentinelle > Brise-coque > Vaisseau-monde > Sentinelle at x1.5 to x2 of
/// its price, the Lanceur relativiste that breaks a Citadel and a Bastion from beyond their guns and dies to a Sentinelle,
/// and the Bastion that holds against three Sentinelles. Fights on the real galaxy, in a field clear of nebulae.
/// </summary>
public class GalaxyFleetTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    private static (Simulation Sim, int Galaxy) Galaxy(GameContent? content = null)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        int galaxy = sim.SandboxAddGalaxy(replicators: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompleteGreatBeam(p);
        return (sim, galaxy);
    }

    /// <summary>Every stock the ship costs, as --bench-galaxy: Flux and Exotic matter.</summary>
    private static int Price(UnitDef d) => d.Cost.Flux + d.Cost.ExoticMatter;

    /// <summary>2 520 buys a whole number of each ship of the triangle (28 Sentinelles, 25 Brise-coques, 9 Vaisseaux-mondes).</summary>
    private const int Budget = 2520;

    /// <summary>
    /// The top-left corner of a 20 by 40 tile field, free, out of every nebula (they slow ships down) and far from every
    /// Citadel's guns, the nearest the north-west corner; as --bench-galaxy (SolarBench.GalaxyArena).
    /// </summary>
    private static (int X, int Y) Arena(Simulation sim, int galaxy)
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
        throw new System.InvalidOperationException("No open field in the galaxy.");
    }

    /// <summary>
    /// <paramref name="na"/> A against <paramref name="nb"/> B, 22 tiles apart in the field, each ship at its own speed (loose
    /// orders: the group march re-forms the fleets at every order of this loop); the price left on each side, damage counted.
    /// </summary>
    private static (int LeftA, int LeftB) Fight(string a, int na, string b, int nb, bool swap = false, int phase = 0, GameContent? content = null)
    {
        var (sim, galaxy) = Galaxy(content);
        sim.Run(phase);
        var (x, y) = Arena(sim, galaxy);
        int ya = swap ? y + 22 : y, yb = swap ? y : y + 22;
        var fleetA = Enumerable.Range(0, na).Select(i => sim.SandboxSpawnUnit(a, 0, At(x + i % 5 * 2, ya + i / 5 * 2), galaxy)).ToList();
        var fleetB = Enumerable.Range(0, nb).Select(i => sim.SandboxSpawnUnit(b, 1, At(x + i % 5 * 2, yb + i / 5 * 2), galaxy)).ToList();
        for (int t = 0; t < Seconds(120) && fleetA.Any(u => u.Alive) && fleetB.Any(u => u.Alive); t++)
        {
            if (t % Seconds(2) == 0)
                sim.Step([Command.AttackMove(0, fleetA.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, yb), loose: true),
                          Command.AttackMove(1, fleetB.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, ya), loose: true)]);
            else sim.Step([]);
        }
        int Left(List<Entity> fleet) => (int)fleet.Where(u => u.Alive).Sum(u => (long)Price(sim.UnitDef(u)) * u.Hp / sim.UnitDef(u).Hp);
        return (Left(fleetA), Left(fleetB));
    }

    private static (int LeftA, int LeftB) EqualCostFight(string a, string b, bool swap, GameContent? content = null)
    {
        var c = content ?? GameContent.CreateDefault();
        return Fight(a, Budget / Price(c.Units[a]), b, Budget / Price(c.Units[b]), swap, content: content);
    }

    [Theory]
    [InlineData(GameContent.SentinelKey, GameContent.HullBreakerKey)]
    [InlineData(GameContent.HullBreakerKey, GameContent.WorldShipKey)]
    [InlineData(GameContent.WorldShipKey, GameContent.SentinelKey)]
    // The nations' versions keep their family's place in the triangle (GameContent.Nation.*.cs).
    [InlineData(GameContent.HullBreakerKey, GameContent.StarFortressKey)]
    [InlineData(GameContent.StarFortressKey, GameContent.SentinelKey)]
    // The Lanceur is a siege ship: the Sentinelle and the Vaisseau-monde beat it clearly in open space (the Brise-coque by
    // little, 1.14 at --bench-galaxy).
    [InlineData(GameContent.SentinelKey, GameContent.RelativisticLauncherKey)]
    [InlineData(GameContent.WorldShipKey, GameContent.RelativisticLauncherKey)]
    // A nation's version keeps its place in the triangle (Nigeria's Coursière stellaire).
    [InlineData(GameContent.StarCourierKey, GameContent.HullBreakerKey)]
    [InlineData(GameContent.WorldShipKey, GameContent.StarCourierKey)]
    [InlineData(GameContent.StarCourierKey, GameContent.RelativisticLauncherKey)]
    [InlineData(GameContent.StarFortressKey, GameContent.RelativisticLauncherKey)]
    // Japan's Sentinelle sans équipage keeps the Sentinelle's place in the triangle (japan.md).
    [InlineData(GameContent.CrewlessSentinelKey, GameContent.HullBreakerKey)]
    [InlineData(GameContent.WorldShipKey, GameContent.CrewlessSentinelKey)]
    // Brazil's Vaisseau-forêt keeps the Vaisseau-monde's place in the triangle (brazil.md).
    [InlineData(GameContent.HullBreakerKey, GameContent.ForestShipKey)]
    [InlineData(GameContent.ForestShipKey, GameContent.SentinelKey)]
    // South Korea's Vaisseau-chantier (south_korea.md).
    [InlineData(GameContent.HullBreakerKey, GameContent.YardShipKey)]
    [InlineData(GameContent.YardShipKey, GameContent.SentinelKey)]
    [InlineData(GameContent.YardShipKey, GameContent.RelativisticLauncherKey)]
    public void Each_ship_beats_the_one_it_counters_at_equal_cost(string winner, string loser)
    {
        foreach (bool swap in new[] { false, true })
        {
            var (left, leftLoser) = EqualCostFight(winner, loser, swap);
            Assert.True(leftLoser == 0, $"{loser} wiped out (swap {swap}): {leftLoser} left, {winner} {left} left");
            Assert.True(left >= Budget / 3, $"{winner} wins clearly (swap {swap}): {left} of {Budget} left");
        }
    }

    /// <summary>
    /// Over both sides and the eight phases of target acquisition (a unit looks for a target when the tick plus its Id is
    /// a multiple of 8), as SolarFleetTests: a fight turns on who picks first, which one phase alone would measure.
    /// </summary>
    private static bool Wins(string a, int na, string b, int nb)
    {
        long left = 0;
        for (int phase = 0; phase < 8; phase++)
            foreach (bool swap in new[] { false, true })
            {
                var (la, lb) = Fight(a, na, b, nb, swap, phase);
                left += la - lb;
            }
        return left > 0;
    }

    /// <summary>
    /// The price of the victim that one unit of the counter's price beats (design, section 5.1: x1.5 to x2), as an interval:
    /// the counter's fleet shrinks one ship at a time, so the true ratio lies between the last fleet that wins and the
    /// first that loses. Nine Vaisseaux-mondes step through 1.5, 1.8, 2.25: a measure of 1.8 means 1.8 to 2.25.
    /// </summary>
    private static (double Low, double High) BreakEven(string counter, string victim)
    {
        var c = GameContent.CreateDefault();
        int pc = Price(c.Units[counter]), pv = Price(c.Units[victim]);
        int nv = Budget / pv, nc = Budget / pc;
        while (nc > 1 && Wins(counter, nc - 1, victim, nv)) nc--;
        return (nv * pv / (double)(nc * pc), nc > 1 ? nv * pv / (double)((nc - 1) * pc) : double.PositiveInfinity);
    }

    /// <summary>Nested so that xUnit runs these longer fights beside the other tests of the class.</summary>
    public class Counters
    {
        [Theory]
        [InlineData(GameContent.SentinelKey, GameContent.HullBreakerKey)]
        [InlineData(GameContent.HullBreakerKey, GameContent.WorldShipKey)]
        [InlineData(GameContent.WorldShipKey, GameContent.SentinelKey)]
        [InlineData(GameContent.StarCourierKey, GameContent.HullBreakerKey)]
        [InlineData(GameContent.WorldShipKey, GameContent.StarCourierKey)]
        // Russia's Lanceur à fragmentation keeps the Brise-coque's place in the triangle (russia.md).
        [InlineData(GameContent.SentinelKey, GameContent.FragmentationLauncherKey)]
        [InlineData(GameContent.FragmentationLauncherKey, GameContent.WorldShipKey)]
        [InlineData(GameContent.HullBreakerKey, GameContent.StarFortressKey)]
        [InlineData(GameContent.StarFortressKey, GameContent.SentinelKey)]
        // India's Sentinelle de série keeps the Sentinelle's place in the triangle (india.md).
        [InlineData(GameContent.SeriesSentinelKey, GameContent.HullBreakerKey)]
        [InlineData(GameContent.WorldShipKey, GameContent.SeriesSentinelKey)]
        // Japan's Sentinelle sans équipage (japan.md).
        [InlineData(GameContent.CrewlessSentinelKey, GameContent.HullBreakerKey)]
        [InlineData(GameContent.WorldShipKey, GameContent.CrewlessSentinelKey)]
        [InlineData(GameContent.HullBreakerKey, GameContent.ForestShipKey)]
        [InlineData(GameContent.ForestShipKey, GameContent.SentinelKey)]
        [InlineData(GameContent.HullBreakerKey, GameContent.YardShipKey)]
        [InlineData(GameContent.YardShipKey, GameContent.SentinelKey)]
        // Saudi Arabia's Vaisseau-ligne keeps the Vaisseau-monde's place (saudi_arabia.md).
        [InlineData(GameContent.HullBreakerKey, GameContent.LineShipKey)]
        [InlineData(GameContent.LineShipKey, GameContent.SentinelKey)]
        public void Each_counter_of_the_triangle_beats_one_and_a_half_to_twice_its_price(string counter, string victim)
        {
            var (low, high) = BreakEven(counter, victim);
            System.Console.WriteLine($"{counter} > {victim}: {low:0.00} to {high:0.00}");
            // The smallest winning fleet within x1.5 to x2, and one ship fewer no longer winning at x2.5: a counter at x3 fails.
            Assert.InRange(low, 1.5, 2.0);
            Assert.True(high <= 2.5, $"{counter} > {victim}: {low:0.00} to {high:0.00}");
        }
    }

    /// <summary>The same content with no damage bonus for the ships of the galaxy: what is left is the bare stats.</summary>
    private static GameContent WithoutGalaxyBonuses()
    {
        var c = GameContent.CreateDefault();
        var bonuses = typeof(UnitDef).GetProperty(nameof(UnitDef.Bonuses))!;
        foreach (var u in c.Units.All.Where(u => u.Theatre == GameContent.GalaxyTheatre)) bonuses.SetValue(u, System.Array.Empty<DamageBonus>());
        return c;
    }

    [Theory]
    [InlineData(GameContent.SentinelKey, GameContent.HullBreakerKey)]
    [InlineData(GameContent.HullBreakerKey, GameContent.WorldShipKey)]
    [InlineData(GameContent.WorldShipKey, GameContent.SentinelKey)]
    public void The_triangle_is_won_by_the_bonuses_not_by_the_bare_stats(string winner, string loser)
    {
        var bare = WithoutGalaxyBonuses();
        var (left, leftLoser) = EqualCostFight(winner, loser, swap: false, bare);
        var (left2, leftLoser2) = EqualCostFight(winner, loser, swap: true, bare);
        System.Console.WriteLine($"{winner}/{loser} bare: {left}-{leftLoser}, swapped {left2}-{leftLoser2}");
        Assert.False(leftLoser == 0 && left >= Budget / 3 && leftLoser2 == 0 && left2 >= Budget / 3,
            $"{winner} beats {loser} clearly without its bonus: {left}, {left2} of {Budget} left");
    }

    [Fact]
    public void Each_ship_wears_an_armour_of_the_older_maps_and_costs_exotic_matter()
    {
        var c = GameContent.CreateDefault();
        var ships = new[] { GameContent.SentinelKey, GameContent.HullBreakerKey, GameContent.WorldShipKey, GameContent.RelativisticLauncherKey }.Select(k => c.Units[k]).ToList();
        Assert.Equal([ArmorClass.Fighter, ArmorClass.Torpedo, ArmorClass.Ship, ArmorClass.Siege], ships.Select(s => s.Armor));
        Assert.All(ships, s => Assert.Equal(GameContent.GalaxyTheatre, s.Theatre));
        // Design, section 5.1: the Exotic matter is in every warship, so whoever holds it holds the size of the fleets.
        Assert.All(ships, s => Assert.True(s.Cost.ExoticMatter > 0 && s.Cost.Flux > 0, $"{s.Key}: {s.Cost}"));
        Assert.True(c.Buildings[GameContent.BastionKey].Cost.ExoticMatter > 0 && c.Buildings[GameContent.GalacticYardKey].Cost.ExoticMatter > 0);
        // The Lanceur outranges every gun of the galaxy: the Bastion, and the Citadel even with 2 more tiles (lot 6e).
        var launcher = c.Units[GameContent.RelativisticLauncherKey];
        Assert.True(launcher.Range > c.Buildings[GameContent.BastionKey].Range);
        Assert.True(launcher.Range > c.Buildings[GameContent.CitadelKey].Range + Fix.FromInt(2));
        Assert.All(ships.Where(s => s != launcher), s => Assert.True(s.Range < c.Buildings[GameContent.BastionKey].Range, $"{s.Key} outranges the Bastion"));
    }

    [Fact]
    public void The_yard_trains_the_four_ships_of_the_galaxy()
    {
        var (sim, galaxy) = Galaxy();
        var (x, y) = Arena(sim, galaxy);
        var yard = sim.SandboxSpawnBuilding(GameContent.GalacticYardKey, 0, x + 8, y + 2, galaxy)!;
        sim.SandboxSpawnBuilding(GameContent.GalacticHabitatKey, 0, x + 8, y + 30, galaxy);
        sim.Give(0, new Cost(0, 0, 0, Flux: 2000, ExoticMatter: 1000));
        string[] ships = [GameContent.SentinelKey, GameContent.HullBreakerKey, GameContent.WorldShipKey, GameContent.RelativisticLauncherKey];
        Assert.Equal(ships, sim.BuildingDef(yard).Trains);

        sim.Run(Seconds(150), ships.Select(k => Command.Train(0, yard.Id, sim.Content.Units.IndexOf(k))).ToArray());

        foreach (var key in ships)
            Assert.Equal(galaxy, Assert.Single(sim.UnitsOf(0, key)).Theatre);
    }

    /// <summary>
    /// An enemy building in the field and one ship of ours 25 tiles south of it, ordered onto it; runs until the building
    /// falls or the limit. Returns the building, the ship and the ticks taken.
    /// </summary>
    private static (Entity Target, Entity Ship, int Ticks) Assault(string ship, string building, int limit)
    {
        var (sim, galaxy) = Galaxy();
        var (x, y) = Arena(sim, galaxy);
        var target = sim.SandboxSpawnBuilding(building, 1, x + 8, y + 2, galaxy)!;
        var unit = sim.SandboxSpawnUnit(ship, 0, At(x + 10, y + 2 + sim.BuildingDef(target).Size + 25), galaxy);
        sim.Step([Command.Interact(0, [unit.Id], target.Id)]);
        int ticks = 1;
        for (; ticks < limit && target.Alive && unit.Alive; ticks++) sim.Step([]);
        return (target, unit, ticks);
    }

    [Theory]
    [InlineData(GameContent.CitadelKey)]
    [InlineData(GameContent.BastionKey)]
    public void A_launcher_breaks_a_citadel_and_a_bastion_from_beyond_their_guns(string building)
    {
        var (target, launcher, ticks) = Assault(GameContent.RelativisticLauncherKey, building, Minutes(5));
        Assert.False(target.Alive, $"{building} still stands after {ticks} ticks: {target.Hp} hit points");
        Assert.True(launcher.Alive && launcher.Hp == GameContent.CreateDefault().Units[GameContent.RelativisticLauncherKey].Hp,
            $"the Lanceur was hit: {launcher.Hp} hit points left");

        // The same guns do fire at a ship that comes within their reach: a Vaisseau-monde, whose guns reach 6, is hit.
        var (_, worldShip, _) = Assault(GameContent.WorldShipKey, building, Seconds(30));
        Assert.True(worldShip.Hp < GameContent.CreateDefault().Units[GameContent.WorldShipKey].Hp, $"the {building} never fired at the Vaisseau-monde");
    }

    [Fact]
    public void A_sentinel_kills_a_launcher()
    {
        var (sim, galaxy) = Galaxy();
        var (x, y) = Arena(sim, galaxy);
        var sentinel = sim.SandboxSpawnUnit(GameContent.SentinelKey, 0, At(x + 10, y + 2), galaxy);
        var launcher = sim.SandboxSpawnUnit(GameContent.RelativisticLauncherKey, 1, At(x + 10, y + 24), galaxy);
        sim.Step([Command.Interact(0, [sentinel.Id], launcher.Id)]);
        for (int t = 0; t < Seconds(60) && launcher.Alive && sentinel.Alive; t++) sim.Step([]);
        Assert.False(launcher.Alive, $"the Lanceur lives: {launcher.Hp} hit points");
        Assert.True(sentinel.Alive, "the Sentinelle died");
        // The Lanceur fought back: the Sentinelle won on its bonus, not on a free run.
        Assert.True(sentinel.Hp < sim.UnitDef(sentinel).Hp, "the Lanceur never fired");
    }

    [Fact]
    public void A_bastion_falls_to_four_times_its_price_of_world_ships_without_a_launcher()
    {
        // A turret, not a fortress: a line of battle of four times its price breaks it, losing about one ship; the Lanceur
        // only does it from out of reach.
        var (sim, galaxy) = Galaxy();
        var (x, y) = Arena(sim, galaxy);
        var bastion = sim.SandboxSpawnBuilding(GameContent.BastionKey, 1, x + 9, y + 2, galaxy)!;
        var def = sim.BuildingDef(bastion);
        int count = 4 * (def.Cost.Flux + def.Cost.ExoticMatter) / Price(sim.Content.Units[GameContent.WorldShipKey]);
        var ships = Enumerable.Range(0, count).Select(i => sim.SandboxSpawnUnit(GameContent.WorldShipKey, 0, At(x + 4 + 3 * i, y + 30), galaxy)).ToList();
        sim.Step([Command.Interact(0, ships.Select(s => s.Id).ToArray(), bastion.Id)]);
        for (int t = 0; t < Seconds(120) && bastion.Alive && ships.Any(s => s.Alive); t++) sim.Step([]);
        Assert.False(bastion.Alive, $"the Bastion holds against {count} Vaisseaux-mondes: {bastion.Hp} hit points left");
        Assert.True(ships.Count(s => s.Alive) >= count - 2, $"{ships.Count(s => s.Alive)} of {count} Vaisseaux-mondes left");
    }

    [Fact]
    public void A_bastion_holds_against_three_sentinels()
    {
        var (sim, galaxy) = Galaxy();
        var (x, y) = Arena(sim, galaxy);
        var bastion = sim.SandboxSpawnBuilding(GameContent.BastionKey, 1, x + 9, y + 2, galaxy)!;
        var sentinels = Enumerable.Range(0, 3).Select(i => sim.SandboxSpawnUnit(GameContent.SentinelKey, 0, At(x + 8 + 2 * i, y + 30), galaxy)).ToList();
        sim.Step([Command.Interact(0, sentinels.Select(s => s.Id).ToArray(), bastion.Id)]);
        for (int t = 0; t < Seconds(90) && sentinels.Any(s => s.Alive); t++) sim.Step([]);
        Assert.All(sentinels, s => Assert.False(s.Alive));
        Assert.True(bastion.Alive && bastion.Hp * 2 > sim.BuildingDef(bastion).Hp, $"the Bastion is left with {bastion.Hp} hit points");
    }
}
