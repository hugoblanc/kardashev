using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// What every model shows the same way, on top of its own animation: a strike picket in front of a building on
/// strike (brazier, placards, banner and one of the owner's workers), smoke when a building or a machine is damaged,
/// then fire. Created by <see cref="Model.Update"/> the first time it is needed: a healthy, working entity pays nothing.
/// </summary>
public sealed class ModelDressing
{
    /// <summary>Health below which a building or a machine smokes, then burns.</summary>
    public const float SmokeBelow = 0.6f, FireBelow = 0.3f;

    private readonly Model _model;
    private readonly ModelSpec? _spec;
    private PicketModel? _picket;
    private Model? _striker;
    private CpuParticles3D? _smokeA, _smokeB, _fire;

    public ModelDressing(Model model)
    {
        _model = model;
        _spec = ModelRegistry.Find(model.Root.Name);
    }

    /// <summary>Only buildings strike, only buildings and machines burn: infantry and workers just fall.</summary>
    public static bool Concerns(ModelSpec? spec) => spec != null && (spec.Kind == ModelKind.Building || spec.Machine);

    public void Update(in ModelState s)
    {
        if (_spec == null) return;
        if (_spec.Kind == ModelKind.Building) Picket(s);
        Damage(s);
    }

    private void Picket(in ModelState s)
    {
        bool on = s.OnStrike && s.Complete;
        if (on && _picket == null) BuildPicket();
        if (_picket == null) return;
        _picket.Root.Visible = on;
        if (_striker != null) _striker.Root.Visible = on;
        if (!on) return;
        _picket.Flicker(s.Time);
        _striker?.Animate(ModelState.Default with { Time = s.Time, Dt = s.Dt });
    }

    /// <summary>The picket stands just in front of the footprint, on the camera side, slightly right of centre.</summary>
    private void BuildPicket()
    {
        float half = _spec!.Footprint / 2f;
        _picket = new PicketModel(_model.Owner, _model.Seed);
        _picket.Root.Position = new Vector3(half * 0.35f, 0, half + 0.22f);
        _model.Root.AddChild(_picket.Root);
        // A nation's striker ("striker_<nation>", a skinned worker brandishing a placard), else the shared worker.
        _striker = ModelRegistry.Create(ModelFactory.ModelKey("striker", ModelFactory.OwnerNation(_model.Owner)), ModelKind.Unit, _model.Owner, _model.Seed + 1);
        _striker.Root.Scale = Vector3.One * EntityVisual.UnitScale;
        // Units face +X: a quarter turn makes it face the camera, beside the brazier.
        _striker.Root.Position = _picket.Root.Position + new Vector3(-0.32f, 0, 0.12f);
        _striker.Root.Rotation = new Vector3(0, -Mathf.Pi / 2f + 0.5f, 0);
        _model.Root.AddChild(_striker.Root);
    }

    private void Damage(in ModelState s)
    {
        float h = s.Complete ? s.Health : 1f;
        if (h < SmokeBelow && _smokeA == null) BuildDamage();
        if (_smokeA == null) return;
        _smokeA.Emitting = h < SmokeBelow;
        _smokeB!.Emitting = h < FireBelow;
        _fire!.Emitting = h < FireBelow;
    }

    /// <summary>Two plumes and a fire at fixed spots of the model, so a damaged building always smokes from the same roof.</summary>
    private void BuildDamage()
    {
        bool building = _spec!.Kind == ModelKind.Building;
        float fp = _spec.Footprint, top = _spec.Height;
        var a = building ? new Vector3(-fp * 0.18f, top * 0.55f, -fp * 0.08f) : new Vector3(-0.12f, top * 0.6f, 0f);
        var b = building ? new Vector3(fp * 0.2f, top * 0.4f, fp * 0.12f) : new Vector3(0.1f, top * 0.5f, 0.05f);
        float size = building ? 0.22f + 0.04f * fp : 0.1f;
        _smokeA = Plume(a, new Color(0.18f, 0.17f, 0.17f, 0.7f), size);
        _smokeB = Plume(b, new Color(0.12f, 0.11f, 0.11f, 0.8f), size * 1.2f);
        _fire = Fire(b, building ? 0.11f + 0.02f * fp : 0.06f);
    }

    private CpuParticles3D Plume(Vector3 at, Color color, float size)
    {
        ModelKit.Smoke(_model.Root, at, color, size);
        var p = (CpuParticles3D)_model.Root.GetChild(_model.Root.GetChildCount() - 1);
        p.Name = "Damage";  // not "Smoke": BuildingModel switches its own plumes by name
        p.Emitting = false;
        return p;
    }

    private static readonly Material FireMaterial = FireMat();

    private CpuParticles3D Fire(Vector3 at, float size)
    {
        var p = new CpuParticles3D
        {
            Name = "Fire", Position = at, Amount = 14, Lifetime = 0.6f, Emitting = false,
            Direction = Vector3.Up, Spread = 18f, InitialVelocityMin = 0.5f, InitialVelocityMax = 0.9f, Gravity = Vector3.Zero,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = size,
            Mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 6, Rings = 3, Material = FireMaterial },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 1f));
        curve.AddPoint(new Vector2(1, 0.1f));
        p.ScaleAmountCurve = curve;
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1f, 0.85f, 0.4f));
        ramp.SetColor(1, new Color(0.9f, 0.25f, 0.05f, 0.6f));
        p.ColorRamp = ramp;
        _model.Root.AddChild(p);
        return p;
    }

    private static Material FireMat()
    {
        var m = Palette.Glow(new Color(1f, 0.55f, 0.15f), 3f);
        m.VertexColorUseAsAlbedo = true;
        return m;
    }

    /// <summary>The picket of art/models/picket.py: its flames flicker.</summary>
    private sealed class PicketModel : GlbModel
    {
        public PicketModel(int owner, int seed) : base("picket", owner, seed) { }

        public void Flicker(float time)
        {
            if (Part("Flame") is not { } flame) return;
            float t = time + Seed * 0.7f;
            flame.Scale = new Vector3(1f + 0.12f * Mathf.Sin(t * 19f), 0.8f + 0.3f * Mathf.Abs(Mathf.Sin(t * 11f) + 0.4f * Mathf.Sin(t * 27f)), 1f + 0.12f * Mathf.Cos(t * 17f));
        }
    }
}
