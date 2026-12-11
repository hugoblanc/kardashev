using Godot;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// Height of the drawn ground under a point of the Earth, from the map's elevation (docs/design/rapport-biomes.md): what the terrain
/// mesh is built on, where entities stand and where a click lands. Zero everywhere on a flat map, as before the relief.
/// </summary>
public static class GroundHeight
{
    /// <summary>
    /// Metres per elevation unit: a climbable slope (6 a tile) rises 60 cm a tile, a mesa stands 4 m over the sand and the
    /// highest crests near 10 m, so that the relief reads from the camera's height.
    /// </summary>
    public const float MetresPerUnit = 0.1f;
    /// <summary>Bed of a ford, under the water surface (<see cref="TerrainBuilder.WaterLevel"/>): waders stand in it.</summary>
    public const float FordBed = -0.25f;
    /// <summary>Top of the ice on a frozen lake.</summary>
    public const float IceTop = TerrainBuilder.WaterLevel + 0.03f;

    /// <summary>The map whose ground the camera looks at (the theatre shown), for clicks; null on a flat or space map.</summary>
    public static Map? Shown { get; set; }

    public static bool Flat(Map map) => !map.HasRelief && !map.HasFeatures;

    /// <summary>Height of a tile's centre.</summary>
    public static float Tile(Map map, int x, int y)
    {
        x = Mathf.Clamp(x, 0, map.Width - 1);
        y = Mathf.Clamp(y, 0, map.Height - 1);
        if (map.HasFeatures)
        {
            if (map.Has(x, y, TileFeature.Ice)) return IceTop;
            if (map.Has(x, y, TileFeature.Ford)) return FordBed;
        }
        return map.HasRelief && map.GetTerrain(x, y) != Terrain.Water ? map.Elevation(x, y) * MetresPerUnit : 0f;
    }

    /// <summary>Height at a world point (x, z): tile centres interpolated, so a unit climbs smoothly.</summary>
    public static float At(Map map, float x, float z)
    {
        if (Flat(map)) return 0f;
        float fx = x - 0.5f, fz = z - 0.5f;
        int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
        float u = fx - x0, v = fz - z0;
        float top = Mathf.Lerp(Tile(map, x0, z0), Tile(map, x0 + 1, z0), u);
        float bottom = Mathf.Lerp(Tile(map, x0, z0 + 1), Tile(map, x0 + 1, z0 + 1), u);
        return Mathf.Lerp(top, bottom, v);
    }

    /// <summary>Where a camera ray meets the ground of <see cref="Shown"/> (the plane y = 0 without one).</summary>
    public static Vector3? Hit(Vector3 from, Vector3 dir)
    {
        if (Mathf.Abs(dir.Y) < 1e-4f) return null;
        float h = 0f;
        Vector3 p = default;
        // The camera looks down steeply and slopes are gentle: a few fixed-point steps settle within a centimetre.
        for (int i = 0; i < (Shown == null || Flat(Shown) ? 1 : 8); i++)
        {
            float t = (h - from.Y) / dir.Y;
            if (t < 0) return null;
            p = from + dir * t;
            if (Shown == null) break;
            h = At(Shown, p.X, p.Z);
        }
        return p;
    }
}
