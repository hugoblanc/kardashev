using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What the bot knows during one decision, rebuilt at each think from the simulation.
/// Information cheat (MVP): the bot reads the whole simulation, enemy army and base included,
/// as if there were no fog of war. It never reads internal state (paths, cooldowns).
/// All lists follow the simulation's entity order (ascending Id), so decisions are reproducible.
/// </summary>
internal sealed class BotContext
{
    public Simulation Sim = null!;
    public int Player;
    public PlayerState Me = null!;
    public DifficultyProfile Profile = null!;
    /// <summary>Ethical stance: decrees, research, power plants and the Planetary project.</summary>
    public BotProfile Stance;
    /// <summary>Technology keys never researched (see <see cref="SkirmishBot.ForbiddenTechs"/>).</summary>
    public string[] ForbiddenTechs = [];
    public DetRandom Rng = null!;
    public List<Command> Out = null!;

    public readonly List<Entity> Workers = new();
    public readonly List<Entity> Army = new();
    public readonly List<Entity> Buildings = new();
    public readonly List<Entity> EnemyArmy = new();
    public readonly List<Entity> EnemyWorkers = new();
    public readonly List<Entity> EnemyBuildings = new();
    public readonly List<Entity> Nodes = new();
    public Entity? Hq;
    /// <summary>Headquarters of the enemy the bot attacks: the nearest one (see <see cref="Refresh"/>).</summary>
    public Entity? EnemyHq;
    /// <summary>
    /// Army of the team owning <see cref="EnemyHq"/>: what an attack on it meets. In a free-for-all,
    /// <see cref="EnemyArmy"/> sums every enemy and would make every attack look hopeless.
    /// </summary>
    public readonly List<Entity> TargetArmy = new();
    /// <summary>Resources promised to the next building, so unit production does not starve it.</summary>
    public Cost Reserved;
    /// <summary>The Planetary project is on the way: spaceport, required research, launches (see <see cref="PlanetaryPlan"/>).</summary>
    public bool PlanetaryPrep;
    /// <summary>The bot aims at the Planetary victory: power up to the requirement, resources saved for the project.</summary>
    public bool PlanetaryCommitted;
    /// <summary>Units already ordered during this think (lookup only, never iterated).</summary>
    public readonly HashSet<int> Busy = new();

    public int Minute => Sim.Tick / (60 * Simulation.TicksPerSecond);
    public int Second => Sim.Tick / Simulation.TicksPerSecond;

    public void Refresh(Simulation sim, int player, List<Command> output)
    {
        Sim = sim;
        Player = player;
        Me = sim.Players[player];
        Out = output;
        Reserved = Cost.None;
        Busy.Clear();
        Workers.Clear(); Army.Clear(); Buildings.Clear();
        EnemyArmy.Clear(); EnemyWorkers.Clear(); EnemyBuildings.Clear(); Nodes.Clear(); TargetArmy.Clear();
        Hq = null; EnemyHq = null;
        foreach (var e in sim.Entities)
        {
            // The bot plays the Earth only: every list, and so every nearest-enemy search, stays on that map.
            if (!e.Alive || e.Theatre != Simulation.Ground) continue;
            if (e.Kind == EntityKind.ResourceNode) { Nodes.Add(e); continue; }
            bool mine = e.Owner == player;
            if (!mine && !sim.AreEnemies(player, e.Owner)) continue;
            if (e.Kind == EntityKind.Building)
            {
                (mine ? Buildings : EnemyBuildings).Add(e);
                if (mine && Hq == null && sim.BuildingDef(e).IsHeadquarters) Hq = e;
                continue;
            }
            var def = sim.UnitDef(e);
            if (def.CanGather) (mine ? Workers : EnemyWorkers).Add(e);
            else (mine ? Army : EnemyArmy).Add(e);
        }
        EnemyHq = PickTarget(sim, player, Hq?.Position ?? FixVec2.Zero);
        if (EnemyHq != null)
            foreach (var e in EnemyArmy) if (sim.Players[e.Owner].Team == sim.Players[EnemyHq.Owner].Team) TargetArmy.Add(e);
    }

    /// <summary>
    /// The enemy headquarters to attack: the nearest one, allies excluded (see AreEnemies). Starts sit
    /// on a ring, so several enemies are often about as near: among those within 15 % of the nearest,
    /// the next player after us in index order wins. With a plain nearest-first rule, ties went to
    /// the lowest index, and in a four-player free-for-all two bots ganged up on player 0 and 1 while
    /// players 2 and 3 won every match; the cyclic rule makes everyone face one neighbour. The
    /// direction of the cycle flips with the seed's parity: in a fixed direction, one seat of a three-player
    /// match never won (12 games, same nation everywhere); flipped, wins spread over the three seats.
    /// The balance holds over seeds, not within one seed.
    /// </summary>
    private Entity? PickTarget(Simulation sim, int player, FixVec2 home)
    {
        long nearest = long.MaxValue;
        foreach (var b in EnemyBuildings)
            if (sim.BuildingDef(b).IsHeadquarters) nearest = System.Math.Min(nearest, Dist2(b.Position, home));
        if (nearest == long.MaxValue) return null;
        // 1.15 squared is about 1.32.
        long limit = nearest + nearest / 100 * 32;
        int n = sim.Players.Count;
        Entity? best = null;
        int bestRank = int.MaxValue;
        foreach (var b in EnemyBuildings)
        {
            if (!sim.BuildingDef(b).IsHeadquarters || Dist2(b.Position, home) > limit) continue;
            int rank = (sim.Setup.Seed & 1) == 0 ? (b.Owner - player + n) % n : (player - b.Owner + n) % n;
            if (rank < bestRank) { bestRank = rank; best = b; }
        }
        return best;
    }

    /// <summary>
    /// The live entity with this id if it stands on the Earth, else null. Every lookup by id of the Earth modules goes
    /// through here, so none of them ever orders an orbit unit: the orbit is OrbitModule's and PetalModule's, with their own lists.
    /// </summary>
    public Entity? OnEarth(int id) => Sim.Get(id) is { Theatre: Simulation.Ground } e ? e : null;

    /// <summary>
    /// Index of the galaxy of age 4, or -1 in a match without it. No bot plays it yet (plan-technique-age4.md, lot 7a; lot 7b
    /// gives it its module): every module keeps its own lists of the Earth, the orbit or the system, and the only scan over
    /// every map (<see cref="Returns.Underway"/>) skips it, so no bot reads or orders an entity of the galaxy.
    /// </summary>
    public int Galaxy => Sim.TheatreIndex(GameContent.GalaxyTheatre);

    /// <summary>
    /// The last age whose technologies and buildings the research of <see cref="SystemsModule"/> weighs (plan-technique-age3.md,
    /// lot 7a): content of age 3 never enters an age 1 choice, so a match of age 1 or 2 plays the same once it is there.
    /// The solar system itself is played by <see cref="SolarModule"/>, with its own lists: none of the lists here ever
    /// holds an entity of another map than the Earth.
    /// </summary>
    public const int LastAge = 2;

    // Counting ------------------------------------------------------------------------------------

    public int CountBuildings(string key, bool completeOnly = false)
    {
        int n = 0;
        foreach (var b in Buildings)
            if (Sim.BuildingDef(b).Key == key && (!completeOnly || b.IsComplete)) n++;
        return n;
    }

    public int UnderConstruction()
    {
        int n = 0;
        foreach (var b in Buildings) if (!b.IsComplete) n++;
        return n;
    }

    public int Queued(string unitKey)
    {
        int idx = Sim.Content.Units.IndexOf(unitKey), n = 0;
        foreach (var b in Buildings)
            foreach (int q in b.ProductionQueue) if (q == idx) n++;
        return n;
    }

    // Resources -----------------------------------------------------------------------------------

    /// <summary>
    /// Every stock, on top of what the modules that ran before reserved, in three budgets: the age 1 stocks, the age 2
    /// ones and the Flux of the solar system. A reserve in one never blocks a price paid only in the others (a Dock paid
    /// in Orbital mass is not held back by Materials saved for a house, nor by Flux saved for a Substrat), while within
    /// a budget the reserve still holds every stock back, as at age 1.
    /// </summary>
    public bool CanAfford(Cost cost, bool ignoreReserve = false)
    {
        var r = ignoreReserve ? Cost.None : Reserved;
        int touched = 0; // one bit per budget
        foreach (var kind in Cost.Kinds)
            if (cost[kind] > 0) touched |= 1 << BudgetOf(kind);
        // A free price still respects what is set aside on the Earth, as before the age 2 stocks.
        if (touched == 0) touched = 1;
        foreach (var kind in Cost.Kinds)
        {
            if (cost[kind] == 0 && (touched & (1 << BudgetOf(kind))) == 0) continue;
            if (Me.Get(kind) < Fix.FromInt(cost[kind] + r[kind])) return false;
        }
        return true;
    }

    /// <summary>
    /// 0 for the age 1 stocks, 1 for those of age 2 (Compute, Advanced materials, Orbital mass, Helium-3), 2 for the Flux,
    /// 3 for the Exotic matter of age 4: a saving in it never blocks a purchase in Flux (no bot spends it before lot 7b).
    /// Every stock has its budget: a stock added later throws here (<see cref="Cost.UnknownKind"/>) instead of joining one silently.
    /// </summary>
    internal static int BudgetOf(ResourceKind kind) => kind switch
    {
        ResourceKind.Food or ResourceKind.Materials or ResourceKind.Credits => 0,
        ResourceKind.Compute or ResourceKind.AdvancedMaterials or ResourceKind.OrbitalMass or ResourceKind.Helium3 => 1,
        ResourceKind.Flux => 2,
        ResourceKind.ExoticMatter => 3,
        _ => throw Cost.UnknownKind(kind),
    };

    /// <summary>What this player really pays for the unit, the number the simulation takes (its discounts included).</summary>
    public Cost Price(UnitDef unit) => Sim.UnitCost(Player, unit);

    /// <summary>Keeps resources away from the modules that run next (a purchase issued, or a goal saved for).</summary>
    public void Reserve(Cost cost) => Reserved = Sum(Reserved, cost);

    /// <summary>
    /// The part of this price already in stock, resource by resource. Reserving it saves for a goal without freezing a
    /// whole budget: a reserve above the stock would block every purchase of the budget, even one paid in other stocks.
    /// </summary>
    public Cost InStock(Cost cost)
    {
        int Have(ResourceKind kind) => System.Math.Min(cost[kind], System.Math.Max(0, Me.Get(kind).ToIntFloor()));
        return new(Have(ResourceKind.Food), Have(ResourceKind.Materials), Have(ResourceKind.Credits), Have(ResourceKind.Compute),
            Have(ResourceKind.AdvancedMaterials), Have(ResourceKind.OrbitalMass), Have(ResourceKind.Helium3), Have(ResourceKind.Flux),
            Have(ResourceKind.ExoticMatter));
    }

    public static Cost Sum(Cost a, Cost b) => new(a.Food + b.Food, a.Materials + b.Materials, a.Credits + b.Credits,
        a.Compute + b.Compute, a.AdvancedMaterials + b.AdvancedMaterials, a.OrbitalMass + b.OrbitalMass, a.Helium3 + b.Helium3, a.Flux + b.Flux,
        a.ExoticMatter + b.ExoticMatter);

    public bool PopRoom(int pop) => Me.PopUsed + pop <= Me.PopCap;

    /// <summary>One point per unit of any stock: an age 2 ship is worth what it costs in Orbital mass and Advanced materials.</summary>
    public static int Value(Cost c)
    {
        int v = 0;
        foreach (var kind in Cost.Kinds) v += c[kind];
        return v;
    }
    public int Value(Entity unit) => Value(Sim.UnitDef(unit).Cost);

    // Geometry ------------------------------------------------------------------------------------

    public static long Dist2(FixVec2 a, FixVec2 b) => FixVec2.DistanceSquared(a, b).Raw;
    public static long Tiles2(int tiles) => Fix.FromInt(tiles * tiles).Raw;
    public static bool Within(FixVec2 a, FixVec2 b, int tiles) => Dist2(a, b) <= Tiles2(tiles);

    public static FixVec2 Centroid(List<Entity> units)
    {
        if (units.Count == 0) return FixVec2.Zero;
        long x = 0, y = 0;
        foreach (var u in units) { x += u.Position.X.Raw; y += u.Position.Y.Raw; }
        return new FixVec2(Fix.FromRaw(x / units.Count), Fix.FromRaw(y / units.Count));
    }

    /// <summary>Point at <paramref name="tiles"/> from <paramref name="from"/> toward <paramref name="to"/> (or <paramref name="to"/> when closer).</summary>
    public static FixVec2 Toward(FixVec2 from, FixVec2 to, int tiles)
    {
        var delta = to - from;
        var len = delta.Length();
        if (len <= Fix.FromInt(tiles)) return to;
        return from + delta * (Fix.FromInt(tiles) / len);
    }

    public Entity? Nearest(List<Entity> list, FixVec2 from)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var e in list)
        {
            long d = Dist2(e.Position, from);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    // Commands ------------------------------------------------------------------------------------

    public void Issue(Command c)
    {
        Out.Add(c);
        foreach (int id in c.Units) Busy.Add(id);
    }

    /// <summary>
    /// Gives one stance to the units of <paramref name="units"/> that fight and do not have it yet, in a single order. A
    /// stance is no order: the units stay free for the orders of this think (not <see cref="Busy"/>).
    /// </summary>
    public void SetStance(List<Entity> units, UnitStance stance)
    {
        List<int>? ids = null;
        foreach (var u in units)
            if (u.Stance != stance && Sim.UnitDef(u).Damage > 0) (ids ??= new()).Add(u.Id);
        if (ids != null) Out.Add(Command.SetStance(Player, ids.ToArray(), stance));
    }
}
