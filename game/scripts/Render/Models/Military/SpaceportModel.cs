using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centre spatial (4x4): built by art/models/spaceport.py. The rocket on its pad is the focal point of a match.
/// Running: the tower beacon blinks, the rocket vents a thin plume of vapour, steam drifts out of the flame trench.
/// Producing: the beacon blinks faster.
/// Planetary project (<see cref="ProjectTarget"/>): the pad ring, the rocket bands, the tower rings and the engines
/// glow in the team colour, the crew arm swings away,
/// steam billows all around the pad - the countdown look.
/// </summary>
public sealed class SpaceportModel : GlbModel
{
    /// <summary>
    /// Hook for the interface: a spaceport whose <see cref="ModelState.TargetKey"/> is this value shows the
    /// planetary project in progress (EntityVisual sets it for the spaceport running the project).
    /// </summary>
    public const string ProjectTarget = "planetary_project";

    public static readonly ModelSpec Spec = new("spaceport", ModelKind.Building, 4.0f, 4, (owner, seed) => new SpaceportModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("Terminé", ModelState.Default, 4f),
        new("En production", ModelState.Default with { Producing = true }, 4f),
        new("Projet planétaire", ModelState.Default with { Producing = true, TargetKey = ProjectTarget }, 8f),
    ]);

    private readonly Node3D? _arm, _beacon, _fx, _engines;
    private readonly CpuParticles3D _vent, _trench, _billow;
    private float _project;

    private SpaceportModel(int owner, int seed) : base("spaceport", owner, seed)
    {
        _arm = Part("Arm");
        _beacon = Part("Beacon");
        _fx = Part("ProjectFx");
        _engines = Part("ProjectEngines");
        if (_fx != null) _fx.Visible = false;
        if (_engines != null) _engines.Visible = false;
        // Blender (x, y, z) is Godot (x, z, -y): positions taken from spaceport.py.
        _vent = Vapour("SteamVent", new Vector3(0.57f, 2.55f, -0.1f), new Vector3(1f, -0.2f, 0.3f), 15f, 0.45f, 0.09f, 12, 1.8f, 0.7f);
        _trench = Vapour("SteamTrench", new Vector3(1.85f, 0.15f, -0.1f), new Vector3(1f, 0.7f, 0.1f), 25f, 0.5f, 0.18f, 14, 2.6f, 0.65f);
        _billow = Vapour("SteamProject", new Vector3(0.35f, 0.45f, -0.1f), Vector3.Up, 70f, 0.8f, 0.3f, 44, 3f, 0.85f);
        _billow.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _billow.EmissionSphereRadius = 0.45f;
        _billow.Gravity = new Vector3(0.05f, 0.25f, 0f);
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool running = s.Complete && !s.OnStrike;
        bool project = running && s.TargetKey == ProjectTarget;
        _project = Mathf.MoveToward(_project, project ? 1f : 0f, s.Dt * 0.5f);
        float p = Mathf.SmoothStep(0f, 1f, _project);

        Switch(_vent, running);
        Switch(_trench, running);
        Switch(_billow, project);

        if (_fx != null) _fx.Visible = p > 0.02f;
        if (_engines != null)
        {
            _engines.Visible = p > 0.02f;
            float flicker = 1f + 0.12f * Mathf.Sin(s.Time * 31f) + 0.08f * Mathf.Sin(s.Time * 17f + Seed);
            _engines.Scale = new Vector3(flicker, Mathf.Max(p, 0.05f) * flicker, flicker);
        }
        if (_arm != null) _arm.Rotation = new Vector3(0, 1.4f * p, 0);  // swings back towards the tower, off the fairing
        if (_beacon != null)
        {
            float period = project ? 0.35f : s.Producing ? 0.7f : 1.4f;
            _beacon.Visible = running && Mathf.PosMod(s.Time + Seed * 0.17f, period) < period * 0.45f;
        }
    }

    /// <summary>Restarting replays the preprocess: the vapour is already there when it switches on.</summary>
    private static void Switch(CpuParticles3D p, bool on)
    {
        if (on && !p.Emitting) p.Restart();
        p.Emitting = on;
    }

    /// <summary>Soft white vapour puffs that grow and fade, off until <see cref="Switch"/> turns them on.</summary>
    private CpuParticles3D Vapour(string name, Vector3 at, Vector3 dir, float spread, float speed, float size, int amount, float life, float alpha)
    {
        var p = new CpuParticles3D
        {
            Name = name, Position = at, Amount = amount, Lifetime = life, Preprocess = life, Emitting = false,
            Direction = dir, Spread = spread, InitialVelocityMin = speed * 0.6f, InitialVelocityMax = speed,
            Gravity = new Vector3(0.04f, 0.14f, 0f), DampingMin = 0.3f, DampingMax = 0.6f, LocalCoords = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 8, Rings = 4 };
        var mat = Palette.Unshaded(new Color(0.94f, 0.95f, 0.96f, alpha));
        mat.VertexColorUseAsAlbedo = true;
        mesh.Material = mat;
        p.Mesh = mesh;
        var grow = new Curve();
        grow.AddPoint(new Vector2(0, 0.5f));
        grow.AddPoint(new Vector2(1, 2.2f));
        p.ScaleAmountCurve = grow;
        var fade = new Gradient();
        fade.SetColor(0, new Color(1, 1, 1, alpha));
        fade.SetColor(1, new Color(1, 1, 1, 0));
        p.ColorRamp = fade;
        Root.AddChild(p);
        return p;
    }
}
