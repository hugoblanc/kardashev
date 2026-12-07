using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Drone d'attaque: built by art/models/drone.py, drawn at its flying height (<see cref="EntityVisual.FlyHeight"/>
/// once scaled). It hovers, leans into its flight, spins its four rotors, aims its chin gun and kicks back on a shot.
/// A soft blob on the ground, right below it, tells where it flies.
/// </summary>
public sealed class DroneModel : GlbModel
{
    // Height 1.9 (above the rotors) is also what Ui/IconFactory centres the drone icon on.
    public static readonly ModelSpec Spec = new("drone", ModelKind.Unit, 1.9f, 1, (owner, seed) => new DroneModel(owner, seed),
    [
        new("Vol stationnaire", ModelState.Default, 2.8f),
        new("Vol", ModelState.Default with { Speed = FlySpeed }, 0.6f),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = 0.9f }, 1.2f),
        new("Tir, départ", Shot(0.02f), 1.2f),
        new("Tir, recul", Shot(0.1f), 1.2f),
        new("Tir, retour", Shot(0.3f), 1.2f),
    ]);

    /// <summary>World speed of the drone in the content (4 tiles per second).</summary>
    private const float FlySpeed = 4f;
    private const float Lean = 0.2f;
    /// <summary>Height of the shadow projection box: from below the ground to just under the drone's belly.</summary>
    private const float ShadowReach = 1.6f;

    private static Texture2D? _blob;

    private readonly VehicleMotion.Recoil _recoil = new(Distance: 0f, Rock: 0.14f);
    private readonly VehicleMotion.ShotClock _shot = new();
    private readonly Node3D? _body, _gun, _flash;
    private readonly Node3D?[] _rotors = new Node3D?[4];
    private readonly Vector3 _bodyRest;
    private readonly Decal _shadow;
    private float _lean, _spin;

    private DroneModel(int owner, int seed) : base("drone", owner, seed)
    {
        _body = Part("Body");
        _gun = Part("Gun");
        _flash = Part("Flash");
        _bodyRest = _body?.Position ?? new Vector3(0, 1.5f, 0);
        for (int i = 0; i < 4; i++) _rotors[i] = Part($"rotor_{i}");
        if (_flash != null) _flash.Visible = false;
        // The sun would throw the drone's shadow 1.5 m aside, where it reads as a second drone: a blob right below
        // replaces it. A decal drapes over the ground, low roofs and units underneath, and stops under the drone.
        NoShadow(Scene);
        _shadow = new Decal
        {
            Name = "GroundShadow",
            Size = new Vector3(0.8f, ShadowReach, 0.8f),
            Position = new Vector3(0, ShadowReach / 2f - 0.3f, 0),
            TextureAlbedo = _blob ??= Blob(),
            UpperFade = 0.05f,
            LowerFade = 0.05f,
        };
        Root.AddChild(_shadow);
    }

    private static ModelState Shot(float since) =>
        ModelState.Default with { Action = UnitAction.Attack, Aiming = true, AimYaw = 0.6f, SinceShot = since };

    public override void Animate(in ModelState s)
    {
        float bob = Mathf.Sin(s.Time * 2.2f + Seed) * 0.04f;
        _lean = Mathf.Lerp(_lean, s.Moving ? Lean : 0f, 1f - Mathf.Exp(-s.Dt * 5f));
        if (_gun != null) Turrets.Aim(_gun, s);
        float since = _shot.Read(s);
        if (_body != null)
        {
            _body.Position = _bodyRest + new Vector3(0, bob, 0);
            _body.Quaternion = _recoil.Tilt(since, _gun?.Rotation.Y ?? 0f) * new Quaternion(Vector3.Back, -_lean);
        }
        if (_flash != null) _flash.Visible = since < 0.06f;

        // Neighbouring rotors turn opposite ways, as on a real quadcopter.
        _spin = Mathf.PosMod(_spin + s.Dt * (s.Moving ? 34f : 26f), Mathf.Tau);
        for (int i = 0; i < 4; i++)
            if (_rotors[i] is { } r) r.Rotation = new Vector3(0, i % 2 == 0 ? _spin : -_spin, 0);

        // Like a penumbra, the blob tightens when the drone dips.
        _shadow.Scale = new Vector3(1f + bob * 2f, 1f, 1f + bob * 2f);
    }

    private static Texture2D Blob()
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0, 0, 0, 0.6f));
        ramp.SetColor(1, new Color(0, 0, 0, 0f));
        ramp.AddPoint(0.6f, new Color(0, 0, 0, 0.45f));
        return new GradientTexture2D
        {
            Gradient = ramp, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 64, Height = 64,
        };
    }

    private static void NoShadow(Node node)
    {
        if (node is GeometryInstance3D g) g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        foreach (var c in node.GetChildren()) NoShadow(c);
    }
}
