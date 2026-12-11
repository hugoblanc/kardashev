using System.Collections.Generic;
using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Render;

/// <summary>
/// The desert's sandstorms (docs/design/rapport-biomes.md): a swirling dome of dust over each storm of the simulation, the size of the
/// area where sight and range drop. Weather is the same for every player, so it shows through the fog.
/// </summary>
public sealed partial class StormView : Node3D
{
    private const float DomeHeight = 4.5f;
    private Simulation _sim = null!;
    private readonly List<MeshInstance3D> _domes = new();

    public static StormView? For(Simulation sim, int theatre) => sim.StormsOn(theatre) ? new StormView { Name = "Storms", _sim = sim } : null;

    public override void _Ready()
    {
        float radius = _sim.Content.StormRadius;
        var mesh = new SphereMesh { Radius = radius, Height = DomeHeight * 2f, RadialSegments = 40, Rings = 16 };
        var mat = new ShaderMaterial { Shader = new Shader { Code = DustShader } };
        mat.SetShaderParameter("radius", radius);
        for (int i = 0; i < _sim.Storms.Count; i++)
        {
            var dome = new MeshInstance3D { Name = $"Storm{i}", Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _domes.Add(dome);
            AddChild(dome);
        }
        _Process(0);
    }

    public override void _Process(double delta)
    {
        var storms = _sim.Storms;
        for (int i = 0; i < _domes.Count && i < storms.Count; i++)
        {
            var at = SimBridge.ToWorld(storms[i]);
            _domes[i].Position = new Vector3(at.X, -0.3f, at.Z);
        }
    }

    private const string DustShader = @"
shader_type spatial;
render_mode cull_disabled, depth_draw_never, unshaded;
uniform float radius;
varying vec3 local;
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
void vertex() { local = VERTEX; }
void fragment() {
    float r = length(local.xz) / radius;
    float a = atan(local.z, local.x);
    float t = TIME;
    // Dust bands that wind around the eye, faster near it.
    vec2 swirl = vec2(a * 3.0 + t * (0.9 - 0.5 * r), r * 5.0 - local.y * 0.6);
    float n = vnoise(swirl * 1.7) * 0.6 + vnoise(swirl * 4.3 + vec2(t * 0.4, 0.0)) * 0.4;
    // Seen from above, the dome's top is what shows: thick in the middle, thinning to nothing at the edge.
    float rim = 1.0 - smoothstep(0.45, 1.0, r);
    ALBEDO = mix(vec3(0.66, 0.50, 0.32), vec3(0.90, 0.78, 0.58), n);
    ALPHA = clamp((0.35 + 0.5 * n) * rim, 0.0, 0.8);
}";
}
