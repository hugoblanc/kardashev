using System;
using System.Collections.Generic;
using Godot;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space;

/// <summary>Primitives of the space mock-up: faceted spheres, rings, glows, labels and the starry environment.</summary>
public static class SpaceKit
{
    /// <summary>Unit icosphere as a list of triangles. Subdivision n gives 20 * 4^n faces.</summary>
    public static List<(Vector3 A, Vector3 B, Vector3 C)> Icosphere(int subdivisions)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] v =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        int[] f =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ];
        var tris = new List<(Vector3, Vector3, Vector3)>();
        for (int i = 0; i < f.Length; i += 3) tris.Add((v[f[i]].Normalized(), v[f[i + 1]].Normalized(), v[f[i + 2]].Normalized()));
        for (int s = 0; s < subdivisions; s++)
        {
            var next = new List<(Vector3, Vector3, Vector3)>(tris.Count * 4);
            foreach (var (a, b, c) in tris)
            {
                var ab = (a + b).Normalized();
                var bc = (b + c).Normalized();
                var ca = (c + a).Normalized();
                next.Add((a, ab, ca));
                next.Add((b, bc, ab));
                next.Add((c, ca, bc));
                next.Add((ab, bc, ca));
            }
            tris = next;
        }
        return tris;
    }

    /// <summary>
    /// Flat-shaded sphere: each vertex is pushed out by <paramref name="height"/> (relative to the radius), each face
    /// takes the colour of its centre. Faces whose colour has alpha 0 are skipped (cloud shells).
    /// </summary>
    public static ArrayMesh Faceted(int subdivisions, float radius, Func<Vector3, float> height, Func<Vector3, Color> color)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var cache = new Dictionary<Vector3, Vector3>();
        Vector3 P(Vector3 d)
        {
            if (!cache.TryGetValue(d, out var p)) cache[d] = p = d * radius * (1f + height(d));
            return p;
        }
        foreach (var (a, b, c) in Icosphere(subdivisions))
        {
            var col = color((a + b + c).Normalized());
            if (col.A <= 0f) continue;
            Vector3 pa = P(a), pb = P(b), pc = P(c);
            var n = (pc - pa).Cross(pb - pa).Normalized();
            if (n.Dot(pa) < 0) n = -n;
            foreach (var p in new[] { pa, pc, pb })
            {
                st.SetNormal(n);
                st.SetColor(col);
                st.AddVertex(p);
            }
        }
        return st.Commit();
    }

    public static StandardMaterial3D VertexColor(float roughness = 0.9f, bool transparent = false) => new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = roughness,
        Transparency = transparent ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
    };

    /// <summary>A flat annulus in the XZ plane, unshaded: orbits and belts. Width in world units.</summary>
    public static MeshInstance3D Ring(float radius, float width, Color color, int segments = 160)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Tau * i / segments, a1 = Mathf.Tau * (i + 1) / segments;
            Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 i0 = Dir(a0) * (radius - width / 2), o0 = Dir(a0) * (radius + width / 2);
            Vector3 i1 = Dir(a1) * (radius - width / 2), o1 = Dir(a1) * (radius + width / 2);
            foreach (var p in new[] { i0, o0, o1, i0, o1, i1 }) st.AddVertex(p);
        }
        var m = Flat(color);
        return new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>Unshaded, double-sided, transparent colour, drawn without writing depth (overlays, orbits).</summary>
    public static StandardMaterial3D Flat(Color color, bool additive = false) => new()
    {
        AlbedoColor = color,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
    };

    public static StandardMaterial3D Emissive(Color color, float energy) => new()
    {
        AlbedoColor = color,
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = energy,
        Roughness = 0.6f,
    };

    private static GradientTexture2D? _glowTexture;

    /// <summary>A soft radial glow, always facing the camera: suns, stars, halos.</summary>
    public static MeshInstance3D Glow(float size, Color color)
    {
        _glowTexture ??= new GradientTexture2D
        {
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0f),
            Width = 128,
            Height = 128,
            Gradient = new Gradient
            {
                Offsets = [0f, 0.18f, 0.5f, 1f],
                Colors = [new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 0)],
            },
        };
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = _glowTexture,
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        return new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(size, size) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>A name that keeps its size on screen whatever the zoom, readable over stars and planets.</summary>
    public static Label3D Label(string text, Color color, int fontSize = 24, float pixelSize = 0.0011f, bool throughWalls = true) => new()
    {
        Text = text,
        Font = UiTheme.Bold,
        FontSize = fontSize,
        PixelSize = pixelSize,
        FixedSize = true,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        NoDepthTest = throughWalls,
        Modulate = color,
        OutlineSize = 10,
        OutlineModulate = new Color(0.02f, 0.03f, 0.05f, 0.9f),
        RenderPriority = 10,
        OutlineRenderPriority = 9,
    };

    /// <summary>Black space with a star field and a faint galactic band, a cold fill light and the game's tone mapping.</summary>
    public static WorldEnvironment SpaceEnvironment(float ambient = 0.10f)
    {
        var sky = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = @"
shader_type sky;
float hash(vec3 p) { return fract(sin(dot(p, vec3(12.9898, 78.233, 37.719))) * 43758.5453); }
float stars(vec3 d, float scale, float density) {
    vec3 p = d * scale;
    vec3 cell = floor(p);
    float h = hash(cell);
    if (h < 1.0 - density) return 0.0;
    vec3 c = vec3(hash(cell + 1.7), hash(cell + 3.1), hash(cell + 5.3)) * 0.6 + 0.2;
    float r = length(fract(p) - c);
    return smoothstep(0.09, 0.0, r) * (0.35 + 0.65 * (h - (1.0 - density)) / density);
}
void sky() {
    vec3 d = EYEDIR;
    float band = exp(-pow(dot(d, normalize(vec3(0.25, 0.9, 0.35))), 2.0) * 9.0);
    vec3 c = vec3(0.006, 0.009, 0.018) + vec3(0.030, 0.034, 0.050) * band;
    float s = stars(d, 180.0, 0.020) + stars(d, 420.0, 0.012 + 0.03 * band) * 0.6;
    vec3 tint = mix(vec3(0.75, 0.85, 1.0), vec3(1.0, 0.9, 0.75), hash(floor(d * 180.0) + 9.0));
    COLOR = c + tint * s * 1.4;
}",
            },
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky, ProcessMode = Sky.ProcessModeEnum.Quality },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.55f, 0.65f, 0.85f),
            AmbientLightEnergy = ambient,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 6f,
            GlowEnabled = true,
            GlowIntensity = 0.7f,
            GlowBloom = 0.08f,
            GlowHdrThreshold = 1.0f,
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.08f,
            AdjustmentContrast = 1.04f,
        };
        return new WorldEnvironment { Environment = env };
    }

    /// <summary>The sun of a space scene: a white key light coming from <paramref name="from"/>.</summary>
    public static DirectionalLight3D Sun(Vector3 from, float energy = 1.5f)
    {
        var light = new DirectionalLight3D { LightColor = new Color(1f, 0.96f, 0.9f), LightEnergy = energy, ShadowEnabled = false };
        light.LookAtFromPosition(from, Vector3.Zero, Mathf.Abs(from.Normalized().Y) > 0.95f ? Vector3.Forward : Vector3.Up);
        return light;
    }

    /// <summary>Additive rim of an atmosphere, brighter on the day side.</summary>
    public static MeshInstance3D Atmosphere(float radius, Color color, Vector3 sunDirection)
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;
uniform vec3 tint;
uniform vec3 sun_dir;
varying vec3 wnormal;
void vertex() { wnormal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz); }
void fragment() {
    float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
    float day = smoothstep(-0.35, 0.45, dot(wnormal, normalize(sun_dir)));
    ALBEDO = tint * rim * (0.15 + 1.3 * day);
}",
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("tint", color);
        mat.SetShaderParameter("sun_dir", sunDirection);
        return new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 96, Rings = 48 },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>Thin box between two points: beams, routes, space elevator cables.</summary>
    public static MeshInstance3D Segment(Vector3 a, Vector3 b, float width, Material material)
    {
        float len = a.DistanceTo(b);
        var mi = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(width, width, len) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var mid = (a + b) / 2;
        var dir = (b - a).Normalized();
        var up = Mathf.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up;
        mi.Transform = new Transform3D(Basis.LookingAt(dir, up), mid);
        return mi;
    }
}
