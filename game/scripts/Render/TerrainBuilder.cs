using Godot;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>Faceted low-poly terrain from the simulation map: flat grass, sunken lakes, raised rocky ridges.</summary>
public static class TerrainBuilder
{
    public const float WaterLevel = -0.16f;

    public static Node3D Build(Map map)
    {
        var root = new Node3D { Name = "Terrain" };
        var noise = new FastNoiseLite { Seed = map.Width * 31 + 7, Frequency = 0.08f };
        var heights = Heights(map, noise);

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var a = V(heights, map, x, y);
                var b = V(heights, map, x + 1, y);
                var c = V(heights, map, x + 1, y + 1);
                var d = V(heights, map, x, y + 1);
                var baseColor = TileColor(map, noise, x, y);
                // Alternate the diagonal so ridges do not all lean the same way.
                if ((x + y) % 2 == 0) { Tri(st, a, b, c, baseColor, map, x, y); Tri(st, a, c, d, baseColor, map, x, y); }
                else { Tri(st, a, b, d, baseColor, map, x, y); Tri(st, b, c, d, baseColor, map, x, y); }
            }
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        st.SetMaterial(mat);
        var ground = new MeshInstance3D { Name = "Ground", Mesh = st.Commit() };
        root.AddChild(ground);

        var water = new MeshInstance3D
        {
            Name = "Water",
            Mesh = new PlaneMesh { Size = new Vector2(map.Width, map.Height) },
            Position = new Vector3(map.Width / 2f, WaterLevel, map.Height / 2f),
            MaterialOverride = WaterMaterial(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (OS.GetEnvironment("KD_NOWATER") != "1") root.AddChild(water);

        var outside = new MeshInstance3D
        {
            Name = "Outside",
            Mesh = new PlaneMesh { Size = new Vector2(map.Width * 6, map.Height * 6) },
            Position = new Vector3(map.Width / 2f, -0.7f, map.Height / 2f),
            MaterialOverride = Palette.Mat(new Color(0.05f, 0.06f, 0.07f)),
        };
        root.AddChild(outside);
        return root;
    }

    private static ShaderMaterial WaterMaterial()
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_disabled;
uniform vec3 deep : source_color = vec3(0.07, 0.27, 0.40);
uniform vec3 shallow : source_color = vec3(0.16, 0.48, 0.58);
void fragment() {
    vec3 w = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float t = TIME * 0.6;
    float waves = sin(w.x * 2.1 + t) * 0.5 + sin(w.z * 1.7 - t * 1.3) * 0.5;
    ALBEDO = mix(deep, shallow, 0.35 + 0.15 * waves);
    NORMAL = normalize((VIEW_MATRIX * vec4(0.06 * cos(w.x * 2.1 + t), 1.0, 0.06 * cos(w.z * 1.7 - t * 1.3), 0.0)).xyz);
    ROUGHNESS = 0.08;
    METALLIC = 0.1;
    SPECULAR = 0.6;
    ALPHA = 0.86;
}",
        };
        return new ShaderMaterial { Shader = shader };
    }

    private static float[] Heights(Map map, FastNoiseLite noise)
    {
        int w = map.Width + 1, h = map.Height + 1;
        var heights = new float[w * h];
        for (int vy = 0; vy < h; vy++)
            for (int vx = 0; vx < w; vx++)
            {
                int rock = 0, water = 0, total = 0;
                for (int dy = -1; dy <= 0; dy++)
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        int tx = vx + dx, ty = vy + dy;
                        if (!map.InBounds(tx, ty)) continue;
                        total++;
                        var t = map.GetTerrain(tx, ty);
                        if (t == Terrain.Rock) rock++;
                        else if (t == Terrain.Water) water++;
                    }
                float n = noise.GetNoise2D(vx, vy);
                float height;
                if (total > 0 && rock == total) height = 0.85f + (n + 1f) * 0.45f;
                else if (total > 0 && water == total) height = -0.55f;
                else if (water > 0) height = -0.08f;
                else if (rock > 0) height = 0.12f;
                else height = n * 0.05f;
                heights[vy * w + vx] = height;
            }
        return heights;
    }

    private static Vector3 V(float[] heights, Map map, int x, int y) => new(x, heights[y * (map.Width + 1) + x], y);

    private static Color TileColor(Map map, FastNoiseLite noise, int x, int y)
    {
        float n = (noise.GetNoise2D(x * 0.6f + 100, y * 0.6f) + 1f) * 0.5f;
        float fine = (noise.GetNoise2D(x * 9f, y * 9f) + 1f) * 0.5f;
        switch (map.GetTerrain(x, y))
        {
            case Terrain.Rock:
                return new Color(0.46f, 0.44f, 0.42f).Lerp(new Color(0.56f, 0.53f, 0.49f), n);
            case Terrain.Water:
                return new Color(0.42f, 0.40f, 0.30f);
            default:
                if (NearWater(map, x, y)) return new Color(0.72f, 0.66f, 0.48f).Lerp(new Color(0.62f, 0.6f, 0.42f), fine);
                var grass = new Color(0.30f, 0.47f, 0.21f).Lerp(new Color(0.44f, 0.56f, 0.26f), n);
                return grass.Lerp(new Color(0.36f, 0.50f, 0.23f), fine * 0.12f);
        }
    }

    private static bool NearWater(Map map, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (map.InBounds(x + dx, y + dy) && map.GetTerrain(x + dx, y + dy) == Terrain.Water) return true;
        return false;
    }

    private static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color color, Map map, int x, int y)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Y < 0) { (b, c) = (c, b); normal = -normal; }
        // Steep faces are cliffs: darker and greyer than the flat tops.
        float steep = 1f - normal.Y;
        var col = color;
        if (steep > 0.15f) col = color.Lerp(new Color(0.38f, 0.36f, 0.34f), Mathf.Clamp(steep * 1.6f, 0f, 0.85f));
        // Godot treats clockwise triangles (seen from the front) as front faces.
        foreach (var v in new[] { a, b, c })
        {
            st.SetNormal(normal);
            st.SetColor(col);
            st.AddVertex(v);
        }
    }

    /// <summary>One pixel per tile, for the minimap.</summary>
    public static Image MinimapImage(Map map)
    {
        var img = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.Rgba8);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var c = map.GetTerrain(x, y) switch
                {
                    Terrain.Water => new Color(0.12f, 0.36f, 0.52f),
                    Terrain.Rock => new Color(0.45f, 0.43f, 0.4f),
                    _ => new Color(0.28f, 0.44f, 0.2f),
                };
                img.SetPixel(x, y, c);
            }
        return img;
    }
}
