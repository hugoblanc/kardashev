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

    public static int Value(Cost c) => c.Food + c.Materials + c.Credits;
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
        var sim = Simulation.CreateSandbox(2, MapSize, content);
        var left = new FixVec2(Fix.FromInt(20), Fix.FromInt(MapSize / 2));
        var right = new FixVec2(Fix.FromInt(MapSize - 20), Fix.FromInt(MapSize / 2));
        if (swapSides) (left, right) = (right, left);
        var idsA = Spawn(sim, a, 0, countA, left);
        var idsB = Spawn(sim, b, 1, countB, right);
        sim.Step([Command.AttackMove(0, idsA, right), Command.AttackMove(1, idsB, left)]);
        int maxTicks = maxSeconds * Simulation.TicksPerSecond;
        while (sim.Tick < maxTicks && Alive(sim, idsA) > 0 && Alive(sim, idsB) > 0)
        {
            // Survivors that reached the far side turn around to finish the fight.
            if (sim.Tick % 40 == 0)
                sim.Step([Command.AttackMove(0, IdleIds(sim, idsA), right), Command.AttackMove(1, IdleIds(sim, idsB), left)]);
            else
                sim.Step([]);
        }
        int va = Value(sim.Content, a), vb = Value(sim.Content, b);
        return new FightResult(a, countA, b, countB, Alive(sim, idsA), Alive(sim, idsB), va * countA, vb * countB,
            ValueLeft(sim, idsA, va), ValueLeft(sim, idsB, vb), sim.Tick / Simulation.TicksPerSecond);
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

    private static int ValueLeft(Simulation sim, int[] ids, int unitValue)
    {
        long total = 0;
        foreach (int id in ids)
            if (sim.Get(id) is { } e) total += (long)unitValue * e.Hp / sim.UnitDef(e).Hp;
        return (int)total;
    }
}
