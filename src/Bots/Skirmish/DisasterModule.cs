using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Climate disasters (biomes v2): the countermeasures the level knows to raise. Very easy and Easy ignore the disasters. Normal answers
/// a warning: it researches the technology or builds the shelter where its zone is drawn, ready for the next one. Hard also
/// prepares ahead (Hard and Extreme) once the climate crosses its first tier, when disasters become twice as frequent and severe (it reads which
/// disasters strike this map, as a player reads the map's description), and keeps a second shelter for the zones away from its
/// headquarters. Preparing from the start cost it more than the mild early disasters took (A/B of 11/12, rapport-biomes-v2.md).
/// Only what a player sees: the kinds of the map, the warning and its own zone; never an enemy's zone (no Intel needed).
/// </summary>
internal sealed class DisasterModule
{
    private readonly Placement _placement = new();
    private int _answeredWarning = -1;

    public void Think(BotContext c)
    {
        if (c.Hq == null || c.Profile.Level <= BotDifficulty.Easy) return;
        bool hard = c.Profile.Level >= BotDifficulty.Hard;
        var sim = c.Sim;
        if (sim.Disaster is { } now && sim.DisasterWarnTick != _answeredWarning && sim.DisasterZoneOf(c.Player) is { } zone)
        {
            _answeredWarning = sim.DisasterWarnTick;
            Counter(c, now, zone.Centre, hard ? 2 : 1);
            return;
        }
        if (!hard || sim.ClimateTier < 1) return;
        foreach (var def in sim.DisastersOfMap)
            if (Counter(c, def, c.Hq.Position, 1)) return;
    }

    /// <summary>Researches the disaster's technology, or builds its shelter near <paramref name="at"/> up to <paramref name="shelters"/>; true when an order left.</summary>
    private bool Counter(BotContext c, DisasterDef def, FixVec2 at, int shelters)
    {
        if (def.CounterTech is { } techKey) return Research(c, c.Sim.Content.Techs[techKey]);
        if (def.CounterBuilding is not { } key) return false;
        var bdef = c.Sim.Content.Buildings[key];
        if (c.CountBuildings(key) >= shelters || Covered(c, bdef, def, at) || !c.Sim.MeetsRequirements(c.Player, bdef)) return false;
        var cost = c.Sim.BuildingCost(c.Player, bdef);
        if (!c.CanAfford(cost)) return false;
        var spot = _placement.Find(c, bdef.Size, at, 1, def.CounterRadiusTiles - 2, 1, avoidResources: true);
        if (spot == null) return false;
        var builder = Builder(c, FixVec2.TileCenter(spot.Value.X, spot.Value.Y));
        if (builder == null) return false;
        c.Issue(Command.Build(c.Player, [builder.Id], bdef.Index, spot.Value.X, spot.Value.Y));
        c.Reserve(cost);
        return true;
    }

    /// <summary>One of its shelters, built or rising, already covers the point.</summary>
    private static bool Covered(BotContext c, BuildingDef shelter, DisasterDef def, FixVec2 at)
    {
        foreach (var b in c.Buildings)
            if (b.DefIndex == shelter.Index && BotContext.Within(b.Position, at, def.CounterRadiusTiles)) return true;
        return false;
    }

    private static bool Research(BotContext c, TechDef tech)
    {
        if (c.Me.HasTech(tech.Index)) return false;
        var cost = c.Sim.TechCost(c.Player, tech);
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || c.Sim.BuildingDef(b).Key != tech.Building || b.ResearchQueue.Contains(tech.Index)) continue;
            if (c.Sim.ResearchBlocker(c.Player, b, tech) != null || !c.CanAfford(cost)) return false;
            c.Issue(Command.Research(c.Player, b.Id, tech.Index));
            c.Reserve(cost);
            return true;
        }
        return false;
    }

    /// <summary>The nearest free worker that carries little, as the construction module picks.</summary>
    private static Entity? Builder(BotContext c, FixVec2 site)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var w in c.Workers)
        {
            if (c.Busy.Contains(w.Id) || w.Order == OrderKind.Build || w.CarryAmount > Fix.FromInt(5)) continue;
            long d = BotContext.Dist2(w.Position, site);
            if (d < bestD) { bestD = d; best = w; }
        }
        return best;
    }
}
