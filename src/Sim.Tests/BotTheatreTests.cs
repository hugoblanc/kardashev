using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The bots play the Earth only (docs/design/plan-technique-age2.md, lot 7a): with a second map full of
/// their own units, enemy bases and resources, they neither order nor target anything that is not on the Earth.
/// </summary>
public class BotTheatreTests(ITestOutputHelper output)
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    /// <summary>Earth headquarters of the sandbox: player 0 at tile (2, 2), player 1 at (58, 58).</summary>
    private static readonly (int X, int Y)[] EarthHq = [(2, 2), (58, 58)];

    /// <summary>
    /// On the other map, an enemy headquarters closer to each player than its real enemy, in a corner of the map
    /// where nothing of the Earth ever goes: an order toward it can only come from reading the other map.
    /// </summary>
    private static readonly (int X, int Y)[] Decoy = [(4, 40), (56, 20)];

    /// <summary>
    /// Sandbox of 64 tiles with a second theatre. The Earth: a small working economy per player, and a large
    /// army for player 0 so that it attacks within the test. The other map: for each player, workers and soldiers
    /// on the tiles of its Earth base, enemy soldiers among them, an enemy headquarters (the decoy) and resources.
    /// </summary>
    private static (Simulation Sim, int Other) Setup()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        foreach (var p in sim.Players) { p.Food = Fix.FromInt(3000); p.Materials = Fix.FromInt(3000); p.Credits = Fix.FromInt(3000); }
        int other = sim.SandboxAddTheatre(64, 64);
        for (int p = 0; p < 2; p++)
        {
            int sign = p == 0 ? 1 : -1;
            var (hx, hy) = (EarthHq[p].X + 2, EarthHq[p].Y + 2);
            int enemy = 1 - p;
            foreach (int theatre in new[] { Simulation.Ground, other })
            {
                Assert.NotNull(sim.SandboxSpawnNode("ore", hx + 8 * sign, hy, theatre));
                Assert.NotNull(sim.SandboxSpawnNode("forest", hx, hy + 8 * sign, theatre));
                for (int i = 0; i < 6; i++) sim.SandboxSpawnUnit("worker", p, At(hx + 4 * sign, hy + i * sign), theatre);
            }
            int soldiers = p == 0 ? 40 : 4;
            for (int i = 0; i < soldiers; i++) sim.SandboxSpawnUnit(i % 4 == 3 ? "tank" : "infantry", p, At(hx + 6 * sign + i % 6 * sign, hy + 6 * sign + i / 6 * sign));
            for (int i = 0; i < 8; i++)
            {
                sim.SandboxSpawnUnit("infantry", p, At(hx + 6 * sign + i, hy + 6 * sign), other);
                sim.SandboxSpawnUnit(i % 2 == 0 ? "drone" : "infantry", enemy, At(hx + 3 * sign + i * sign, hy + 10 * sign), other);
            }
            Assert.NotNull(sim.SandboxSpawnBuilding("hq", enemy, Decoy[p].X, Decoy[p].Y, other));
            Assert.NotNull(sim.SandboxSpawnBuilding("barracks", p, hx + 10 * sign, hy + 10 * sign, other));
        }
        return (sim, other);
    }

    [Theory]
    [InlineData(BotLevel.Easy)]
    [InlineData(BotLevel.Normal)]
    [InlineData(BotLevel.Hard)]
    [InlineData(BotLevel.Basic)]
    public void A_bot_neither_orders_nor_targets_anything_off_the_earth(BotLevel level)
    {
        var (sim, other) = Setup();
        var bots = new[] { BotFactory.CreateBot(level, 0), BotFactory.CreateBot(level, 1) };
        int orders = 0, interacts = 0, attackOrders = 0;
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < 14 * 60 * Simulation.TicksPerSecond)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands)
            {
                foreach (int id in c.Units)
                    Assert.True(sim.Get(id) is { Theatre: Simulation.Ground }, $"{level}: {c.Type} of player {c.Player} at tick {sim.Tick} orders entity {id}, not on the Earth");
                if (c.Type == CommandType.Interact)
                {
                    interacts++;
                    Assert.True(sim.Get(c.TargetId) is { Theatre: Simulation.Ground }, $"{level}: player {c.Player} at tick {sim.Tick} targets entity {c.TargetId}, not on the Earth");
                }
                if (c.Type is CommandType.Move or CommandType.AttackMove or CommandType.Patrol or CommandType.SetRally)
                {
                    Assert.False(FixVec2.Distance(c.TargetPos, At(Decoy[c.Player].X + 2, Decoy[c.Player].Y + 2)) < Fix.FromInt(10),
                        $"{level}: player {c.Player} at tick {sim.Tick} sends {c.Type} toward the enemy headquarters of the other map");
                    if (c.Player == 0 && c.Type == CommandType.AttackMove
                        && FixVec2.Distance(c.TargetPos, At(EarthHq[1].X + 2, EarthHq[1].Y + 2)) < FixVec2.Distance(c.TargetPos, At(EarthHq[0].X + 2, EarthHq[0].Y + 2)))
                        attackOrders++;
                }
                orders++;
            }
            sim.Step(commands);
        }
        output.WriteLine($"{level}: {orders} orders, {interacts} on an entity, {attackOrders} attack orders of player 0 past the middle, " +
                         $"tick {sim.Tick}, winner {sim.WinningTeam}");
        // Not vacuous: the bots played their Earth economy and player 0 marched on the real enemy base.
        Assert.True(interacts > 0, "the bots gather and fight through orders on entities");
        Assert.True(attackOrders > 0, "player 0 attacks the Earth enemy");
        Assert.All(sim.Entities.Where(e => e.Theatre == other && e.Kind == EntityKind.Unit && e.Owner == 0), u => Assert.NotEqual(OrderKind.Gather, u.Order));
    }
}
