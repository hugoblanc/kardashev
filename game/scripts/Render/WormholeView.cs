using System.Collections.Generic;
using Godot;
using Kardashev.Client.Prototypes.Space;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// The wormholes of decision 84. In the galaxy, one at each exit (Theatre.Exits), beside the Citadel's spot: dormant,
/// a faint slow vortex, until someone comes out of it, then open, brighter and faster, with a flash and a wave the moment
/// the Citadel arrives. Like the rest of the scenery it shows once explored; an enemy's exit only opens on screen when the
/// player sees it, so that nothing tells where the others came out. In the solar system, the mouth above each Grand
/// Faisceau that opened the galaxy, when the player sees that Faisceau.
/// </summary>
public sealed partial class WormholeView : Node3D
{
    /// <summary>Pale violet-white: neither a player's colour, nor the black hole's orange, nor the ruins' cyan.</summary>
    public static readonly Color Tint = new(0.8f, 0.72f, 1f);
    /// <summary>Distance in tiles from the Citadel's centre to its wormhole, away from the black hole.</summary>
    public const float FromCitadel = 7.5f;
    public const float Radius = 3.2f;
    private const float BurstSeconds = 2.6f, FlashEnergy = 3f;

    private Simulation _sim = null!;
    private FogOfWar _fog = null!;
    private int _player, _theatre;
    private readonly List<Exit> _exits = new();
    private readonly Dictionary<int, Node3D> _mouths = new();
    private float _clock;

    private sealed class Exit
    {
        public required Node3D Node;
        public required ShaderMaterial Vortex;
        public required Vector3 At;
        public bool Open;
        public float Burst = -1f;
        public MeshInstance3D? Wave;
        public OmniLight3D? Flash;
    }

    /// <summary>Whether this map has wormholes to draw: the galaxy's exits, or the system's mouths in a match that has the galaxy.</summary>
    public static bool Wanted(Simulation sim, int theatre) =>
        sim.Theatres[theatre].DrawsExits || (sim.Theatres[theatre].Def.Generator == TheatreGenerator.Solar && sim.GreatBeamOpensGalaxy);

    public void Init(Simulation sim, FogOfWar fog, int player, int theatre)
    {
        Name = "Wormholes";
        _sim = sim;
        _fog = fog;
        _player = player;
        _theatre = theatre;
        var t = sim.Theatres[theatre];
        if (!t.DrawsExits) return;
        for (int e = 0; e < t.Exits.Count; e++)
        {
            var at = ExitPoint(t, e);
            var vortex = VortexMaterial();
            var node = Vortex($"Wormhole{e}", vortex, Radius);
            node.Position = at;
            node.Visible = false;
            AddChild(node);
            _exits.Add(new Exit { Node = node, Vortex = vortex, At = at });
        }
        Update(0f);
    }

    /// <summary>Where the wormhole of an exit stands: beside its Citadel's spot, on the side away from the black hole.</summary>
    public static Vector3 ExitPoint(Theatre t, int exit)
    {
        var zone = t.Exits[exit];
        float half = Kardashev.Sim.World.GalaxyMapGenerator.CitadelSize / 2f;
        var citadel = new Vector3(zone.AnchorX + half, 0, zone.AnchorY + half);
        var outward = (citadel - new Vector3(t.Hub.X, 0, t.Hub.Y)).Normalized();
        return citadel + outward * FromCitadel;
    }

    public override void _Process(double delta) => Update((float)delta);

    private void Update(float dt)
    {
        if (_sim == null) return;
        var t = _sim.Theatres[_theatre];
        for (int e = 0; e < _exits.Count; e++)
        {
            var x = _exits[e];
            int cx = Mathf.FloorToInt(x.At.X), cy = Mathf.FloorToInt(x.At.Z);
            if (!x.Node.Visible && _fog.IsExplored(cx, cy)) x.Node.Visible = true;
            int holder = t.HolderOfExit(e);
            if (!x.Open && holder >= 0 && (!_sim.AreEnemies(_player, holder) || _fog.IsVisible(cx, cy)))
            {
                x.Open = true;
                x.Node.Visible = true;
                SetOpen(x.Vortex, true);
                // Seen as it happens (or one's own and allies' arrival): the flash; found later, only the open wormhole.
                if (_sim.Tick - _sim.Players[holder].ArrivedAt(_theatre) < 3 * Simulation.TicksPerSecond) StartBurst(x);
            }
            if (x.Burst >= 0) StepBurst(x, dt);
        }
        _clock += dt;
        if (t.Def.Generator == TheatreGenerator.Solar && (_clock >= 0.5f || dt == 0f))
        {
            _clock = 0;
            UpdateMouths();
        }
    }

    /// <summary>A Grand Faisceau that opened the galaxy carries the wormhole's mouth, seen whenever the Faisceau is.</summary>
    private void UpdateMouths()
    {
        var seen = new HashSet<int>();
        foreach (var p in _sim.Players)
        {
            if (!p.GreatBeamDone || _sim.FindGreatBeam(p.Index) is not { IsComplete: true } beam || beam.Theatre != _theatre || !_fog.CanSee(beam)) continue;
            seen.Add(beam.Id);
            if (_mouths.ContainsKey(beam.Id)) continue;
            var vortex = VortexMaterial();
            SetOpen(vortex, true);
            var mouth = Vortex($"Mouth{beam.Id}", vortex, 2.4f);
            float size = _sim.BuildingDef(beam).Size;
            mouth.Position = new Vector3(beam.TileX + size / 2f, 3.2f, beam.TileY + size / 2f);
            AddChild(mouth);
            _mouths[beam.Id] = mouth;
        }
        foreach (var id in new List<int>(_mouths.Keys))
            // An enemy's Faisceau destroyed under the fog keeps its mouth until its spot is seen again: its last state seen.
            if (!seen.Contains(id) && _sim.Get(id) == null
                && _fog.IsVisible(Mathf.FloorToInt(_mouths[id].Position.X), Mathf.FloorToInt(_mouths[id].Position.Z)))
            {
                _mouths[id].QueueFree();
                _mouths.Remove(id);
            }
    }

    private void StartBurst(Exit x)
    {
        x.Burst = 0;
        x.Wave = SpaceKit.Ring(1f, 0.05f, Tint with { A = 0.9f }, 128);
        x.Wave.Position = new Vector3(0, 0.06f, 0);
        x.Node.AddChild(x.Wave);
        x.Flash = new OmniLight3D { Position = new Vector3(0, 3, 0), OmniRange = 18, LightColor = Tint, LightEnergy = FlashEnergy };
        x.Node.AddChild(x.Flash);
    }

    /// <summary>A wave that runs out over the Citadel and fades, a flash that dies, and the vortex spinning fast then settling.</summary>
    private static void StepBurst(Exit x, float dt)
    {
        x.Burst += dt;
        float k = Mathf.Min(1f, x.Burst / BurstSeconds);
        float wave = Radius + 14f * Mathf.Sqrt(k);
        x.Wave!.Scale = new Vector3(wave, 1, wave);
        ((StandardMaterial3D)x.Wave.MaterialOverride).AlbedoColor = Tint with { A = 0.9f * (1f - k) };
        x.Flash!.LightEnergy = FlashEnergy * (1f - k) * (1f - k);
        x.Vortex.SetShaderParameter("spin", Mathf.Lerp(1.6f, 0.45f, k));
        x.Vortex.SetShaderParameter("strength", Mathf.Lerp(2.4f, 1f, k));
        if (k < 1f) return;
        x.Wave.QueueFree();
        x.Flash.QueueFree();
        x.Wave = null;
        x.Flash = null;
        x.Burst = -1f;
    }

    private static void SetOpen(ShaderMaterial m, bool open)
    {
        m.SetShaderParameter("strength", open ? 1f : 0.35f);
        m.SetShaderParameter("spin", open ? 0.45f : 0.08f);
    }

    /// <summary>A flat vortex: spiral arms winding into a dark core, a bright rim, and a soft glow around.</summary>
    private static Node3D Vortex(string name, ShaderMaterial vortex, float radius)
    {
        var root = new Node3D { Name = name };
        root.AddChild(new MeshInstance3D
        {
            Name = "Core", Mesh = new CylinderMesh { TopRadius = radius * 0.3f, BottomRadius = radius * 0.3f, Height = 0.02f, RadialSegments = 32 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0, 0, 0), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            Position = new Vector3(0, 0.03f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "Spiral", Mesh = new PlaneMesh { Size = new Vector2(2 * radius, 2 * radius) }, MaterialOverride = vortex,
            Position = new Vector3(0, 0.05f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        root.AddChild(SpaceKit.Glow(radius * 2.2f, Tint with { A = 0.14f }));
        return root;
    }

    private static Shader? _shader;

    private static ShaderMaterial VortexMaterial()
    {
        _shader ??= new Shader
        {
            Code = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
uniform vec3 tint : source_color = vec3(0.8, 0.72, 1.0);
uniform float strength = 1.0;
uniform float spin = 0.45;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float a = atan(p.y, p.x);
    float arms = 0.5 + 0.5 * sin(3.0 * a + 6.0 * log(r + 0.04) + TIME * spin * 6.2832);
    float body = smoothstep(1.0, 0.7, r) * smoothstep(0.26, 0.5, r);
    float rim = exp(-pow((r - 0.84) / 0.07, 2.0));
    float v = body * (0.2 + 0.8 * arms * arms) * 0.75 + rim * 0.9;
    ALBEDO = tint * v * strength;
}",
        };
        var m = new ShaderMaterial { Shader = _shader };
        m.SetShaderParameter("tint", new Vector3(Tint.R, Tint.G, Tint.B));
        SetOpen(m, false);
        return m;
    }
}
