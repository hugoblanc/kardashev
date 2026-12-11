using System.Collections.Generic;
using Godot;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// The biomes of the Earth (docs/design/rapport-biomes.md): ground colour per climate and altitude, rocks capped with snow or sand,
/// decor props (cacti, ferns, termite mounds...) and the ice sheet of the lakes that freeze in winter.
/// A temperate tile keeps the meadow of the flat maps, so a continent looks as it did.
/// </summary>
public static partial class TerrainBuilder
{
    /// <summary>Ground colour of one tile's climate at a point, before the per-vertex shimmer.</summary>
    private static Color BiomeColor(Field f, Biome biome, int elevation, float x, float y)
    {
        float large = Mathf.SmoothStep(-0.4f, 0.6f, f.Large.GetNoise2D(x, y));
        float patch = Mathf.Clamp(f.Patches.GetNoise2D(x, y) * 0.9f, 0f, 0.45f);
        switch (biome)
        {
            case Biome.Desert:
            {
                var sand = new Color(0.80f, 0.66f, 0.43f).Lerp(new Color(0.87f, 0.75f, 0.52f), large);
                // Mesas and high dunes turn to red sandstone.
                return sand.Lerp(new Color(0.70f, 0.45f, 0.30f), Mathf.SmoothStep(26f, 40f, elevation) * 0.8f);
            }
            case Biome.Beach:
                return new Color(0.84f, 0.78f, 0.58f).Lerp(new Color(0.78f, 0.72f, 0.52f), patch);
            case Biome.Oasis:
                return new Color(0.27f, 0.50f, 0.20f).Lerp(new Color(0.36f, 0.56f, 0.22f), large);
            case Biome.Tundra:
            {
                // Snow with patches of grey-green moss showing through.
                var snow = new Color(0.86f, 0.89f, 0.92f).Lerp(new Color(0.78f, 0.82f, 0.86f), large);
                return snow.Lerp(new Color(0.50f, 0.56f, 0.47f), Mathf.SmoothStep(0.15f, 0.45f, patch) * 0.75f);
            }
            case Biome.Jungle:
                return new Color(0.14f, 0.34f, 0.13f).Lerp(new Color(0.22f, 0.42f, 0.15f), large).Lerp(new Color(0.30f, 0.26f, 0.16f), patch * 0.5f);
            case Biome.Savanna:
            {
                var grass = new Color(0.72f, 0.62f, 0.33f).Lerp(new Color(0.60f, 0.56f, 0.30f), large);
                return grass.Lerp(new Color(0.64f, 0.40f, 0.26f), patch * 0.9f);
            }
            case Biome.Alpine:
            {
                // Meadows low down, then scree, bare rock and snow on the crests.
                var meadow = new Color(0.30f, 0.46f, 0.25f).Lerp(new Color(0.40f, 0.52f, 0.30f), large);
                var scree = new Color(0.52f, 0.52f, 0.46f).Lerp(new Color(0.46f, 0.47f, 0.42f), patch * 2f);
                var c = meadow.Lerp(scree, Mathf.SmoothStep(34f, 58f, elevation));
                return c.Lerp(new Color(0.92f, 0.94f, 0.97f), Mathf.SmoothStep(66f, 80f, elevation));
            }
            default:
                return f.Grass(x, y);
        }
    }

    /// <summary>Ground colour at vertex (vx, vy): the climates of the tiles around it blended, so biomes fade into each other.</summary>
    private static Color GroundColor(Field f, int vx, int vy)
    {
        var map = f.Map;
        if (map.BiomeAt(Mathf.Min(vx, map.Width - 1), Mathf.Min(vy, map.Height - 1)) == Biome.Temperate && !map.HasRelief)
            return f.Grass(vx, vy);
        var sum = new Color(0, 0, 0, 0);
        int n = 0;
        for (int dy = -1; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
            {
                int tx = Mathf.Clamp(vx + dx, 0, map.Width - 1), ty = Mathf.Clamp(vy + dy, 0, map.Height - 1);
                var c = BiomeColor(f, map.BiomeAt(tx, ty), map.Elevation(tx, ty), vx, vy);
                sum = new Color(sum.R + c.R, sum.G + c.G, sum.B + c.B);
                n++;
            }
        return new Color(sum.R / n, sum.G / n, sum.B / n);
    }

    /// <summary>
    /// The terrain as drawn: a lake that freezes is always water, the ice being the water's material. The ground is built
    /// once, and may be built in winter (a save or a reconnection replayed up to then), so it never draws ice as land.
    /// </summary>
    private static Terrain Drawn(Map map, int x, int y) => map.Has(x, y, TileFeature.Freezes) ? Terrain.Water : map.GetTerrain(x, y);

    /// <summary>
    /// Bare rock on steep ground and snow on the heights, after the heights are known: the faces of cliffs, mesas and crests
    /// read as stone, and every peak above <see cref="SnowLine"/> as white, whatever the climate (but the hot ones).
    /// </summary>
    private static void ShadeSlopes(Map map, float[] heights, Color[] colors)
    {
        int vw = map.Width + 1, vh = map.Height + 1;
        for (int vy = 1; vy < vh - 1; vy++)
            for (int vx = 1; vx < vw - 1; vx++)
            {
                int i = vy * vw + vx;
                float h = heights[i];
                float steep = Mathf.Max(Mathf.Max(Mathf.Abs(h - heights[i - 1]), Mathf.Abs(h - heights[i + 1])),
                    Mathf.Max(Mathf.Abs(h - heights[i - vw]), Mathf.Abs(h - heights[i + vw])));
                int tx = Mathf.Min(vx, map.Width - 1), ty = Mathf.Min(vy, map.Height - 1);
                var biome = map.BiomeAt(tx, ty);
                bool hot = biome is Biome.Desert or Biome.Savanna or Biome.Oasis or Biome.Beach;
                var stone = hot ? new Color(0.66f, 0.44f, 0.30f) : biome == Biome.Tundra ? new Color(0.56f, 0.58f, 0.60f) : new Color(0.50f, 0.49f, 0.45f);
                var c = colors[i].Lerp(stone * (0.94f + Hash(vx + 3, vy + 5) * 0.12f), Mathf.SmoothStep(0.35f, 0.95f, steep) * 0.85f);
                if (!hot) c = c.Lerp(new Color(0.93f, 0.95f, 0.98f), Mathf.SmoothStep(SnowLine, SnowLine + 0.8f, h) * Mathf.Clamp(1.2f - steep, 0.35f, 1f));
                colors[i] = c;
            }
    }

    /// <summary>Height above which peaks are white (metres): the crests of the mountains, not the plateaus.</summary>
    private const float SnowLine = 6.2f;

    /// <summary>Ground lift of a vertex: the mean elevation of the land tiles around it (water lies at 0).</summary>
    private static float VertexLift(Map map, int vx, int vy)
    {
        if (!map.HasRelief) return 0f;
        float sum = 0f;
        int n = 0;
        for (int dy = -1; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
            {
                int tx = Mathf.Clamp(vx + dx, 0, map.Width - 1), ty = Mathf.Clamp(vy + dy, 0, map.Height - 1);
                if (Drawn(map, tx, ty) == Terrain.Water || map.Has(tx, ty, TileFeature.Ford)) continue;
                sum += map.Elevation(tx, ty) * GroundHeight.MetresPerUnit;
                n++;
            }
        return n == 0 ? 0f : sum / n;
    }

    /// <summary>Colour of a rock's upward faces and how much of it: moss in the meadows, snow up high and in the north, sand in the desert.</summary>
    private static Color RockCap(Map map, int x, int y)
    {
        var biome = map.BiomeAt(x, y);
        int h = map.Elevation(x, y);
        return biome switch
        {
            Biome.Tundra => new Color(0.90f, 0.93f, 0.96f, 0.85f),
            Biome.Alpine when h >= 62 => new Color(0.92f, 0.94f, 0.97f, 0.9f),
            Biome.Alpine => new Color(0.30f, 0.36f, 0.24f, 0.35f),
            Biome.Desert or Biome.Beach => new Color(0.84f, 0.72f, 0.50f, 0.55f),
            Biome.Savanna => new Color(0.70f, 0.58f, 0.32f, 0.45f),
            Biome.Jungle => new Color(0.10f, 0.26f, 0.08f, 0.8f),
            _ => new Color(0.11f, 0.2f, 0.07f, 0.6f),
        };
    }

    /// <summary>Stone colour of a rock: sandstone in hot climates, grey granite elsewhere.</summary>
    private static Color RockStone(Map map, int x, int y, RandomNumberGenerator rng)
    {
        float g = rng.RandfRange(0.46f, 0.6f);
        float warm = rng.RandfRange(-0.015f, 0.02f);
        return map.BiomeAt(x, y) switch
        {
            Biome.Desert or Biome.Beach or Biome.Oasis => new Color(g * 1.45f, g * 1.05f, g * 0.72f),
            Biome.Savanna => new Color(g * 1.3f, g * 0.9f, g * 0.66f),
            Biome.Jungle => new Color(g * 0.8f, g * 0.84f, g * 0.78f),
            _ => new Color(g + warm, g * 0.97f, g * 0.92f - warm),
        };
    }

    // Decor props ---------------------------------------------------------------------------------

    /// <summary>The props of each climate (art/models/decor_biomes.py) and how many per tile, on average.</summary>
    private static readonly Dictionary<Biome, (string[] Props, float PerTile)> PropsOf = new()
    {
        [Biome.Desert] = (["prop_cactus_tall", "prop_cactus_round", "prop_dry_bush", "prop_dry_bush", "prop_sand_rock"], 0.12f),
        [Biome.Oasis] = (["prop_fern", "prop_jungle_bush"], 0.25f),
        [Biome.Tundra] = (["prop_snow_rock", "prop_snow_bush"], 0.08f),
        [Biome.Jungle] = (["prop_fern", "prop_jungle_bush", "prop_jungle_bush"], 0.3f),
        [Biome.Savanna] = (["prop_tall_grass", "prop_tall_grass", "prop_dry_bush", "prop_termite_mound"], 0.12f),
        [Biome.Alpine] = (["prop_alpine_rock", "prop_alpine_rock", "prop_snow_bush"], 0.06f),
        [Biome.Beach] = (["prop_driftwood", "prop_shell_rock"], 0.05f),
    };

    /// <summary>Tuft colour: the ground's own, so a savanna's tufts are golden and a jungle's dark.</summary>
    private static Color TuftColor(Field f, float x, float y)
    {
        int tx = Mathf.Clamp((int)x, 0, f.Map.Width - 1), ty = Mathf.Clamp((int)y, 0, f.Map.Height - 1);
        return BiomeColor(f, f.Map.BiomeAt(tx, ty), f.Map.Elevation(tx, ty), x, y);
    }

    /// <summary>Whether this tile or a neighbour is a ford, so the water surface covers it.</summary>
    private static bool NearFord(Map map, int x, int y)
    {
        if (!map.HasFeatures) return false;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (map.Has(x + dx, y + dy, TileFeature.Ford)) return true;
        return false;
    }

    /// <summary>Whether a biome lets the meadow's tufts and flowers grow.</summary>
    private static bool Meadow(Biome biome) => biome is Biome.Temperate or Biome.Oasis or Biome.Jungle or Biome.Savanna or Biome.Alpine;

    /// <summary>
    /// Decor props, one multimesh per prop and chunk of the map, hidden like the details on unexplored and occupied tiles.
    /// Each surface keeps its colour from the model, in a material that reads the fog and occupancy textures.
    /// </summary>
    private static Node3D? Props(Map map, Field f, Texture2D fog, Texture2D occupancy)
    {
        if (map.BiomeAt(0, 0) == Biome.Temperate && !map.HasRelief) return null;
        // Read like the models (GlbModel): the .glb files are kept as they are, not imported.
        var doc = new GltfDocument();
        var state = new GltfState();
        if (doc.AppendFromFile("res://assets/models/decor_biomes.glb", state) != Error.Ok || doc.GenerateScene(state) is not Node3D scene)
        {
            GD.PushError("Modèle res://assets/models/decor_biomes.glb illisible : lancer art/build.sh decor_biomes");
            return null;
        }
        var meshes = new Dictionary<string, Mesh>();
        foreach (var node in scene.FindChildren("prop_*", "MeshInstance3D", true, false))
            if (node is MeshInstance3D { Mesh: { } mesh } mi) meshes[mi.Name] = PropMesh(mesh, map, fog, occupancy);
        scene.Free();

        var rng = new RandomNumberGenerator { Seed = (ulong)(map.Width * 6151 + 29) };
        var chunks = new Dictionary<(int, int, string), List<Transform3D>>();
        for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                if (Drawn(map, x, y) == Terrain.Water || map.FeatureAt(x, y) != TileFeature.None) continue;
                var biome = map.BiomeAt(x, y);
                if (!PropsOf.TryGetValue(biome, out var props)) continue;
                // Props gather in thickets where the patch noise is high (jungle undergrowth, desert scrub), sparse elsewhere.
                float thicket = Mathf.SmoothStep(0.05f, 0.4f, f.Meadows.GetNoise2D(x * 1.3f, y * 1.3f));
                float perTile = props.PerTile * (1f + thicket * (biome is Biome.Jungle ? 5f : 3f)) * (Drawn(map, x, y) == Terrain.Rock ? 0.4f : 1f);
                for (int n = (int)perTile + (rng.Randf() < perTile - (int)perTile ? 1 : 0); n > 0; n--)
                {
                    var key = props.Props[rng.RandiRange(0, props.Props.Length - 1)];
                    if (!meshes.ContainsKey(key)) continue;
                    float px = x + rng.RandfRange(0.1f, 0.9f), pz = y + rng.RandfRange(0.1f, 0.9f);
                    int tx = (int)px, tz = (int)pz;
                    var at = f.PointAt(tx, tz, px - tx, pz - tz) - new Vector3(0, 0.01f, 0);
                    // A thicket's plants grow taller; they stay under a soldier's height (props hide on occupied tiles only).
                    float scale = rng.RandfRange(0.8f, 1.2f) * (1f + thicket * (biome is Biome.Jungle ? 0.9f : 0.4f));
                    var basis = new Basis(Vector3.Up, rng.RandfRange(0, Mathf.Tau)).Scaled(Vector3.One * scale);
                    var chunk = (x / ChunkTiles, y / ChunkTiles, key);
                    if (!chunks.TryGetValue(chunk, out var list)) chunks[chunk] = list = new();
                    list.Add(new Transform3D(basis, at));
                }
            }

        var root = new Node3D { Name = "Props" };
        foreach (var ((cx, cy, key), list) in chunks)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = meshes[key], InstanceCount = list.Count };
            for (int i = 0; i < list.Count; i++) mm.SetInstanceTransform(i, list[i]);
            root.AddChild(new MultiMeshInstance3D { Name = $"{key}_{cx}_{cy}", Multimesh = mm });
        }
        return root;
    }

    /// <summary>A copy of a prop's mesh whose every surface takes the fog-aware prop material, in the surface's own colour.</summary>
    private static Mesh PropMesh(Mesh mesh, Map map, Texture2D fog, Texture2D occupancy)
    {
        var copy = (Mesh)mesh.Duplicate();
        for (int i = 0; i < copy.GetSurfaceCount(); i++)
        {
            var color = copy.SurfaceGetMaterial(i) is BaseMaterial3D m ? m.AlbedoColor : new Color(0.5f, 0.5f, 0.5f);
            var mat = new ShaderMaterial { Shader = PropShader };
            mat.SetShaderParameter("albedo", color);
            mat.SetShaderParameter("fog_tex", fog);
            mat.SetShaderParameter("occ_tex", occupancy);
            mat.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
            copy.SurfaceSetMaterial(i, mat);
        }
        return copy;
    }

    private static Shader? _propShader;

    private static Shader PropShader => _propShader ??= new Shader
    {
        Code = @"
shader_type spatial;
uniform vec4 albedo : source_color;
uniform sampler2D fog_tex : filter_nearest, repeat_disable;
uniform sampler2D occ_tex : filter_nearest, repeat_disable;
uniform vec2 map_size;
void vertex() {
    vec2 tile = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz / map_size;
    if (textureLod(fog_tex, tile, 0.0).r < 0.25 || textureLod(occ_tex, tile, 0.0).r > 0.5) VERTEX = vec3(0.0);
}
void fragment() {
    ALBEDO = albedo.rgb;
    ROUGHNESS = 0.9;
}",
    };

    // Ice -------------------------------------------------------------------------------------------

    /// <summary>
    /// The surface of the water that freezes (tundra, mixed maps): water in summer, ice while the simulation keeps the lakes
    /// frozen, fading over a second. A few checks a second of one of its tiles, since every lake freezes and thaws at once.
    /// </summary>
    private static MeshInstance3D? FreezingWater(Map map, Field f)
    {
        if (!map.HasFeatures || WaterMesh(map, f, freezing: true) is not { } mesh) return null;
        (int X, int Y)? probe = null;
        for (int y = 0; y < map.Height && probe == null; y++)
            for (int x = 0; x < map.Width && probe == null; x++)
                if (map.Has(x, y, TileFeature.Freezes)) probe = (x, y);
        var (px, py) = probe!.Value;
        var mat = WaterMaterial();
        float ice = map.Has(px, py, TileFeature.Ice) ? 1f : 0f;
        mat.SetShaderParameter("ice", ice);
        var surface = new MeshInstance3D { Name = "FreezingWater", Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var timer = new Timer { Name = "IceRefresh", WaitTime = 0.05, Autostart = true };
        timer.Timeout += () =>
        {
            float goal = map.Has(px, py, TileFeature.Ice) ? 1f : 0f;
            if (ice == goal) return;
            ice = Mathf.MoveToward(ice, goal, 0.05f);
            mat.SetShaderParameter("ice", ice);
        };
        surface.AddChild(timer);
        return surface;
    }

    private static bool NearFeature(Map map, int x, int y, TileFeature feature)
    {
        if (!map.HasFeatures) return false;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (map.Has(x + dx, y + dy, feature)) return true;
        return false;
    }

    /// <summary>Minimap colour of a tile: its climate, lighter up high; fords and freezing water stand out.</summary>
    private static Color MinimapColor(Map map, int x, int y)
    {
        var t = Drawn(map, x, y);
        if (map.Has(x, y, TileFeature.Ice)) return new Color(0.80f, 0.90f, 0.96f);
        if (map.Has(x, y, TileFeature.Ford)) return new Color(0.36f, 0.58f, 0.62f);
        if (t == Terrain.Water) return new Color(0.12f, 0.36f, 0.52f);
        if (t == Terrain.Rock) return map.BiomeAt(x, y) is Biome.Desert or Biome.Savanna ? new Color(0.60f, 0.44f, 0.32f) : new Color(0.50f, 0.48f, 0.45f);
        var c = map.BiomeAt(x, y) switch
        {
            Biome.Desert => new Color(0.80f, 0.68f, 0.45f),
            Biome.Beach => new Color(0.84f, 0.78f, 0.58f),
            Biome.Oasis => new Color(0.27f, 0.50f, 0.20f),
            Biome.Tundra => new Color(0.82f, 0.85f, 0.88f),
            Biome.Jungle => new Color(0.16f, 0.36f, 0.14f),
            Biome.Savanna => new Color(0.68f, 0.60f, 0.32f),
            Biome.Alpine => map.Elevation(x, y) >= 66 ? new Color(0.90f, 0.92f, 0.95f) : new Color(0.32f, 0.46f, 0.26f),
            _ => new Color(0.28f, 0.44f, 0.2f),
        };
        return c.Lightened(Mathf.Clamp(map.Elevation(x, y) / 240f, 0f, 0.25f));
    }
}
