using System;
using Godot;

namespace Kardashev.Client.Prototypes.Space;

/// <summary>
/// A hand-drawn, coarse map of the Earth (5° cells), enough for continents to be recognisable on a low-poly
/// globe without any downloaded asset. Directions use +Y for the north pole and longitude 0 on +X,
/// longitude 90° east on -Z (Godot's forward), so <see cref="Direction"/> and <see cref="LatLon"/> are inverses.
/// </summary>
public static class EarthMap
{
    // Land intervals per 5° latitude band, from 90°N (row 0) to 90°S (row 35); column c covers longitudes
    // -180 + 5c to -175 + 5c.
    private static readonly string[] Rows =
    [
        "",
        "18-31,45-46",
        "12-32,39-40,55-57,64",
        "4-7,11-21,24-31,41,46-47,49-50,53-71",
        "2-23,25-31,38-71",
        "3-16,20-23,27-29,32-33,37-39,41-71",
        "5-16,19-23,35,37-39,41-63,67-68",
        "9-18,20-24,34-63,67",
        "11-25,35-64",
        "11-22,34-41,44,47-61,63-64",
        "11-21,34-35,38,40-61,63-64",
        "12-19,34-38,40-60,62-63",
        "13-16,19,33-42,44-45,48-60",
        "14-16,18-20,33-42,44-47,49-59",
        "15-18,21,33-43,44-46,50-53,56-58,60",
        "17-19,33-46,51-52,56-57,60",
        "19-24,34-45,51-52,56,60",
        "20-26,37-45,55-59,60",
        "20-28,38-44,56-59,60,62-65",
        "21-29,38-44,57-60,64-65",
        "21-28,38-44,45,61-64",
        "22-28,38-43,45,60-65",
        "22-27,38-43,45,58-66",
        "22-26,39-42,59-66",
        "22-25,39-41,59,63-66",
        "22-24,64-65,70-71",
        "22-23,65,69-70",
        "22-23,69",
        "22-23",
        "",
        "23-24",
        "0-15,20-29,34-71",
        "0-71",
        "0-71",
        "0-71",
        "0-71",
    ];

    private static readonly bool[,] Land = Parse();
    private static readonly FastNoiseLite Coast = new() { Seed = 7, Frequency = 2.2f, FractalOctaves = 3 };
    private static readonly FastNoiseLite Tone = new() { Seed = 11, Frequency = 5f, FractalOctaves = 2 };

    private static bool[,] Parse()
    {
        var land = new bool[36, 72];
        for (int r = 0; r < Rows.Length; r++)
            foreach (var part in Rows[r].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var ab = part.Split('-');
                int a = int.Parse(ab[0]), b = ab.Length > 1 ? int.Parse(ab[1]) : a;
                for (int c = a; c <= b; c++) land[r, c] = true;
            }
        return land;
    }

    public static Vector3 Direction(float latDeg, float lonDeg)
    {
        float lat = Mathf.DegToRad(latDeg), lon = Mathf.DegToRad(lonDeg);
        return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), -Mathf.Cos(lat) * Mathf.Sin(lon));
    }

    public static (float Lat, float Lon) LatLon(Vector3 d)
    {
        d = d.Normalized();
        return (Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(d.Y, -1f, 1f))), Mathf.RadToDeg(Mathf.Atan2(-d.Z, d.X)));
    }

    /// <summary>Land or sea, with a noisy coastline so the 5° grid does not show.</summary>
    public static bool IsLand(Vector3 d)
    {
        var (lat, lon) = LatLon(d);
        float jitter = 3.2f;
        lat += Coast.GetNoise3D(d.X, d.Y, d.Z) * jitter;
        lon += Coast.GetNoise3D(d.X + 40, d.Y, d.Z) * jitter / Mathf.Max(0.3f, Mathf.Cos(Mathf.DegToRad(lat)));
        int row = Math.Clamp((int)((90f - lat) / 5f), 0, 35);
        int col = ((int)Mathf.Floor((lon + 180f) / 5f) % 72 + 72) % 72;
        return Land[row, col];
    }

    /// <summary>Relief added to a vertex, relative to the radius: flat seas, low plains, three mountain chains.</summary>
    public static float Height(Vector3 d, float scale = 1f)
    {
        if (!IsLand(d)) return 0f;
        var (lat, lon) = LatLon(d);
        float h = 0.006f + Mathf.Max(0f, Tone.GetNoise3D(d.X * 2, d.Y * 2, d.Z * 2)) * 0.008f;
        if (Mountain(lat, lon)) h += 0.012f;
        return h * scale;
    }

    private static bool Mountain(float lat, float lon) =>
        (lat > 27 && lat < 37 && lon > 72 && lon < 97)          // Himalaya, Tibet
        || (lat > -50 && lat < 8 && lon > -76 && lon < -66)      // Andes
        || (lat > 35 && lat < 58 && lon > -122 && lon < -106)    // Rockies
        || (lat > 44 && lat < 48 && lon > 6 && lon < 15);        // Alps

    private static bool Desert(float lat, float lon) =>
        (lat > 15 && lat < 32 && lon > -17 && lon < 35)
        || (lat > 13 && lat < 33 && lon > 35 && lon < 62)
        || (lat > 25 && lat < 40 && lon > 50 && lon < 70)
        || (lat > 37 && lat < 47 && lon > 75 && lon < 112)
        || (lat > -32 && lat < -18 && lon > 117 && lon < 143)
        || (lat > 25 && lat < 37 && lon > -117 && lon < -103)
        || (lat > -28 && lat < -16 && lon > 12 && lon < 26);

    /// <summary>Colour of a face: oceans in the game's water tones, biomes by latitude, ice at the poles.</summary>
    public static Color FaceColor(Vector3 d)
    {
        var (lat, lon) = LatLon(d);
        float n = Tone.GetNoise3D(d.X * 3, d.Y * 3, d.Z * 3);
        if (!IsLand(d))
        {
            if (Mathf.Abs(lat) > 74) return new Color(0.82f, 0.87f, 0.9f);
            var deep = new Color(0.07f, 0.20f, 0.30f);
            var shallow = new Color(0.12f, 0.33f, 0.40f);
            return deep.Lerp(shallow, Mathf.Clamp(0.5f + n * 0.8f, 0f, 1f));
        }
        bool greenland = lat > 60 && lon > -60 && lon < -18;
        if (Mathf.Abs(lat) > 66 || greenland || lat < -60) return new Color(0.88f, 0.92f, 0.95f).Darkened(Mathf.Abs(n) * 0.08f);
        if (Mountain(lat, lon) && n > -0.1f) return new Color(0.47f, 0.45f, 0.41f).Lerp(new Color(0.85f, 0.88f, 0.9f), Mathf.Clamp(n * 2f, 0f, 1f));
        if (Desert(lat, lon)) return new Color(0.78f, 0.67f, 0.45f).Lerp(new Color(0.67f, 0.55f, 0.36f), Mathf.Clamp(0.5f + n, 0f, 1f));
        if (lat > 56) return new Color(0.13f, 0.30f, 0.20f).Lerp(new Color(0.38f, 0.42f, 0.33f), Mathf.Clamp((lat - 56) / 12f + n * 0.4f, 0f, 1f));
        if (Mathf.Abs(lat) < 12) return new Color(0.10f, 0.33f, 0.14f).Lerp(new Color(0.16f, 0.40f, 0.17f), Mathf.Clamp(0.5f + n, 0f, 1f));
        return new Color(0.27f, 0.46f, 0.20f).Lerp(new Color(0.52f, 0.56f, 0.28f), Mathf.Clamp(0.5f + n * 1.2f, 0f, 1f));
    }

    /// <summary>The player's region (centre of the United States) and the opponent's (central China).</summary>
    public static readonly Vector2 PlayerRegion = new(39f, -97f), FoeRegion = new(33f, 106f);
}
