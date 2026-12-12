using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Walls of a base (M2, Simulation.Fortifications.cs): from Normal up, once the base has its barracks and enough workers,
/// one stretch of wall across the enemy's approach, a gate in its middle for the bot's own army. It is no ring around the
/// base: a wave walks round its ends or breaks it, but it slows a raid on the way to the workers and gives the towers time.
/// Laid once; breaking enemy walls is the simulation's (a wave shut out turns on the wall in its way).
/// </summary>
internal sealed class WallModule
{
    /// <summary>Tiles from the headquarters to the middle of the wall, toward the enemy: beyond the towers (7).</summary>
    private const int DistanceTiles = 12;
    /// <summary>Tiles of wall on each side of the gate.</summary>
    private const int HalfLengthTiles = 6;
    private const int Builders = 2;
    /// <summary>Materials left in stock once the wall is paid for: the wall never starves a house.</summary>
    private const int Margin = 150;

    private bool _laid;

    private static int FirstMinute(BotContext c) => c.Profile.Level switch
    {
        BotDifficulty.Normal => 11,
        BotDifficulty.Hard => 10,
        _ => 9,
    };

    public void Think(BotContext c)
    {
        if (_laid || c.Profile.Level < BotDifficulty.Normal || c.Hq == null || c.EnemyHq == null) return;
        var content = c.Sim.Content;
        if (!content.Buildings.Contains(GameContent.WallKey) || c.Minute < FirstMinute(c) || c.Workers.Count < 16) return;
        if (c.CountBuildings("barracks", completeOnly: true) == 0) return;
        // A bot made again (a resumed match) finds its wall standing.
        if (HasWall(c)) { _laid = true; return; }
        var wall = content.Buildings[GameContent.WallKey];
        var gate = content.Buildings[GameContent.GateKey];
        var price = c.Sim.BuildingCost(c.Player, wall).Materials * (2 * HalfLengthTiles + 1) + c.Sim.BuildingCost(c.Player, gate).Materials;
        if (c.Me.Materials < Fix.FromInt(price + Margin) || c.Reserved.Materials > 0) return;

        var home = c.Hq.Position;
        var dir = (c.EnemyHq.Position - home).Normalized();
        var middle = BotContext.Toward(home, c.EnemyHq.Position, DistanceTiles);
        var side = new FixVec2(-dir.Y, dir.X) * Fix.FromInt(HalfLengthTiles);
        var (a, b) = (middle - side, middle + side);
        var line = Simulation.WallLine(a.TileX, a.TileY, b.TileX, b.TileY);
        var gateTile = MiddleFree(c, line, wall.Index);
        if (gateTile == null) return;
        var builders = PickBuilders(c, middle);
        if (builders.Length == 0) return;
        c.Issue(Command.BuildLine(c.Player, builders, wall.Index, a.TileX, a.TileY, b.TileX, b.TileY));
        // In the same tick, after the line: the gate replaces the site of wall in the middle.
        c.Issue(Command.Build(c.Player, builders, gate.Index, gateTile.Value.X, gateTile.Value.Y).AsQueued());
        _laid = true;
    }

    /// <summary>The free tile of the line nearest its middle, where the gate goes; null when the line has no free tile.</summary>
    private static (int X, int Y)? MiddleFree(BotContext c, System.Collections.Generic.List<(int X, int Y)> line, int wallDef)
    {
        int mid = line.Count / 2;
        for (int off = 0; off <= mid; off++)
            foreach (int i in new[] { mid - off, mid + off })
                if (i >= 0 && i < line.Count && c.Sim.CanBuildAt(c.Player, Simulation.Ground, wallDef, line[i].X, line[i].Y)) return line[i];
        return null;
    }

    /// <summary>The workers nearest the wall, not busy nor building, carrying little.</summary>
    private static int[] PickBuilders(BotContext c, FixVec2 site)
    {
        var free = new System.Collections.Generic.List<Entity>();
        foreach (var w in c.Workers)
            if (!c.Busy.Contains(w.Id) && w.Order != OrderKind.Build && w.CarryAmount <= Fix.FromInt(5)) free.Add(w);
        free.Sort((x, y) => BotContext.Dist2(x.Position, site).CompareTo(BotContext.Dist2(y.Position, site)) is var d && d != 0 ? d : x.Id.CompareTo(y.Id));
        var ids = new int[System.Math.Min(Builders, free.Count)];
        for (int i = 0; i < ids.Length; i++) { ids[i] = free[i].Id; c.Busy.Add(free[i].Id); }
        return ids;
    }

    /// <summary>A wall or gate: kept out of the count of sites (a line is many) and of the targets worth a siege.</summary>
    public static bool IsFortification(Simulation sim, int buildingDef) => sim.Content.Buildings[buildingDef].Fort != FortKind.None;

    private static bool HasWall(BotContext c)
    {
        foreach (var e in c.Sim.Entities)
            if (e.Alive && e.Owner == c.Player && e.Kind == EntityKind.Building && c.Sim.IsFortification(e)) return true;
        return false;
    }
}
