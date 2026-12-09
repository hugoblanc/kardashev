using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The supply launches of lot E2: the Centre spatial sends the Earth's Food and Credits up as a Cargo and
/// Orbital mass, the Dock sends Food and Orbital mass on to the system as an Essaim and Advanced materials. A bot launches
/// from an idle building while it keeps <see cref="Floor"/> of every age 1 stock for the Earth, so that the stocks it
/// would leave unused (Food above all) go to space instead of starving the army.
/// </summary>
internal static class Supplies
{
    /// <summary>What a launch must leave in stock, on top of what the modules before it reserved.</summary>
    private static readonly Cost Floor = new(300, 200, 300);

    /// <summary>Whether a building's productions are all supply launches: it is no barracks, whatever its queue.</summary>
    public static bool OnlySupplies(Simulation sim, BuildingDef def)
    {
        if (def.Trains.Length == 0) return false;
        foreach (var key in def.Trains)
            if (!Simulation.IsSupply(sim.Content.Units[key])) return false;
        return true;
    }

    /// <summary>
    /// One launch of this supply from the first idle building of the bot that makes it, on the map <paramref name="theatre"/>,
    /// when the target map <paramref name="target"/> wants it (<paramref name="wanted"/>) and has room for its unit (a
    /// supply with no room waits at the head of the queue and would block the building), and the stocks allow it above
    /// <see cref="Floor"/>.
    /// </summary>
    public static void Launch(BotContext c, string key, int theatre, string target, bool wanted)
    {
        if (!wanted || !c.Sim.Content.Units.Contains(key)) return;
        var supply = c.Sim.Content.Units[key];
        if (c.Sim.DeliveryBlocker(c.Player, supply) != null) return;
        var grid = c.Me.EconomyIn(c.Sim.TheatreIndex(target));
        if (supply.SupplyUnit != null && grid.PopUsed + c.Sim.Content.Units[supply.SupplyUnit].Pop > grid.PopCap) return;
        var price = c.Price(supply);
        var margin = BotContext.Sum(price, Floor);
        if (!c.Me.CanAfford(margin) || !c.CanAfford(margin)) return;
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Owner != c.Player || e.Kind != EntityKind.Building || e.Theatre != theatre || !e.IsComplete || e.ProductionQueue.Count > 0) continue;
            if (System.Array.IndexOf(c.Sim.BuildingDef(e).Trains, key) < 0) continue;
            c.Issue(Command.Train(c.Player, e.Id, supply.Index));
            c.Reserve(price);
            return;
        }
    }

    /// <summary>Under this much of the stock a supply brings, the map it lands on still wants it.</summary>
    public static bool Short(Fix stock, int below) => stock < Fix.FromInt(below);
}
