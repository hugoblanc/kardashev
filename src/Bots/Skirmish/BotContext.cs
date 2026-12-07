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
    public Entity? EnemyHq;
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
        EnemyArmy.Clear(); EnemyWorkers.Clear(); EnemyBuildings.Clear(); Nodes.Clear();
        Hq = null; EnemyHq = null;
        foreach (var e in sim.Entities)
        {
            if (!e.Alive) continue;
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
        var home = Hq?.Position ?? FixVec2.Zero;
        foreach (var b in EnemyBuildings)
            if (sim.BuildingDef(b).IsHeadquarters && (EnemyHq == null || Dist2(b.Position, home) < Dist2(EnemyHq.Position, home)))
                EnemyHq = b;
    }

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

    public bool CanAfford(Cost cost, bool ignoreReserve = false)
    {
        var r = ignoreReserve ? Cost.None : Reserved;
        return Me.Food >= Fix.FromInt(cost.Food + r.Food)
            && Me.Materials >= Fix.FromInt(cost.Materials + r.Materials)
            && Me.Credits >= Fix.FromInt(cost.Credits + r.Credits);
    }

    /// <summary>Keeps resources away from the modules that run next (a purchase issued, or a goal saved for).</summary>
    public void Reserve(Cost cost) =>
        Reserved = new Cost(Reserved.Food + cost.Food, Reserved.Materials + cost.Materials, Reserved.Credits + cost.Credits);

    public bool PopRoom(int pop) => Me.PopUsed + pop <= Me.PopCap;

    public static int Value(Cost c) => c.Food + c.Materials + c.Credits;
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
}
