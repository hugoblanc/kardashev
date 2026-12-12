using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// Camouflage near the trees, a generic rule the civilisations ask for (brazil.md, section 3): a unit with
/// <see cref="UnitDef.CamouflageForestTiles"/> that stands still close to a tree, and has not fired lately, is seen by an
/// enemy only when one of that enemy's (or its allies') units or buildings stands within
/// <see cref="UnitDef.CamouflageSpotTiles"/> of it. The rule lives in the simulation, so that no one targets what he cannot
/// see (<see cref="CanSpot"/>), the bots read it through their fog (Intel) and the client's fog never shows it.
/// Worked out once after each step into <see cref="Entity.HiddenFrom"/>, which the next step and the client read.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Whether this entity is hidden from <paramref name="player"/> by its camouflage right now.</summary>
    public bool HiddenFrom(int player, Entity e) => player >= 0 && (e.HiddenFrom >> player & 1) != 0;

    /// <summary>
    /// Whether this unit stands where its camouflage works (close to a tree, still), whoever looks: the player's own view
    /// of his hidden units, and the bots that post them.
    /// </summary>
    public bool InCover(Entity u)
    {
        if (u.Kind != EntityKind.Unit || !u.Alive) return false;
        var def = UnitDef(u);
        // Still means idle: a unit on any order may walk even without a path (a short step, a flying unit).
        return def.CamouflageForestTiles > 0 && !def.Flying && u.Order == OrderKind.Idle && u.Path.Count == 0
            && Tick - u.LastAttackTick > def.CamouflageRevealTicks && NearTree(u.Theatre, u.Position.TileX, u.Position.TileY, def.CamouflageForestTiles);
    }

    /// <summary>A standing tree within <paramref name="tiles"/> of tile (x, y), by the trees' tiles on the map's grid.</summary>
    public bool NearTree(int theatre, int x, int y, int tiles)
    {
        var map = _theatres[theatre].Map;
        int r2 = tiles * tiles + tiles;
        for (int dy = -tiles; dy <= tiles; dy++)
            for (int dx = -tiles; dx <= tiles; dx++)
            {
                if (dx * dx + dy * dy > r2 || !map.InBounds(x + dx, y + dy)) continue;
                if (Get(map.GetOccupant(x + dx, y + dy)) is { Kind: EntityKind.ResourceNode } node && NodeDef(node).Kind == NodeKind.Forest) return true;
            }
        return false;
    }

    /// <summary>
    /// A walkable tile within <paramref name="search"/> tiles of <paramref name="near"/> where a unit with this camouflage
    /// is in cover, the nearest one, or null: where a bot posts its camouflaged units.
    /// </summary>
    public FixVec2? CoverNear(int theatre, FixVec2 near, int search, int forestTiles)
    {
        var map = _theatres[theatre].Map;
        int cx = near.TileX, cy = near.TileY, best = int.MaxValue;
        FixVec2? found = null;
        for (int dy = -search; dy <= search; dy++)
            for (int dx = -search; dx <= search; dx++)
            {
                int d = dx * dx + dy * dy, x = cx + dx, y = cy + dy;
                if (d >= best || !map.InBounds(x, y) || !map.IsWalkable(x, y) || !NearTree(theatre, x, y, forestTiles)) continue;
                best = d;
                found = FixVec2.TileCenter(x, y);
            }
        return found;
    }

    /// <summary>
    /// Sets <see cref="Entity.HiddenFrom"/> for every unit: the enemies that have no unit nor building within its spotting
    /// distance while it is in cover. Only units that can hide are looked at; for each one, the entities of its map once.
    /// </summary>
    private void UpdateCamouflage()
    {
        if (!Content.HasCamouflage) return;
        foreach (var u in _entities)
        {
            if (u.Kind != EntityKind.Unit) continue;
            u.HiddenFrom = 0;
            if (u.Owner < 0 || UnitDef(u).CamouflageForestTiles <= 0 || !InCover(u)) continue;
            int hidden = 0;
            for (int p = 0; p < _players.Count; p++)
                if (AreEnemies(u.Owner, p)) hidden |= 1 << p;
            var spot = Fix.FromInt(UnitDef(u).CamouflageSpotTiles);
            var spot2 = spot * spot;
            foreach (var e in _entities)
            {
                if (hidden == 0) break;
                if (!e.Alive || e.Owner < 0 || e.Theatre != u.Theatre || e.Kind == EntityKind.ResourceNode || (hidden >> e.Owner & 1) == 0) continue;
                if (DistanceToEdgeSquared(u.Position, e) > spot2) continue;
                // Whoever stands this close sees it, and so does every ally of his (shared sight).
                for (int p = 0; p < _players.Count; p++)
                    if (!AreEnemies(e.Owner, p)) hidden &= ~(1 << p);
            }
            u.HiddenFrom = hidden;
        }
    }
}
