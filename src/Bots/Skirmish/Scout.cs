using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The scout of a map beyond the Earth (lot E1): once a few gatherers work, one probe from the anchor, then a tour of
/// the map's middle and of every other start zone, again and again. The bot reads the map as it reads the Earth (no more
/// knowledge than there), so the probe is how its moves look to a player watching: it goes and looks before the fleet
/// comes. Lost, a new one goes out, at most <see cref="MaxProbes"/> in a match.
/// </summary>
internal sealed class Scout
{
    private const int MaxProbes = 3;
    /// <summary>Gatherers at work before the probe: the economy comes first.</summary>
    private const int GatherersFirst = 3;
    private readonly string _probeKey;
    private int _trained;
    private int _probeId = -1;
    private int _leg;

    public Scout(string probeKey) => _probeKey = probeKey;

    /// <param name="home">The anchor that trains the probe (the Dock, the Forge).</param>
    /// <param name="gatherers">Gatherers of the map now.</param>
    /// <param name="popFree">Population free on the map, production queued included.</param>
    public void Think(BotContext c, int theatre, Entity? home, int gatherers, int popFree)
    {
        if (home == null || !home.IsComplete) return;
        var unit = c.Sim.Content.Units[_probeKey];
        if (c.Sim.Get(_probeId) is not { Alive: true } probe)
        {
            _probeId = Own(c, theatre, unit.Index)?.Id ?? -1;
            if (_probeId >= 0 || _trained >= MaxProbes || gatherers < GatherersFirst || popFree < unit.Pop) return;
            if (home.ProductionQueue.Count > 0 || !c.CanAfford(c.Price(unit))) return;
            c.Issue(Command.Train(c.Player, home.Id, unit.Index));
            _trained++;
            return;
        }
        if (probe.Order != OrderKind.Idle) return;
        var stops = Stops(c, theatre, home);
        if (stops.Count == 0) return;
        c.Issue(Command.Move(c.Player, [probe.Id], stops[_leg++ % stops.Count]));
    }

    private Entity? Own(BotContext c, int theatre, int unitDef)
    {
        foreach (var e in c.Sim.Entities)
            if (e.Alive && e.Owner == c.Player && e.Theatre == theatre && e.Kind == EntityKind.Unit && e.DefIndex == unitDef) return e;
        return null;
    }

    /// <summary>The map's middle, then every enemy start zone in seat order, then home: the same tour each time.</summary>
    private static List<FixVec2> Stops(BotContext c, int theatre, Entity home)
    {
        var t = c.Sim.Theatres[theatre];
        var stops = new List<FixVec2>();
        // Beside the middle body (the globe, the Sun): its centre is solid.
        stops.Add(FixVec2.TileCenter(t.Hub.X, t.Hub.Y - t.Map.Height / 6));
        for (int s = 0; s < t.StartZones.Count; s++)
        {
            if (s >= c.Sim.Players.Count || !c.Sim.AreEnemies(c.Player, s)) continue;
            var z = t.StartZones[s];
            // In the galaxy, an enemy has a zone only once the wormhole drew its exit.
            if (z.IsNone) continue;
            // On the anchor's side facing the middle, just out of its guns, close enough to see in.
            double dx = t.Hub.X - z.AnchorX, dy = t.Hub.Y - z.AnchorY, len = System.Math.Max(1, System.Math.Sqrt(dx * dx + dy * dy));
            double away = Kardashev.Sim.Content.GameContent.AnchorRange + 4;
            int x = System.Math.Clamp((int)(z.AnchorX + dx / len * away), 2, t.Map.Width - 3);
            int y = System.Math.Clamp((int)(z.AnchorY + dy / len * away), 2, t.Map.Height - 3);
            stops.Add(FixVec2.TileCenter(x, y));
        }
        stops.Add(home.Position);
        return stops;
    }
}
