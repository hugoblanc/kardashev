using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The war in the solar system (plan-technique-age3.md, lot 6b): the Chantier stellaire and its ships, the triangle
/// Corvette > Nuée > Frégate > Corvette, the Voile that rides the light near the Sun, the Remorqueur that breaks the
/// Forges, and the Lance-faisceau whose shots are paid in Flux.
/// </summary>
public class SolarFleetTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    private static (Simulation Sim, int Solar) Solar(GameContent? content = null)
    {
        var sim = Simulation.CreateSandbox(2, 64, content);
        int solar = sim.SandboxAddSolar(swarms: 0);
        for (int p = 0; p < 2; p++) sim.SandboxCompletePetal(p);
        return (sim, solar);
    }

    private static int Price(UnitDef d) => d.Cost.AdvancedMaterials + d.Cost.Flux + d.Cost.Helium3 + d.Cost.Compute;

    /// <summary>The top-left corner of the arena: open space toward the system's north-west corner, far from the Sun and out of every Forge's reach.</summary>
    private static (int X, int Y) Arena(Simulation sim, int solar)
    {
        var (cx, cy) = SpaceTestUtil.OpenSpot(sim, solar, 22, 30, 29);
        return (cx - 5, cy - 17);
    }

    /// <summary>
    /// Two fleets of the same total price meet in open space, toward the north-west corner of the system, far from
    /// the Sun (so the Voile is at its plain speed); returns the price left on each side after the fight. 2,100 buys a
    /// whole number of each ship of the triangle (15 Corvettes, 21 Nuées, 10 Frégates).
    /// </summary>
    /// <param name="loose">Each ship at its own speed (Command.LooseMarch): the march of the fleets as they fought before group marches.</param>
    private static (int LeftA, int LeftB) EqualCostFight(string a, string b, GameContent? content = null, bool loose = false)
    {
        var (sim, solar) = Solar(content);
        var (da, db) = (sim.Content.Units[a], sim.Content.Units[b]);
        var (x, y) = Arena(sim, solar);
        const int budget = 2100;
        var fleetA = Enumerable.Range(0, budget / Price(da)).Select(i => sim.SandboxSpawnUnit(a, 0, At(x + i % 5 * 2, y + i / 5 * 2), solar)).ToList();
        var fleetB = Enumerable.Range(0, budget / Price(db)).Select(i => sim.SandboxSpawnUnit(b, 1, At(x + i % 5 * 2, y + 22 + i / 5 * 2), solar)).ToList();
        for (int t = 0; t < Seconds(120) && fleetA.Any(u => u.Alive) && fleetB.Any(u => u.Alive); t++)
        {
            if (t % Seconds(2) == 0)
                sim.Step([Command.AttackMove(0, fleetA.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, y + 22), loose),
                          Command.AttackMove(1, fleetB.Where(u => u.Alive).Select(u => u.Id).ToArray(), At(x + 4, y), loose)]);
            else sim.Step([]);
        }
        return (fleetA.Count(u => u.Alive) * Price(da), fleetB.Count(u => u.Alive) * Price(db));
    }

    [Theory]
    [InlineData(GameContent.CorvetteKey, GameContent.DroneSwarmKey)]
    [InlineData(GameContent.DroneSwarmKey, GameContent.StellarFrigateKey)]
    [InlineData(GameContent.StellarFrigateKey, GameContent.CorvetteKey)]
    // The nations' versions keep their family's place in the triangle (GameContent.Nation.*.cs).
    [InlineData(GameContent.DroneSwarmKey, GameContent.TokamakFrigateKey)]
    [InlineData(GameContent.TokamakFrigateKey, GameContent.CorvetteKey)]
    // The Voile loses to every warship, and the Remorqueur to the Corvette (design, section 5).
    [InlineData(GameContent.CorvetteKey, GameContent.SolarSailKey)]
    [InlineData(GameContent.DroneSwarmKey, GameContent.SolarSailKey)]
    [InlineData(GameContent.StellarFrigateKey, GameContent.SolarSailKey)]
    [InlineData(GameContent.CorvetteKey, GameContent.TugKey)]
    // A nation's version keeps its place in the triangle (Nigeria's Nuée de microdrones).
    [InlineData(GameContent.CorvetteKey, GameContent.MicroSwarmKey)]
    [InlineData(GameContent.MicroSwarmKey, GameContent.StellarFrigateKey)]
    [InlineData(GameContent.CorvetteKey, GameContent.IcebreakerTugKey)] // Russia's version of the Remorqueur (russia.md)
    // Japan's Nuée d'assemblage keeps the Nuée's place in the triangle (japan.md).
    [InlineData(GameContent.CorvetteKey, GameContent.AssemblySwarmKey)]
    [InlineData(GameContent.AssemblySwarmKey, GameContent.StellarFrigateKey)]
    // Brazil's Nuée symbiotique keeps the Nuée de drones' place in the triangle (brazil.md).
    [InlineData(GameContent.CorvetteKey, GameContent.SymbioticSwarmKey)]
    [InlineData(GameContent.SymbioticSwarmKey, GameContent.StellarFrigateKey)]
    // South Korea's Nuée synchronisée (south_korea.md).
    [InlineData(GameContent.CorvetteKey, GameContent.SyncedSwarmKey)]
    [InlineData(GameContent.SyncedSwarmKey, GameContent.StellarFrigateKey)]
    // Saudi Arabia's Escorteur d'hélium keeps the Frégate à bouclier de glace's place (saudi_arabia.md).
    [InlineData(GameContent.DroneSwarmKey, GameContent.HeliumEscortKey)]
    [InlineData(GameContent.HeliumEscortKey, GameContent.CorvetteKey)]
    public void Each_ship_beats_the_one_it_counters_at_equal_cost(string winner, string loser)
    {
        var (left, leftLoser) = EqualCostFight(winner, loser);
        Assert.True(leftLoser == 0, $"{loser} wiped out: {leftLoser} left, {winner} {left} left");
        Assert.True(left >= 700, $"{winner} wins clearly: {left} of 2100 left");
        var (leftLoser2, left2) = EqualCostFight(loser, winner);
        Assert.True(leftLoser2 == 0, $"{loser} wiped out from the other side: {leftLoser2} left, {winner} {left2} left");
        Assert.True(left2 >= 700, $"{winner} wins clearly from the other side: {left2} of 2100 left");
    }

    /// <summary>
    /// The price of the victim that one unit of the counter's price beats (decision 64; design, section 5: x1.5 to x2).
    /// The victim's fleet stays at the budget; the counter's shrinks while it still keeps more price than the victim.
    /// </summary>
    private static double BreakEven(string counter, string victim)
    {
        var c = GameContent.CreateDefault();
        int pc = Price(c.Units[counter]), pv = Price(c.Units[victim]);
        int nv = 2100 / pv, nc = 2100 / pc;
        while (nc > 1 && Wins(counter, nc - 1, victim, nv)) nc--;
        return nv * pv / (double)(nc * pc);
    }

    /// <summary>
    /// Over both sides and the eight phases of target acquisition (a unit looks for a target when the tick plus its Id
    /// is a multiple of 8): a fight of a few ships turns on who picks first, which the number of entities on the map
    /// shifts, so one phase alone measures the map rather than the ships.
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
    /// One fight of <paramref name="na"/> A against <paramref name="nb"/> B; the price left on each side, damage counted. Each
    /// ship at its own speed (loose orders): the ratio measures the ships, and the group march (Simulation.Formation.cs)
    /// re-forms the fleets at every order of this loop, which shifts a fight of ten ships by a few percent.
    /// </summary>
    private static (int LeftA, int LeftB) Fight(string a, int na, string b, int nb, bool swap, int phase)
    {
        var (sim, solar) = Solar();
        sim.Run(phase);
        var (x, y) = Arena(sim, solar);
        int ya = swap ? y + 22 : y, yb = swap ? y : y + 22;
        var fleetA = Enumerable.Range(0, na).Select(i => sim.SandboxSpawnUnit(a, 0, At(x + i % 5 * 2, ya + i / 5 * 2), solar)).ToList();
        var fleetB = Enumerable.Range(0, nb).Select(i => sim.SandboxSpawnUnit(b, 1, At(x + i % 5 * 2, yb + i / 5 * 2), solar)).ToList();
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

    /// <summary>Nested so that xUnit runs these longer fights beside the other tests of the class.</summary>
    public class Counters
    {
        [Theory]
        [InlineData(GameContent.CorvetteKey, GameContent.DroneSwarmKey)]
        [InlineData(GameContent.DroneSwarmKey, GameContent.StellarFrigateKey)]
        [InlineData(GameContent.StellarFrigateKey, GameContent.CorvetteKey)]
        [InlineData(GameContent.CorvetteKey, GameContent.MicroSwarmKey)]
        [InlineData(GameContent.MicroSwarmKey, GameContent.StellarFrigateKey)]
        [InlineData(GameContent.DroneSwarmKey, GameContent.TokamakFrigateKey)]
        [InlineData(GameContent.TokamakFrigateKey, GameContent.CorvetteKey)]
        // Japan's Nuée d'assemblage (japan.md).
        [InlineData(GameContent.CorvetteKey, GameContent.AssemblySwarmKey)]
        [InlineData(GameContent.AssemblySwarmKey, GameContent.StellarFrigateKey)]
        [InlineData(GameContent.CorvetteKey, GameContent.SymbioticSwarmKey)]
        [InlineData(GameContent.SymbioticSwarmKey, GameContent.StellarFrigateKey)]
        [InlineData(GameContent.CorvetteKey, GameContent.SyncedSwarmKey)]
        [InlineData(GameContent.SyncedSwarmKey, GameContent.StellarFrigateKey)]
        public void Each_counter_of_the_triangle_beats_one_and_a_half_to_twice_its_price(string counter, string victim)
        {
            double ratio = BreakEven(counter, victim);
            System.Console.WriteLine($"{counter} > {victim}: {ratio:0.00}");
            Assert.InRange(ratio, 1.5, 2.0);
        }
    }

    /// <summary>The same content with no damage bonus for the ships of the system: what is left is the bare stats.</summary>
    private static GameContent WithoutSystemBonuses()
    {
        var c = GameContent.CreateDefault();
        var bonuses = typeof(UnitDef).GetProperty(nameof(UnitDef.Bonuses))!;
        foreach (var u in c.Units.All.Where(u => u.Theatre == GameContent.SolarTheatre)) bonuses.SetValue(u, System.Array.Empty<DamageBonus>());
        return c;
    }

    [Theory]
    [InlineData(GameContent.CorvetteKey, GameContent.DroneSwarmKey)]
    [InlineData(GameContent.DroneSwarmKey, GameContent.StellarFrigateKey)]
    [InlineData(GameContent.StellarFrigateKey, GameContent.CorvetteKey)]
    public void The_triangle_is_won_by_the_bonuses_not_by_the_bare_stats(string winner, string loser)
    {
        // Without the bonuses, the bare stats of two ships of the triangle are close: neither side sweeps the other. Each ship
        // at its own speed: a fleet marching as one block (Simulation.Formation.cs) lets the sturdier Corvette sweep the
        // bare Nuée, which says more about the march than about the stats this checks.
        var bare = WithoutSystemBonuses();
        var (left, leftLoser) = EqualCostFight(winner, loser, bare, loose: true);
        var (leftLoser2, left2) = EqualCostFight(loser, winner, bare, loose: true);
        System.Console.WriteLine($"{winner}/{loser} bare: {left}-{leftLoser}, swapped {left2}-{leftLoser2}");
        Assert.False(leftLoser == 0 && left >= 700 && leftLoser2 == 0 && left2 >= 700, $"{winner} beats {loser} clearly without its bonus: {left}, {left2} of 2100 left");
    }

    [Fact]
    public void Each_ship_of_the_triangle_has_its_own_armour_and_the_bonuses_hit_only_their_target()
    {
        var c = GameContent.CreateDefault();
        var (corvette, swarm, frigate) = (c.Units[GameContent.CorvetteKey], c.Units[GameContent.DroneSwarmKey], c.Units[GameContent.StellarFrigateKey]);
        Assert.Equal(ArmorClass.Drone, swarm.Armor);
        Assert.Equal(3, new[] { corvette.Armor, swarm.Armor, frigate.Armor }.Distinct().Count());
        Assert.Contains(corvette.Bonuses, b => b.Against == swarm.Armor && b.Percent > 0);
        Assert.Contains(swarm.Bonuses, b => b.Against == frigate.Armor && b.Percent > 0);
        Assert.Contains(frigate.Bonuses, b => b.Against == corvette.Armor && b.Percent > 0);
        // No unit of another map wears the Drone class: the Corvette's bonus reaches the Nuée alone, and the nations' versions of it.
        Assert.Equal([GameContent.DroneSwarmKey], c.Units.All.Where(u => u.Armor == ArmorClass.Drone && u.Nation == null).Select(u => u.Key));
        Assert.All(c.Units.All.Where(u => u.Armor == ArmorClass.Drone && u.Nation != null), u => Assert.Equal(GameContent.DroneSwarmKey, u.BaseUnit));
        // The Voile has no bonus against buildings (plan, section 4): the Segments are fragile, that is enough.
        Assert.DoesNotContain(c.Units[GameContent.SolarSailKey].Bonuses, b => b.Against == ArmorClass.Building);
    }

    [Fact]
    public void The_yard_trains_the_five_ships_of_the_system()
    {
        var (sim, solar) = Solar();
        var forge = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Building && e.Theatre == solar);
        var yard = sim.SandboxSpawnBuilding(GameContent.StellarYardKey, 0, forge.TileX + 8, forge.TileY, solar)!;
        sim.Give(0, new Cost(0, 0, 0, Compute: 1000, AdvancedMaterials: 2000, Helium3: 1000, Flux: 1000));
        string[] ships = [GameContent.CorvetteKey, GameContent.DroneSwarmKey, GameContent.StellarFrigateKey, GameContent.SolarSailKey, GameContent.TugKey];
        Assert.Equal(ships, sim.BuildingDef(yard).Trains);

        sim.Run(Seconds(150), ships.Select(k => Command.Train(0, yard.Id, sim.Content.Units.IndexOf(k))).ToArray());

        foreach (var key in ships)
            Assert.Equal(solar, Assert.Single(sim.UnitsOf(0, key)).Theatre);
    }

    /// <summary>
    /// Ticks a unit takes to cross ten tiles southward from the open spot nearest (dx, dy) tiles off the Sun's centre,
    /// straight across open space.
    /// </summary>
    private static int CrossTen(string key, (int X, int Y) offset)
    {
        var (sim, solar) = Solar();
        var hub = sim.Theatres[solar].Hub;
        var (sx, sy) = SpaceTestUtil.OpenSpot(sim, solar, 6, hub.X + offset.X, hub.Y + offset.Y + 5);
        var from = (X: sx, Y: sy - 5);
        var unit = sim.SandboxSpawnUnit(key, 0, At(from.X, from.Y), solar);
        var goal = At(from.X, from.Y + 10);
        sim.Step([Command.Move(0, [unit.Id], goal)]);
        int ticks = 1;
        for (; ticks < Seconds(30) && unit.Position != goal; ticks++) sim.Step([]);
        Assert.Equal(goal, unit.Position);
        return ticks;
    }

    [Fact]
    public void A_sail_goes_half_again_as_fast_within_sixty_tiles_of_the_sun()
    {
        // About 45 tiles from the Sun's centre, then about 90.
        int near = CrossTen(GameContent.SolarSailKey, (-30, -35));
        int far = CrossTen(GameContent.SolarSailKey, (-65, -65));
        Assert.True(near * 3 <= far * 2 + 3, $"near the Sun {near} ticks, far {far}");
        // Every other ship keeps its speed wherever it is.
        Assert.Equal(CrossTen(GameContent.CorvetteKey, (-30, -35)), CrossTen(GameContent.CorvetteKey, (-65, -65)));
    }

    [Fact]
    public void A_beam_lance_holds_fire_without_flux_and_pays_one_flux_a_shot()
    {
        var (sim, solar) = Solar();
        var lance = sim.SandboxSpawnBuilding(GameContent.BeamLanceKey, 0, 30, 12, solar)!;
        // A Corvette parked 13 tiles beyond the lance's edge: inside its reach of 14, far beyond its own 4.
        var edge = lance.Position.X + Fix.Ratio(sim.BuildingDef(lance).Size, 2);
        var corvette = sim.SandboxSpawnUnit(GameContent.CorvetteKey, 1, new FixVec2(edge + Fix.FromInt(13), lance.Position.Y), solar);
        var player = sim.Players[0];

        // The Forge's trickle never reaches a whole unit of Flux: the stock is emptied before each tick.
        for (int t = 0; t < Seconds(20); t++)
        {
            player.Flux = Fix.Zero;
            sim.Step([]);
        }
        Assert.Equal(sim.UnitDef(corvette).Hp, corvette.Hp);

        player.Flux = Fix.FromInt(100);
        sim.Run(Seconds(20));
        Assert.False(corvette.Alive);
        // One Flux a shot until the Corvette falls, plus the Forge's Flux of those 20 seconds.
        int damage = sim.BuildingDef(lance).Damage, shots = (sim.UnitDef(corvette).Hp + damage - 1) / damage;
        Assert.Equal(Fix.FromInt(100 - shots) + Fix.FromInt(20) / 2, player.Flux);
    }

    /// <summary>Ticks a fleet of about 1,200 of <paramref name="key"/> takes to destroy an enemy building, or the limit.</summary>
    private static int TimeToRaze(string key, string building, int budget)
    {
        var (sim, solar) = Solar();
        var target = sim.SandboxSpawnBuilding(building, 1, 30, 12, solar)!;
        var def = sim.Content.Units[key];
        var fleet = Enumerable.Range(0, System.Math.Max(1, budget / Price(def)))
            .Select(i => sim.SandboxSpawnUnit(key, 0, At(30 + i % 5 * 2, 30 + i / 5 * 2), solar)).ToList();
        sim.Step([Command.Interact(0, fleet.Select(u => u.Id).ToArray(), target.Id)]);
        int ticks = 1;
        for (; ticks < Seconds(300) && target.Alive; ticks++) sim.Step([]);
        return ticks;
    }

    [Fact]
    public void A_tug_fleet_breaks_a_forge_faster_than_a_frigate_fleet_of_the_same_price()
    {
        int tugs = TimeToRaze(GameContent.TugKey, GameContent.StellarForgeKey, 1200);
        int frigates = TimeToRaze(GameContent.StellarFrigateKey, GameContent.StellarForgeKey, 1200);
        Assert.True(tugs * 2 < frigates, $"tugs {tugs} ticks, frigates {frigates}");
    }

    [Fact]
    public void A_sail_razes_a_segment_faster_than_a_corvette()
    {
        int sail = TimeToRaze(GameContent.SolarSailKey, GameContent.SwarmSegmentKey, 0);
        int corvette = TimeToRaze(GameContent.CorvetteKey, GameContent.SwarmSegmentKey, 0);
        Assert.True(sail < corvette, $"sail {sail} ticks, corvette {corvette}");
    }
}
