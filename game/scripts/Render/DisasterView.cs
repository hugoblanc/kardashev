using System.Collections.Generic;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// The climate disasters of the Earth (biomes v2, rapport-biomes-v2.md). From the warning, each threatened zone is a disc laid on
/// the ground in the disaster's colour, with a dashed pulsing rim; when it strikes, the disc becomes the disaster itself (water
/// that rises, heat haze, mud, embers, a swirl of wind) with particles above it (flames and smoke, rain, rising heat).
/// A zone shows to its owner and allies, to a spectator, and to anyone who has it in sight: the disc marks where a base is.
/// </summary>
public sealed partial class DisasterView : Node3D
{
    /// <summary>Spacing of the disc's vertices, in tiles: fine enough to follow the relief.</summary>
    private const float Step = 0.5f;
    /// <summary>Seconds the flood takes to rise to its full height.</summary>
    private const float FloodRise = 5f;
    private Simulation _sim = null!;
    private FogOfWar _fog = null!;
    private int _player;
    private Map _map = null!;
    private (int Tick, int Def) _shownWarning = (-1, -1);
    private readonly List<(DisasterZone Zone, MeshInstance3D Disc, ShaderMaterial Mat, List<CpuParticles3D> Particles)> _zones = new();
    private static Shader? _shader;

    public static DisasterView Create(Simulation sim, int player, FogOfWar fog) =>
        new() { Name = "Disasters", _sim = sim, _player = player, _fog = fog, _map = sim.Theatres[Simulation.Ground].Map };

    /// <summary>Zones drawn this frame, for the self-test.</summary>
    public int ZonesShown { get; private set; }

    public override void _Process(double delta)
    {
        var def = _sim.Disaster;
        if (def == null) { Clear(); return; }
        if (_shownWarning != (_sim.DisasterWarnTick, def.Index)) Build(def);
        bool striking = _sim.DisasterStriking;
        float elapsed = striking ? (_sim.Tick - _sim.DisasterStartTick) / (float)Simulation.TicksPerSecond : 0f;
        ZonesShown = 0;
        foreach (var (zone, disc, mat, particles) in _zones)
        {
            bool shown = Shown(zone);
            disc.Visible = shown;
            if (shown) ZonesShown++;
            mat.SetShaderParameter("striking", striking ? 1f : 0f);
            mat.SetShaderParameter("rise", Mathf.Clamp(elapsed / FloodRise, 0f, 1f));
            foreach (var p in particles)
            {
                p.Visible = shown;
                p.Emitting = shown && striking;
            }
        }
    }

    public bool Shown(DisasterZone zone)
    {
        if (_fog.Disabled || zone.Player == _player || (zone.Player >= 0 && !_sim.AreEnemies(_player, zone.Player))) return true;
        var c = SimBridge.ToWorld(zone.Centre);
        return _fog.IsVisible((int)c.X, (int)c.Z);
    }

    private void Clear()
    {
        foreach (var z in _zones)
        {
            z.Disc.QueueFree();
            foreach (var p in z.Particles) p.QueueFree();
        }
        _zones.Clear();
        _shownWarning = (-1, -1);
        ZonesShown = 0;
    }

    private void Build(DisasterDef def)
    {
        Clear();
        _shownWarning = (_sim.DisasterWarnTick, def.Index);
        _shader ??= new Shader { Code = ZoneShader };
        var color = DisasterInfo.ColorOf(def.Kind);
        for (int i = 0; i < _sim.DisasterZones.Count; i++)
        {
            var zone = _sim.DisasterZones[i];
            var at = SimBridge.ToWorld(zone.Centre);
            var (mesh, low) = Disc(at.X, at.Z, zone.Radius);
            var mat = new ShaderMaterial { Shader = _shader };
            mat.SetShaderParameter("tint", new Vector3(color.R, color.G, color.B));
            mat.SetShaderParameter("kind", (int)def.Kind);
            mat.SetShaderParameter("radius", (float)zone.Radius);
            mat.SetShaderParameter("water", Mathf.Max(low, TerrainBuilder.WaterLevel) + 0.45f);
            var disc = new MeshInstance3D { Name = $"Zone{i}", Mesh = mesh, MaterialOverride = mat, Position = new Vector3(at.X, 0, at.Z),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(disc);
            float ground = GroundHeight.At(_map, at.X, at.Z);
            var particles = Particles(def.Kind, new Vector3(at.X, ground, at.Z), zone.Radius);
            foreach (var p in particles) AddChild(p);
            _zones.Add((zone, disc, mat, particles));
        }
    }

    /// <summary>A disc of the zone's radius that follows the ground, centred on the node; and the lowest ground it covers.</summary>
    private (ArrayMesh Mesh, float Low) Disc(float cx, float cz, int radius)
    {
        int n = Mathf.CeilToInt(radius / Step);
        int side = 2 * n + 1;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float low = float.MaxValue;
        for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                float x = (i - n) * Step, z = (j - n) * Step;
                float h = GroundHeight.At(_map, cx + x, cz + z);
                if (x * x + z * z <= radius * radius) low = Mathf.Min(low, h);
                st.AddVertex(new Vector3(x, h + 0.06f, z));
            }
        float limit = (radius + Step) * (radius + Step);
        for (int j = 0; j < side - 1; j++)
            for (int i = 0; i < side - 1; i++)
            {
                float x = (i - n + 0.5f) * Step, z = (j - n + 0.5f) * Step;
                if (x * x + z * z > limit) continue;
                int a = j * side + i, b = a + 1, c = a + side, d = c + 1;
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(c);
                st.AddIndex(b); st.AddIndex(d); st.AddIndex(c);
            }
        return (st.Commit(), low == float.MaxValue ? 0f : low);
    }

    private static List<CpuParticles3D> Particles(DisasterKind kind, Vector3 at, int radius) => kind switch
    {
        DisasterKind.Wildfire =>
        [
            Emitter(at, radius, 140, 0.9f, new Color(1f, 0.55f, 0.15f), Glow(new Color(1f, 0.5f, 0.12f)), new SphereMesh { Radius = 0.16f, Height = 0.45f, RadialSegments = 6, Rings = 3 },
                Vector3.Up, 1.2f, 2.4f, Vector3.Zero, 1f, 0.1f),
            Emitter(at + Vector3.Up * 0.8f, radius, 40, 4f, new Color(0.16f, 0.15f, 0.15f, 0.55f), Soft(), new SphereMesh { Radius = 0.55f, Height = 1.1f, RadialSegments = 6, Rings = 3 },
                Vector3.Up, 0.6f, 1.1f, new Vector3(0.25f, 0.1f, 0.1f), 0.6f, 1.8f),
        ],
        DisasterKind.Storm =>
        [
            Emitter(at + Vector3.Up * 7f, radius, 160, 0.9f, new Color(0.78f, 0.85f, 0.95f, 0.6f), Soft(), new BoxMesh { Size = new Vector3(0.04f, 0.9f, 0.04f) },
                new Vector3(0.35f, -1f, 0.1f), 7f, 9f, Vector3.Zero, 1f, 1f),
            Emitter(at + Vector3.Up * 1.5f, radius, 40, 1.6f, new Color(1f, 1f, 1f, 0.45f), Soft(), new BoxMesh { Size = new Vector3(1.6f, 0.03f, 0.05f) },
                new Vector3(1f, 0f, 0.3f), 6f, 9f, Vector3.Zero, 1f, 1f),
        ],
        DisasterKind.Heatwave =>
        [
            Emitter(at + Vector3.Up * 0.3f, radius, 90, 2.5f, new Color(1f, 0.8f, 0.45f, 0.45f), Soft(), new SphereMesh { Radius = 0.1f, Height = 0.2f, RadialSegments = 6, Rings = 3 },
                Vector3.Up, 0.8f, 1.4f, Vector3.Zero, 0.6f, 1.4f),
        ],
        DisasterKind.Thaw =>
        [
            Emitter(at + Vector3.Up * 0.2f, radius, 30, 2.5f, new Color(0.55f, 0.43f, 0.3f, 0.5f), Soft(), new SphereMesh { Radius = 0.3f, Height = 0.3f, RadialSegments = 6, Rings = 3 },
                Vector3.Up, 0.2f, 0.4f, Vector3.Zero, 0.8f, 1.4f),
        ],
        _ => [],
    };

    private static CpuParticles3D Emitter(Vector3 at, int radius, int amount, float lifetime, Color color, Material material, PrimitiveMesh mesh,
        Vector3 direction, float speedMin, float speedMax, Vector3 gravity, float scaleFrom, float scaleTo)
    {
        mesh.Material = material;
        var p = new CpuParticles3D
        {
            Position = at, Amount = amount, Lifetime = lifetime, Preprocess = lifetime, Emitting = false, LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = 0.1f,
            EmissionRingRadius = radius * 0.9f, EmissionRingInnerRadius = 0f,
            Direction = direction, Spread = 8f, InitialVelocityMin = speedMin, InitialVelocityMax = speedMax, Gravity = gravity,
            Mesh = mesh, Color = new Color(color.R, color.G, color.B), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ParticleFlagAlignY = direction != Vector3.Up,
        };
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, scaleFrom));
        curve.AddPoint(new Vector2(1, scaleTo));
        p.ScaleAmountCurve = curve;
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1, 1, 1, color.A));
        ramp.SetColor(1, new Color(1, 1, 1, 0));
        p.ColorRamp = ramp;
        return p;
    }

    private static Material Glow(Color c)
    {
        var m = Palette.Glow(c, 2.5f);
        m.VertexColorUseAsAlbedo = true;
        m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        return m;
    }

    private static Material Soft()
    {
        var m = Palette.Unshaded(Colors.White);
        m.VertexColorUseAsAlbedo = true;
        return m;
    }

    private const string ZoneShader = @"
shader_type spatial;
render_mode cull_disabled, depth_draw_never, unshaded, shadows_disabled;
uniform vec3 tint;
uniform int kind;
uniform float radius;
uniform float striking;
uniform float rise;
uniform float water;
varying vec2 local;
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p) { return vnoise(p) * 0.55 + vnoise(p * 2.3) * 0.3 + vnoise(p * 5.1) * 0.15; }
void vertex() {
    local = VERTEX.xz / radius;
    // The flood: water rises over the low ground and levels it.
    if (kind == 0 && striking > 0.5) VERTEX.y = max(VERTEX.y, mix(VERTEX.y, water, rise));
}
void fragment() {
    float r = length(local);
    if (r > 1.0) discard;
    float t = TIME;
    vec2 p = local * radius;
    float ang = atan(local.y, local.x);
    // The rim: dashes that turn, pulsing during the warning, a steady line once it strikes.
    float dash = step(0.45, fract(ang * 5.0 + t * 0.25));
    float pulse = 0.5 + 0.5 * sin(t * 5.0);
    float rim = smoothstep(0.92, 0.95, r) * (1.0 - smoothstep(0.985, 1.0, r));
    vec3 col = tint;
    float a;
    if (striking < 0.5) {
        float stripes = step(0.82, fract((p.x + p.y) * 0.35 - t * 0.6));
        a = max(rim * dash * (0.65 + 0.35 * pulse), (0.16 + 0.22 * stripes) * (0.65 + 0.35 * pulse) * (1.0 - smoothstep(0.85, 0.95, r)));
        col = mix(tint, vec3(1.0), 0.3 * stripes);
    } else {
        float fade = 1.0 - smoothstep(0.82, 1.0, r);
        if (kind == 0) {
            float n = fbm(p * 0.7 + vec2(t * 0.35, t * 0.2));
            float ripple = 0.5 + 0.5 * sin((p.x * 1.3 + p.y) * 2.0 + t * 2.5 + n * 6.0);
            col = mix(vec3(0.03, 0.17, 0.38), vec3(0.22, 0.48, 0.78), n * 0.7 + ripple * 0.3);
            col = mix(col, vec3(0.85, 0.93, 1.0), 0.6 * smoothstep(0.86, 0.94, r) * (1.0 - smoothstep(0.97, 1.0, r)));
            a = (0.62 + 0.2 * rise) * max(fade, 0.7 * (1.0 - smoothstep(0.97, 1.0, r)));
        } else if (kind == 1) {
            float n = fbm(p * 0.5 + vec2(0.0, -t * 0.8));
            float bands = 0.5 + 0.5 * sin(p.y * 3.0 - t * 3.0 + n * 8.0);
            col = mix(vec3(1.0, 0.45, 0.10), vec3(1.0, 0.85, 0.45), bands * n);
            a = (0.22 + 0.22 * n * bands) * fade;
        } else if (kind == 2) {
            float n = fbm(p * 0.8);
            float cracks = 1.0 - smoothstep(0.0, 0.05, abs(vnoise(p * 1.4) - 0.5));
            float puddles = smoothstep(0.62, 0.7, fbm(p * 0.35 + 7.0));
            col = mix(vec3(0.24, 0.16, 0.09), vec3(0.42, 0.30, 0.18), n);
            col = mix(col, vec3(0.30, 0.33, 0.30), 0.6 * puddles);
            col = mix(col, vec3(0.08, 0.05, 0.03), cracks);
            a = (0.72 + 0.2 * cracks) * fade;
        } else if (kind == 3) {
            float n = fbm(p * 0.9 + vec2(t * 0.3, -t * 0.9));
            float embers = pow(n, 3.0) * (0.7 + 0.3 * sin(t * 13.0 + hash(floor(p * 2.0)) * 6.28));
            col = mix(vec3(0.10, 0.06, 0.05), vec3(1.0, 0.45, 0.08), clamp(embers * 3.0, 0.0, 1.0));
            col = mix(col, vec3(1.0, 0.85, 0.35), clamp(embers * 6.0 - 1.5, 0.0, 1.0));
            a = (0.55 + 0.3 * embers) * fade;
        } else {
            vec2 swirl = vec2(ang * 3.0 + t * (1.4 - 0.8 * r), r * 5.0);
            float n = vnoise(swirl * 1.7) * 0.6 + vnoise(swirl * 4.3 + vec2(t * 0.6, 0.0)) * 0.4;
            col = mix(vec3(0.35, 0.40, 0.48), vec3(0.85, 0.90, 0.97), n);
            a = (0.25 + 0.35 * n) * fade;
        }
        a = max(a, rim * 0.8);
        if (rim > 0.0) col = mix(col, tint, rim);
    }
    ALBEDO = col;
    ALPHA = clamp(a, 0.0, 0.9);
}";
}
