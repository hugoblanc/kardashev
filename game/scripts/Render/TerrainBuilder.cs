using Godot;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// Faceted low-poly terrain from the simulation map: gently rolling grass with smooth colour
/// gradients, lakes with sandy shores, and rock tiles covered with boulders (a multimesh, so a
/// whole ridge costs a few draw calls).
/// </summary>
public static class TerrainBuilder
{
    public const float WaterLevel = -0.16f;
    private const float LakeBed = -0.55f;

    /// <param name="fog">Fog-of-war texture (one texel per tile): boulders on never-explored tiles are not drawn,
    /// so tall rocks cannot stick out of the black.</param>
    public static Node3D Build(Map map, Texture2D fog)
    {
        var root = new Node3D { Name = "Terrain" };
        var noise = new FastNoiseLite { Seed = map.Width * 31 + 7, Frequency = 0.05f };
        int vw = map.Width + 1;
        var heights = new float[vw * (map.Height + 1)];
        var colors = new Color[heights.Length];
        for (int vy = 0; vy <= map.Height; vy++)
            for (int vx = 0; vx <= map.Width; vx++)
            {
                var (h, c) = VertexInfo(map, noise, vx, vy);
                heights[vy * vw + vx] = h;
                colors[vy * vw + vx] = c;
            }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                int ia = y * vw + x, ib = ia + 1, id = ia + vw, ic = id + 1;
                var a = new Vector3(x, heights[ia], y);
                var b = new Vector3(x + 1, heights[ib], y);
                var c = new Vector3(x + 1, heights[ic], y + 1);
                var d = new Vector3(x, heights[id], y + 1);
                // Alternate the diagonal so slopes do not all lean the same way.
                if ((x + y) % 2 == 0)
                {
                    Tri(st, a, b, c, colors[ia], colors[ib], colors[ic]);
                    Tri(st, a, c, d, colors[ia], colors[ic], colors[id]);
                }
                else
                {
                    Tri(st, a, b, d, colors[ia], colors[ib], colors[id]);
                    Tri(st, b, c, d, colors[ib], colors[ic], colors[id]);
                }
            }
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f };
        st.SetMaterial(mat);
        root.AddChild(new MeshInstance3D { Name = "Ground", Mesh = st.Commit() });

        root.AddChild(Boulders(map, fog));

        root.AddChild(new MeshInstance3D
        {
            Name = "Water",
            Mesh = new PlaneMesh { Size = new Vector2(map.Width, map.Height) },
            Position = new Vector3(map.Width / 2f, WaterLevel, map.Height / 2f),
            MaterialOverride = WaterMaterial(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "Outside",
            Mesh = new PlaneMesh { Size = new Vector2(map.Width * 6, map.Height * 6) },
            Position = new Vector3(map.Width / 2f, -0.7f, map.Height / 2f),
            MaterialOverride = Palette.Mat(new Color(0.05f, 0.06f, 0.07f)),
        });
        return root;
    }

    private static (float Height, Color Color) VertexInfo(Map map, FastNoiseLite noise, int vx, int vy)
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
        float n2 = (noise.GetNoise2D(vx * 0.35f + 300, vy * 0.35f) + 1f) * 0.5f;
        if (water > 0)
        {
            var bed = new Color(0.30f, 0.36f, 0.30f);
            return (LakeBed + n * 0.05f, water == total ? bed : new Color(0.66f, 0.62f, 0.45f));
        }
        var grass = new Color(0.29f, 0.46f, 0.20f).Lerp(new Color(0.43f, 0.55f, 0.25f), n2);
        grass = grass.Lerp(new Color(0.36f, 0.42f, 0.22f), Mathf.Clamp(n * 0.5f, 0f, 0.3f));
        if (rock > 0)
        {
            var stone = new Color(0.46f, 0.44f, 0.40f).Lerp(new Color(0.40f, 0.38f, 0.36f), n2);
            return (0.06f + Mathf.Abs(n) * 0.08f, grass.Lerp(stone, (float)rock / total * 0.85f + 0.15f));
        }
        if (NearWater(map, vx, vy)) return (n * 0.03f, new Color(0.62f, 0.60f, 0.40f).Lerp(grass, 0.35f));
        return (n * 0.06f, grass);
    }

    private static bool NearWater(Map map, int vx, int vy)
    {
        for (int dy = -2; dy <= 1; dy++)
            for (int dx = -2; dx <= 1; dx++)
                if (map.InBounds(vx + dx, vy + dy) && map.GetTerrain(vx + dx, vy + dy) == Terrain.Water) return true;
        return false;
    }

    private static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Y < 0) { (b, c) = (c, b); (cb, cc) = (cc, cb); normal = -normal; }
        st.SetNormal(normal); st.SetColor(ca); st.AddVertex(a);
        st.SetNormal(normal); st.SetColor(cb); st.AddVertex(b);
        st.SetNormal(normal); st.SetColor(cc); st.AddVertex(c);
    }

    // Boulders ------------------------------------------------------------------------------------

    private static Node3D Boulders(Map map, Texture2D fog)
    {
        var root = new Node3D { Name = "Rocks" };
        var rng = new RandomNumberGenerator { Seed = (ulong)(map.Width * 977 + 3) };
        const int variants = 3;
        var lists = new System.Collections.Generic.List<(Transform3D, Color)>[variants];
        for (int i = 0; i < variants; i++) lists[i] = new();
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (map.GetTerrain(x, y) != Terrain.Rock) continue;
                bool edge = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
                int count = edge ? 1 : rng.RandiRange(1, 2);
                for (int k = 0; k < count; k++)
                {
                    float big = k == 0 ? 1f : 0.55f;
                    float sxz = rng.RandfRange(0.95f, 1.35f) * big;
                    float sy = (edge ? rng.RandfRange(1.4f, 2.4f) : rng.RandfRange(0.8f, 1.9f)) * big;
                    var basis = new Basis(Vector3.Up, rng.RandfRange(0, Mathf.Tau)).Scaled(new Vector3(sxz, sy, sxz));
                    var pos = new Vector3(x + 0.5f + rng.RandfRange(-0.2f, 0.2f), 0.02f, y + 0.5f + rng.RandfRange(-0.2f, 0.2f));
                    float g = rng.RandfRange(0.42f, 0.58f);
                    var col = new Color(g, g * 0.96f, g * 0.9f);
                    lists[rng.RandiRange(0, variants - 1)].Add((new Transform3D(basis, pos), col));
                }
            }
        var mat = BoulderMaterial(map, fog);
        for (int v = 0; v < variants; v++)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = RockMesh(v) };
            mm.InstanceCount = lists[v].Count;
            for (int i = 0; i < lists[v].Count; i++)
            {
                mm.SetInstanceTransform(i, lists[v][i].Item1);
                mm.SetInstanceColor(i, lists[v][i].Item2);
            }
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat });
        }
        return root;
    }

    /// <summary>A jittered faceted rock about 1 m wide and 0.7 m tall.</summary>
    private static Mesh RockMesh(int seed)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 131 + 17) };
        const int sides = 7;
        var bottom = new Vector3[sides];
        var middle = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = Mathf.Tau * i / sides;
            float r0 = 0.5f * rng.RandfRange(0.85f, 1.05f);
            float r1 = 0.36f * rng.RandfRange(0.75f, 1.1f);
            bottom[i] = new Vector3(Mathf.Cos(a) * r0, 0f, Mathf.Sin(a) * r0);
            float a1 = a + Mathf.Pi / sides;
            middle[i] = new Vector3(Mathf.Cos(a1) * r1, 0.42f * rng.RandfRange(0.85f, 1.15f), Mathf.Sin(a1) * r1);
        }
        var top = new Vector3(rng.RandfRange(-0.08f, 0.08f), 0.7f, rng.RandfRange(-0.08f, 0.08f));
        var center = new Vector3(0, 0.3f, 0);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Face(st, bottom[i], bottom[j], middle[i], center);
            Face(st, bottom[j], middle[j], middle[i], center);
            Face(st, middle[i], middle[j], top, center);
        }
        return st.Commit();
    }

    private static void Face(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot((a + b + c) / 3f - inside) < 0) { (b, c) = (c, b); normal = -normal; }
        foreach (var v in new[] { a, b, c })
        {
            st.SetNormal(normal);
            st.SetColor(Colors.White);
            st.AddVertex(v);
        }
    }

    /// <summary>
    /// Vertex-coloured rock, hidden while the tile under the rock (its instance origin, not each pixel) is unexplored.
    /// The full-screen fog pass works per pixel: a tall rock just outside the explored area showed through its soft edge.
    /// </summary>
    private static ShaderMaterial BoulderMaterial(Map map, Texture2D fog)
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
uniform sampler2D fog_tex : filter_nearest, repeat_disable;
uniform vec2 map_size;
varying float seen;
void vertex() {
    vec2 anchor = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz;
    seen = textureLod(fog_tex, anchor / map_size, 0.0).r;
}
void fragment() {
    if (seen < 0.25) discard;
    vec3 c = COLOR.rgb;
    ALBEDO = mix(pow((c + vec3(0.055)) / vec3(1.055), vec3(2.4)), c / vec3(12.92), lessThan(c, vec3(0.04045)));
    ROUGHNESS = 1.0;
}",
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("fog_tex", fog);
        mat.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
        return mat;
    }

    private static ShaderMaterial WaterMaterial()
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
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
    ALPHA = 0.82;
}",
        };
        return new ShaderMaterial { Shader = shader };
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
                    Terrain.Rock => new Color(0.50f, 0.48f, 0.45f),
                    _ => new Color(0.28f, 0.44f, 0.2f),
                };
                img.SetPixel(x, y, c);
            }
        return img;
    }
}
