using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// Walls and gates (M2, decision of Hugo, 12/12): « la porte s'ouvre d'elle-même, comme dans Age of [...] elle ne laisse pas
/// passer les ennemis, sauf s'ils rentrent en même temps que les alliés ».
/// A wall or gate holds its tiles like any building. The map keeps a layer of them (Map.SetFortification), derived from the
/// entities: the pathfinder lets a player's units through the gates of its side, closed or open, and anyone through an open
/// gate. A gate opens on its own when a unit of its side is about to cross it, and stays open while anyone stands in it:
/// an enemy right behind slips in. A unit sent to fight beyond a wall it cannot get round breaks it instead of waiting.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Ticks a gate stays open after the last unit of its side that wanted to cross.</summary>
    public const int GateHoldTicks = TicksPerSecond;
    /// <summary>A unit opens a gate when it is among the next waypoints of its path.</summary>
    private const int GateLookAhead = 3;
    /// <summary>Tiles from its goal within which a unit has arrived: closer, it never breaks a wall to get there.</summary>
    private const int BreachMinTiles = 2;
    /// <summary>Tiles around a finished wall where its builder looks for the next site of the line.</summary>
    private const int NextFortSiteTiles = 3;

    public bool IsFortification(Entity e) => e.Kind == EntityKind.Building && BuildingDef(e).Fort != FortKind.None;
    public bool IsGate(Entity e) => e.Kind == EntityKind.Building && BuildingDef(e).Fort == FortKind.Gate;

    /// <summary>A gate open this tick (for the renderer: the leaves swing open).</summary>
    public bool IsGateOpen(Entity e) => e.GateOpenTicks > 0;

    /// <summary>Players who pass a gate of this owner even closed: the owner and its allies, one bit each.</summary>
    private int SidesOf(int owner)
    {
        int mask = 0;
        for (int p = 0; p < _players.Count; p++)
            if (owner >= 0 && !AreEnemies(owner, p)) mask |= 1 << p;
        return mask & Map.FortSides;
    }

    /// <summary>Writes a wall or gate in its map's layer: its side, and for a finished gate whether it is open.</summary>
    private void RefreshFortification(Entity b)
    {
        var def = BuildingDef(b);
        if (def.Fort == FortKind.None) return;
        int value = Map.FortBit | SidesOf(b.Owner);
        if (def.Fort == FortKind.Gate && b.IsComplete) value |= Map.GateBit | (b.GateOpenTicks > 0 ? Map.OpenBit : 0);
        var map = MapOf(b);
        for (int y = b.TileY; y < b.TileY + def.Size; y++)
            for (int x = b.TileX; x < b.TileX + def.Size; x++)
                if (map.InBounds(x, y) && map.GetOccupant(x, y) == b.Id) map.SetFortification(x, y, value);
    }

    /// <summary>After a load: the layer is derived, written again from every wall and gate.</summary>
    private void RebuildFortifications()
    {
        foreach (var t in _theatres) t.Map.ClearFortifications();
        foreach (var e in _entities)
            if (e.Alive && IsFortification(e)) RefreshFortification(e);
    }

    // Gates --------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Opens each finished gate that a unit of its side is about to cross (or stands in), and closes it a second after the
    /// last one, never on anyone. Runs right after SeparateUnits, whose bucket grid of units it reads.
    /// </summary>
    private void UpdateGates()
    {
        for (int i = 0; i < _entities.Count; i++)
        {
            var g = _entities[i];
            if (!g.Alive || g.Kind != EntityKind.Building || !g.IsComplete || BuildingDef(g).Fort != FortKind.Gate) continue;
            var (wanted, occupied) = GateTraffic(g);
            bool wasOpen = g.GateOpenTicks > 0;
            if (wanted) g.GateOpenTicks = GateHoldTicks;
            else if (g.GateOpenTicks > 0 && !occupied) g.GateOpenTicks--;
            if (wasOpen != g.GateOpenTicks > 0) RefreshFortification(g);
        }
    }

    /// <summary>Whether a unit of the gate's side wants through (or stands in it), and whether any unit stands in it.</summary>
    private (bool Wanted, bool Occupied) GateTraffic(Entity gate)
    {
        var theatre = TheatreOf(gate);
        var map = theatre.Map;
        bool wanted = false, occupied = false;
        int gx = gate.TileX, gy = gate.TileY;
        for (int cy = gy - GateLookAhead; cy <= gy + GateLookAhead; cy++)
            for (int cx = gx - GateLookAhead; cx <= gx + GateLookAhead; cx++)
            {
                if (!map.InBounds(cx, cy) || theatre.CellHead.Length != map.Width * map.Height) continue;
                for (int j = theatre.CellHead[cy * map.Width + cx]; j != -1; j = _cellNext[j])
                {
                    var u = _cellUnits[j]!;
                    if (!u.Alive || UnitDef(u).Flying) continue;
                    bool inside = u.Position.TileX == gx && u.Position.TileY == gy;
                    bool side = map.FortificationAllows(gx, gy, u.Owner);
                    // An enemy in the gate jams it open (it would be shut in a closed one); one of ours standing there does not.
                    occupied |= inside && !side;
                    if (side && (inside && u.PathIndex < u.Path.Count || HeadsThrough(u, gx, gy))) wanted = true;
                }
            }
        return (wanted, occupied);
    }

    private static bool HeadsThrough(Entity u, int x, int y)
    {
        int end = System.Math.Min(u.Path.Count, u.PathIndex + GateLookAhead);
        for (int k = u.PathIndex; k < end; k++)
            if (u.Path[k].X == x && u.Path[k].Y == y) return true;
        return false;
    }

    // Building walls ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The tiles of a wall line from one tile to another, joined by their sides (a diagonal becomes a staircase, with no
    /// gap a unit could slip through), at most <see cref="GameContent.MaxWallLine"/>. Read by the client for its preview.
    /// </summary>
    public static List<(int X, int Y)> WallLine(int x0, int y0, int x1, int y1)
    {
        var tiles = new List<(int, int)> { (x0, y0) };
        // In long: the ends come from the network, and |int.MinValue| overflows.
        long dx = System.Math.Abs((long)x1 - x0), dy = System.Math.Abs((long)y1 - y0);
        int sx = x1 >= x0 ? 1 : -1, sy = y1 >= y0 ? 1 : -1;
        int x = x0, y = y0;
        long ix = 0, iy = 0;
        while ((ix < dx || iy < dy) && tiles.Count < GameContent.MaxWallLine)
        {
            // Step along x while the centre of the next column stays closer to the start than the next row's.
            if (iy >= dy || ix < dx && (1 + 2 * ix) * dy < (1 + 2 * iy) * dx) { x += sx; ix++; }
            else { y += sy; iy++; }
            tiles.Add((x, y));
        }
        return tiles;
    }

    /// <summary>
    /// Lays a wall line (<see cref="CommandType.BuildLine"/>): a site on each free tile of the line, paid one by one until the
    /// stocks run out; each builder starts on its own stretch, the nearest one first, and goes on to the next site once its
    /// own stands (<see cref="NextFortSite"/>).
    /// </summary>
    private void ApplyBuildLine(Command cmd)
    {
        if (cmd.DefIndex < 0 || cmd.DefIndex >= Content.Buildings.Count) return;
        var def = Content.Buildings[cmd.DefIndex];
        if (def.Fort != FortKind.Wall || !MeetsRequirements(cmd.Player, def)) return;
        var builders = OwnUnits(cmd).FindAll(u => UnitDef(u).CanBuild && (!cmd.Queued || u.OrderQueue.Count < MaxOrderQueue));
        if (builders.Count == 0) return;
        int theatre = builders[0].Theatre;
        var map = _theatres[theatre].Map;
        if (!map.InBounds(cmd.TileX, cmd.TileY) || !map.InBounds(cmd.TargetPos.TileX, cmd.TargetPos.TileY)) return;
        var player = _players[cmd.Player];
        var sites = new List<Entity>();
        foreach (var (x, y) in WallLine(cmd.TileX, cmd.TileY, cmd.TargetPos.TileX, cmd.TargetPos.TileY))
        {
            if (!CanBuildAt(cmd.Player, theatre, def.Index, x, y)) continue;
            var cost = BuildingCost(cmd.Player, def);
            if (!player.CanAfford(cost))
            {
                _events.Add(new SimEvent(SimEventType.NotEnoughResources, 0, cmd.Player, Tick));
                break;
            }
            player.Pay(cost);
            var site = SpawnBuilding(def.Index, cmd.Player, x, y, complete: false, theatre);
            site.SitePaid = cost;
            sites.Add(site);
        }
        if (sites.Count == 0) return;
        int stretches = System.Math.Min(builders.Count, sites.Count);
        var free = new List<Entity>(builders);
        for (int k = 0; k < builders.Count; k++)
        {
            var site = sites[k % stretches * sites.Count / stretches];
            // The nearest builder left takes this stretch; the first in id order on a tie.
            Entity? best = null;
            var bestD = Fix.MaxValue;
            foreach (var u in free)
            {
                var d = FixVec2.DistanceSquared(u.Position, site.Position);
                if (d < bestD) { bestD = d; best = u; }
            }
            free.Remove(best!);
            if (TryQueue(best!, cmd.Queued, new QueuedOrder(CommandType.Interact, site.Id, site.Position))) continue;
            StartWork(best!, OrderKind.Build, site);
        }
    }

    /// <summary>The nearest own unfinished wall or gate around a finished one: where its builder goes next, null when none.</summary>
    private Entity? NextFortSite(Entity builder, Entity built)
    {
        Entity? best = null;
        var bestD = Fix.MaxValue;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.IsComplete || e.Owner != builder.Owner || e.Theatre != builder.Theatre || !IsFortification(e)) continue;
            if (System.Math.Abs(e.TileX - built.TileX) > NextFortSiteTiles || System.Math.Abs(e.TileY - built.TileY) > NextFortSiteTiles) continue;
            var d = FixVec2.DistanceSquared(builder.Position, e.Position);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    /// <summary>The own wall (finished or not) a gate of this player would replace at this tile, or null.</summary>
    private Entity? WallUnderGate(int player, int theatre, BuildingDef def, int x, int y)
    {
        if (def.Fort != FortKind.Gate || def.Size != 1 || theatre < 0 || theatre >= _theatres.Count) return null;
        var map = _theatres[theatre].Map;
        if (!map.InBounds(x, y) || Get(map.GetOccupant(x, y)) is not { } wall) return null;
        return wall.Owner == player && wall.Kind == EntityKind.Building && BuildingDef(wall).Fort == FortKind.Wall ? wall : null;
    }

    /// <summary>
    /// A gate goes up in place of a stretch of wall: the wall is pulled down at once. A finished one is lost; a site gives
    /// back the share of its price not yet worked, as a cancelled one (a gate laid on a line just drawn costs no wall).
    /// </summary>
    private void PullDownForGate(Entity wall)
    {
        if (!wall.IsComplete && wall.Owner >= 0) _players[wall.Owner].Refund(SiteRefund(wall));
        wall.SitePaid = Cost.None;
        wall.Hp = 0;
        MapOf(wall).Free(wall.TileX, wall.TileY, BuildingDef(wall).Size, wall.Id);
    }

    // Breaking through ----------------------------------------------------------------------------------------------

    private readonly List<(int Theatre, int Player, int Region, int Gx, int Gy, int Ignore, int Wall)> _breaches = new();
    private int _breachesTick = -1;

    /// <summary>
    /// The enemy wall or gate a fighter must break to reach <paramref name="goal"/>, when the walls surely shut it out (the
    /// regions say so); null when the goal is reachable, too close, or shut out by something else (water, rock). One search
    /// per tick serves all the units of a player going from one region to another (or to one tile, when the goal stands on
    /// no region): a wave costs one search, and breaks one stretch of wall together.
    /// </summary>
    private Entity? BreachTarget(Entity u, UnitDef def, FixVec2 goal, int ignore)
    {
        if (def.Flying || def.Damage <= 0 || def.CanGather) return null;
        var map = MapOf(u);
        if (!map.HasFortifications) return null;
        var reach = Fix.FromInt(BreachMinTiles);
        if (FixVec2.DistanceSquared(u.Position, goal) <= reach * reach) return null;
        var pf = TheatreOf(u).Pathfinder;
        int sx = u.Position.TileX, sy = u.Position.TileY, gx = goal.TileX, gy = goal.TileY;
        if (!pf.SurelyUnreachable(sx, sy, gx, gy, ignore, u.Owner)) return null;
        if (_breachesTick != Tick) { _breaches.Clear(); _breachesTick = Tick; }
        int region = pf.RegionOf(sx, sy, u.Owner);
        if (region != 0 && WallUnderFire(u, pf, map, region) is { } focus) return focus;
        // A unit on no region (in a gate, on a site) is keyed by its tile, so that it does not search again every tick.
        if (region == 0) region = -1 - (sy * map.Width + sx);
        // The goal's region, as one key for every goal in it; a goal standing on none is keyed by its tile.
        int beyond = ignore == 0 ? pf.RegionOf(gx, gy, u.Owner) : 0;
        var (kx, ky) = beyond != 0 ? (-beyond, -1) : (gx, gy);
        foreach (var b in _breaches)
            if (b.Theatre == u.Theatre && b.Player == u.Owner && b.Region == region && b.Gx == kx && b.Gy == ky && b.Ignore == ignore)
                return Get(b.Wall);
        int wall = 0;
        foreach (var (x, y) in pf.FindPath(sx, sy, gx, gy, ignore, u.Owner, breach: true))
            if (map.IsHostileFortification(x, y, u.Owner) && map.GetOccupant(x, y) != ignore) { wall = map.GetOccupant(x, y); break; }
        _breaches.Add((u.Theatre, u.Owner, region, kx, ky, ignore, wall));
        return Get(wall);
    }

    /// <summary>Tiles around a unit where it looks for a wall its side already breaks.</summary>
    private const int BreachFocusTiles = 8;

    /// <summary>
    /// The weakest enemy wall or gate that the unit's side nearby already attacks, on the edge of the unit's region: a
    /// wave arriving in a trickle breaks one stretch together instead of scratching many. Null when none.
    /// </summary>
    private Entity? WallUnderFire(Entity u, Pathfinder pf, Map map, int region)
    {
        Entity? best = null;
        var theatre = TheatreOf(u);
        if (theatre.CellHead.Length != map.Width * map.Height) return null;
        int ux = u.Position.TileX, uy = u.Position.TileY;
        for (int cy = uy - BreachFocusTiles; cy <= uy + BreachFocusTiles; cy++)
            for (int cx = ux - BreachFocusTiles; cx <= ux + BreachFocusTiles; cx++)
            {
                if (!map.InBounds(cx, cy)) continue;
                for (int j = theatre.CellHead[cy * map.Width + cx]; j != -1; j = _cellNext[j])
                {
                    var e = _cellUnits[j]!;
                    if (!e.Alive || e == u || e.Owner != u.Owner || e.Order != OrderKind.Attack) continue;
                    if (Get(e.TargetId) is not { } wall || !IsFortification(wall) || !map.IsHostileFortification(wall.TileX, wall.TileY, u.Owner)) continue;
                    // Weakest first, then lowest id: the same wall whatever the order of the cells.
                    if (best != null && (wall.Hp > best.Hp || wall.Hp == best.Hp && wall.Id >= best.Id) || !Borders(pf, wall, region, u.Owner)) continue;
                    best = wall;
                }
            }
        return best;
    }

    private static bool Borders(Pathfinder pf, Entity wall, int region, int player)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (pf.RegionOf(wall.TileX + dx, wall.TileY + dy, player) == region) return true;
        return false;
    }

    /// <summary>Share of a shot a wall or gate takes, in percent: <see cref="GameContent.FortificationSmallArmsPercent"/> unless the weapon breaks buildings.</summary>
    private int FortificationDamagePercent(DamageBonus[] bonuses, Entity target)
    {
        if (target.Kind != EntityKind.Building || BuildingDef(target).Fort == FortKind.None) return 100;
        foreach (var b in bonuses)
            if (b.Against == ArmorClass.Building && b.Percent > 0) return 100;
        return GameContent.FortificationSmallArmsPercent;
    }
}
