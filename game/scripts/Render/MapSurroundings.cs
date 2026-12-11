using System.Collections.Generic;
using Godot;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// Colours of the scenery around an Earth map. One per biome in time: <see cref="MapSurroundings.PaletteFor"/> is the
/// only place that picks it, so a biome can bring its own (sand dunes, snowfields) without touching the mesh.
/// </summary>
public sealed record SurroundingsPalette(
    Color Lowland, Color Highland, Color Rock, Color Peak, Color Border, Color Shore, Color Seabed, Color Water, Color Haze,
    Color Woods, float MountainHeight)
{
    /// <summary>The temperate meadow of today's maps, a little greyer than the playable grass.</summary>
    public static readonly SurroundingsPalette Temperate = new(
        Lowland: new Color(0.33f, 0.45f, 0.24f), Highland: new Color(0.30f, 0.37f, 0.22f), Rock: new Color(0.44f, 0.43f, 0.40f),
        Peak: new Color(0.86f, 0.88f, 0.90f), Border: new Color(0.20f, 0.19f, 0.15f), Shore: new Color(0.58f, 0.54f, 0.40f),
        Seabed: new Color(0.20f, 0.28f, 0.26f), Water: new Color(0.10f, 0.30f, 0.42f, 0.86f), Haze: new Color(0.47f, 0.54f, 0.55f),
        Woods: new Color(0.17f, 0.30f, 0.16f), MountainHeight: 15f);
}

/// <summary>
/// The scenery past the edge of an Earth map, so that the map does not look cut out of the void: the ground goes on,
/// rises into hills then mountains where the edge is land, sinks under the sea where it is water, and greys into the
/// haze with the distance. Never playable, and never mistaken for it: a dark berm marks the edge, the scenery is
/// greyer than the map, and the fog of war keeps it dimmed (<see cref="FogOfWar.ShowSurroundings"/>), black past the
/// stretches of edge not yet explored, so it tells nothing the player has not seen.
/// Faceted like the terrain (<see cref="TerrainBuilder"/>), with coarser facets further out.
/// </summary>
public static class MapSurroundings
{
    /// <summary>
    /// Tiles drawn past each edge. At the widest zoom with the camera at the north edge the view reaches about 30 tiles
    /// past it and 50 sideways (55° pitch, 40° field of view): the scenery always fills the screen.
    /// </summary>
    public const int Margin = 64;
    /// <summary>The south edge is the one under the camera: low hills there, so nothing rises in front of the map.</summary>
    private const float SouthMountains = 0.3f;

    public static SurroundingsPalette PaletteFor(Map map) => SurroundingsPalette.Temperate;

    public static Node3D Build(Map map, FogOfWar fog)
    {
        var palette = PaletteFor(map);
        var shape = new Shape(map, palette);
        var root = new Node3D { Name = "Surroundings" };
        root.AddChild(Ground(map, shape));
        root.AddChild(Woods(map, shape, palette));
        if (shape.HasSea) root.AddChild(Sea(map, palette));
        fog.ShowSurroundings();
        return root;
    }

    /// <summary>Offsets of the grid lines past an edge: one tile apart near the map, then 2, then 4.</summary>
    private static List<float> OutsideSteps()
    {
        var steps = new List<float>();
        for (int d = 1; d <= 12; d++) steps.Add(d);
        for (int d = 14; d <= 24; d += 2) steps.Add(d);
        for (int d = 28; d <= Margin; d += 4) steps.Add(d);
        return steps;
    }

    private static List<float> Axis(int size)
    {
        var steps = OutsideSteps();
        var axis = new List<float>();
        for (int i = steps.Count - 1; i >= 0; i--) axis.Add(-steps[i]);
        for (int v = 0; v <= size; v++) axis.Add(v);
        foreach (float d in steps) axis.Add(size + d);
        return axis;
    }

    private static MeshInstance3D Ground(Map map, Shape shape)
    {
        var xs = Axis(map.Width);
        var zs = Axis(map.Height);
        var points = new Vector3[xs.Count * zs.Count];
        var colors = new Color[points.Length];
        for (int j = 0; j < zs.Count; j++)
            for (int i = 0; i < xs.Count; i++)
            {
                // Points strictly inside belong to no outside cell.
                bool inner = xs[i] > 0 && xs[i] < map.Width && zs[j] > 0 && zs[j] < map.Height;
                var (h, c) = inner ? (0f, Colors.Black) : shape.At(xs[i], zs[j]);
                points[j * xs.Count + i] = new Vector3(xs[i], h, zs[j]);
                colors[j * xs.Count + i] = c;
            }
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 0; j + 1 < zs.Count; j++)
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                // The map draws its own ground: only the cells outside it.
                if (xs[i] >= 0 && xs[i + 1] <= map.Width && zs[j] >= 0 && zs[j + 1] <= map.Height) continue;
                int a = j * xs.Count + i, b = a + 1, c = a + xs.Count, d = c + 1;
                Tri(st, points[a], points[b], points[d], colors[a], colors[b], colors[d]);
                Tri(st, points[a], points[d], points[c], colors[a], colors[d], colors[c]);
            }
        st.SetMaterial(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.97f });
        return new MeshInstance3D { Name = "SurroundingsGround", Mesh = st.Commit(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Y < 0) { (b, c) = (c, b); (cb, cc) = (cc, cb); normal = -normal; }
        // One colour per facet, like the terrain's flat shading reads: the mean of its corners.
        var mean = (ca + cb + cc) / 3f;
        st.SetNormal(normal); st.SetColor(mean); st.AddVertex(a);
        st.SetNormal(normal); st.SetColor(mean); st.AddVertex(b);
        st.SetNormal(normal); st.SetColor(mean); st.AddVertex(c);
    }

    /// <summary>
    /// Clumps of low-poly conifers on the lower slopes, as the map's own forests would go on: a few thousand cones in one
    /// multimesh. None on the berm, the rock or the sea.
    /// </summary>
    private static MultiMeshInstance3D Woods(Map map, Shape shape, SurroundingsPalette palette)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(map.Width * 7919 + map.Height) };
        var spots = new List<(Vector3 At, float Scale, Color Color)>();
        const float step = 1.6f;
        for (float z = -40; z <= map.Height + 40; z += step)
            for (float x = -40; x <= map.Width + 40; x += step)
            {
                if (x > -2 && x < map.Width + 2 && z > -2 && z < map.Height + 2) continue;
                float px = x + rng.RandfRange(-0.7f, 0.7f), pz = z + rng.RandfRange(-0.7f, 0.7f);
                if (shape.TreeHeight(px, pz, rng.Randf()) is not { } h) continue;
                var tint = palette.Woods.Lerp(palette.Highland, rng.Randf() * 0.5f) * rng.RandfRange(0.85f, 1.1f);
                spots.Add((new Vector3(px, h - 0.1f, pz), rng.RandfRange(0.6f, 1.45f), new Color(tint, 1f)));
            }
        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.6f, Height = 1.9f, RadialSegments = 6, Rings = 1 },
            InstanceCount = spots.Count,
        };
        for (int i = 0; i < spots.Count; i++)
        {
            var (at, scale, color) = spots[i];
            var basis = Basis.Identity.Rotated(Vector3.Up, rng.Randf() * Mathf.Tau).Scaled(new Vector3(scale, scale * rng.RandfRange(0.9f, 1.3f), scale));
            multimesh.SetInstanceTransform(i, new Transform3D(basis, at + new Vector3(0, 0.95f * scale, 0)));
            multimesh.SetInstanceColor(i, color);
        }
        return new MultiMeshInstance3D
        {
            Name = "SurroundingsWoods", Multimesh = multimesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f },
        };
    }

    /// <summary>The open sea past the edges that are water: four bands around the map, at the lakes' level.</summary>
    private static MeshInstance3D Sea(Map map, SurroundingsPalette palette)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float w = map.Width, h = map.Height, m = Margin, y = TerrainBuilder.WaterLevel;
        Rect2[] bands =
        [
            new(-m, -m, w + 2 * m, m), new(-m, h, w + 2 * m, m),
            new(-m, 0, m, h), new(w, 0, m, h),
        ];
        foreach (var r in bands)
        {
            Vector3 a = new(r.Position.X, y, r.Position.Y), b = new(r.End.X, y, r.Position.Y), c = new(r.End.X, y, r.End.Y), d = new(r.Position.X, y, r.End.Y);
            foreach (var v in new[] { a, b, c, a, c, d }) { st.SetNormal(Vector3.Up); st.AddVertex(v); }
        }
        var mat = new StandardMaterial3D
        {
            AlbedoColor = palette.Water, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f, Metallic = 0.1f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        return new MeshInstance3D { Name = "SurroundingsSea", Mesh = st.Commit(), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>Height and colour of the scenery at a point outside the map, from the nearest stretch of edge.</summary>
    private sealed class Shape
    {
        private readonly Map _map;
        private readonly SurroundingsPalette _p;
        private readonly FastNoiseLite _hills, _ridges, _tint, _woods;
        /// <summary>Share of water along each edge tile and its neighbours, by edge: north, south, west, east.</summary>
        private readonly float[][] _sea;
        public bool HasSea { get; }

        public Shape(Map map, SurroundingsPalette palette)
        {
            _map = map;
            _p = palette;
            int seed = map.Width * 17 + map.Height;
            _hills = new FastNoiseLite { Seed = seed, Frequency = 0.07f, FractalOctaves = 3 };
            _ridges = new FastNoiseLite { Seed = seed + 1, Frequency = 0.035f, FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 3 };
            _tint = new FastNoiseLite { Seed = seed + 2, Frequency = 0.05f };
            _woods = new FastNoiseLite { Seed = seed + 3, Frequency = 0.06f, FractalOctaves = 2 };
            _sea =
            [
                EdgeWater(map.Width, x => (x, 0), x => (x, 1)),
                EdgeWater(map.Width, x => (x, map.Height - 1), x => (x, map.Height - 2)),
                EdgeWater(map.Height, z => (0, z), z => (1, z)),
                EdgeWater(map.Height, z => (map.Width - 1, z), z => (map.Width - 2, z)),
            ];
            foreach (var edge in _sea)
                foreach (float s in edge)
                    if (s > 0.3f) HasSea = true;
        }

        /// <summary>Water share of the two outer rows, smoothed over 7 tiles along the edge, so a lone pond does not open a sea.</summary>
        private float[] EdgeWater(int length, System.Func<int, (int, int)> outer, System.Func<int, (int, int)> inner)
        {
            var raw = new float[length];
            for (int i = 0; i < length; i++)
            {
                var (ox, oy) = outer(i);
                var (ix, iy) = inner(i);
                raw[i] = ((_map.GetTerrain(ox, oy) == Terrain.Water ? 1f : 0f) + (_map.GetTerrain(ix, iy) == Terrain.Water ? 1f : 0f)) / 2f;
            }
            var smooth = new float[length];
            for (int i = 0; i < length; i++)
            {
                float sum = 0;
                int n = 0;
                for (int k = -3; k <= 3; k++)
                    if (i + k >= 0 && i + k < length) { sum += raw[i + k]; n++; }
                smooth[i] = sum / n;
            }
            return smooth;
        }

        /// <summary>How much of the nearest edge is sea, weighted between the two edges near a corner.</summary>
        private float SeaAt(float x, float z)
        {
            float w = _map.Width, h = _map.Height;
            int ix = Mathf.Clamp((int)x, 0, _map.Width - 1), iz = Mathf.Clamp((int)z, 0, _map.Height - 1);
            float outX = x < 0 ? -x : x > w ? x - w : 0f, outZ = z < 0 ? -z : z > h ? z - h : 0f;
            float fromZ = z < h / 2 ? _sea[0][ix] : _sea[1][ix];
            float fromX = x < w / 2 ? _sea[2][iz] : _sea[3][iz];
            if (outX <= 0) return fromZ;
            if (outZ <= 0) return fromX;
            float k = outX / (outX + outZ);
            return Mathf.Lerp(fromZ, fromX, k);
        }

        /// <summary>The ground height where a tree stands, or null: in a wood clump, on land, below the rock line.</summary>
        public float? TreeHeight(float x, float z, float chance)
        {
            float w = _map.Width, h = _map.Height;
            float dx = x < 0 ? -x : x > w ? x - w : 0f, dz = z < 0 ? -z : z > h ? z - h : 0f;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 2.5f || SeaAt(x, z) > 0.3f) return null;
            float density = Mathf.SmoothStep(0.0f, 0.35f, _woods.GetNoise2D(x, z)) * (1f - Mathf.SmoothStep(24f, 40f, d));
            if (chance > density * 0.85f) return null;
            var (height, _) = At(x, z);
            return height < 3.2f ? height : null;
        }

        public (float Height, Color Color) At(float x, float z)
        {
            float w = _map.Width, h = _map.Height;
            float dx = x < 0 ? -x : x > w ? x - w : 0f, dz = z < 0 ? -z : z > h ? z - h : 0f;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            // The south edge is under the camera: its mountains stay low; the corners blend the two sides.
            float southness = z > h ? Mathf.Clamp(dz / Mathf.Max(d, 0.01f), 0f, 1f) : 0f;
            float mountainScale = Mathf.Lerp(1f, SouthMountains, southness);

            float sea = Mathf.SmoothStep(0.25f, 0.75f, SeaAt(x, z));
            var (landH, landC) = Land(x, z, d, mountainScale);
            var (seaH, seaC) = Sea(x, z, d);
            float height = Mathf.Lerp(landH, seaH, sea);
            var color = landC.Lerp(seaC, sea);
            // Further out, the colours grey into the haze; the scene's own fog finishes the job.
            color = color.Lerp(_p.Haze, Mathf.SmoothStep(18f, Margin, d) * 0.4f);
            return (height, color);
        }

        private (float, Color) Land(float x, float z, float d, float mountainScale)
        {
            // A dark berm one tile wide marks the edge: the ground dips, then climbs.
            if (d <= 0.01f) return (-0.08f, _p.Border);
            float hills = Mathf.SmoothStep(1f, 12f, d) * (0.8f + 1.6f * (_hills.GetNoise2D(x, z) + 1f) * 0.5f);
            float ridge = (_ridges.GetNoise2D(x, z) + 1f) * 0.5f;
            float mountains = Mathf.SmoothStep(10f, 40f, d) * _p.MountainHeight * (0.35f + 0.65f * ridge) * mountainScale;
            float height = (d < 1.5f ? -0.18f + 0.12f * d : 0f) + hills + mountains;
            float t = (_tint.GetNoise2D(x, z) + 1f) * 0.5f;
            var grass = _p.Lowland.Lerp(_p.Highland, Mathf.Clamp(height / 4f, 0f, 1f) * 0.8f + t * 0.2f);
            float rocky = Mathf.SmoothStep(3.5f, 7f, height);
            var c = grass.Lerp(_p.Rock.Lerp(_p.Highland, t * 0.3f), rocky);
            c = c.Lerp(_p.Peak, Mathf.SmoothStep(_p.MountainHeight * 0.62f, _p.MountainHeight * 0.8f, height));
            if (d < 1.5f) c = _p.Border.Lerp(c, d / 1.5f);
            return (height, c);
        }

        private (float, Color) Sea(float x, float z, float d)
        {
            float depth = Mathf.SmoothStep(0f, 10f, d);
            // Above the dark plane TerrainBuilder lays under everything (y = -0.7), like the lake beds.
            float height = Mathf.Lerp(-0.36f, -0.62f, depth) + _hills.GetNoise2D(x, z) * 0.03f;
            return (height, _p.Shore.Lerp(_p.Seabed, Mathf.SmoothStep(0f, 3f, d)));
        }
    }
}
