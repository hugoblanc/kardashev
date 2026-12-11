using System.Collections.Generic;
using Godot;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// Faceted low-poly terrain from the simulation map: rolling grass with soft patches of colour, sandy shores
/// that slope into lakes, water with depth colour, foam and ripples, rounded mossy boulders on rock tiles, and
/// small ground details (grass tufts, flowers, pebbles, reeds). Boulders and details are multimeshes, so the
/// screen costs a few dozen draw calls.
/// </summary>
public static partial class TerrainBuilder
{
    public const float WaterLevel = -0.16f;
    /// <summary>Height of the shoreline vertices: just under the surface, so the shore is a shallow shelf.</summary>
    private const float Shelf = -0.27f;
    private const int ChunkTiles = 16;

    /// <param name="fogOfWar">Boulders and details on never-explored tiles are not drawn (its texture has one texel
    /// per tile), so tall rocks cannot stick out of the black; details only learn what covers a tile while it is in sight.</param>
    public static Node3D Build(Map map, FogOfWar fogOfWar)
    {
        var fog = fogOfWar.Texture;
        var root = new Node3D { Name = "Terrain" };
        var field = new Field(map);
        root.AddChild(Ground(map, field));
        root.AddChild(Boulders(map, fog));
        root.AddChild(GroundDetails(map, field, fogOfWar));
        if (WaterMesh(map, field, freezing: false) is { } water)
            root.AddChild(new MeshInstance3D
            {
                Name = "Water", Mesh = water, MaterialOverride = WaterMaterial(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        if (FreezingWater(map, field) is { } frozen) root.AddChild(frozen);
        root.AddChild(new MeshInstance3D
        {
            Name = "Outside",
            Mesh = new PlaneMesh { Size = new Vector2(map.Width * 6, map.Height * 6) },
            Position = new Vector3(map.Width / 2f, -0.7f, map.Height / 2f),
            MaterialOverride = Palette.Mat(new Color(0.05f, 0.06f, 0.07f)),
        });
        root.AddChild(MapSurroundings.Build(map, fogOfWar));
        return root;
    }

    /// <summary>Noise, distances to water and vertex heights shared by the ground, the shores and the details.</summary>
    private sealed class Field
    {
        private const int Far = 8;
        public readonly Map Map;
        public readonly FastNoiseLite Relief, Large, Patches, Meadows;
        /// <summary>Per tile, in tiles (8-neighbour): distance to the nearest water tile, and from water to the nearest land tile.</summary>
        public readonly int[] ToWater, ToLand;
        /// <summary>Vertex heights, filled by <see cref="Ground"/>, which must run before the details.</summary>
        public float[] Heights = null!;
        /// <summary>Ground vertices as drawn (moved sideways a little), filled by <see cref="Ground"/>.</summary>
        public Vector3[] Points = null!;

        public Field(Map map)
        {
            Map = map;
            int seed = map.Width * 31 + 7;
            Relief = new FastNoiseLite { Seed = seed, Frequency = 0.05f };
            Large = new FastNoiseLite { Seed = seed + 1, Frequency = 0.022f, FractalOctaves = 2 };
            Patches = new FastNoiseLite { Seed = seed + 2, Frequency = 0.11f };
            Meadows = new FastNoiseLite { Seed = seed + 3, Frequency = 0.07f };
            ToWater = Distance(map, t => t == Terrain.Water);
            ToLand = Distance(map, t => t != Terrain.Water);
        }

        private static int[] Distance(Map map, System.Func<Terrain, bool> source)
        {
            var d = new int[map.Width * map.Height];
            var queue = new Queue<int>();
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = source(Drawn(map, i % map.Width, i / map.Width)) ? 0 : Far;
                if (d[i] == 0) queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % map.Width, y = i / map.Width;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!map.InBounds(x + dx, y + dy)) continue;
                        int j = (y + dy) * map.Width + x + dx;
                        if (d[j] <= d[i] + 1) continue;
                        d[j] = d[i] + 1;
                        queue.Enqueue(j);
                    }
            }
            return d;
        }

        public int TileToWater(int x, int y) => Map.InBounds(x, y) ? ToWater[y * Map.Width + x] : Far;
        public int TileToLand(int x, int y) => Map.InBounds(x, y) ? ToLand[y * Map.Width + x] : 0;

        /// <summary>Meadow green: large lush and dry areas, darker clover patches.</summary>
        public Color Grass(float x, float y)
        {
            float large = Mathf.SmoothStep(-0.35f, 0.55f, Large.GetNoise2D(x, y));
            var c = new Color(0.30f, 0.48f, 0.21f).Lerp(new Color(0.47f, 0.57f, 0.27f), large);
            return c.Lerp(new Color(0.25f, 0.41f, 0.19f), Mathf.Clamp(Patches.GetNoise2D(x, y) * 0.9f, 0f, 0.4f));
        }

        /// <summary>
        /// The ground point at fraction (u, v) of tile (x, z), on the drawn surface: corners interpolated, so it
        /// follows the vertices that were moved sideways (within the fold of the tile diagonal, a centimetre or two).
        /// </summary>
        public Vector3 PointAt(int x, int z, float u, float v)
        {
            int vw = Map.Width + 1, i = z * vw + x;
            return Points[i].Lerp(Points[i + 1], u).Lerp(Points[i + vw].Lerp(Points[i + vw + 1], u), v);
        }
    }

    // Ground ----------------------------------------------------------------------------------------

    private static MeshInstance3D Ground(Map map, Field field)
    {
        int vw = map.Width + 1;
        field.Heights = new float[vw * (map.Height + 1)];
        var colors = new Color[field.Heights.Length];
        for (int vy = 0; vy <= map.Height; vy++)
            for (int vx = 0; vx <= map.Width; vx++)
            {
                var (h, c) = VertexInfo(field, vx, vy);
                field.Heights[vy * vw + vx] = h;
                colors[vy * vw + vx] = c;
            }
        if (map.HasRelief) ShadeSlopes(map, field.Heights, colors);

        // Inner vertices move a little sideways, so lake and rock outlines do not follow the tile grid.
        var points = field.Points = new Vector3[field.Heights.Length];
        for (int vy = 0; vy <= map.Height; vy++)
            for (int vx = 0; vx <= map.Width; vx++)
            {
                bool border = vx <= 1 || vy <= 1 || vx >= map.Width - 1 || vy >= map.Height - 1;
                float jx = border ? 0f : (Hash(vx + 31, vy) - 0.5f) * 0.5f;
                float jz = border ? 0f : (Hash(vx, vy + 57) - 0.5f) * 0.5f;
                points[vy * vw + vx] = new Vector3(vx + jx, field.Heights[vy * vw + vx], vy + jz);
            }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                int ia = y * vw + x, ib = ia + 1, id = ia + vw, ic = id + 1;
                Vector3 a = points[ia], b = points[ib], c = points[ic], d = points[id];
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
        return new MeshInstance3D { Name = "Ground", Mesh = st.Commit() };
    }

    private static (float Height, Color Color) VertexInfo(Field f, int vx, int vy)
    {
        var map = f.Map;
        int rock = 0, water = 0, ford = 0, total = 0, toWater = 99, toLand = 99;
        for (int dy = -1; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
            {
                int tx = vx + dx, ty = vy + dy;
                if (!map.InBounds(tx, ty)) continue;
                total++;
                var t = Drawn(map, tx, ty);
                if (t == Terrain.Rock) rock++;
                else if (t == Terrain.Water) water++;
                else if (map.Has(tx, ty, TileFeature.Ford)) ford++;
                toWater = Mathf.Min(toWater, f.TileToWater(tx, ty));
                toLand = Mathf.Min(toLand, f.TileToLand(tx, ty));
            }
        float n = f.Relief.GetNoise2D(vx, vy);
        // A faint per-vertex shimmer: neighbouring facets never have exactly the same colour.
        float jitter = 1f + (Hash(vx, vy) - 0.5f) * 0.07f;
        var wetSand = new Color(0.55f, 0.50f, 0.36f);
        if (water == total)
        {
            // Lake bed slopes down away from the shore: the water shader turns depth into colour.
            float depth = toLand <= 0 ? 0f : Mathf.Clamp((toLand - 1) / 2f, 0f, 1f);
            float h = Mathf.Lerp(-0.38f, -0.62f, depth) + n * 0.04f;
            return (h, wetSand.Lerp(new Color(0.24f, 0.31f, 0.27f), depth) * jitter);
        }
        // Shore heights wander, so the waterline meanders across the tile edges instead of tracing them.
        float wander = Hash(vx + 7, vy + 13) * 2f - 1f;
        // A ford is a sandy bed under a hand of water, its banks a shelf like a lake's.
        if (ford > 0 && water + ford == total) return (GroundHeight.FordBed + wander * 0.03f, wetSand.Lerp(new Color(0.62f, 0.56f, 0.40f), 0.5f) * jitter);
        if (water > 0 || ford > 0) return (Shelf + wander * 0.09f + (water == 0 ? VertexLift(map, vx, vy) * 0.5f : 0f), wetSand * jitter);
        float lift = VertexLift(map, vx, vy);
        var grass = GroundColor(f, vx, vy) * jitter;
        if (rock > 0)
        {
            float n2 = (f.Patches.GetNoise2D(vx * 0.5f + 300, vy * 0.5f) + 1f) * 0.5f;
            var stone = new Color(0.47f, 0.45f, 0.41f).Lerp(new Color(0.38f, 0.39f, 0.33f), n2);
            return (lift + 0.06f + Mathf.Abs(n) * 0.08f, grass.Lerp(stone, (float)rock / total * 0.8f + 0.15f));
        }
        var sand = new Color(0.67f, 0.62f, 0.45f) * jitter;
        if (toWater <= 1) return (lift - 0.04f + wander * 0.04f, sand.Lerp(grass, Mathf.Clamp(0.25f + wander * 0.3f, 0f, 0.55f)));
        if (toWater == 2) return (lift + n * 0.03f, sand.Lerp(grass, 0.88f));
        return (lift + n * 0.06f, grass);
    }

    private static float Hash(int x, int y)
    {
        uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xffff) / 65535f;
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
        const int variants = 4;
        var lists = new List<(Transform3D, Color, Color)>[variants];
        for (int i = 0; i < variants; i++) lists[i] = new();
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (Drawn(map, x, y) != Terrain.Rock) continue;
                bool edge = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
                // The border is a ridge of large boulders with smaller ones at their feet; inner rock tiles are looser piles.
                int count = edge ? 3 : rng.RandiRange(1, 2);
                for (int k = 0; k < count; k++)
                {
                    float big = k == 0 ? 1f : rng.RandfRange(0.4f, 0.7f);
                    float sxz = (edge ? rng.RandfRange(1.15f, 1.5f) : rng.RandfRange(0.7f, 1.35f)) * big;
                    float sy = (edge ? rng.RandfRange(1.3f, 2.1f) : rng.RandfRange(0.55f, 1.4f)) * big;
                    // Now and then a low slab instead of a round boulder: piles of identical stones read as eggs.
                    if (!edge && rng.Randf() < 0.3f) { sxz *= 1.3f; sy *= 0.45f; }
                    // On a mountain the ground itself is the rock face: a few crags only, not a pile of stones.
                    if (!edge && map.Elevation(x, y) >= 40 && (k > 0 || rng.Randf() < 0.8f)) continue;
                    if (!edge && map.Elevation(x, y) >= 40) { sxz *= 1.2f; sy *= 1.6f; }
                    var tilt = new Vector3(rng.RandfRange(-1, 1), 0, rng.RandfRange(-1, 1)).Normalized();
                    var basis = new Basis(Vector3.Up, rng.RandfRange(0, Mathf.Tau))
                        .Rotated(tilt, rng.RandfRange(-0.15f, 0.15f))
                        .Scaled(new Vector3(sxz * rng.RandfRange(0.8f, 1.2f), sy, sxz));
                    float spread = k == 0 ? 0.15f : 0.4f;
                    var pos = new Vector3(x + 0.5f + rng.RandfRange(-spread, spread), 0.0f, y + 0.5f + rng.RandfRange(-spread, spread));
                    pos.Y = GroundHeight.At(map, pos.X, pos.Z);
                    lists[rng.RandiRange(0, variants - 1)].Add((new Transform3D(basis, pos), RockStone(map, x, y, rng), RockCap(map, x, y)));
                }
            }
        var mat = BoulderMaterial(map, fog);
        for (int v = 0; v < variants; v++)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = RockMesh(v) };
            mm.InstanceCount = lists[v].Count;
            for (int i = 0; i < lists[v].Count; i++)
            {
                mm.SetInstanceTransform(i, lists[v][i].Item1);
                mm.SetInstanceColor(i, lists[v][i].Item2);
                mm.SetInstanceCustomData(i, lists[v][i].Item3);
            }
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat });
        }
        return root;
    }

    /// <summary>A rounded faceted boulder about 1 m wide and 0.7 m tall: rings of jittered points, offset half a step.</summary>
    private static Mesh RockMesh(int seed)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 131 + 17) };
        const int sides = 8;
        (float R, float Y)[] rings = [(0.5f, -0.15f), (0.53f, 0.16f), (0.44f, 0.4f), (0.25f, 0.58f)];
        var pts = new Vector3[rings.Length, sides];
        for (int r = 0; r < rings.Length; r++)
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.Tau * (i + 0.5f * r) / sides;
                float radius = rings[r].R * rng.RandfRange(0.8f, 1.08f);
                pts[r, i] = new Vector3(Mathf.Cos(a) * radius, rings[r].Y * rng.RandfRange(0.88f, 1.12f), Mathf.Sin(a) * radius);
            }
        var top = new Vector3(rng.RandfRange(-0.06f, 0.06f), 0.66f, rng.RandfRange(-0.06f, 0.06f));
        var center = new Vector3(0, 0.25f, 0);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r + 1 < rings.Length; r++)
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Face(st, pts[r, i], pts[r, j], pts[r + 1, i], center);
                Face(st, pts[r, j], pts[r + 1, j], pts[r + 1, i], center);
            }
        for (int i = 0; i < sides; i++) Face(st, pts[rings.Length - 1, i], pts[rings.Length - 1, (i + 1) % sides], top, center);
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

    private const string SrgbToLinear = @"
vec3 to_linear(vec3 c) {
    return mix(pow((c + vec3(0.055)) / vec3(1.055), vec3(2.4)), c / vec3(12.92), lessThan(c, vec3(0.04045)));
}";

    /// <summary>
    /// Vertex-coloured rock with moss on its upward faces and a darker foot, hidden while the tile under the rock
    /// (its instance origin, not each pixel) is unexplored. The full-screen fog pass works per pixel: a tall rock
    /// just outside the explored area showed through its soft edge.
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
varying float up;
varying float foot;
varying vec4 cap;
" + SrgbToLinear + @"
void vertex() {
    cap = INSTANCE_CUSTOM;
    vec2 anchor = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz;
    seen = textureLod(fog_tex, anchor / map_size, 0.0).r;
    up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz).y;
    foot = VERTEX.y;
}
void fragment() {
    if (seen < 0.25) discard;
    vec3 c = to_linear(COLOR.rgb);
    c = mix(c, to_linear(cap.rgb), smoothstep(0.62, 0.92, up) * cap.a);
    c *= mix(0.62, 1.0, smoothstep(-0.05, 0.28, foot));
    ALBEDO = c;
    ROUGHNESS = 1.0;
}",
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("fog_tex", fog);
        mat.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
        return mat;
    }

    // Ground details --------------------------------------------------------------------------------

    private enum Detail { Tuft, Flower, Pebble, Reed }

    private readonly record struct DetailInstance(Transform3D Transform, Color Tint, Color Custom);

    /// <summary>
    /// Grass tufts, flower patches, pebbles and reeds, chunked so the camera culls them. They hide on tiles that
    /// a building or a resource stands on (an occupancy texture refreshed a few times per second) and on tiles
    /// never explored.
    /// </summary>
    private static Node3D GroundDetails(Map map, Field f, FogOfWar fogOfWar)
    {
        var fog = fogOfWar.Texture;
        var root = new Node3D { Name = "Details" };
        var rng = new RandomNumberGenerator { Seed = (ulong)(map.Width * 4447 + 11) };
        var chunks = new Dictionary<(int, int, Detail), List<DetailInstance>>();
        void Add(Detail d, float x, float z, float scale, Color tint, Color custom = default)
        {
            var basis = new Basis(Vector3.Up, rng.RandfRange(0, Mathf.Tau)).Scaled(Vector3.One * scale);
            int tx = (int)x, tz = (int)z;
            var at = f.PointAt(tx, tz, x - tx, z - tz) - new Vector3(0, 0.015f, 0);
            var key = (tx / ChunkTiles, tz / ChunkTiles, d);
            if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new();
            list.Add(new DetailInstance(new Transform3D(basis, at), tint, custom));
        }

        Color[] flowers = [new(0.96f, 0.95f, 0.88f), new(0.98f, 0.84f, 0.26f), new(0.80f, 0.70f, 0.90f), new(0.97f, 0.72f, 0.45f)];
        for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                var terrain = Drawn(map, x, y);
                int toWater = f.TileToWater(x, y);
                if (terrain == Terrain.Water)
                {
                    // Reeds stand in the shallows along the bank.
                    if (f.TileToLand(x, y) == 1 && rng.Randf() < 0.3f)
                        for (int k = rng.RandiRange(1, 2); k > 0; k--)
                            Add(Detail.Reed, x + rng.Randf(), y + rng.Randf(), rng.RandfRange(0.8f, 1.15f), Colors.White);
                    continue;
                }
                bool nearRock = NearTerrain(map, x, y, Terrain.Rock);
                if (terrain == Terrain.Rock)
                {
                    if (rng.Randf() < 0.5f) Add(Detail.Pebble, x + rng.Randf(), y + rng.Randf(), rng.RandfRange(0.9f, 1.4f), Gray(rng));
                    continue;
                }
                if (toWater == 1 && rng.Randf() < 0.45f)
                    Add(Detail.Reed, x + rng.Randf(), y + rng.Randf(), rng.RandfRange(0.7f, 1f), Colors.White);
                if (rng.Randf() < (nearRock ? 0.45f : 0.07f))
                    Add(Detail.Pebble, x + rng.Randf(), y + rng.Randf(), rng.RandfRange(0.7f, 1.2f), Gray(rng));
                if (toWater <= 1 || !Meadow(map.BiomeAt(x, y))) continue;
                // Tufts thicken in lush areas; their colour follows the ground, a little lighter or darker.
                float lush = (f.Patches.GetNoise2D(x * 1.7f, y * 1.7f) + 1f) * 0.5f;
                int tufts = (int)(lush * 1.7f + rng.Randf());
                for (int k = 0; k < tufts; k++)
                {
                    float px = x + rng.Randf(), pz = y + rng.Randf();
                    Add(Detail.Tuft, px, pz, rng.RandfRange(0.95f, 1.5f), TuftColor(f, px, pz) * rng.RandfRange(1.05f, 1.35f));
                }
                // Flowers grow in meadows, each meadow mostly one colour.
                float meadow = f.Meadows.GetNoise2D(x, y);
                if (meadow > 0.36f && rng.Randf() < 0.7f && map.BiomeAt(x, y) is Biome.Temperate or Biome.Alpine && map.Elevation(x, y) < 40)
                {
                    var color = flowers[(int)((f.Meadows.GetNoise2D(x * 0.2f + 500, y * 0.2f) + 1f) * 2f) % flowers.Length];
                    for (int k = rng.RandiRange(1, 3); k > 0; k--)
                        Add(Detail.Flower, x + rng.Randf(), y + rng.Randf(), rng.RandfRange(0.8f, 1.15f), TuftColor(f, x, y), color);
                }
            }

        var occupancy = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.L8);
        var occTex = ImageTexture.CreateFromImage(occupancy);
        var mat = DetailMaterial(map, fog, occTex);
        if (Props(map, f, fog, occTex) is { } props) root.AddChild(props);
        var meshes = new Dictionary<Detail, Mesh>
        {
            [Detail.Tuft] = TuftMesh(), [Detail.Flower] = FlowerMesh(), [Detail.Pebble] = PebbleMesh(), [Detail.Reed] = ReedMesh(),
        };
        foreach (var ((cx, cy, d), list) in chunks)
        {
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = d == Detail.Flower, Mesh = meshes[d],
                InstanceCount = list.Count,
            };
            for (int i = 0; i < list.Count; i++)
            {
                mm.SetInstanceTransform(i, list[i].Transform);
                mm.SetInstanceColor(i, list[i].Tint);
                if (d == Detail.Flower) mm.SetInstanceCustomData(i, list[i].Custom);
            }
            root.AddChild(new MultiMeshInstance3D
            {
                Name = $"{d}_{cx}_{cy}", Multimesh = mm, MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        // Buildings come and go and trees get cut: refresh which tiles are covered a few times per second, only
        // where the player sees, or the grass would give away an enemy building hidden in the fog.
        var bytes = new byte[map.Width * map.Height];
        var timer = new Timer { Name = "OccupancyRefresh", WaitTime = 0.25, Autostart = true };
        timer.Timeout += () => RefreshOccupancy(map, fogOfWar, bytes, occupancy, occTex);
        root.AddChild(timer);
        RefreshOccupancy(map, fogOfWar, bytes, occupancy, occTex);
        return root;
    }

    private static void RefreshOccupancy(Map map, FogOfWar fog, byte[] bytes, Image image, ImageTexture texture)
    {
        bool changed = false;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (!fog.IsVisible(x, y)) continue;
                byte b = map.GetOccupant(x, y) != 0 ? (byte)255 : (byte)0;
                int i = y * map.Width + x;
                if (bytes[i] == b) continue;
                bytes[i] = b;
                changed = true;
            }
        if (!changed) return;
        image.SetData(map.Width, map.Height, false, Image.Format.L8, bytes);
        texture.Update(image);
    }

    private static bool NearTerrain(Map map, int x, int y, Terrain t)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (map.InBounds(x + dx, y + dy) && Drawn(map, x + dx, y + dy) == t) return true;
        return false;
    }

    private static Color Gray(RandomNumberGenerator rng)
    {
        float g = rng.RandfRange(0.4f, 0.54f);
        return new Color(g, g * 0.97f, g * 0.92f);
    }

    /// <summary>
    /// Details shader. Vertex colour times instance colour; UV.x = 1 marks parts that take the instance custom colour
    /// (flower heads); UV.y is how much the vertex bends in the wind (0 at the root).
    /// </summary>
    private static ShaderMaterial DetailMaterial(Map map, Texture2D fog, Texture2D occupancy)
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D fog_tex : filter_nearest, repeat_disable;
uniform sampler2D occ_tex : filter_nearest, repeat_disable;
uniform vec2 map_size;
varying vec3 tint;
varying vec3 world_normal;
" + SrgbToLinear + @"
void vertex() {
    world_normal = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
    vec3 anchor = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
    vec2 tile = anchor.xz / map_size;
    if (textureLod(fog_tex, tile, 0.0).r < 0.25 || textureLod(occ_tex, tile, 0.0).r > 0.5) {
        VERTEX = vec3(0.0);
    } else {
        float t = TIME * 1.7 + anchor.x * 0.31 + anchor.z * 0.23;
        VERTEX.xz += vec2(sin(t), sin(t * 0.73 + 1.3) * 0.6) * 0.035 * UV.y;
    }
    tint = UV.x > 0.5 ? INSTANCE_CUSTOM.rgb : COLOR.rgb;
}
void fragment() {
    // Both sides of a blade share its upward normal (a two-sided material flips it on the back face).
    NORMAL = normalize((VIEW_MATRIX * vec4(world_normal, 0.0)).xyz);
    ALBEDO = to_linear(tint);
    ROUGHNESS = 0.9;
}",
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("fog_tex", fog);
        mat.SetShaderParameter("occ_tex", occupancy);
        mat.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
        return mat;
    }

    /// <summary>A tapered blade from a base point toward a tip, lit like the ground (normals point up).</summary>
    private static void Blade(SurfaceTool st, Vector3 basePoint, Vector3 tip, float width, Color root, Color top)
    {
        var side = (tip - basePoint).Cross(Vector3.Up).Normalized() * width * 0.5f;
        if (side.LengthSquared() < 1e-6f) side = new Vector3(width * 0.5f, 0, 0);
        var n = new Vector3(0, 1, 0);
        Vertex(st, basePoint - side, n, root, new Vector2(0, 0));
        Vertex(st, basePoint + side, n, root, new Vector2(0, 0));
        Vertex(st, tip, n, top, new Vector2(0, 1));
    }

    private static void Vertex(SurfaceTool st, Vector3 at, Vector3 normal, Color color, Vector2 uv)
    {
        st.SetNormal(normal);
        st.SetColor(color);
        st.SetUV(uv);
        st.AddVertex(at);
    }

    private static Mesh TuftMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new RandomNumberGenerator { Seed = 5 };
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Tau * i / 7f + rng.RandfRange(-0.3f, 0.3f);
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var b = dir * rng.RandfRange(0.01f, 0.035f);
            var tip = dir * rng.RandfRange(0.05f, 0.09f) + new Vector3(0, rng.RandfRange(0.08f, 0.14f), 0);
            Blade(st, b, tip, 0.035f, new Color(0.68f, 0.7f, 0.68f), new Color(1f, 1f, 0.86f));
        }
        return st.Commit();
    }

    private static Mesh FlowerMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var stem = new Color(0.8f, 0.9f, 0.75f);
        (float X, float Z, float H)[] heads = [(0f, 0f, 0.13f), (0.06f, 0.03f, 0.1f), (-0.04f, 0.05f, 0.085f)];
        foreach (var (x, z, h) in heads)
        {
            var top = new Vector3(x, h, z);
            Blade(st, new Vector3(x * 0.4f, 0, z * 0.4f), top, 0.02f, stem, stem);
            // Five-petal star seen from above: a flat fan of triangles, raised a touch in the middle.
            const int petals = 5;
            const float r = 0.04f;
            for (int i = 0; i < petals; i++)
            {
                float a0 = Mathf.Tau * i / petals, a1 = Mathf.Tau * (i + 0.5f) / petals, a2 = Mathf.Tau * (i + 1) / petals;
                var p0 = top + new Vector3(Mathf.Cos(a0) * r * 0.45f, 0, Mathf.Sin(a0) * r * 0.45f);
                var p1 = top + new Vector3(Mathf.Cos(a1) * r, -0.006f, Mathf.Sin(a1) * r);
                var p2 = top + new Vector3(Mathf.Cos(a2) * r * 0.45f, 0, Mathf.Sin(a2) * r * 0.45f);
                var c = top + new Vector3(0, 0.008f, 0);
                var n = Vector3.Up;
                Vertex(st, c, n, Colors.White, new Vector2(1, 1));
                Vertex(st, p0, n, Colors.White, new Vector2(1, 1));
                Vertex(st, p1, n, Colors.White, new Vector2(1, 1));
                Vertex(st, c, n, Colors.White, new Vector2(1, 1));
                Vertex(st, p1, n, Colors.White, new Vector2(1, 1));
                Vertex(st, p2, n, Colors.White, new Vector2(1, 1));
            }
        }
        return st.Commit();
    }

    private static Mesh PebbleMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new RandomNumberGenerator { Seed = 9 };
        (float X, float Z, float R)[] stones = [(0f, 0f, 0.07f), (0.09f, 0.05f, 0.045f), (-0.06f, 0.08f, 0.035f)];
        foreach (var (x, z, r) in stones)
        {
            const int sides = 6;
            var center = new Vector3(x, r * 0.25f, z);
            var top = new Vector3(x, r * 0.75f, z);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.Tau * i / sides;
                float rr = r * rng.RandfRange(0.8f, 1.1f);
                ring[i] = new Vector3(x + Mathf.Cos(a) * rr, r * 0.3f, z + Mathf.Sin(a) * rr * 0.8f);
            }
            for (int i = 0; i < sides; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % sides];
                var bottomA = new Vector3(a.X, 0, a.Z) * 0.9f + new Vector3(x, 0, z) * 0.1f;
                var bottomB = new Vector3(b.X, 0, b.Z) * 0.9f + new Vector3(x, 0, z) * 0.1f;
                SolidTri(st, a, b, top, center);
                SolidTri(st, bottomA, bottomB, a, center);
                SolidTri(st, bottomB, b, a, center);
            }
        }
        return st.Commit();
    }

    private static void SolidTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot((a + b + c) / 3f - inside) < 0) { (b, c) = (c, b); normal = -normal; }
        Vertex(st, a, normal, Colors.White, Vector2.Zero);
        Vertex(st, b, normal, Colors.White, Vector2.Zero);
        Vertex(st, c, normal, Colors.White, Vector2.Zero);
    }

    private static Mesh ReedMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new RandomNumberGenerator { Seed = 13 };
        var root = new Color(0.22f, 0.34f, 0.16f);
        var tipColor = new Color(0.46f, 0.56f, 0.26f);
        for (int i = 0; i < 9; i++)
        {
            float a = Mathf.Tau * i / 9f + rng.RandfRange(-0.3f, 0.3f);
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var b = dir * rng.RandfRange(0.0f, 0.06f);
            var tip = b + dir * rng.RandfRange(0.03f, 0.08f) + new Vector3(0, rng.RandfRange(0.24f, 0.38f), 0);
            Blade(st, b, tip, 0.03f, root, tipColor);
        }
        // Two cattails: brown spikes on bare stems.
        var brown = new Color(0.42f, 0.27f, 0.15f);
        foreach (var (x, z, h) in new[] { (0.03f, -0.02f, 0.4f), (-0.04f, 0.03f, 0.34f) })
        {
            Blade(st, new Vector3(x, 0, z), new Vector3(x, h, z), 0.014f, root, root);
            var lo = new Vector3(x, h - 0.08f, z);
            var hi = new Vector3(x, h, z);
            for (int i = 0; i < 4; i++)
            {
                float a0 = Mathf.Tau * i / 4f, a1 = Mathf.Tau * (i + 1) / 4f;
                var o0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.018f;
                var o1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.018f;
                var n = ((o0 + o1) * 0.5f).Normalized();
                Vertex(st, lo + o0, n, brown, new Vector2(0, 0.9f));
                Vertex(st, lo + o1, n, brown, new Vector2(0, 0.9f));
                Vertex(st, hi + o1, n, brown, new Vector2(0, 1));
                Vertex(st, lo + o0, n, brown, new Vector2(0, 0.9f));
                Vertex(st, hi + o1, n, brown, new Vector2(0, 1));
                Vertex(st, hi + o0, n, brown, new Vector2(0, 1));
            }
        }
        return st.Commit();
    }

    // Water -----------------------------------------------------------------------------------------

    /// <summary>
    /// The water surface only over lakes and their banks (a tile of margin), not the whole map: the water shader
    /// reads the depth buffer, and a map-wide plane cost it on every pixel of grass.
    /// </summary>
    /// <param name="freezing">The surface of the water that freezes in winter (its own mesh, whose material turns to ice), or of the rest.</param>
    private static ArrayMesh? WaterMesh(Map map, Field f, bool freezing)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        bool any = false;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (f.TileToWater(x, y) > 1 && !NearFord(map, x, y)) continue;
                if (NearFeature(map, x, y, TileFeature.Freezes) != freezing) continue;
                any = true;
                Vector3 a = new(x, WaterLevel, y), b = new(x + 1, WaterLevel, y), c = new(x + 1, WaterLevel, y + 1), d = new(x, WaterLevel, y + 1);
                foreach (var v in new[] { a, b, c, a, c, d })
                {
                    st.SetNormal(Vector3.Up);
                    st.AddVertex(v);
                }
            }
        return any ? st.Commit() : null;
    }

    /// <summary>
    /// Lake surface: colour from the depth of water under each pixel (turquoise shallows, deep blue middle), a
    /// broken foam line with slow ripples along the shore, and moving wave normals that catch the sun.
    /// </summary>
    private static ShaderMaterial WaterMaterial()
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_back;
uniform sampler2D depth_texture : hint_depth_texture, repeat_disable, filter_nearest;
uniform vec3 deep : source_color = vec3(0.04, 0.19, 0.31);
uniform vec3 shallow : source_color = vec3(0.10, 0.52, 0.55);
uniform vec3 foam_color : source_color = vec3(0.86, 0.93, 0.93);
uniform vec3 ice_color : source_color = vec3(0.80, 0.89, 0.95);
/// 0 for open water, 1 for a frozen lake (tundra in winter).
uniform float ice = 0.0;
varying vec3 world;
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
    float raw = textureLod(depth_texture, SCREEN_UV, 0.0).r;
    vec4 below = INV_VIEW_MATRIX * INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw, 1.0);
    below.xyz /= below.w;
    float d = max(world.y - below.y, 0.0);
    float t = TIME;
    vec2 p = world.xz;
    float n1 = vnoise(p * 1.3 + vec2(t * 0.25, t * 0.12));
    float n2 = vnoise(p * 2.9 - vec2(t * 0.18, -t * 0.27));
    vec2 slope = vec2(cos(p.x * 2.1 + p.y * 0.6 + t * 0.9) * 0.5 + n1 - 0.5, cos(p.y * 1.7 - p.x * 0.4 - t * 1.1) * 0.5 + n2 - 0.5) * 0.14;
    NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(-slope.x, 1.0, -slope.y)), 0.0)).xyz);
    float deepness = smoothstep(0.02, 0.3, d);
    vec3 col = mix(shallow, deep, deepness);
    float breakup = vnoise(p * 7.0 + vec2(t * 0.35, -t * 0.2));
    float edge = 1.0 - smoothstep(0.0, 0.018 + 0.025 * breakup, d);
    float ripple = smoothstep(0.85, 0.98, sin(d * 55.0 - t * 1.8) * 0.5 + 0.5) * (1.0 - smoothstep(0.015, 0.06, d));
    float foam = smoothstep(0.5, 0.8, (edge + ripple * 0.7) * (0.35 + 0.9 * breakup)) * 0.75;
    ALBEDO = mix(col, foam_color, foam);
    ALPHA = mix(mix(0.66, 0.95, deepness), 0.9, foam);
    ROUGHNESS = mix(0.1, 0.7, foam);
    SPECULAR = 0.3;
    if (ice > 0.0) {
        // Ice: milky where it is thick, cracked, still showing the dark deep water a little; no waves nor foam.
        float crack = smoothstep(0.035, 0.0, abs(vnoise(p * 1.6) - 0.5)) * 0.35 + smoothstep(0.03, 0.0, abs(vnoise(p * 3.7 + 9.0) - 0.5)) * 0.25;
        vec3 frozen = mix(ice_color, ice_color * vec3(0.72, 0.82, 0.92), deepness * 0.6 + vnoise(p * 0.7) * 0.25) - crack * 0.18;
        ALBEDO = mix(ALBEDO, frozen, ice);
        ALPHA = mix(ALPHA, 0.97, ice);
        ROUGHNESS = mix(ROUGHNESS, 0.35, ice);
        NORMAL = normalize(mix(NORMAL, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz, ice));
    }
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
                img.SetPixel(x, y, MinimapColor(map, x, y));
            }
        return img;
    }
}
