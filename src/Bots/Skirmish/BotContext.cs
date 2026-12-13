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
/// On the Earth, the enemy comes only through <see cref="Intel"/>: what is in sight now, the buildings seen once and the
/// units seen lately, as a human in the seat would know them (Hugo's 2026-12-11 match). Its own side is read whole.
/// The orbit, the system and the galaxy are still read whole by their modules (rapport-ia-strategies.md).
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
    /// <summary>Enemy fighters of the Earth in sight now.</summary>
    public readonly List<Entity> EnemyArmy = new();
    /// <summary>Enemy gatherers of the Earth in sight now.</summary>
    public readonly List<Entity> EnemyWorkers = new();
    /// <summary>Enemy buildings of the Earth seen once and not seen gone since (<see cref="Intel"/>).</summary>
    public readonly List<KnownBuilding> EnemyBuildings = new();
    /// <summary>Enemy fighters of the Earth seen lately, as last seen: the bot's estimate of every enemy army.</summary>
    public readonly List<KnownUnit> KnownEnemyArmy = new();
    public readonly List<Entity> Nodes = new();
    public Entity? Hq;
    /// <summary>
    /// What the bot attacks: the headquarters of the nearest enemy among those it has seen (see <see cref="PickTarget"/>), else
    /// the nearest enemy building it knows. Null while it has seen none: a base never seen is never attacked.
    /// </summary>
    public KnownBuilding? EnemyHq;
    /// <summary>
    /// Estimated army of the team owning <see cref="EnemyHq"/>: what an attack on it meets. In a free-for-all,
    /// <see cref="KnownEnemyArmy"/> sums every enemy and would make every attack look hopeless.
    /// </summary>
    public readonly List<KnownUnit> TargetArmy = new();
    /// <summary>Gatherers of that team seen lately.</summary>
    public int TargetWorkers;
    /// <summary>What the bot saw: kept from one think to the next, as the context is.</summary>
    public readonly Intel Intel = new();

    /// <summary>
    /// Whether an enemy still holds the Earth: public (a lost map is announced to all), unlike where its base is.
    /// Never read "no known base" as "no base": a bot that has not scouted yet would think the Earth was won.
    /// </summary>
    public bool EnemyOnEarth
    {
        get
        {
            foreach (var p in Sim.Players)
                if (!p.Defeated && Sim.AreEnemies(Player, p.Index) && p.InTheatre(Simulation.Ground)) return true;
            return false;
        }
    }
    /// <summary>The strategy drawn at the start, and its calendar of attacks (see <see cref="StrategyPlan"/>).</summary>
    public StrategyPlan Strategy = null!;
    /// <summary>How the bot's nation plays (NationDef.Ai): its strategy weights and the share of its unique units.</summary>
    public NationAi NationAi = new();
    /// <summary>Resources promised to the next building, so unit production does not starve it.</summary>
    public Cost Reserved;
    /// <summary>The Planetary project is on the way: spaceport, required research, launches (see <see cref="PlanetaryPlan"/>).</summary>
    public bool PlanetaryPrep;
    /// <summary>The bot aims at the Planetary victory: power up to the requirement, resources saved for the project.</summary>
    public bool PlanetaryCommitted;
    /// <summary>Units already ordered during this think (lookup only, never iterated).</summary>
    public readonly HashSet<int> Busy = new();
    /// <summary>Units of the squad out for a neutral objective (<see cref="ObjectivesModule"/>): the tactics leave them alone.</summary>
    public readonly HashSet<int> Detached = new();

    public int Minute => Sim.Tick / (60 * Simulation.TicksPerSecond);
    public int Second => Sim.Tick / Simulation.TicksPerSecond;

    /// <param name="scouts">Own units out scouting (<see cref="ScoutModule"/>): left out of the workers and the army.</param>
    public void Refresh(Simulation sim, int player, List<Command> output, IReadOnlyCollection<int>? scouts = null)
    {
        Sim = sim;
        Player = player;
        Me = sim.Players[player];
        NationAi = NationAiOf(sim, player);
        Out = output;
        Reserved = Cost.None;
        Busy.Clear();
        Detached.Clear();
        Workers.Clear(); Army.Clear(); Buildings.Clear();
        EnemyArmy.Clear(); EnemyWorkers.Clear(); EnemyBuildings.Clear(); KnownEnemyArmy.Clear(); Nodes.Clear(); TargetArmy.Clear();
        Hq = null; EnemyHq = null; TargetWorkers = 0;
        foreach (var e in sim.Entities)
        {
            // The bot plays the Earth only: every list, and so every nearest-enemy search, stays on that map.
            if (!e.Alive || e.Theatre != Simulation.Ground) continue;
            if (e.Kind == EntityKind.ResourceNode) { Nodes.Add(e); continue; }
            if (e.Owner != player) continue;
            if (e.Kind == EntityKind.Building)
            {
                Buildings.Add(e);
                if (Hq == null && sim.BuildingDef(e).IsHeadquarters) Hq = e;
                continue;
            }
            if (scouts != null && Contains(scouts, e.Id)) continue;
            (sim.UnitDef(e).CanGather ? Workers : Army).Add(e);
        }
        Intel.Update(sim, player);
        foreach (var e in Intel.VisibleEnemies)
            if (e.Kind == EntityKind.Unit) (sim.UnitDef(e).CanGather ? EnemyWorkers : EnemyArmy).Add(e);
        EnemyBuildings.AddRange(Intel.Buildings);
        foreach (var u in Intel.Units) if (!u.Gatherer) KnownEnemyArmy.Add(u);
        EnemyHq = PickTarget(sim, player, Hq?.Position ?? MapCenter);
        if (EnemyHq == null) return;
        int team = sim.Players[EnemyHq.Owner].Team;
        foreach (var u in Intel.Units)
        {
            if (u.Owner < 0 || sim.Players[u.Owner].Team != team) continue;
            if (u.Gatherer) TargetWorkers++;
            else TargetArmy.Add(u);
        }
    }

    private static bool Contains(IReadOnlyCollection<int> ids, int id)
    {
        foreach (int x in ids) if (x == id) return true;
        return false;
    }

    /// <summary>Middle of the Earth map: where the enemy is guessed to come from while the bot has seen none.</summary>
    public FixVec2 MapCenter
    {
        get
        {
            var map = Sim.Theatres[Simulation.Ground].Map;
            return FixVec2.TileCenter(map.Width / 2, map.Height / 2);
        }
    }

    /// <summary>
    /// The enemy headquarters to attack, among those seen: the nearest one, allies excluded (see AreEnemies). Starts sit
    /// on a ring, so several enemies are often about as near: among those within 15 % of the nearest,
    /// the next player after us in index order wins. With a plain nearest-first rule, ties went to
    /// the lowest index, and in a four-player free-for-all two bots ganged up on player 0 and 1 while
    /// players 2 and 3 won every match; the cyclic rule makes everyone face one neighbour. The
    /// direction of the cycle flips with the seed's parity: in a fixed direction, one seat of a three-player
    /// match never won (12 games, same nation everywhere); flipped, wins spread over the three seats.
    /// The balance holds over seeds, not within one seed. With no headquarters seen, the nearest building seen.
    /// </summary>
    private KnownBuilding? PickTarget(Simulation sim, int player, FixVec2 home)
    {
        long nearest = long.MaxValue;
        KnownBuilding? nearestBuilding = null;
        long nearestAny = long.MaxValue;
        foreach (var b in EnemyBuildings)
        {
            if (WallModule.IsFortification(sim, b.DefIndex)) continue;
            long d = Dist2(b.Position, home);
            if (b.IsHeadquarters) nearest = System.Math.Min(nearest, d);
            if (d < nearestAny) { nearestAny = d; nearestBuilding = b; }
        }
        if (nearest == long.MaxValue) return nearestBuilding;
        // 1.15 squared is about 1.32.
        long limit = nearest + nearest / 100 * 32;
        int n = sim.Players.Count;
        KnownBuilding? best = null;
        int bestRank = int.MaxValue;
        foreach (var b in EnemyBuildings)
        {
            if (!b.IsHeadquarters || Dist2(b.Position, home) > limit) continue;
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
    /// Index of the galaxy of age 4, or -1 in a match without it. Played by <see cref="GalaxyModule"/> (plan-technique-age4.md,
    /// lot 7b), with its own lists, as every module keeps its own of the Earth, the orbit or the system.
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
        // A wall line is many sites, built by its own two workers (WallModule): it does not hold the other sites back.
        foreach (var b in Buildings) if (!b.IsComplete && !WallModule.IsFortification(Sim, b.DefIndex)) n++;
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

    /// <summary>The player holds the price, and it fits in what the modules that ran before left (<see cref="CanAfford"/>).</summary>
    public bool CanPay(Cost cost) => Me.CanAfford(cost) && CanAfford(cost);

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
    /// 3 for the Exotic matter of age 4: a saving in it never blocks a purchase in Flux.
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

    /// <summary>The AI profile of a seat's nation, neutral for a nation without content (the sandbox).</summary>
    public static NationAi NationAiOf(Simulation sim, int player)
    {
        int nation = sim.Players[player].NationIndex;
        return nation >= 0 ? sim.Content.Nations[nation].Ai : new NationAi();
    }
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
