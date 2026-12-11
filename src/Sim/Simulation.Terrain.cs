using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// The Earth's relief, fords, seasons and sandstorms (rapport-biomes.md). Every rule reads the map or the tick, both
/// the same on every machine, and nothing here happens on a flat map without features: those matches play as before.
/// </summary>
public sealed partial class Simulation
{
    // Relief ---------------------------------------------------------------------------------------------------

    /// <summary>Tile an entity stands on: the centre of its footprint for a building.</summary>
    private (int X, int Y) TileOf(Entity e)
    {
        if (e.Kind == EntityKind.Building) { int half = BuildingDef(e).Size / 2; return (e.TileX + half, e.TileY + half); }
        return e.Kind == EntityKind.Unit ? (e.Position.TileX, e.Position.TileY) : (e.TileX, e.TileY);
    }

    private bool Flies(Entity e) => e.Kind == EntityKind.Unit && UnitDef(e).Flying;

    /// <summary>Elevation of the ground under an entity, in <see cref="Relief"/> units (0 on a flat map).</summary>
    public int ElevationOf(Entity e)
    {
        var map = MapOf(e);
        if (!map.HasRelief) return 0;
        var (x, y) = TileOf(e);
        return map.Elevation(x, y);
    }

    /// <summary>Steps of <see cref="GameContent.HighGroundStep"/> the attacker stands above its target (negative below); 0 when either flies.</summary>
    private int StepsAbove(Entity attacker, Entity target)
    {
        if (!MapOf(attacker).HasRelief || Flies(attacker) || Flies(target)) return 0;
        int diff = ElevationOf(attacker) - ElevationOf(target);
        return diff / Content.HighGroundStep;
    }

    /// <summary>Damage bonus of the ground, in percent: from above or below, and from a ford.</summary>
    private int TerrainDamagePercent(Entity attacker, Entity target)
    {
        int steps = StepsAbove(attacker, target);
        int percent = steps > 0 ? Content.HighGroundDamagePercent : steps < 0 ? -Content.HighGroundDamagePercent : 0;
        var map = MapOf(attacker);
        if (map.HasFeatures && attacker.Kind == EntityKind.Unit && !Flies(attacker) && map.Has(attacker.Position.TileX, attacker.Position.TileY, TileFeature.Ford))
            percent -= Content.FordDamagePercent;
        return percent;
    }

    /// <summary>
    /// A unit's range against this target where both stand: one tile more for a ranged shooter well above it, and no more
    /// than <see cref="GameContent.StormSightTiles"/> when either is inside a sandstorm.
    /// </summary>
    internal Fix ReachOf(Entity attacker, Fix range, Entity target)
    {
        if (range >= Fix.FromInt(2) && StepsAbove(attacker, target) >= Content.HighGroundRangeSteps) range += Fix.One;
        if (StormsOn(attacker.Theatre) && (InStorm(attacker.Theatre, attacker.Position) || InStorm(target.Theatre, target.Position)))
            range = Fix.Min(range, Fix.FromInt(Content.StormSightTiles));
        return range;
    }

    /// <summary>
    /// Whether <paramref name="from"/> can pick <paramref name="target"/> out: no ridge between them (a flyer sees over
    /// them), and no sandstorm around either unless they are close.
    /// </summary>
    internal bool CanSpot(Entity from, Entity target)
    {
        var map = MapOf(from);
        if (map.HasRelief && !Flies(from) && !Flies(target))
        {
            var (fx, fy) = TileOf(from);
            var (tx, ty) = TileOf(target);
            if (!map.LineOfSight(fx, fy, tx, ty)) return false;
        }
        if (StormsOn(from.Theatre) && (InStorm(from.Theatre, from.Position) || InStorm(target.Theatre, target.Position)))
        {
            var sight = Fix.FromInt(Content.StormSightTiles);
            if (DistanceToEdgeSquared(from.Position, target) > sight * sight) return false;
        }
        return true;
    }

    /// <summary>
    /// Whether <paramref name="viewer"/>, within its sight, sees tile (x, y) of its map: the rules of <see cref="CanSpot"/>
    /// for a tile, so that the fog of war hides what a unit could not pick out. Always true on a flat map without storms.
    /// </summary>
    public bool SeesTile(Entity viewer, int x, int y)
    {
        var map = MapOf(viewer);
        var (vx, vy) = TileOf(viewer);
        if (map.HasRelief && !Flies(viewer) && !map.LineOfSight(vx, vy, x, y)) return false;
        if (!StormsOn(viewer.Theatre)) return true;
        int dx = x - vx, dy = y - vy, sight = Content.StormSightTiles;
        return dx * dx + dy * dy <= sight * sight || !InStorm(viewer.Theatre, FixVec2.TileCenter(x, y));
    }

    /// <summary>Whether a sight can be hidden on this map, so that the fog must ask <see cref="SeesTile"/>.</summary>
    public bool SightIsBlocked(int theatre) => _theatres[theatre].Map.HasRelief || StormsOn(theatre);

    /// <summary>Sight of an entity where it stands, in tiles: the storm's when inside one.</summary>
    public int SightTilesOf(Entity e)
    {
        int sight = e.Kind == EntityKind.Unit ? UnitDef(e).SightTiles : e.Kind == EntityKind.Building ? BuildingDef(e).SightTiles + BuildingDef(e).Size / 2 : 0;
        return StormsOn(e.Theatre) && InStorm(e.Theatre, e.Position) ? System.Math.Min(sight, Content.StormSightTiles) : sight;
    }

    /// <summary>Percent of its speed a ground unit keeps on the tile it stands on: ford, ice, sandstorm.</summary>
    private int GroundSpeedPercent(Entity u, UnitDef def)
    {
        if (def.Flying || u.Theatre != Ground) return 100;
        var map = MapOf(u);
        int percent = 100;
        if (map.HasFeatures)
        {
            var f = map.FeatureAt(u.Position.TileX, u.Position.TileY);
            if ((f & TileFeature.Ford) != 0) percent = Content.FordSpeedPercent;
            else if ((f & TileFeature.Ice) != 0) percent = Content.IceSpeedPercent;
        }
        if (StormsOn(u.Theatre) && InStorm(u.Theatre, u.Position)) percent = percent * Content.StormSpeedPercent / 100;
        return percent;
    }

    /// <summary>Percent of its speed a ground unit keeps on the way to the next tile: the climb (TerrainCosts).</summary>
    private int ClimbPercent(Entity u, UnitDef def, FixVec2 to)
    {
        if (def.Flying) return 100;
        var map = MapOf(u);
        if (!map.HasRelief) return 100;
        int climb = map.Elevation(to.TileX, to.TileY) - map.Elevation(u.Position.TileX, u.Position.TileY);
        return TerrainCosts.ClimbPercent(climb, Content.UphillSlowPercentPerUnit);
    }

    // Sandstorms (desert) ----------------------------------------------------------------------------------------

    /// <summary>Whether this map has sandstorms: the desert's Earth.</summary>
    public bool StormsOn(int theatre) => theatre == Ground && Setup.MapType == MapType.Desert;

    private int _stormsTick = -1;
    private readonly List<FixVec2> _storms = new();

    /// <summary>
    /// Centres of the sandstorms now. They turn around the map centre, at half the way out to the bases, evenly spaced
    /// and in step: every seat sees them pass the same way, and none ever reaches a start zone.
    /// </summary>
    public IReadOnlyList<FixVec2> Storms
    {
        get
        {
            if (_stormsTick == Tick) return _storms;
            _stormsTick = Tick;
            _storms.Clear();
            if (!StormsOn(Ground)) return _storms;
            int count = _players.Count >= 4 ? _players.Count / 2 : 2;
            var centre = Fix.Ratio(Setup.MapSize, 2);
            var orbit = (centre - Fix.FromInt(MapGenerator.StartInset)) / 2;
            long turn = 360_000L * (Tick % Content.StormTurnTicks) / Content.StormTurnTicks;
            for (int k = 0; k < count; k++)
            {
                long angle = turn + 360_000L * k / count;
                _storms.Add(new FixVec2(centre + orbit * FixTrig.Cos(angle), centre + orbit * FixTrig.Sin(angle)));
            }
            return _storms;
        }
    }

    public bool InStorm(int theatre, FixVec2 p)
    {
        if (!StormsOn(theatre)) return false;
        var r = Fix.FromInt(Content.StormRadius);
        foreach (var c in Storms)
            if (FixVec2.DistanceSquared(c, p) <= r * r) return true;
        return false;
    }

    // Seasons (tundra and mixed maps) ------------------------------------------------------------------------------

    /// <summary>Whether this match has seasons: an Earth with water that freezes.</summary>
    public bool HasSeasons => Setup.MapType is MapType.Tundra or MapType.Pangaea;

    /// <summary>Winter now: from <see cref="GameContent.WinterTicks"/> before the end of each year to its end.</summary>
    public bool IsWinter => HasSeasons && Tick % Content.YearTicks >= Content.YearTicks - Content.WinterTicks;

    /// <summary>Ticks until the season changes.</summary>
    public int TicksToNextSeason
    {
        get
        {
            int phase = Tick % Content.YearTicks, winterAt = Content.YearTicks - Content.WinterTicks;
            return phase < winterAt ? winterAt - phase : Content.YearTicks - phase;
        }
    }

    /// <summary>Freezes the lakes at the start of winter, unless the warming has passed the threshold; thaws them at its end.</summary>
    private void UpdateSeasons()
    {
        if (!HasSeasons) return;
        int phase = Tick % Content.YearTicks, winterAt = Content.YearTicks - Content.WinterTicks;
        var map = _theatres[Ground].Map;
        if (phase == winterAt)
        {
            bool freezes = ClimateNanoDeg < Content.NoFreezeAboveNanoDeg;
            if (freezes) SetFrozen(map, true);
            _events.Add(new SimEvent(SimEventType.SeasonChanged, 0, freezes ? 1 : 2, Tick, 0, Ground));
        }
        else if (phase == Content.YearTicks - Content.ThawWarningTicks && Frozen(map))
            _events.Add(new SimEvent(SimEventType.ThawComing, 0, Content.ThawWarningTicks, Tick, 0, Ground));
        else if (phase == 0 && Tick > 0 && Frozen(map))
        {
            SetFrozen(map, false);
            DrownStranded(map);
            _events.Add(new SimEvent(SimEventType.SeasonChanged, 0, 0, Tick, 0, Ground));
        }
    }

    private static bool Frozen(Map map)
    {
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (map.Has(x, y, TileFeature.Ice)) return true;
        return false;
    }

    private static void SetFrozen(Map map, bool frozen)
    {
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (!map.Has(x, y, TileFeature.Freezes)) continue;
                map.SetTerrain(x, y, frozen ? Terrain.Grass : Terrain.Water);
                map.SetFeature(x, y, frozen ? TileFeature.Freezes | TileFeature.Ice : TileFeature.Freezes);
            }
    }

    /// <summary>
    /// After a thaw, a ground unit on open water swims to the nearest shore within <see cref="UnstickRings"/> tiles (as
    /// SeparateUnits would) or drowns: the thaw was announced <see cref="GameContent.ThawWarningTicks"/> before.
    /// </summary>
    private void DrownStranded(Map map)
    {
        foreach (var u in _entities)
        {
            if (!u.Alive || u.Kind != EntityKind.Unit || u.Theatre != Ground || UnitDef(u).Flying) continue;
            if (map.IsWalkable(u.Position.TileX, u.Position.TileY) || map.GetTerrain(u.Position.TileX, u.Position.TileY) != Terrain.Water) continue;
            if (Unstick(u)) continue;
            u.Hp = 0;
            Emit(SimEventType.EntityDied, u, u.Owner);
            if (u.Owner >= 0) _players[u.Owner].UnitsLost++;
        }
    }
}
