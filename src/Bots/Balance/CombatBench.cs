using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Balance;

/// <summary>Outcome of one sandbox fight. Value = Food + Materials + Credits of the units.</summary>
public sealed record FightResult(string A, int CountA, string B, int CountB, int SurvivorsA, int SurvivorsB,
                                 int ValueA, int ValueB, int ValueLeftA, int ValueLeftB, int Seconds)
{
    /// <summary>+1 when A ends with more value left than B, -1 for the opposite, 0 for a tie.</summary>
    public int Winner => System.Math.Sign(ValueLeftA - ValueLeftB);
    /// <summary>Value destroyed by A per value A lost (higher is better for A).</summary>
    public double ExchangeA => (ValueB - ValueLeftB) / (double)System.Math.Max(1, ValueA - ValueLeftA);
}

/// <summary>
/// Balance bench: N units of A against M units of B on an open sandbox map, both attack-moving
/// toward each other. Used by the headless runner (--bench) and by the balance tests.
/// </summary>
public static class CombatBench
{
    public const int MapSize = 64;

    /// <summary>A Compute counts double: it is the scarce stock of the AI's units (GameContent.ArtificialIntelligence.cs), the only Earth units that cost it.</summary>
    public static int Value(Cost c) => c.Food + c.Materials + c.Credits + 2 * c.Compute;
    public static int Value(GameContent content, string unit) => Value(content.Units[unit].Cost);

    /// <summary>
    /// Fights once from each side of the map and adds both outcomes up: tiny asymmetries (spawn
    /// grid, update order) can tip an even fight, so a single run is not a measure.
    /// </summary>
    public static FightResult Fight(string a, int countA, string b, int countB, GameContent? content = null, int maxSeconds = 180)
    {
        var r1 = FightOnce(a, countA, b, countB, content, maxSeconds, swapSides: false);
        var r2 = FightOnce(a, countA, b, countB, content, maxSeconds, swapSides: true);
        return new FightResult(a, countA, b, countB, r1.SurvivorsA + r2.SurvivorsA, r1.SurvivorsB + r2.SurvivorsB,
            r1.ValueA + r2.ValueA, r1.ValueB + r2.ValueB, r1.ValueLeftA + r2.ValueLeftA, r1.ValueLeftB + r2.ValueLeftB,
            (r1.Seconds + r2.Seconds) / 2);
    }

    public static FightResult FightOnce(string a, int countA, string b, int countB, GameContent? content, int maxSeconds, bool swapSides)
    {
        var r = FightOnce([(a, countA)], [(b, countB)], content, maxSeconds, swapSides);
        return r with { A = a, CountA = countA, B = b, CountB = countB };
    }

    /// <summary>
    /// Mixed armies (an escort of medics, a combined force): both sides played from each side of the map and added up,
    /// like <see cref="Fight(string, int, string, int, GameContent?, int)"/>. Names read "infantry 18 + medic 4".
    /// </summary>
    public static FightResult Fight((string Unit, int Count)[] a, (string Unit, int Count)[] b, GameContent? content = null, int maxSeconds = 180)
    {
        var r1 = FightOnce(a, b, content, maxSeconds, swapSides: false);
        var r2 = FightOnce(a, b, content, maxSeconds, swapSides: true);
        return new FightResult(r1.A, r1.CountA, r1.B, r1.CountB, r1.SurvivorsA + r2.SurvivorsA, r1.SurvivorsB + r2.SurvivorsB,
            r1.ValueA + r2.ValueA, r1.ValueB + r2.ValueB, r1.ValueLeftA + r2.ValueLeftA, r1.ValueLeftB + r2.ValueLeftB,
            (r1.Seconds + r2.Seconds) / 2);
    }

    /// <summary>
    /// Like <see cref="Fight((string, int)[], (string, int)[], GameContent?, int)"/>, each side owning these technologies
    /// from the start (the army tiers, M8): what a tier is worth in a fight.
    /// </summary>
    public static FightResult FightWithTechs((string Unit, int Count)[] a, string[] techsA, (string Unit, int Count)[] b, string[] techsB,
                                             GameContent? content = null, int maxSeconds = 180)
    {
        var r1 = FightOnce(a, b, content, maxSeconds, swapSides: false, techsA, techsB);
        var r2 = FightOnce(a, b, content, maxSeconds, swapSides: true, techsA, techsB);
        return new FightResult(r1.A, r1.CountA, r1.B, r1.CountB, r1.SurvivorsA + r2.SurvivorsA, r1.SurvivorsB + r2.SurvivorsB,
            r1.ValueA + r2.ValueA, r1.ValueB + r2.ValueB, r1.ValueLeftA + r2.ValueLeftA, r1.ValueLeftB + r2.ValueLeftB,
            (r1.Seconds + r2.Seconds) / 2);
    }

    private static FightResult FightOnce((string Unit, int Count)[] a, (string Unit, int Count)[] b, GameContent? content, int maxSeconds, bool swapSides,
                                          string[]? techsA = null, string[]? techsB = null)
    {
        var sim = Simulation.CreateSandbox(2, MapSize, content);
        foreach (var t in techsA ?? []) sim.SandboxGrantTech(0, t);
        foreach (var t in techsB ?? []) sim.SandboxGrantTech(1, t);
        var left = new FixVec2(Fix.FromInt(20), Fix.FromInt(MapSize / 2));
        var right = new FixVec2(Fix.FromInt(MapSize - 20), Fix.FromInt(MapSize / 2));
        if (swapSides) (left, right) = (right, left);
        var idsA = SpawnArmy(sim, a, 0, left);
        var idsB = SpawnArmy(sim, b, 1, right);
        sim.Step([Command.AttackMove(0, idsA, right), Command.AttackMove(1, idsB, left)]);
        int maxTicks = maxSeconds * Simulation.TicksPerSecond;
        while (sim.Tick < maxTicks && Fighting(sim, idsA) && Fighting(sim, idsB))
        {
            // Survivors that reached the far side turn around to finish the fight.
            if (sim.Tick % 40 == 0)
                sim.Step([Command.AttackMove(0, IdleIds(sim, idsA), right), Command.AttackMove(1, IdleIds(sim, idsB), left)]);
            else
                sim.Step([]);
        }
        return new FightResult(Name(a), Count(a), Name(b), Count(b), Alive(sim, idsA), Alive(sim, idsB), FullValue(sim.Content, a),
            FullValue(sim.Content, b), ValueLeft(sim, idsA), ValueLeft(sim, idsB), sim.Tick / Simulation.TicksPerSecond);
    }

    private static int[] SpawnArmy(Simulation sim, (string Unit, int Count)[] army, int owner, FixVec2 center)
    {
        var ids = new List<int>();
        // Unarmed units (medics) start behind the line, on the side away from the enemy.
        var back = new FixVec2(center.X > Fix.FromInt(MapSize / 2) ? Fix.FromInt(3) : Fix.FromInt(-3), Fix.Zero);
        foreach (var (unit, count) in army)
            ids.AddRange(Spawn(sim, unit, owner, count, sim.Content.Units[unit].Damage > 0 ? center : center + back));
        return ids.ToArray();
    }

    /// <summary>A side is still fighting while it has a live unit with a weapon: medics alone do not hold the field.</summary>
    private static bool Fighting(Simulation sim, int[] ids)
    {
        foreach (int id in ids)
            if (sim.Get(id) is { } e && sim.UnitDef(e).Damage > 0) return true;
        return false;
    }

    private static string Name((string Unit, int Count)[] army) => string.Join(" + ", System.Array.ConvertAll(army, g => $"{g.Unit} {g.Count}"));
    private static int Count((string Unit, int Count)[] army) { int n = 0; foreach (var g in army) n += g.Count; return n; }

    private static int FullValue(GameContent content, (string Unit, int Count)[] army)
    {
        int total = 0;
        foreach (var (unit, count) in army) total += Value(content, unit) * count;
        return total;
    }

    private static int ValueLeft(Simulation sim, int[] ids)
    {
        long total = 0;
        foreach (int id in ids)
            if (sim.Get(id) is { } e) total += (long)Value(sim.UnitDef(e).Cost) * e.Hp / sim.UnitDef(e).Hp;
        return (int)total;
    }

    /// <summary>Same fight at (about) equal total value: budget / unit value units on each side.</summary>
    public static FightResult EqualCost(string a, string b, int budget, GameContent? content = null)
    {
        content ??= GameContent.CreateDefault();
        return Fight(a, Count(content, a, budget), b, Count(content, b, budget), content);
    }

    /// <summary>
    /// How much of B's value one unit of A's value beats: 2.0 means A wins against twice its own
    /// value of B. Found by lowering (or raising) A's count against a fixed B group.
    /// </summary>
    public static double BreakEvenRatio(string a, string b, int budgetB, GameContent? content = null)
    {
        content ??= GameContent.CreateDefault();
        int nb = Count(content, b, budgetB);
        int na = Count(content, a, budgetB);
        int n = na;
        if (Fight(a, na, b, nb, content).Winner <= 0)
        {
            while (n < na * 4 && Fight(a, n, b, nb, content).Winner <= 0) n++;
        }
        else
        {
            while (n > 1 && Fight(a, n - 1, b, nb, content).Winner > 0) n--;
        }
        return nb * (double)Value(content, b) / (n * Value(content, a));
    }

    public static int Count(GameContent content, string unit, int budget) =>
        System.Math.Max(1, (budget + Value(content, unit) / 2) / Value(content, unit));

    /// <summary>Seconds for a group of units to destroy a building (the defender's HQ by default), or -1 on failure.</summary>
    public static int SiegeSeconds(string unit, int count, string building = "hq", GameContent? content = null, int maxSeconds = 600)
    {
        var sim = Simulation.CreateSandbox(2, MapSize, content);
        var target = building == "hq" ? Hq(sim, 1) : sim.SandboxSpawnBuilding(building, 1, MapSize / 2, MapSize / 2)!;
        var start = new FixVec2(target.Position.X - Fix.FromInt(14), target.Position.Y - Fix.FromInt(14));
        var ids = Spawn(sim, unit, 0, count, start);
        sim.Step([Command.Interact(0, ids, target.Id)]);
        int maxTicks = maxSeconds * Simulation.TicksPerSecond;
        while (target.Alive && sim.Tick < maxTicks && Alive(sim, ids) > 0)
        {
            if (sim.Tick % 40 == 0) sim.Step([Command.Interact(0, IdleIds(sim, ids), target.Id)]);
            else sim.Step([]);
        }
        return target.Alive ? -1 : sim.Tick / Simulation.TicksPerSecond;
    }

    private static Entity Hq(Simulation sim, int player)
    {
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters) return e;
        throw new System.InvalidOperationException("no hq");
    }

    private static int[] Spawn(Simulation sim, string unit, int owner, int count, FixVec2 center)
    {
        var ids = new int[count];
        int side = 1;
        while (side * side < count) side++;
        var half = Fix.Cents(45);
        // Groups on the far half are the point mirror of groups on the near half: a fair fight.
        bool flip = center.X > Fix.FromInt(MapSize / 2);
        for (int i = 0; i < count; i++)
        {
            var offset = new FixVec2(half * (2 * (i % side) - side + 1), half * (2 * (i / side) - side + 1));
            ids[i] = sim.SandboxSpawnUnit(unit, owner, flip ? center - offset : center + offset).Id;
        }
        return ids;
    }

    private static int Alive(Simulation sim, int[] ids)
    {
        int n = 0;
        foreach (int id in ids) if (sim.Get(id) != null) n++;
        return n;
    }

    private static int[] IdleIds(Simulation sim, int[] ids)
    {
        var list = new List<int>();
        foreach (int id in ids)
            if (sim.Get(id) is { Order: OrderKind.Idle }) list.Add(id);
        return list.ToArray();
    }
}
