using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>The ways back to a lost map (Station module, Return capsule, Swarm seed, Return shuttle), shared by the modules that train them.</summary>
internal static class Returns
{
    /// <summary>The unit that makes this return, or null when the content has none.</summary>
    public static UnitDef? Unit(BotContext c, Delivery kind)
    {
        foreach (var u in c.Sim.Content.Units.All)
            if (u.Delivers == kind) return u;
        return null;
    }

    /// <summary>Trains it when affordable, otherwise keeps its price away from every later purchase.</summary>
    public static void TrainOrSave(BotContext c, Entity building, UnitDef unit)
    {
        if (c.Me.CanAfford(c.Price(unit)) && c.CanAfford(c.Price(unit))) c.Issue(Command.Train(c.Player, building.Id, unit.Index));
        c.Reserve(c.Price(unit));
    }

    /// <summary>
    /// This return is in a production queue of the bot, on any map (the galaxy's Citadels train the Vaisseau de retour, lot
    /// 7b), or ordered earlier in this think: the orbit has two ways back (a Station module from the Earth, a Return shuttle
    /// from the system), the system two (a Swarm seed from the orbit, a Vaisseau de retour from the galaxy), and two landings
    /// would waste one price.
    /// </summary>
    public static bool Underway(BotContext c, Delivery kind)
    {
        if (Unit(c, kind) is not { } unit) return false;
        foreach (var cmd in c.Out) if (cmd.Type == CommandType.Train && cmd.DefIndex == unit.Index) return true;
        foreach (var e in c.Sim.Entities)
            if (e.Alive && e.Owner == c.Player && e.Kind == EntityKind.Building)
                foreach (int q in e.ProductionQueue) if (q == unit.Index) return true;
        return false;
    }
}
