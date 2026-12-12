using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>Shortcuts that put a player in a given situation without playing the whole economy.</summary>
internal static class SystemsTestUtil
{
    /// <summary>Spawns a completed building on the first free spot around the player's HQ.</summary>
    public static Entity Place(this Simulation sim, int player, string key)
    {
        var def = sim.Content.Buildings[key];
        var hq = sim.Hq(player);
        for (int r = 5; r < 30; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = hq.TileX + dx, y = hq.TileY + dy;
                    if (sim.Theatres[Simulation.Ground].Map.CanPlace(x - 1, y - 1, def.Size + 2))
                        return sim.SpawnBuilding(def.Index, player, x, y, complete: true, Simulation.Ground);
                }
        throw new System.InvalidOperationException("no room for " + key);
    }

    public static void Give(this Simulation sim, int player, int food, int materials, int credits)
    {
        var p = sim.Players[player];
        p.Food += Fix.FromInt(food);
        p.Materials += Fix.FromInt(materials);
        p.Credits += Fix.FromInt(credits);
    }

    /// <summary>
    /// Removes every building of the player that makes a stock on its own (Nanofabriques, Centre de données, Fonderie...): the age 3
    /// and 4 starts come with that industry, and a test that counts a stock to the unit must not see it grow meanwhile.
    /// </summary>
    public static void RemoveIndustry(this Simulation sim, int player)
    {
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).ProducesPerMinute != Content.Cost.None) e.Hp = 0;
        sim.Step([]);
    }

    /// <summary>Adds <paramref name="stock"/> to the player's stocks, age 2 ones included.</summary>
    public static void Give(this Simulation sim, int player, Content.Cost stock) => sim.Players[player].Refund(stock);

    /// <summary>The same amount of every stock, age 2 ones included.</summary>
    public static Content.Cost Each(int amount) => new(amount, amount, amount, amount, amount, amount, amount);

    public static void GrantTech(this Simulation sim, int player, string key) =>
        sim.Players[player].TechTicks[sim.Content.Techs.IndexOf(key)] = sim.Tick;

    public static int TechIndex(this Simulation sim, string key) => sim.Content.Techs.IndexOf(key);
    public static int DecreeIndex(this Simulation sim, string key) => sim.Content.Decrees.IndexOf(key);

    /// <summary>Runs the simulation and returns every event raised meanwhile.</summary>
    public static List<SimEvent> RunCollect(this Simulation sim, int ticks, params Command[] firstTickCommands)
    {
        var events = new List<SimEvent>();
        sim.Step(firstTickCommands);
        events.AddRange(sim.Events);
        for (int i = 1; i < ticks && !sim.IsOver; i++)
        {
            sim.Step([]);
            events.AddRange(sim.Events);
        }
        return events;
    }

    public static int Seconds(int s) => s * Simulation.TicksPerSecond;
    public static int Minutes(int m) => m * 60 * Simulation.TicksPerSecond;
}
